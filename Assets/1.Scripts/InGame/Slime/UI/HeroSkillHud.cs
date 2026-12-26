using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// (2026-11-24) wave 중 하단 UI (브레이크타임엔 카드 줄 OfferButtons가 그 자리. BottomGameCanvas가 켜고 끔)
//   1. 슬라임 체력 = Slider (경험치바 ExpSlider와 같은 모양, 슬라임 머리 위 체력 표시는 숨김)
//   2. 에너지: 용사마다 이름·아이콘·색 (투지·집중·어둠). 개수는 숫자만 "1/2" + 다음 1개 충전 Slider + 남은 초
//      최대 개수 = 2개 + 용사 강화 카드 "에너지 보유 증가" (HeroSlimeAbility.MaxCharges)
//   3. 스킬 버튼 3칸: 누르면 필요한 에너지를 쓰고 발동 (HeroSlimeAbility.TryUseSkill)
//      소모량 = 에너지 아이콘을 필요한 개수만큼 (costContainer 아래 costIconTemplate을 복사, 모자라면 흐리게)
//      아직 해방 레벨(Lv.2·5·8)에 못 미친 칸 = 자물쇠 아이콘 + 필요 레벨 "Lv.N" (lockObject·lockLevelText)
//   (2026-11-25) 스킬 칸에 마우스를 올리거나 손가락으로 길게(tooltipHoldTime) 누르면 위에 설명 말풍선 (이름·소모 에너지·설명·해방 레벨)
//      길게 눌렀다 떼면 스킬은 안 씀. (2026-12-11 사용자) 길게 눌러 연 말풍선은 손을 떼도 남아 있고 화면 다른 곳을 누르면 닫힘 (마우스도 길게 누르기 됨)
//       말풍선 = tooltipRoot = 씬 HeroSkillHud/SkillTooltip (2026-12-06, 메뉴 Tools/Hero/Add Skill Tooltip To HeroSkillHud,
//      비어 있으면 경고만 — 실행 중 생성 안 함). (2026-12-07 사용자) 위치도 씬에서 정한 그대로(followPressedSlot 끄면),
//      씬에서 켜 둔 채 저장해도 됨(Awake에서 숨김) → Scene 뷰에서 보면서 위치·크기 수정
// 씬: InGame BottomGameCanvas/Panel/HeroSkillHud (메뉴 Tools/Hero/Add HeroSkillHud To InGame Scene으로 생성, 모양·위치는 씬에서 직접 수정)
//   아래 연결 칸에 씬 오브젝트를 넣어 두면 그걸 갱신만 함. 비어 있는 칸은 무시 (원하는 것만 남기고 지워도 됨)
//   씬에 없으면 실행 중 OfferButtons 자리에 기본 모양 생성 (Create)
public class HeroSkillHud : MonoBehaviour
{
    public const float SIDE = 30f, HP_H = 64f, ENERGY_H = 64f, SKILL_H = 210f, GAP = 14f;

    [Header("슬라임 체력")]
    public Slider hpSlider;       // 0~1 = 체력 비율
    public TMP_Text hpText;       // "12 / 20"
    [HideInInspector] public Image hpFill; // (이전 방식, 연결돼 있으면 같이 갱신)

    [Header("에너지 (용사 색으로 칠함)")]
    public Image energyIcon;      // 용사 energyIcon, 없으면 용사 색 사각형
    public TMP_Text energyNameText;
    public TMP_Text energyCountText; // "1/2"
    [HideInInspector] public TMP_Text energyTimeText; // (2026-11-25 삭제) 남은 초 글씨. 씬에 연결돼 있으면 Awake에서 숨김
    public Slider energySlider;   // 다음 1개 충전 진행도 (채움 색 = 용사 색)
    [HideInInspector] public Image energyFill; // (이전 방식)

    [Header("스킬 버튼 (0 = 1단계, 1 = 2단계, 2 = 공용)")]
    public HeroSkillSlot[] slots = new HeroSkillSlot[HeroSlimeAbility.SKILL_COUNT];
    [Tooltip("켜면 해방된 스킬 칸 바탕 = 용사 색 × slotColorMul. 끄면 씬에서 정한 바탕색 그대로")]
    public bool tintSlotWithHeroColor = true;
    public Color slotColorMul = new Color(0.55f, 0.55f, 0.55f, 1f);
    public Color lockedSlotColor = new Color(0.25f, 0.25f, 0.25f, 1f);
    [Tooltip("잠긴 칸의 스킬 이름 글씨 투명도 (자물쇠·필요 레벨은 그대로 선명하게)")]
    [Range(0f, 1f)] public float lockedAlpha = 0.45f;
    [Tooltip("에너지가 모자랄 때 칸 투명도")]
    [Range(0f, 1f)] public float noEnergyAlpha = 0.65f;
    [Tooltip("소모 아이콘 중 아직 모자란 개수만큼 흐리게")]
    [Range(0f, 1f)] public float missingCostAlpha = 0.3f;

    [Header("스킬 설명 말풍선 (씬 HeroSkillHud/SkillTooltip)")]
    public RectTransform tooltipRoot;
    public TMP_Text tooltipTitleText;
    public TMP_Text tooltipDescText;
    [Tooltip("말풍선 꼬리 — 누른 칸 가운데를 가리키게 x를 옮김. 비어 있으면 tooltipRoot 아래 'Tail'")]
    public RectTransform tooltipTail;
    [Tooltip("손가락으로 이만큼(초, 실제 시간) 누르고 있으면 설명이 보임")]
    public float tooltipHoldTime = 0.35f;
    [Tooltip("켜면 누를 때마다 누른 칸 위로 옮김(tooltipGap). 끄면 씬에서 놓은 위치 그대로 (2026-12-07 사용자: 끔)")]
    public bool followPressedSlot = false;
    public float tooltipGap = 16f; // 스킬 칸 위 간격 (followPressedSlot일 때만)

    [System.Serializable]
    public class HeroSkillSlot
    {
        public Button button;
        public Image bg;
        public Image icon;
        public TMP_Text nameText;
        public RectTransform costContainer; // 소모 에너지 아이콘 줄
        public Image costIconTemplate;      // 이걸 복사해 필요한 개수만큼 (용사 energyIcon, 없으면 용사 색)
        public CanvasGroup group;   // 에너지 부족 흐리게
        public GameObject lockObject; // 잠김 표시 (자물쇠 아이콘 + 필요 레벨). 해방되면 숨김
        public TMP_Text lockLevelText; // "Lv.2"
        // (2026-12-06) 쿨타임·발동 중 표시 (씬 칸 하위 Cooldown, 메뉴 Tools/Hero/Add Skill Cooldown To HeroSkillHud)
        //   쿨타임 = 어두운 덮개가 시계 방향으로 줄어듦(Filled Radial) + 남은 초 / 발동 중 = 덮개 가득 + "발동 중"
        public GameObject cooldownObject;
        public Image cooldownFill;
        public TMP_Text cooldownText;
        [HideInInspector] public TMP_Text infoText; // (이전 방식 "투지 1", 연결돼 있으면 숨김)
        [HideInInspector] public Color baseColor;
        [System.NonSerialized] public System.Collections.Generic.List<Image> costIcons;
    }

    Sprite whiteSprite;

