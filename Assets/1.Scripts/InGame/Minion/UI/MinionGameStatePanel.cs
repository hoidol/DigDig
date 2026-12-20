using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 미니언 머리 위 상태 표시 하나. GameWorldCanvas 하위에 템플릿으로 하나 두면 미니언마다 복사해서 씀 (풀링, 미니언마다 Canvas를 두지 않음)
// 스킬(쿨타임)이 있는 미니언(MinionData.hasSkill) 또는 진화 발동 스킬이 있는 미니언 = mergeLvForCooltime(머지 레벨 + 쿨타임 바), 없으면 mergeLv(머지 레벨만)
public class MinionGameStatePanel : MonoBehaviour
{
    [Header("쿨타임 없는 미니언")]
    public GameObject mergeLv;
    public TMP_Text mergeLvText;

    [Header("쿨타임 있는 미니언")]
    public GameObject mergeLvForCooltime;
    public TMP_Text mergeLvForCooltimeText;
    public Slider cooltimeSlider; // 다음 스킬까지 차오르는 바 (0~1, 조작 불가로 씀)

    [Header("추가 상태 글씨 (버서커 중첩 등, Minion.StateText)")]
    public TMP_Text stateText; // 미니언이 StateText를 주면 보이고, null이면 숨김

    [Header("정예 칸 미니언 레벨 배경 (정예가 아니면 원래 그림·색으로 되돌림)")]
    public Image mergeLvBg; // mergeLv의 배경 Image
    public Image mergeLvForCooltimeBg; // mergeLvForCooltime 안 레벨 배경 Image
    public Sprite eliteLvBgSprite; // (2026-12-20) TapIcon_2
    public Color eliteLvBgColor = new Color(1f, 0xBC / 255f, 0x15 / 255f, 1f); // FFBC15

    public Vector3 offset; // Minion.StatePointPosition 기준 추가 위치 (월드 단위)

    public Minion Target { get; private set; }
    RectTransform rect;
    Canvas canvas;
    int shownMergeLevel = -1;
    string shownStateText;
    int shownBarMode = -1; // 0 = 머지 레벨만, 1 = 쿨타임 바
    int shownElite = -1; // 0 = 일반, 1 = 정예
    Sprite normalBgSprite, normalCooltimeBgSprite;
    Color normalBgColor, normalCooltimeBgColor;


    void Awake()
    {
        rect = transform as RectTransform;
        canvas = GetComponentInParent<Canvas>();
        if (cooltimeSlider != null)
        {
            cooltimeSlider.minValue = 0f;
            cooltimeSlider.maxValue = 1f;
            cooltimeSlider.interactable = false;
        }
        if (mergeLvBg != null)
        {
            normalBgSprite = mergeLvBg.sprite;
            normalBgColor = mergeLvBg.color;
        }
        if (mergeLvForCooltimeBg != null)
        {
            normalCooltimeBgSprite = mergeLvForCooltimeBg.sprite;
            normalCooltimeBgColor = mergeLvForCooltimeBg.color;
        }
        if (eliteLvBgSprite == null)
            Debug.LogWarning("[MinionGameStatePanel] eliteLvBgSprite 미연결 → 정예 레벨 배경 안 바뀜");
    }

    public void Bind(Minion minion)
    {
        Target = minion;
        shownMergeLevel = -1;
        shownStateText = null;
        if (stateText != null)
            stateText.gameObject.SetActive(false);
        gameObject.SetActive(true);
        shownBarMode = -1;
        shownElite = -1;
        Refresh();
        FollowTarget();
    }

    public void Unbind()
    {
        Target = null;
        gameObject.SetActive(false);
    }

