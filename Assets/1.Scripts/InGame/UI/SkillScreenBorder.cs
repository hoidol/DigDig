using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-07 사용자) 용사 스킬을 쓰면 화면 테두리가 용사 에너지 색으로 빛남 → "스킬 적용 중"을 확실하게 보여 줌
// - 효과가 이어지는 스킬(칼날 회오리·화살비·매의 눈 등, HeroSlimeAbility.IsSkillRunning) = 발동 중 내내 테두리 + 맥박, 끝나면 사라짐
// - 즉시 끝나는 스킬(대검·저주 등) = flashTime 동안 번쩍하고 사라짐
// - 위쪽 가운데 글씨 = "스킬 이름 발동 중" (가장 최근 스킬)
// 씬 오브젝트 = InGame 씬 루트 SkillScreenBorderCanvas (메뉴 Tools/InGame/Add SkillScreenBorder To Scene), 모양·색·두께는 씬에서 수정
// 터치는 막지 않음 (모든 Image raycastTarget 끔). 정렬 -1 = 필드 위, 다른 UI 아래
public class SkillScreenBorder : MonoBehaviour
{
    [Tooltip("평소 꺼 두는 연출 묶음")]
    public CanvasGroup root;
    [Tooltip("넓고 흐린 테두리 빛 (Sliced, 가운데 비움)")]
    public Image glowImage;
    [Tooltip("가장자리 선명한 선 (Sliced, 가운데 비움)")]
    public Image edgeImage;
    [Tooltip("위쪽 가운데 \"OO 발동 중\" (비우면 표시 안 함)")]
    public TMP_Text label;

    [Header("연출")]
    public float fadeInTime = 0.15f;
    public float fadeOutTime = 0.35f;
    [Tooltip("즉시 끝나는 스킬의 번쩍임 시간 (실제 시간)")]
    public float flashTime = 0.6f;
    [Tooltip("발동 중 맥박 (투명도 폭·속도)")]
    [Range(0f, 1f)] public float pulseAmount = 0.35f;
    public float pulseSpeed = 5f;
    [Tooltip("가장자리 선에 섞을 흰색")]
    [Range(0f, 1f)] public float edgeWhiteMix = 0.35f;

    struct Running { public HeroSlimeAbility hero; public int skill; }

    readonly List<Running> running = new();
    float flashRemain;
    float alpha;
    Color color = Color.white;
    HeroSlimeAbility labelHero;
    int labelSkill = -1;

    public bool IsShowing => alpha > 0.001f;
    public Color CurrentColor => color;
    public string CurrentLabel => label != null ? label.text : "";

    void Awake()
    {
        if (root != null)
        {
            root.alpha = 0f;
            root.blocksRaycasts = false;
            root.interactable = false;
            root.gameObject.SetActive(false);
        }
        GameEventBus.Subscribe<HeroSkillUsedEvent>(OnSkillUsed);
    }

    void OnDestroy() => GameEventBus.Unsubscribe<HeroSkillUsedEvent>(OnSkillUsed);

    void OnSkillUsed(HeroSkillUsedEvent e)
    {
        if (e.hero == null)
            return;
        if (root == null)
        {
            Debug.LogWarning("[SkillScreenBorder] root 연결 없음 → 메뉴 Tools/InGame/Add SkillScreenBorder To Scene");
            return;
        }
        color = e.hero.energyColor;
        color.a = 1f;
        running.RemoveAll(r => r.hero == e.hero && r.skill == e.skill);
        running.Add(new Running { hero = e.hero, skill = e.skill });
        flashRemain = flashTime;
        labelHero = e.hero;
        labelSkill = e.skill;
        if (label != null)
            label.text = string.Format(TranslateManager.GetText("SkillBorder_Running"), e.hero.GetSkillName(e.skill));
        ApplyColor();
        root.gameObject.SetActive(true);
    }

    void Update()
    {
        if (root == null)
            return;
        running.RemoveAll(r => r.hero == null || !r.hero.IsSkillRunning(r.skill));
        float dt = Time.unscaledDeltaTime;
        flashRemain -= dt;
        bool show = running.Count > 0 || flashRemain > 0f;
        // 글씨는 아직 발동 중인 스킬을 가리킴 (최근 스킬이 끝났으면 남은 것)
        if (running.Count > 0 && !running.Exists(r => r.hero == labelHero && r.skill == labelSkill))
        {
            Running last = running[^1];
            labelHero = last.hero;
            labelSkill = last.skill;
            color = last.hero.energyColor;
            color.a = 1f;
            ApplyColor();
            if (label != null)
                label.text = string.Format(TranslateManager.GetText("SkillBorder_Running"), last.hero.GetSkillName(last.skill));
        }
        float target = show ? 1f : 0f;
        float speed = show ? 1f / Mathf.Max(0.01f, fadeInTime) : 1f / Mathf.Max(0.01f, fadeOutTime);
        alpha = Mathf.MoveTowards(alpha, target, speed * dt);
        float pulse = running.Count > 0 ? 1f - pulseAmount * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * pulseSpeed)) : 1f;
        root.alpha = alpha * pulse;
        if (alpha <= 0f && !show && root.gameObject.activeSelf)
            root.gameObject.SetActive(false);
    }

    void ApplyColor()
    {
        if (glowImage != null)
            glowImage.color = color;
        if (edgeImage != null)
            edgeImage.color = Color.Lerp(color, Color.white, edgeWhiteMix);
        if (label != null)
            label.color = Color.Lerp(color, Color.white, 0.5f);
    }
}