    void Awake()
    {
        if (tooltipRoot != null) // 씬에서 위치를 보려고 켜 둔 채 저장했어도 시작은 숨김
            tooltipRoot.gameObject.SetActive(false);
        if (energyTimeText != null) // (2026-11-25) 충전까지 남은 시간 글씨 삭제 (씬 오브젝트가 남아 있어도 숨김)
            energyTimeText.gameObject.SetActive(false);
        for (int i = 0; i < slots.Length; i++)
        {
            HeroSkillSlot slot = slots[i];
            if (slot == null)
                continue;
            if (slot.bg != null)
                slot.baseColor = slot.bg.color;
            int idx = i;
            if (slot.button != null)
            {
                slot.button.onClick.AddListener(() => OnClickedSkill(idx));
                HeroSkillTooltipTrigger trigger = slot.button.GetComponent<HeroSkillTooltipTrigger>()
                    ?? slot.button.gameObject.AddComponent<HeroSkillTooltipTrigger>();
                trigger.Init(this, idx);
            }
        }
    }

    #region 스킬 설명 말풍선 (2026-11-25)
    int tooltipIdx = -1;
    bool warnedNoTooltip;
    // (2026-12-11 사용자) 길게 눌러 연 말풍선 = 고정 (손을 떼거나 마우스가 나가도 유지, 다음에 화면을 누르면 닫힘)
    bool tooltipPinned;
    int pinnedFrame;
    public bool IsTooltipPinned => tooltipPinned;
    public static event System.Action<int> onTooltipPinned; // 길게 눌러 말풍선이 고정될 때 (스킬 튜토리얼)
    public static bool blockSkillUse; // (2026-12-11) 켜면 스킬 칸을 눌러도 스킬을 안 씀 (스킬 튜토리얼 꾹 누르기 단계)

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        onTooltipPinned = null;
        blockSkillUse = false;
    }

    // 길게 눌러서 보기: 고정해서 보여 줌
    public void PinTooltip(int idx)
    {
        tooltipPinned = false; // 다른 칸이 고정돼 있었어도 바꿔 보여 줌
        ShowTooltip(idx);
        if (tooltipIdx != idx)
            return;
        tooltipPinned = true;
        pinnedFrame = Time.frameCount;
        onTooltipPinned?.Invoke(idx);
    }

    // 고정 여부와 관계없이 닫음
    public void CloseTooltip()
    {
        tooltipPinned = false;
        HideTooltip(-1);
    }

    public void ShowTooltip(int idx)
    {
        if (tooltipPinned) // 고정된 말풍선은 마우스를 올린 다른 칸으로 바뀌지 않음
            return;
        if (slots == null || idx < 0 || idx >= slots.Length || slots[idx] == null)
            return;
        if (tooltipRoot == null)
        {
            if (!warnedNoTooltip)
                Debug.LogWarning("[HeroSkillHud] tooltipRoot가 비어 있음 → 메뉴 Tools/Hero/Add Skill Tooltip To HeroSkillHud 실행 후 씬 저장");
            warnedNoTooltip = true;
        }
        if (tooltipRoot == null)
            return;
        tooltipIdx = idx;
        RefreshTooltipText();
        tooltipRoot.gameObject.SetActive(true);
        tooltipRoot.SetAsLastSibling();
        LayoutRebuilder.ForceRebuildLayoutImmediate(tooltipRoot);
        if (followPressedSlot)
            PlaceTooltip();
        PlaceTooltipTail();
    }

    // (2026-12-17 사용자) 말풍선 꼬리(Tail)가 누른 칸 가운데를 가리키게 x만 옮김 (말풍선 자리는 그대로)
    void PlaceTooltipTail()
    {
        if (tooltipTail == null)
            tooltipTail = tooltipRoot.Find("Tail") as RectTransform;
        if (tooltipTail == null)
            return;
        RectTransform slotRt = slots[tooltipIdx].bg != null ? slots[tooltipIdx].bg.rectTransform
            : slots[tooltipIdx].button != null ? (RectTransform)slots[tooltipIdx].button.transform : null;
        if (slotRt == null)
            return;
        Vector3 center = slotRt.TransformPoint(slotRt.rect.center);
        float x = tooltipRoot.InverseTransformPoint(center).x; // 말풍선 안 좌표 (pivot 기준)
        Rect r = tooltipRoot.rect;
        float margin = tooltipTail.rect.width * 0.75f + 12f; // 모서리 밖으로 안 나가게
        x = Mathf.Clamp(x, r.xMin + margin, r.xMax - margin);
        // 꼬리 앵커 x 기준점(말풍선 안 좌표)을 빼서 anchoredPosition으로
        float anchorX = Mathf.Lerp(r.xMin, r.xMax, tooltipTail.anchorMin.x);
        tooltipTail.anchoredPosition = new Vector2(x - anchorX, tooltipTail.anchoredPosition.y);
    }

    public void HideTooltip(int idx)
    {
        if (tooltipPinned) // 고정된 말풍선은 화면을 눌러야 닫힘 (CloseTooltip)
            return;
        if (idx >= 0 && idx != tooltipIdx)
            return;
        tooltipIdx = -1;
        if (tooltipRoot != null)
            tooltipRoot.gameObject.SetActive(false);
    }

    void RefreshTooltipText()
    {
        HeroSlimeAbility hero = Hero;
        int i = tooltipIdx;
        string title, desc;
        if (hero == null)
        {
            title = i == HeroSlimeAbility.COMMON_SKILL_INDEX ? HeroSlimeAbility.COMMON_SKILL_NAME : TranslateManager.GetText("AbilityCategory.ActiveSkill");
            desc = string.Format(TranslateManager.GetText("HeroHud_SkillByHero"), LevelUpChoiceRule.HERO_LEVEL);
        }
        else if (!hero.IsSkillUnlocked(i))
        {
            // (2026-12-05 사용자) 잠긴 스킬은 이름·설명 없이 해방 레벨만
            title = $"<color=#FFD95A>{string.Format(TranslateManager.GetText("HeroHud_UnlockAt"), LevelUpChoiceRule.GetSkillUnlockLevel(i))}</color>";
            desc = "";
        }
        else
        {
            title = $"{hero.GetSkillNameWithLevel(i)}  <size=80%><color=#{ColorUtility.ToHtmlStringRGB(hero.energyColor)}>{hero.EnergyDisplayName} {hero.GetSkillCost(i)}</color></size>";
            desc = hero.GetSkillDesc(i);
        }
        if (tooltipTitleText != null)
            tooltipTitleText.text = title;
        if (tooltipDescText != null)
            tooltipDescText.text = desc;
    }

    // 누른 칸 위 가운데, HUD 가로 범위 밖으로 안 나가게
    void PlaceTooltip()
    {
        RectTransform slotRt = slots[tooltipIdx].bg != null ? slots[tooltipIdx].bg.rectTransform
            : slots[tooltipIdx].button != null ? (RectTransform)slots[tooltipIdx].button.transform : null;
        var hudRt = (RectTransform)transform;
        if (slotRt == null)
            return;
        var corners = new Vector3[4];
        slotRt.GetWorldCorners(corners); // 0 왼아래, 1 왼위, 2 오른위
        Vector3 topCenter = (corners[1] + corners[2]) * 0.5f;
        Vector2 local = hudRt.InverseTransformPoint(topCenter);
        tooltipRoot.anchorMin = tooltipRoot.anchorMax = new Vector2(0.5f, 0.5f);
        tooltipRoot.pivot = new Vector2(0.5f, 0f);
        float half = tooltipRoot.rect.width * 0.5f;
        Rect hud = hudRt.rect;
        float x = Mathf.Clamp(local.x, hud.xMin + half, hud.xMax - half);
        tooltipRoot.anchoredPosition = new Vector2(x - hud.center.x, local.y - hud.center.y + tooltipGap);
    }

    // 에디터 메뉴(HeroSkillHudBuilder)가 씬에 기본 모양을 만들 때만 씀
    public void BuildDefaultTooltip()
    {
        if (tooltipRoot != null)
            return;
        TMP_Text src = GetComponentInChildren<TMP_Text>(true);
        var go = new GameObject("SkillTooltip", typeof(RectTransform), typeof(Image), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
        tooltipRoot = (RectTransform)go.transform;
        tooltipRoot.SetParent(transform, false);
        tooltipRoot.sizeDelta = new Vector2(560f, 0f);
        var bg = go.GetComponent<Image>();
        bg.color = new Color(0.08f, 0.08f, 0.12f, 0.95f);
        bg.raycastTarget = false;
        var layout = go.GetComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(24, 24, 18, 20);
        layout.spacing = 8f;
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        var fitter = go.GetComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        tooltipTitleText = MakeTooltipText("Title", 36, FontStyles.Bold, src);
        tooltipDescText = MakeTooltipText("Desc", 30, FontStyles.Normal, src);
        go.SetActive(false);
    }

    TMP_Text MakeTooltipText(string name, float size, FontStyles style, TMP_Text src)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(tooltipRoot, false);
        var t = go.GetComponent<TextMeshProUGUI>();
        if (src != null)
            t.font = src.font;
        t.fontSize = size;
        t.fontStyle = style;
        t.color = Color.white;
        t.alignment = TextAlignmentOptions.TopLeft;
        t.enableWordWrapping = true;
        t.raycastTarget = false;
        return t;
    }
    #endregion

    #region 기본 모양 만들기 (실행 중 / 에디터 메뉴 공용)
    // 실행 중: 씬에 없을 때 OfferButtons 자리에 생성 (Slider 모양 = OfferButtons 안 ExpSlider)
    public static HeroSkillHud Create(RectTransform reference)
    {
        if (reference == null || reference.parent == null)
            return null;
        var white = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f));
        HeroSkillHud hud = Build(reference, white, FindSprite(reference.root, "Button_01_White_Bg"), FindSprite(reference.root, "Lock"),
            null, reference.GetComponentInChildren<Slider>(true));
        hud.whiteSprite = white;
        if (hud.hpSlider != null)
            hud.hpSlider.transform.parent.gameObject.SetActive(false); // (2026-12-05) 체력은 슬라임 머리 위
        hud.gameObject.SetActive(false);
        return hud;
    }

    public static Sprite FindSprite(Transform root, string contains)
    {
        foreach (var img in root.GetComponentsInChildren<Image>(true))
            if (img.sprite != null && img.sprite.name.Contains(contains))
                return img.sprite;
        return null;
    }

    // reference(OfferButtons) 옆에 HUD 오브젝트를 만들고 연결 칸을 채움
    // plain = 기본 칸 그림, box = 스킬 버튼 바탕, costSprite = 소모 아이콘 기본 그림, sliderTemplate = 복사할 Slider (없으면 기본 Slider)
    public static HeroSkillHud Build(RectTransform reference, Sprite plain, Sprite box, Sprite lockSprite = null, Sprite costSprite = null, Slider sliderTemplate = null)
    {
        var go = new GameObject("HeroSkillHud", typeof(RectTransform));
        var root = (RectTransform)go.transform;
        root.SetParent(reference.parent, false);
        root.SetSiblingIndex(reference.GetSiblingIndex() + 1);
        root.anchorMin = new Vector2(0f, 0f);
        root.anchorMax = new Vector2(1f, 0f);
        root.pivot = new Vector2(0.5f, 0f);
        root.sizeDelta = new Vector2(-SIDE * 2f, HP_H + ENERGY_H + SKILL_H + GAP * 2f);
        root.anchoredPosition = new Vector2(0f, 40f);
        var hud = go.AddComponent<HeroSkillHud>();
        Builder b = MakeBuilder(reference, plain, box, lockSprite, costSprite, sliderTemplate);

        // 아래부터: 스킬 → 에너지 → 체력
        float y = 0f;
        var skillRow = Builder.Row("SkillRow", root, y, SKILL_H);
        y += SKILL_H + GAP;
        var energyRow = Builder.Row("EnergyRow", root, y, ENERGY_H);
        y += ENERGY_H + GAP;
        var hpRow = Builder.Row("HpRow", root, y, HP_H);

        // 체력
        hud.hpSlider = b.HpSlider(hpRow);
        hud.hpText = b.Text("HpText", hpRow, 40, TextAlignmentOptions.Center, "20 / 20");

        // 에너지: [아이콘][이름][1/2][충전 Slider]
        b.Box("Bg", energyRow, new Color(0f, 0f, 0f, 0.6f));
        hud.energyIcon = b.Image("Icon", energyRow);
        Builder.Place(hud.energyIcon.rectTransform, 8f, 56f, 56f);
        hud.energyNameText = b.Text("Name", energyRow, 36, TextAlignmentOptions.MidlineLeft, TranslateManager.GetText("Hero_Energy"));
        Builder.Place(hud.energyNameText.rectTransform, 72f, 170f, ENERGY_H);
        hud.energyCountText = b.Text("Count", energyRow, 36, TextAlignmentOptions.MidlineLeft, "0/0");
        Builder.Place(hud.energyCountText.rectTransform, 250f, 100f, ENERGY_H);
        hud.energySlider = b.EnergySlider(energyRow);

        // 스킬 3칸
        var layout = skillRow.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = 16f;
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = layout.childForceExpandHeight = true;
        hud.slots = new HeroSkillSlot[HeroSlimeAbility.SKILL_COUNT];
        for (int i = 0; i < hud.slots.Length; i++)
            hud.slots[i] = b.Slot(skillRow, i);
        return hud;
    }

    static Builder MakeBuilder(Transform reference, Sprite plain, Sprite box, Sprite lockSprite, Sprite costSprite, Slider sliderTemplate)
    {
        TMP_Text src = reference.GetComponentInChildren<TMP_Text>(true) ?? reference.root.GetComponentInChildren<TMP_Text>(true);
        return new Builder
        {
            font = src != null ? src.font : null,
            plain = plain,
            box = box,
            lockSprite = lockSprite,
            costSprite = costSprite != null ? costSprite : plain,
            sliderTemplate = sliderTemplate,
        };
    }

    // 이미 만든 스킬 칸에 잠김 표시(자물쇠 + 필요 레벨)만 추가 (씬에 만든 HUD에 나중에 붙일 때, 에디터 메뉴)
    public static void AddCooldown(HeroSkillSlot slot, Sprite plain, TMP_FontAsset font)
    {
        if (slot == null || slot.bg == null)
            return;
        new Builder { font = font, plain = plain }.Cooldown(slot, slot.bg.rectTransform);
    }

    public static void AddLock(HeroSkillSlot slot, int idx, Sprite lockSprite, TMP_FontAsset font)
    {
        if (slot == null || slot.bg == null)
            return;
        new Builder { font = font, lockSprite = lockSprite }.Lock(slot, slot.bg.rectTransform, idx);
    }

    // (2026-11-24) 씬에 만든 이전 HUD를 바꿈: 체력·충전 바 → Slider, 에너지 개수 칸(OOO) 삭제, 스킬 칸 "투지 1" 글씨 → 소모 아이콘 줄
    // 이미 바뀐 부분은 건너뜀. 나머지(위치·글씨 크기 등 직접 고친 것)는 그대로
    public static int Upgrade(HeroSkillHud hud, Sprite plain, Sprite costSprite, Slider sliderTemplate)
    {
        Builder b = MakeBuilder(hud.transform, plain, null, null, costSprite, sliderTemplate);
        int changed = 0;

        if (hud.hpSlider == null)
        {
            Transform row = hud.hpFill != null ? hud.hpFill.transform.parent : hud.hpText != null ? hud.hpText.transform.parent : null;
            if (row != null)
            {
                for (int i = row.childCount - 1; i >= 0; i--) // 이전 바탕·채움 이미지 삭제 (글씨는 남김)
                {
                    Transform c = row.GetChild(i);
                    if (c.GetComponent<TMP_Text>() == null)
                        DestroyNow(c.gameObject);
                }
                hud.hpSlider = b.HpSlider((RectTransform)row);
                hud.hpSlider.transform.SetAsFirstSibling();
                hud.hpFill = null;
                changed++;
            }
        }

        Transform energyRow = hud.energyCountText != null ? hud.energyCountText.transform.parent : null;
        if (energyRow != null)
        {
            for (int i = energyRow.childCount - 1; i >= 0; i--) // 개수 칸(Pip0~2) 삭제
            {
                Transform c = energyRow.GetChild(i);
                if (c.name.StartsWith("Pip"))
                {
                    DestroyNow(c.gameObject);
                    changed++;
                }
            }
            if (hud.energySlider == null)
            {
                Transform oldBar = hud.energyFill != null ? hud.energyFill.transform.parent : energyRow.Find("ChargeBg");
                if (oldBar != null && oldBar != energyRow)
                    DestroyNow(oldBar.gameObject);
                hud.energySlider = b.EnergySlider((RectTransform)energyRow);
                hud.energySlider.transform.SetSiblingIndex(hud.energyCountText.transform.GetSiblingIndex() + 1);
                hud.energyFill = null;
                Builder.Place(hud.energyCountText.rectTransform, 250f, 100f, ENERGY_H);
                changed++;
            }
        }

        for (int i = 0; i < hud.slots.Length; i++)
        {
            HeroSkillSlot slot = hud.slots[i];
            if (slot == null || slot.bg == null)
                continue;
            if (slot.infoText != null)
            {
                DestroyNow(slot.infoText.gameObject);
                slot.infoText = null;
                changed++;
            }
            if (slot.costContainer == null)
            {
                b.Cost(slot, slot.bg.rectTransform);
                if (slot.lockObject != null)
                    slot.lockObject.transform.SetAsLastSibling(); // 자물쇠가 위에
                changed++;
            }
        }
        return changed;
    }

    static void DestroyNow(Object o)
    {
        if (Application.isPlaying)
            Destroy(o);
        else
            DestroyImmediate(o);
    }

    // UI 오브젝트 만드는 도우미
    class Builder
    {
        public TMP_FontAsset font;
        public Sprite plain, box, lockSprite, costSprite;
        public Slider sliderTemplate;

        public static RectTransform Row(string name, RectTransform parent, float bottom, float height)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.sizeDelta = new Vector2(0f, height);
            rt.anchoredPosition = new Vector2(0f, bottom);
            return rt;
        }

        public Image Box(string name, RectTransform parent, Color color, float inset = 0f)
        {
            var img = Image(name, parent);
            Stretch(img.rectTransform, inset);
            img.color = color;
            return img;
        }

        public Image Image(string name, RectTransform parent)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Image));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = plain;
            img.raycastTarget = false;
            return img;
        }

        public static void Stretch(RectTransform rt, float inset)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(inset, inset);
            rt.offsetMax = new Vector2(-inset, -inset);
        }

        // 왼쪽 기준 x에 가로 w, 세로 h (세로 가운데)
        public static void Place(RectTransform rt, float x, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 0.5f);
            rt.pivot = new Vector2(0f, 0.5f);
            rt.sizeDelta = new Vector2(w, h);
            rt.anchoredPosition = new Vector2(x, 0f);
        }

        public TMP_Text Text(string name, RectTransform parent, float size, TextAlignmentOptions align, string text)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            Stretch(rt, 0f);
            var t = go.GetComponent<TextMeshProUGUI>();
            if (font != null)
                t.font = font;
            t.fontSize = size;
            t.color = Color.white;
            t.alignment = align;
            t.raycastTarget = false;
            t.text = text;
            return t;
        }

        // 체력 Slider: 줄 전체, 채움 = 빨강
        public Slider HpSlider(RectTransform row)
        {
            Slider s = MakeSlider("HpSlider", row, new Color(0.9f, 0.25f, 0.3f));
            Stretch((RectTransform)s.transform, 0f);
            return s;
        }

        // 에너지 충전 Slider: 개수 글씨 오른쪽 ~ 남은 초 왼쪽
        public Slider EnergySlider(RectTransform row)
        {
            Slider s = MakeSlider("ChargeSlider", row, new Color(0.55f, 0.85f, 1f));
            var rt = (RectTransform)s.transform;
            rt.anchorMin = new Vector2(0f, 0.5f);
            rt.anchorMax = new Vector2(1f, 0.5f);
            rt.pivot = new Vector2(0f, 0.5f);
            rt.offsetMin = new Vector2(360f, -16f);
            rt.offsetMax = new Vector2(-130f, 16f);
            return s;
        }

        // sliderTemplate(경험치바 ExpSlider)를 복사해 글씨는 빼고 쓰기 전용으로. 템플릿이 없으면 기본 Slider
        Slider MakeSlider(string name, RectTransform parent, Color fillColor)
        {
            Slider s;
            if (sliderTemplate != null)
            {
                s = Object.Instantiate(sliderTemplate, parent, false);
                foreach (var t in s.GetComponentsInChildren<TMP_Text>(true))
                    DestroyNow(t.gameObject);
                foreach (var mb in s.GetComponents<MonoBehaviour>())
                    if (mb != s)
                        DestroyNow(mb);
            }
            else
            {
                var go = new GameObject(name, typeof(RectTransform), typeof(Slider));
                go.transform.SetParent(parent, false);
                s = go.GetComponent<Slider>();
                var bg = Image("Background", (RectTransform)go.transform);
                Stretch(bg.rectTransform, 0f);
                bg.color = new Color(0f, 0f, 0f, 0.6f);
                var area = new GameObject("Fill Area", typeof(RectTransform));
                var areaRt = (RectTransform)area.transform;
                areaRt.SetParent(go.transform, false);
                Stretch(areaRt, 4f);
                var fill = Image("Fill", areaRt);
                fill.rectTransform.anchorMin = Vector2.zero;
                fill.rectTransform.anchorMax = new Vector2(0f, 1f);
                fill.rectTransform.sizeDelta = Vector2.zero;
                s.fillRect = fill.rectTransform;
            }
            s.name = name;
            s.interactable = false;
            s.transition = Selectable.Transition.None;
            s.navigation = new Navigation { mode = Navigation.Mode.None };
            s.minValue = 0f;
            s.maxValue = 1f;
            s.wholeNumbers = false;
            s.value = 1f;
            if (s.fillRect != null && s.fillRect.TryGetComponent(out Image fillImg))
                fillImg.color = fillColor;
            foreach (var g in s.GetComponentsInChildren<Graphic>(true))
                g.raycastTarget = false;
            return s;
        }

        public HeroSkillSlot Slot(RectTransform parent, int idx)
        {
            var go = new GameObject($"Skill{idx}", typeof(RectTransform), typeof(Image), typeof(Button), typeof(CanvasGroup));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            var slot = new HeroSkillSlot
            {
                bg = go.GetComponent<Image>(),
                button = go.GetComponent<Button>(),
                group = go.GetComponent<CanvasGroup>(),
            };
            slot.bg.sprite = box != null ? box : plain;
            slot.bg.type = box != null ? UnityEngine.UI.Image.Type.Sliced : UnityEngine.UI.Image.Type.Simple;
            slot.bg.color = new Color(0.4f, 0.4f, 0.4f, 1f);
            slot.button.targetGraphic = slot.bg;

            slot.icon = Image("Icon", rt);
            var iRt = slot.icon.rectTransform;
            iRt.anchorMin = iRt.anchorMax = new Vector2(0.5f, 1f);
            iRt.pivot = new Vector2(0.5f, 1f);
            iRt.sizeDelta = new Vector2(90f, 90f);
            iRt.anchoredPosition = new Vector2(0f, -12f);
            slot.icon.preserveAspect = true;

            slot.nameText = Text("Name", rt, 34, TextAlignmentOptions.Center, idx == HeroSlimeAbility.COMMON_SKILL_INDEX ? HeroSlimeAbility.COMMON_SKILL_NAME : string.Format(TranslateManager.GetText("HeroHud_SkillN"), idx + 1));
            var nRt = slot.nameText.rectTransform;
            nRt.anchorMin = new Vector2(0f, 0f);
            nRt.anchorMax = new Vector2(1f, 0f);
            nRt.pivot = new Vector2(0.5f, 0f);
            nRt.sizeDelta = new Vector2(-10f, 50f);
            nRt.anchoredPosition = new Vector2(0f, 46f);
            slot.nameText.enableAutoSizing = true;
            slot.nameText.fontSizeMin = 20;
            slot.nameText.fontSizeMax = 34;

            Cost(slot, rt);
            Lock(slot, rt, idx);
            return slot;
        }

        // 소모 에너지 아이콘 줄 (칸 아래쪽 가운데). 템플릿 아이콘 하나만 만들어 두고 실행 중 필요한 개수만큼 복사
        public void Cost(HeroSkillSlot slot, RectTransform parent)
        {
            var go = new GameObject("Cost", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.sizeDelta = new Vector2(-10f, 36f);
            rt.anchoredPosition = new Vector2(0f, 10f);
            var layout = go.GetComponent<HorizontalLayoutGroup>();
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.spacing = 6f;
            layout.childControlWidth = layout.childControlHeight = false;
            layout.childForceExpandWidth = layout.childForceExpandHeight = false;
            var icon = Image("CostIcon", rt);
            icon.sprite = costSprite;
            icon.preserveAspect = true;
            icon.rectTransform.sizeDelta = new Vector2(32f, 32f);
            icon.gameObject.SetActive(false);
            slot.costContainer = rt;
            slot.costIconTemplate = icon;
        }

        // (2026-12-06) 쿨타임·발동 중 덮개: 칸 전체 어두운 Filled Radial + 가운데 글씨. 자물쇠보다 앞(위)
        public void Cooldown(HeroSkillSlot slot, RectTransform parent)
        {
            var go = new GameObject("Cooldown", typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            Stretch(rt, 0f);
            var fill = Image("CooldownFill", rt);
            Stretch(fill.rectTransform, 0f);
            fill.color = new Color(0f, 0f, 0f, 0.6f);
            fill.type = UnityEngine.UI.Image.Type.Filled;
            fill.fillMethod = UnityEngine.UI.Image.FillMethod.Radial360;
            fill.fillOrigin = (int)UnityEngine.UI.Image.Origin360.Top;
            fill.fillClockwise = false;
            fill.raycastTarget = false;
            var t = Text("CooldownText", rt, 34, TextAlignmentOptions.Center, "3");
            Stretch(t.rectTransform, 4f);
            t.fontStyle = FontStyles.Bold;
            t.color = Color.white;
            t.raycastTarget = false;
            if (slot.lockObject != null)
                go.transform.SetSiblingIndex(slot.lockObject.transform.GetSiblingIndex());
            go.SetActive(false);
            slot.cooldownObject = go;
            slot.cooldownFill = fill;
            slot.cooldownText = t;
        }

        // 잠김 표시: 스킬 아이콘 자리에 자물쇠, 아래 글씨 자리에 "Lv.N"
        public void Lock(HeroSkillSlot slot, RectTransform parent, int idx)
        {
            var go = new GameObject("Lock", typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            Stretch(rt, 0f);
            var icon = Image("LockIcon", rt);
            icon.sprite = lockSprite != null ? lockSprite : plain;
            icon.preserveAspect = true;
            var iRt = icon.rectTransform;
            iRt.anchorMin = iRt.anchorMax = new Vector2(0.5f, 1f);
            iRt.pivot = new Vector2(0.5f, 1f);
            iRt.sizeDelta = new Vector2(80f, 80f);
            iRt.anchoredPosition = new Vector2(0f, -16f);
            var t = Text("LockLevel", rt, 34, TextAlignmentOptions.Center, $"Lv.{LevelUpChoiceRule.GetSkillUnlockLevel(idx)}");
            t.color = new Color(1f, 0.85f, 0.35f);
            t.fontStyle = FontStyles.Bold;
            var tRt = t.rectTransform;
            tRt.anchorMin = new Vector2(0f, 0f);
            tRt.anchorMax = new Vector2(1f, 0f);
            tRt.pivot = new Vector2(0.5f, 0f);
            tRt.sizeDelta = new Vector2(-10f, 44f);
            tRt.anchoredPosition = new Vector2(0f, 6f);
            slot.lockObject = go;
            slot.lockLevelText = t;
        }
    }
    #endregion

    void OnEnable()
    {
        Refresh();
    }

    void OnDisable()
    {
        CloseTooltip();
        CancelAim();
    }

    void Update()
    {
        Refresh();
        UpdateAim();
        // (2026-12-11) 고정된 말풍선은 다음에 화면 아무 곳이나 누르면 닫힘 (고정된 그 프레임의 입력은 제외)
        if (tooltipPinned && Time.frameCount != pinnedFrame && Input.GetMouseButtonDown(0))
            CloseTooltip();
        if (tooltipIdx >= 0 && tooltipRoot != null && tooltipRoot.gameObject.activeSelf)
            RefreshTooltipText(); // 에너지·해방 상태가 바뀌어도 맞게
    }

    // (2026-12-05 사용자) 용사 체력 = 다시 슬라임 머리 위(SlimeHealthCanvas). 이 HUD = 에너지 충전량 + 스킬만 (씬 HpRow는 꺼 둠, 이전: 머리 위 숨기고 여기서 체력 표시)

    HeroSlimeAbility Hero => Slime.Instance != null && Slime.Instance.abilityInventory != null
        ? Slime.Instance.abilityInventory.Get<HeroSlimeAbility>() : null;

    static void SetSlider(Slider s, float ratio)
    {
        if (s == null)
            return;
        s.minValue = 0f;
        s.maxValue = 1f;
        s.SetValueWithoutNotify(Mathf.Clamp01(ratio));
    }

    void Refresh()
    {
        Slime slime = Slime.Instance;
        // (2026-11-28) 씬에 HUD를 켠 채 저장하면 슬라임 스탯이 준비되기 전에 OnEnable이 불림 → 준비될 때까지 건너뜀
        if (slime == null || slime.statMgr == null || slime.statMgr.statDic == null || !slime.statMgr.statDic.ContainsKey(StatType.MaxHp))
            return;

        float maxHp = Mathf.Max(1f, slime.MaxHp);
        float hpRatio = Mathf.Clamp01(slime.CurHp / maxHp);
        SetSlider(hpSlider, hpRatio);
        if (hpFill != null)
            hpFill.fillAmount = hpRatio;
        if (hpText != null)
            hpText.text = $"{Mathf.CeilToInt(slime.CurHp)} / {Mathf.CeilToInt(maxHp)}";

        HeroSlimeAbility hero = Hero;
        Color col = hero != null ? hero.energyColor : new Color(0.6f, 0.6f, 0.6f);
        col.a = 1f;
        bool hasIcon = hero != null && hero.energyIcon != null;
        if (energyIcon != null)
        {
            if (hasIcon)
                energyIcon.sprite = hero.energyIcon;
            else if (energyIcon.sprite == null && whiteSprite != null)
                energyIcon.sprite = whiteSprite;
            energyIcon.color = hasIcon ? Color.white : col;
        }
        if (energyNameText != null)
        {
            energyNameText.text = hero != null ? hero.EnergyDisplayName : TranslateManager.GetText("Hero_Energy");
            energyNameText.color = col;
        }
        int max = hero != null ? hero.MaxCharges : 0;
        int cur = hero != null ? hero.Charges : 0;
        string count, time;
        float fill;
        if (hero == null)
        {
            count = "";
            fill = 0f;
            time = string.Format(TranslateManager.GetText("HeroHud_HeroAt"), LevelUpChoiceRule.HERO_LEVEL);
        }
        else if (max == 0)
        {
            count = "0/0";
            fill = 0f;
            time = string.Format(TranslateManager.GetText("HeroHud_UnlockAt"), LevelUpChoiceRule.GetSkillUnlockLevel(0));
        }
        else
        {
            count = $"{cur}/{max}";
            fill = hero.IsFull ? 1f : hero.ChargeRatio;
            time = hero.IsFull ? "MAX" : $"{Mathf.CeilToInt(hero.ChargeTime - hero.ChargeProgress)}s";
        }
        if (energyCountText != null)
            energyCountText.text = count;
        SetSlider(energySlider, fill);
        if (energySlider != null && energySlider.fillRect != null && energySlider.fillRect.TryGetComponent(out Image eFill))
        {
            eFill.color = col;
            // (2026-11-28) Slider_01 모양: 채움 위 빛 줄(Fill_Light·Fill_HightLight)도 용사 색의 밝은 톤으로
            foreach (Transform child in energySlider.fillRect)
                if (child.TryGetComponent(out Image shine))
                    shine.color = child.name == "Fill_Bg" ? col
                        : Color.Lerp(col, Color.white, child.name == "Fill_HightLight" ? 0.35f : 0.2f);
        }
        if (energyFill != null)
        {
            energyFill.fillAmount = fill;
            energyFill.color = col;
        }
        if (energyTimeText != null)
            energyTimeText.text = time;

        if (slots == null)
            return;
        for (int i = 0; i < slots.Length; i++)
        {
            HeroSkillSlot slot = slots[i];
            if (slot == null)
                continue;
            bool unlocked = hero != null && hero.IsSkillUnlocked(i);
            bool showLock = !unlocked && slot.lockObject != null;
            int cost = hero != null ? hero.GetSkillCost(i) : 1;
            if (slot.lockObject != null)
                slot.lockObject.SetActive(!unlocked);
            if (slot.lockLevelText != null)
                slot.lockLevelText.text = $"Lv.{LevelUpChoiceRule.GetSkillUnlockLevel(i)}";
            if (slot.nameText != null)
            {
                // (2026-12-05 사용자) 잠긴 칸은 스킬 이름 숨김 → 자물쇠 + 레벨만
                slot.nameText.gameObject.SetActive(unlocked);
                slot.nameText.text = hero != null ? hero.GetSkillNameWithLevel(i) : i == HeroSlimeAbility.COMMON_SKILL_INDEX ? HeroSlimeAbility.COMMON_SKILL_NAME : TranslateManager.GetText("AbilityCategory.ActiveSkill");
            }
            if (slot.icon != null)
            {
                Sprite icon = hero != null && !showLock ? hero.GetSkillIcon(i) : null;
                slot.icon.sprite = icon;
                slot.icon.enabled = icon != null;
            }
            if (slot.bg != null)
            {
                Color bg = tintSlotWithHeroColor ? col * slotColorMul : slot.baseColor;
                bg.a = 1f;
                slot.bg.color = unlocked ? bg : lockedSlotColor;
            }
            if (slot.infoText != null)
                slot.infoText.gameObject.SetActive(false);
            RefreshCost(slot, unlocked && !showLock ? cost : 0, cur, hasIcon ? hero.energyIcon : null, col);
            if (slot.group != null)
                slot.group.alpha = !unlocked || cur >= cost ? 1f : noEnergyAlpha;
            RefreshCooldown(slot, hero, i, unlocked);
        }
    }

    // (2026-12-06) 발동 중 = 덮개 가득 (+ "발동 중") / 쿨타임 = CooldownFill fillAmount가 줄어듦 (+ 남은 초) / 아니면 숨김
    // (2026-12-08) 모양 = Skill0 Cooldown 기준(메뉴 Tools/Hero/Rebuild Skill Cooldown From Skill0), CooldownText가 없으면 글씨 없이 fillAmount만
    void RefreshCooldown(HeroSkillSlot slot, HeroSlimeAbility hero, int idx, bool unlocked)
    {
        if (slot.cooldownObject == null)
            return;
        bool running = unlocked && hero != null && hero.IsSkillRunning(idx);
        float remain = unlocked && hero != null ? hero.GetSkillCooldownRemain(idx) : 0f;
        bool show = running || remain > 0f;
        if (slot.cooldownObject.activeSelf != show)
            slot.cooldownObject.SetActive(show);
        if (!show)
            return;
        if (slot.cooldownFill != null)
            slot.cooldownFill.fillAmount = running ? 1f : hero.GetSkillCooldownRatio(idx);
        if (slot.cooldownText != null)
            slot.cooldownText.text = running ? TranslateManager.GetText("HeroHud_SkillRunning") : Mathf.CeilToInt(remain).ToString();
    }

    // 소모 아이콘을 cost개 보이게 (가진 에너지보다 많은 칸은 흐리게)
    void RefreshCost(HeroSkillSlot slot, int cost, int have, Sprite icon, Color color)
    {
        if (slot.costContainer == null || slot.costIconTemplate == null)
            return;
        slot.costContainer.gameObject.SetActive(cost > 0);
        if (slot.costIcons == null)
            slot.costIcons = new System.Collections.Generic.List<Image>();
        while (slot.costIcons.Count < cost)
        {
            Image copy = Instantiate(slot.costIconTemplate, slot.costContainer);
            copy.name = $"CostIcon{slot.costIcons.Count}";
            slot.costIcons.Add(copy);
        }
        for (int i = 0; i < slot.costIcons.Count; i++)
        {
            Image img = slot.costIcons[i];
            bool show = i < cost;
            img.gameObject.SetActive(show);
            if (!show)
                continue;
            if (icon != null)
                img.sprite = icon;
            Color c = icon != null ? Color.white : color;
            c.a = i < have ? 1f : missingCostAlpha;
            img.color = c;
        }
    }

    void OnClickedSkill(int idx)
    {
        // 길게 눌러 설명을 본 뒤 손을 떼면 스킬은 안 씀
        if (slots[idx] != null && slots[idx].button != null
            && slots[idx].button.TryGetComponent(out HeroSkillTooltipTrigger trigger) && trigger.ConsumeLongPress())
            return;
        if (blockSkillUse) // (2026-12-11) 스킬 튜토리얼 꾹 누르기 단계: 짧게 눌러도 스킬 안 나감
            return;
        HeroSlimeAbility hero = Hero;
        if (hero == null)
        {
            ToastCanvas.Toast(string.Format(TranslateManager.GetText("HeroHud_PickHero"), LevelUpChoiceRule.HERO_LEVEL));
            return;
        }
        // 조준 중인 칸을 다시 누르면 취소
        if (aimIdx == idx)
        {
            bool continuing = aimContinuing;
            CancelAim();
            if (!continuing) // (2026-12-15) 여러 번 누르는 스킬 도중이면 남은 횟수는 마지막 방향으로 나감 (취소 안내 없음)
                ToastCanvas.Toast(TranslateManager.GetText("HeroHud_SkillCancelled"));
            return;
        }
        CancelAim();
        HandleResult(hero, idx, hero.TryUseSkill(idx));
    }

#if UNITY_EDITOR
    // (2026-12-08 사용자) 에디터 테스트 키 Q/W/E (GameTestUtil.UpdateDebugHeroKeys)
    //   ignoreEnergy false = 버튼을 누른 것과 같음 (위치 지정 스킬은 조준 시작)
    //   ignoreEnergy true(Shift) = 에너지를 채워 바로 쓰고 쓰기 전 에너지로 되돌림, 위치 지정 스킬은 조준 → 클릭한 곳에 (2026-12-08)
    public static void UseSkillForTestKey(int idx, bool ignoreEnergy, Vector2 mouseWorld)
    {
        HeroSkillHud hud = FindFirstObjectByType<HeroSkillHud>(FindObjectsInactive.Include);
        HeroSlimeAbility hero = Slime.Instance != null && Slime.Instance.abilityInventory != null
            ? Slime.Instance.abilityInventory.Get<HeroSlimeAbility>() : null;
        if (hero == null)
        {
            Debug.Log("[TestKey] 용사가 없음 (H+N으로 용사 변경)");
            return;
        }
        if (hud != null)
            hud.CancelAim();
        HeroSlimeAbility.UseResult result;
        if (!ignoreEnergy)
        {
            if (hud != null)
            {
                hud.HandleResult(hero, idx, hero.TryUseSkill(idx));
                return;
            }
            result = hero.TryUseSkill(idx);
        }
        else
        {
            // (2026-12-08 사용자) 위치 지정 스킬도 바로 쓰지 않고 조준 → 클릭한 곳에 (그때 에너지를 채워 쓰고 되돌림)
            if (idx != HeroSlimeAbility.COMMON_SKILL_INDEX && hero.NeedsTargetPosition(idx) && hud != null)
            {
                hud.aimIgnoreEnergy = true;
                hud.StartAim(hero, idx);
                Debug.Log($"[TestKey] 용사 스킬 {idx + 1} (에너지 무시) → 조준 (클릭해서 발동)");
                return;
            }
            int prev = hero.Charges;
            hero.FillChargesForTest();
            result = idx != HeroSlimeAbility.COMMON_SKILL_INDEX && hero.NeedsTargetPosition(idx)
                ? hero.TryUseSkillAt(idx, mouseWorld) : hero.TryUseSkill(idx);
            hero.SetChargesForTest(prev);
            if (hud != null)
                hud.HandleResult(hero, idx, result);
        }
        Debug.Log($"[TestKey] 용사 스킬 {idx + 1} ({(ignoreEnergy ? "에너지 무시" : "에너지 사용")}) → {result}");
    }
#endif

    void HandleResult(HeroSlimeAbility hero, int idx, HeroSlimeAbility.UseResult result)
    {
        switch (result)
        {
            case HeroSlimeAbility.UseResult.Used:
                SoundManager.Play(SFXType.PowerUp);
                if (slots[idx] != null && slots[idx].bg != null)
                {
                    RectTransform rt = slots[idx].bg.rectTransform;
                    DG.Tweening.DOTween.Kill(rt);
                    rt.localScale = Vector3.one * 1.1f;
                    DG.Tweening.ShortcutExtensions.DOScale(rt, 1f, 0.2f);
                }
                break;
            case HeroSlimeAbility.UseResult.NeedPosition:
                StartAim(hero, idx);
                break;
            case HeroSlimeAbility.UseResult.Locked:
                ToastCanvas.Toast(string.Format(TranslateManager.GetText("HeroHud_UnlocksAt"), LevelUpChoiceRule.GetSkillUnlockLevel(idx)));
                break;
            case HeroSlimeAbility.UseResult.NoEnergy:
                ToastCanvas.Toast(string.Format(TranslateManager.GetText("HeroHud_NotEnoughEnergy"), hero.EnergyDisplayName, hero.GetSkillCost(idx)));
                break;
            case HeroSlimeAbility.UseResult.NoTarget:
                ToastCanvas.Toast(TranslateManager.GetText("HeroHud_NoTarget"));
                break;
            case HeroSlimeAbility.UseResult.Running:
                ToastCanvas.Toast(TranslateManager.GetText("HeroHud_SkillRunningToast"));
                break;
            case HeroSlimeAbility.UseResult.Blocked:
                ToastCanvas.Toast(string.Format(TranslateManager.GetText("HeroHud_OtherSkillRunning"), hero.GetSkillName(hero.BlockingSkillIndex(idx))));
                break;
            case HeroSlimeAbility.UseResult.Cooldown:
                ToastCanvas.Toast(string.Format(TranslateManager.GetText("HeroHud_SkillCooldown"), Mathf.CeilToInt(hero.GetSkillCooldownRemain(idx))));
                break;
            case HeroSlimeAbility.UseResult.NotNow:
                ToastCanvas.Toast(TranslateManager.GetText("HeroHud_WaveOnly"));
                break;
        }
    }

    #region 위치 지정 스킬 조준 (2026-11-25)
    // 버튼 → "원하는 위치를 누르세요" → 필드를 누르면 그 자리에 발동 (MinionFieldController.BeginPositionPick)
    // 조준 중: 그 칸이 깜빡이고, 마우스 위치에 범위 원 (손가락은 누르는 순간 발동). 같은 칸을 다시 누르면 취소
    int aimIdx = -1;
    bool aimIgnoreEnergy; // (2026-12-08) 에디터 테스트 키 Shift+Q/W/E 조준: 클릭할 때 에너지를 채워 쓰고 되돌림
    LineRenderer aimRing;
    LineRenderer aimLine; // (2026-12-15) 방향 지정 스킬 = 용사 → 마우스 선 (HeroSlimeAbility.AimsDirection)
    bool aimContinuing; // (2026-12-15) 여러 번 누르는 스킬의 2번째 이후 누름 (에너지 이미 씀 → ContinueSkillAt)
    public bool IsAiming => aimIdx >= 0;

    // (2026-12-15 사용자) "매의 눈을 사용할 위치를 선택해주세요. (3/3)" = 스킬 이름 + 남은 횟수/전체
    static string PickCountText(HeroSlimeAbility hero, int idx, int remain)
    {
        string name = hero.GetSkillName(idx);
        return string.Format(TranslateManager.GetText("HeroHud_PickPositionCount"), name, KoreanObjectParticle(name), remain, hero.GetTargetPickTotal(idx));
    }

    // 을/를 (마지막 글자 받침)
    static string KoreanObjectParticle(string word)
    {
        if (string.IsNullOrEmpty(word))
            return "을";
        char c = word[word.Length - 1];
        if (c < 0xAC00 || c > 0xD7A3)
            return "을(를)";
        return (c - 0xAC00) % 28 == 0 ? "를" : "을";
    }

    void ShowPickToast(HeroSlimeAbility hero, int idx, int remain)
    {
        ToastCanvas.Toast(hero.GetTargetPickTotal(idx) > 1
            ? PickCountText(hero, idx, remain)
            : TranslateManager.GetText(hero.GetTargetPickTextKey(idx)));
    }

    void StartAim(HeroSlimeAbility hero, int idx)
    {
        MinionFieldController field = MinionFieldController.Instance;
        if (field == null)
            return;
        aimIdx = idx;
        aimContinuing = false;
        field.BeginPositionPick(pos => OnAimPicked(idx, pos));
        SkillScreenBorder.ShowAim(hero, idx); // (2026-12-08) 눌러야 하는 동안만 화면 테두리
        ShowPickToast(hero, idx, hero.GetTargetPickTotal(idx));
        CreateAimVisual(hero, idx);
    }

    // (2026-12-15) 여러 번 누르는 스킬: 남은 횟수만큼 다시 위치 받기 (에너지 없음)
    void ContinueAim(HeroSlimeAbility hero, int idx)
    {
        MinionFieldController field = MinionFieldController.Instance;
        if (field == null)
        {
            hero.EndPendingPicks(idx, true);
            return;
        }
        aimIdx = idx;
        aimContinuing = true;
        field.BeginPositionPick(pos => OnContinuePicked(idx, pos));
        SkillScreenBorder.ShowAim(hero, idx);
        ShowPickToast(hero, idx, hero.GetPendingPicks(idx));
        CreateAimVisual(hero, idx);
    }

    void OnContinuePicked(int idx, Vector2 pos)
    {
        SkillScreenBorder.HideAim();
        ClearAimVisual();
        aimIdx = -1;
        aimContinuing = false;
        HeroSlimeAbility hero = Hero;
        if (hero == null)
            return;
        hero.ContinueSkillAt(idx, pos);
        if (hero.GetPendingPicks(idx) > 0)
            ContinueAim(hero, idx);
    }

    void CreateAimVisual(HeroSlimeAbility hero, int idx)
    {
        Color lineColor = hero.energyColor;
        lineColor.a = 0.8f;
        if (hero.AimsDirection(idx))
        {
            aimLine = HeroSkillVisual.CreateLine("HeroAimLine", lineColor, 0.06f, false);
            aimLine.positionCount = 2;
            aimLine.gameObject.SetActive(false);
        }
        float radius = hero.GetTargetRadius(idx);
        if (radius > 0f)
        {
            Color c = hero.energyColor;
            c.a = 0.8f;
            aimRing = HeroSkillVisual.CreateLine("HeroAimRing", c, 0.06f, true);
            aimRing.gameObject.SetActive(false);
        }
    }

    void OnAimPicked(int idx, Vector2 pos)
    {
        SkillScreenBorder.HideAim();
        ClearAimVisual();
        aimIdx = -1;
        HeroSlimeAbility hero = Hero;
        bool ignoreEnergy = aimIgnoreEnergy;
        aimIgnoreEnergy = false;
        if (hero == null)
            return;
        HeroSlimeAbility.UseResult r;
        if (ignoreEnergy)
        {
            int prev = hero.Charges;
            hero.FillChargesForTest();
            r = hero.TryUseSkillAt(idx, pos);
            hero.SetChargesForTest(prev);
        }
        else
            r = hero.TryUseSkillAt(idx, pos);
        HandleResult(hero, idx, r);
        if (r == HeroSlimeAbility.UseResult.Used && hero.GetPendingPicks(idx) > 0) // (2026-12-15) 여러 번 누르는 스킬
            ContinueAim(hero, idx);
    }

    public void CancelAim()
    {
        if (aimIdx >= 0 && MinionFieldController.Instance != null)
            MinionFieldController.Instance.CancelPositionPick();
        if (aimIdx >= 0)
            SkillScreenBorder.HideAim();
        // (2026-12-15) 여러 번 누르는 스킬 도중 취소: wave 중이면 남은 횟수를 마지막 방향으로, wave가 끝났으면 버림
        if (aimContinuing && aimIdx >= 0 && Hero != null)
            Hero.EndPendingPicks(aimIdx, HeroSlimeAbility.IsCharging);
        aimContinuing = false;
        aimIdx = -1;
        aimIgnoreEnergy = false;
        ClearAimVisual();
    }

    void ClearAimVisual()
    {
        if (aimRing != null)
            Destroy(aimRing.gameObject);
        aimRing = null;
        if (aimLine != null)
            Destroy(aimLine.gameObject);
        aimLine = null;
        if (slots != null)
            foreach (var slot in slots)
                if (slot != null && slot.bg != null)
                    slot.bg.rectTransform.localScale = Vector3.one;
    }

    void UpdateAim()
    {
        if (aimIdx < 0)
            return;
        HeroSlimeAbility hero = Hero;
        if (hero == null || !HeroSlimeAbility.IsCharging || MinionFieldController.Instance == null || !MinionFieldController.Instance.IsPickingPosition)
        {
            CancelAim();
            return;
        }
        if (slots != null && aimIdx < slots.Length && slots[aimIdx] != null && slots[aimIdx].bg != null)
            slots[aimIdx].bg.rectTransform.localScale = Vector3.one * (1.05f + 0.05f * Mathf.Sin(Time.unscaledTime * 10f));
        if (aimRing != null && Camera.main != null)
        {
            bool mouse = !Input.touchSupported || Input.mousePresent;
            aimRing.gameObject.SetActive(mouse);
            if (mouse)
            {
                Vector3 w = Camera.main.ScreenToWorldPoint(Input.mousePosition);
                HeroSkillVisual.SetCircle(aimRing, w, hero.GetTargetRadius(aimIdx));
            }
        }
        if (aimLine != null && Camera.main != null && Slime.Instance != null)
        {
            bool mouse = !Input.touchSupported || Input.mousePresent;
            aimLine.gameObject.SetActive(mouse);
            if (mouse)
            {
                Vector2 from = Slime.Instance.transform.position;
                Vector2 to = Camera.main.ScreenToWorldPoint(Input.mousePosition);
                Vector2 d = to - from;
                aimLine.useWorldSpace = true;
                aimLine.SetPosition(0, from);
                aimLine.SetPosition(1, from + (d.sqrMagnitude > 0.0001f ? d.normalized : Vector2.right) * 4f);
            }
        }
    }
    #endregion
}

// (2026-11-25) 스킬 칸 설명 말풍선 입력: 마우스 = 올리면 바로, 손가락 = holdTime 이상 누르고 있으면 (떼면 숨김, 그 클릭은 스킬 안 씀)
// (2026-12-11 사용자) 길게 누르면(마우스도) 말풍선 고정 → 손을 떼도 남고 다음에 화면을 누르면 닫힘 (HeroSkillHud.PinTooltip)
public class HeroSkillTooltipTrigger : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
{
    HeroSkillHud hud;
    int idx;
    bool pressing;
    float pressTime;
    bool longPressed;
    bool hovering;

    public void Init(HeroSkillHud hud, int idx)
    {
        this.hud = hud;
        this.idx = idx;
    }

    static bool IsMouse(PointerEventData e) => e.pointerId < 0;

    public void OnPointerEnter(PointerEventData e)
    {
        if (!IsMouse(e) || hud == null)
            return;
        hovering = true;
        hud.ShowTooltip(idx);
    }

    public void OnPointerExit(PointerEventData e)
    {
        hovering = false;
        pressing = false;
        hud?.HideTooltip(idx);
    }

    public void OnPointerDown(PointerEventData e)
    {
        if (IsMouse(e) && e.button != PointerEventData.InputButton.Left)
            return;
        pressing = true;
        longPressed = false;
        pressTime = Time.unscaledTime;
    }

    public void OnPointerUp(PointerEventData e)
    {
        if (IsMouse(e) && e.button != PointerEventData.InputButton.Left)
            return;
        pressing = false;
        if (!hovering)
            hud?.HideTooltip(idx);
    }

    void Update()
    {
        if (pressing && !longPressed && hud != null && Time.unscaledTime - pressTime >= hud.tooltipHoldTime)
        {
            longPressed = true;
            hud.PinTooltip(idx);
        }
    }

    void OnDisable()
    {
        pressing = hovering = false;
        hud?.HideTooltip(idx);
    }

    // 이번 클릭이 길게 누르기였으면 true (한 번만)
    public bool ConsumeLongPress()
    {
        bool v = longPressed;
        longPressed = false;
        return v;
    }
}