    // 머지 레벨은 바뀔 때만 글씨 갱신, 쿨타임은 매 프레임
    void Refresh()
    {
        if (Target.mergeLevel != shownMergeLevel)
        {
            shownMergeLevel = Target.mergeLevel;
            string text = GetMergeLevelText(shownMergeLevel);
            if (mergeLvText != null)
                mergeLvText.text = text;
            if (mergeLvForCooltimeText != null)
                mergeLvForCooltimeText.text = text;
        }
        // (2026-11-30) 진화 발동 스킬이 있으면 그 쿨타임을 바로 보여 줌 (기본 스킬보다 우선, 발동 중엔 0)
        //   진화는 소환 뒤에 일어나므로 매 프레임 판단
        MinionEvolution evo = Target.EvolutionAbility;
        bool evoSkill = evo != null && evo.HasActiveSkill;
        bool hasBar = evoSkill || (Target.minionData != null && Target.minionData.hasSkill);
        int barMode = hasBar ? 1 : 0;
        if (barMode != shownBarMode)
        {
            shownBarMode = barMode;
            if (mergeLv != null)
                mergeLv.SetActive(!hasBar);
            if (mergeLvForCooltime != null)
                mergeLvForCooltime.SetActive(hasBar);
        }
        if (cooltimeSlider != null && hasBar)
        {
            // (2026-12-01) 스킬 효과 진행 중(뭉치 공속 버프·진화 발동 스킬 등)엔 쿨타임 바 숨김 (머지 레벨은 그대로)
            bool showSlider = evoSkill ? !evo.IsActiveSkillRunning : !Target.IsSkillRunning;
            if (cooltimeSlider.gameObject.activeSelf != showSlider)
                cooltimeSlider.gameObject.SetActive(showSlider);
            float progress = evoSkill ? (evo.IsActiveSkillRunning ? 0f : evo.ActiveSkillProgress) : Target.SkillProgress;
            cooltimeSlider.SetValueWithoutNotify(progress);
        }

        // (2026-12-20) 정예 칸 버프를 받는 미니언 = 레벨 배경 TapIcon_2 + FFBC15, 아니면 원래대로 (바뀔 때만)
        EliteArea area = EliteArea.Current;
        int elite = area != null && area.IsEliteMinion(Target) ? 1 : 0;
        if (elite != shownElite)
        {
            shownElite = elite;
            ApplyLvBg(mergeLvBg, elite == 1, normalBgSprite, normalBgColor);
            ApplyLvBg(mergeLvForCooltimeBg, elite == 1, normalCooltimeBgSprite, normalCooltimeBgColor);
        }

        // 추가 상태 글씨: 바뀔 때만 갱신
        if (stateText != null)
        {
            string state = Target.StateText;
            if (state != shownStateText)
            {
                shownStateText = state;
                stateText.gameObject.SetActive(state != null);
                if (state != null)
                    stateText.text = state;
            }
        }
    }

    void ApplyLvBg(Image bg, bool elite, Sprite normalSprite, Color normalColor)
    {
        if (bg == null || eliteLvBgSprite == null)
            return;
        bg.sprite = elite ? eliteLvBgSprite : normalSprite;
        bg.color = elite ? eliteLvBgColor : normalColor;
    }

    // 머지 레벨 0 = 1단계 (별 1과 같은 기준)
    public static string GetMergeLevelText(int mergeLevel) => (mergeLevel + 1).ToString();

    // 미니언이 움직인(드래그 포함) 뒤 따라가도록 LateUpdate
    void LateUpdate()
    {
        if (Target == null) // Release 없이 미니언이 파괴됨 (Unity null)
        {
            if (!ReferenceEquals(Target, null))
                GameWorldCanvas.Instance.ReleaseMinionState(Target);
            return;
        }
        if (!Target.gameObject.activeInHierarchy)
        {
            GameWorldCanvas.Instance.ReleaseMinionState(Target);
            return;
        }
        Refresh();
        FollowTarget();
    }

    void FollowTarget()
    {
        Vector3 worldPos = Target.StatePointPosition + offset;
        if (canvas == null || canvas.renderMode == RenderMode.WorldSpace)
        {
            transform.position = worldPos;
            return;
        }
        // Screen Space 캔버스면 화면 좌표로 변환
        Camera cam = Camera.main;
        if (cam == null)
            return;
        Vector2 screen = cam.WorldToScreenPoint(worldPos);
        RectTransform parent = rect.parent as RectTransform;
        Camera uiCam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        if (parent != null && RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, screen, uiCam, out Vector2 local))
            rect.anchoredPosition = local;
    }
}
