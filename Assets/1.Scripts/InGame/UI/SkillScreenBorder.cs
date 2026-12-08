using TMPro;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-07 사용자) 용사 스킬 화면 테두리 (용사 에너지 색 Glow·Edge + 위쪽 글씨)
// (2026-12-08 사용자) 보이는 때 = 스킬을 쓰려고 위치·적을 눌러야 하는 동안만 (제일검 검기 질주·기사 심판의 대검 등 위치 지정 스킬 조준 중, HeroSkillHud.StartAim)
//   → 누르거나 취소하면 사라짐. 스킬이 발동 중일 때는 안 보임 (이전: 발동 중 내내·즉시 스킬 번쩍임)
//   글씨 = "스킬 이름 · 원하는 위치를 누르세요" (안내 = HeroSlimeAbility.GetTargetPickTextKey)
// 씬 오브젝트 = InGame 씬 루트 SkillScreenBorderCanvas (메뉴 Tools/InGame/Add SkillScreenBorder To Scene), 모양·색·두께는 씬에서 수정
// 터치는 막지 않음 (모든 Image raycastTarget 끔). 정렬 -1 = 필드 위, 다른 UI 아래
// 켜고 끄기 = 이 오브젝트(SkillScreenBorderCanvas) 자체 → 안 보일 땐 Canvas·Update 모두 꺼짐 (Root는 항상 켜 둠, 투명도만)
//   HeroSkillHud가 ShowAim/HideAim을 직접 부름 → 씬에 꺼진 채 저장돼 있어도 찾아서 켬
public class SkillScreenBorder : MonoBehaviour
{
    [Tooltip("연출 묶음 투명도 (켜고 끄기는 이 오브젝트 자체)")]
    public CanvasGroup root;
    [Tooltip("넓고 흐린 테두리 빛 (Sliced, 가운데 비움)")]
    public Image glowImage;
    [Tooltip("가장자리 선명한 선 (Sliced, 가운데 비움)")]
    public Image edgeImage;
    [Tooltip("위쪽 가운데 \"스킬 이름 · 원하는 위치를 누르세요\" (비우면 표시 안 함)")]
    public TMP_Text label;

    [Header("연출 (실제 시간)")]
    public float fadeInTime = 0.15f;
    public float fadeOutTime = 0.25f;
    [Tooltip("조준 중 맥박 (투명도 폭·속도)")]
    [Range(0f, 1f)] public float pulseAmount = 0.35f;
    public float pulseSpeed = 5f;
    [Tooltip("가장자리 선에 섞을 흰색")]
    [Range(0f, 1f)] public float edgeWhiteMix = 0.35f;

    bool aiming;
    float alpha;
    Color color = Color.white;
    bool activatingForShow;
    static SkillScreenBorder instance;

    public bool IsShowing => gameObject.activeSelf && alpha > 0.001f;
    public bool IsAiming => aiming;
    public Color CurrentColor => color;
    public string CurrentLabel => label != null ? label.text : "";

    void Awake()
    {
        if (root != null)
        {
            root.alpha = 0f;
            root.blocksRaycasts = false;
            root.interactable = false;
            root.gameObject.SetActive(true);
        }
        if (!activatingForShow)
            gameObject.SetActive(false); // 평소엔 캔버스째 꺼 둠
    }

    void OnDestroy()
    {
        if (instance == this)
            instance = null;
    }

    static SkillScreenBorder Find()
    {
        if (instance == null)
            instance = FindFirstObjectByType<SkillScreenBorder>(FindObjectsInactive.Include);
        return instance;
    }

    // 위치·적을 눌러야 하는 스킬 조준 시작 (HeroSkillHud.StartAim)
    public static void ShowAim(HeroSlimeAbility hero, int skill)
    {
        SkillScreenBorder b = Find();
        if (b != null && hero != null)
            b.Show(hero, skill);
    }

    // 조준 끝 (눌러서 발동·취소·wave 끝)
    public static void HideAim()
    {
        if (instance != null)
            instance.aiming = false;
    }

    void Show(HeroSlimeAbility hero, int skill)
    {
        if (root == null)
        {
            Debug.LogWarning("[SkillScreenBorder] root 연결 없음 → 메뉴 Tools/InGame/Add SkillScreenBorder To Scene");
            return;
        }
        color = hero.energyColor;
        color.a = 1f;
        if (label != null)
            label.text = $"{hero.GetSkillName(skill)} · {TranslateManager.GetText(hero.GetTargetPickTextKey(skill))}";
        ApplyColor();
        aiming = true;
        if (!gameObject.activeSelf)
        {
            alpha = 0f;
            root.alpha = 0f;
            activatingForShow = true;
            gameObject.SetActive(true);
            activatingForShow = false;
        }
    }

    void Update()
    {
        if (root == null)
            return;
        // 안전장치: 필드가 위치 선택 중이 아니면 조준 끝 (wave 종료 등으로 조준이 풀렸는데 HideAim을 못 받은 경우)
        if (aiming && MinionFieldController.Instance != null && !MinionFieldController.Instance.IsPickingPosition)
            aiming = false;
        float dt = Time.unscaledDeltaTime;
        float speed = aiming ? 1f / Mathf.Max(0.01f, fadeInTime) : 1f / Mathf.Max(0.01f, fadeOutTime);
        alpha = Mathf.MoveTowards(alpha, aiming ? 1f : 0f, speed * dt);
        float pulse = 1f - pulseAmount * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * pulseSpeed));
        root.alpha = alpha * pulse;
        if (!aiming && alpha <= 0f)
            gameObject.SetActive(false);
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
