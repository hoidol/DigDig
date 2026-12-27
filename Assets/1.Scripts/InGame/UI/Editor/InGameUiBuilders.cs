using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// (2026-11-26) InGame 씬 UI를 실제 오브젝트로 만들어 연결하는 에디터 메뉴 (실행 중 생성 대신. CLAUDE.md "UI 작성 규칙")
// 만든 뒤 모양·위치는 씬에서 직접 수정. 씬 저장은 직접
public static class InGameUiBuilders
{
    // 5성 진화 선택 창: 씬 루트 MinionEvolutionCanvas (오버레이 정렬 140, 갈래 칸 2개, 처음엔 패널 꺼 둠). 이미 있으면 지우고 새로
    [MenuItem("Tools/InGame/Add MinionEvolutionCanvas To Scene")]
    public static void AddEvolutionCanvas()
    {
        var old = Object.FindFirstObjectByType<MinionEvolutionCanvas>(FindObjectsInactive.Include);
        if (old != null)
            Undo.DestroyObjectImmediate(old.gameObject);
        var go = new GameObject(nameof(MinionEvolutionCanvas), typeof(RectTransform));
        Undo.RegisterCreatedObjectUndo(go, "Add MinionEvolutionCanvas");
        var canvas = go.AddComponent<MinionEvolutionCanvas>();
        canvas.BuildUI();
        canvas.panel.SetActive(false);
        Done(go, "MinionEvolutionCanvas");
    }

    // 레벨업 창: 스탯 변화 화면(StatChangeScreen) · 미니언 강화 새로고침 버튼 · 레벨업 보상 줄 — 연결이 빈 것만 새로 (이미 있으면 그대로)
    [MenuItem("Tools/InGame/Add LevelUp Screens To LevelUpCanvas")]
    public static void AddLevelUpScreens()
    {
        var levelUp = Object.FindFirstObjectByType<InGame.LevelUpCanvas>(FindObjectsInactive.Include);
        if (levelUp == null)
        {
            Debug.LogWarning("[InGameUiBuilders] LevelUpCanvas가 없음 (InGame 씬을 열고 실행)");
            return;
        }
        Undo.RecordObject(levelUp, "Add LevelUp Screens");
        string made = "";
        if (levelUp.statScreenRoot == null)
        {
            levelUp.BuildStatScreen();
            if (levelUp.statScreenRoot != null)
            {
                Undo.RegisterCreatedObjectUndo(levelUp.statScreenRoot.gameObject, "Add LevelUp Screens");
                levelUp.statScreenRoot.gameObject.SetActive(false);
                if (levelUp.statScreenText != null)
                    levelUp.statScreenText.text = "공격력 : 15 → <color=#7CFF6B>20</color>";
                made += " StatChangeScreen";
            }
        }
        if (levelUp.rerollButton == null)
        {
            levelUp.BuildRerollButton();
            if (levelUp.rerollButton != null)
            {
                Undo.RegisterCreatedObjectUndo(levelUp.rerollButton.gameObject, "Add LevelUp Screens");
                levelUp.rerollButton.gameObject.SetActive(false);
                if (levelUp.rerollText != null)
                    levelUp.rerollText.text = "새로고침";
                made += " RerollButton";
            }
        }
        if (levelUp.rewardPanel == null)
        {
            levelUp.BuildRewardPanel();
            if (levelUp.rewardPanel != null)
            {
                Undo.RegisterCreatedObjectUndo(levelUp.rewardPanel.gameObject, "Add LevelUp Screens");
                made += " RewardPanel";
            }
        }
        EditorUtility.SetDirty(levelUp);
        Done(levelUp.gameObject, $"LevelUpCanvas:{(made.Length > 0 ? made : " (이미 다 있음)")}");
    }

    // (2026-11-26) 레벨업 창: ① 스탯 변화 화면의 NewSkill(사용자가 카드 복사로 만든 칸) → 새 스킬 칸(LevelUpNewSkillPanel)으로 연결
    //   ② 미니언 강화 새로고침 버튼을 카드 줄(LevelUpContainer) 맨 아래로 옮김 (레이아웃이 카드 아래에 배치, 카드 줄과 같이 켜지고 꺼짐)
    [MenuItem("Tools/InGame/Connect LevelUp NewSkill · Move Reroll Into Cards")]
    public static void ConnectLevelUpNewSkill()
    {
        var levelUp = Object.FindFirstObjectByType<InGame.LevelUpCanvas>(FindObjectsInactive.Include);
        if (levelUp == null)
        {
            Debug.LogWarning("[InGameUiBuilders] LevelUpCanvas가 없음 (InGame 씬을 열고 실행)");
            return;
        }
        Undo.RecordObject(levelUp, "Connect LevelUp NewSkill");
        string made = "";

        // ① 새 스킬 칸
        Transform newSkill = levelUp.statScreenRoot != null ? levelUp.statScreenRoot.Find("NewSkill") : null;
        if (newSkill == null)
            Debug.LogWarning("[InGameUiBuilders] StatChangeScreen/NewSkill이 없음 (카드를 복사해 이름을 NewSkill로)");
        else
        {
            var old = newSkill.GetComponent<LevelUpStatPanel>(); // 카드 복사본의 선택 기능은 빼야 함 (누르면 카드처럼 고르게 됨)
            if (old != null)
                Undo.DestroyObjectImmediate(old);
            var panel = newSkill.GetComponent<LevelUpNewSkillPanel>();
            if (panel == null)
                panel = Undo.AddComponent<LevelUpNewSkillPanel>(newSkill.gameObject);
            Undo.RecordObject(panel, "Connect LevelUp NewSkill");
            panel.headerText = FindComp<TMPro.TMP_Text>(newSkill, "TitleText (1)") ?? panel.headerText;
            panel.titleText = FindComp<TMPro.TMP_Text>(newSkill, "TitleText") ?? panel.titleText;
            panel.descText = FindComp<TMPro.TMP_Text>(newSkill, "DescText") ?? panel.descText;
            panel.thumImage = FindComp<Image>(newSkill, "IconBg/Thum") ?? panel.thumImage;
            panel.levelText = FindComp<TMPro.TMP_Text>(newSkill, "IconBg/LevelBadge/LevelText") ?? panel.levelText;
            panel.borderImage = FindComp<Image>(newSkill, "Border") ?? panel.borderImage;
            panel.iconBgImage = FindComp<Image>(newSkill, "IconBg") ?? panel.iconBgImage;
            EditorUtility.SetDirty(panel);
            levelUp.newSkillPanel = panel;
            made += " NewSkill";
        }

        // ② 새로고침 버튼 → 카드 줄 맨 아래
        LevelUpStatPanel card = levelUp.levelUpStatPanels != null ? System.Array.Find(levelUp.levelUpStatPanels, p => p != null) : null;
        Transform container = card != null ? card.transform.parent : null;
        if (levelUp.rerollButton != null && container != null && levelUp.rerollButton.transform.parent != container)
        {
            Undo.SetTransformParent(levelUp.rerollButton.transform, container, "Move Reroll Button");
            levelUp.rerollButton.transform.SetAsLastSibling();
            var rt = (RectTransform)levelUp.rerollButton.transform;
            Undo.RecordObject(rt, "Move Reroll Button");
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.localScale = Vector3.one;
            made += " RerollButton→" + container.name;
        }
        EditorUtility.SetDirty(levelUp);
        Done(levelUp.gameObject, $"LevelUpCanvas:{(made.Length > 0 ? made : " (바꿀 것 없음)")}");
    }

    // (2026-11-27) Lv.1 용사 선택 카드: LevelUpCanvas 카드 줄(LevelUpContainer) 옆에 HeroSelectContainer + 카드 1장 (일반 카드 모양 복사 → HeroSelectCard)
    // 카드 = 왼쪽 아이콘 · 가운데 이름 + "정예 버프 : …" · 오른쪽 정예 버프 칸 3×3 (레벨 배지 등 다른 글씨 없음). 이미 있으면 지우고 새로
    [MenuItem("Tools/InGame/Add Hero Select Cards To LevelUpCanvas")]
    public static void AddHeroSelectCards()
    {
        var levelUp = Object.FindFirstObjectByType<InGame.LevelUpCanvas>(FindObjectsInactive.Include);
        LevelUpStatPanel src = levelUp != null && levelUp.levelUpStatPanels != null ? System.Array.Find(levelUp.levelUpStatPanels, p => p != null) : null;
        if (src == null)
        {
            Debug.LogWarning("[InGameUiBuilders] LevelUpCanvas 또는 레벨업 카드가 없음 (InGame 씬을 열고 실행)");
            return;
        }
        Undo.RecordObject(levelUp, "Add Hero Select Cards");
        var srcContainer = (RectTransform)src.transform.parent;
        Transform oldContainer = srcContainer.parent.Find("HeroSelectContainer");
        if (oldContainer != null)
            Undo.DestroyObjectImmediate(oldContainer.gameObject);

        // 카드 줄: LevelUpContainer와 같은 자리·같은 세로 레이아웃
        var containerGo = new GameObject("HeroSelectContainer", typeof(RectTransform));
        Undo.RegisterCreatedObjectUndo(containerGo, "Add Hero Select Cards");
        var container = (RectTransform)containerGo.transform;
        container.SetParent(srcContainer.parent, false);
        container.SetSiblingIndex(srcContainer.GetSiblingIndex() + 1);
        container.anchorMin = srcContainer.anchorMin;
        container.anchorMax = srcContainer.anchorMax;
        container.pivot = srcContainer.pivot;
        container.sizeDelta = srcContainer.sizeDelta;
        container.anchoredPosition = srcContainer.anchoredPosition;
        var srcLayout = srcContainer.GetComponent<VerticalLayoutGroup>();
        if (srcLayout != null)
            EditorUtility.CopySerialized(srcLayout, containerGo.AddComponent<VerticalLayoutGroup>());

        // 카드 1장: 일반 카드 복사 → 컴포넌트 교체
        GameObject cardGo = Object.Instantiate(src.gameObject, container);
        cardGo.name = "HeroSelectCard";
        cardGo.SetActive(true);
        Object.DestroyImmediate(cardGo.GetComponent<LevelUpStatPanel>());
        var card = cardGo.AddComponent<HeroSelectCard>();
        Transform t = cardGo.transform;
        card.titleText = FindComp<TMPro.TMP_Text>(t, "TitleText");
        card.eliteBuffText = FindComp<TMPro.TMP_Text>(t, "DescText");
        card.thumImage = FindComp<Image>(t, "IconBg/Thum");
        card.iconBgImage = FindComp<Image>(t, "IconBg");
        card.borderImage = FindComp<Image>(t, "Border");
        Transform badge = t.Find("IconBg/LevelBadge");
        if (badge != null)
            Object.DestroyImmediate(badge.gameObject);

        // 배치 (카드 1000×300): 아이콘 왼쪽 · 글씨 가운데 · 칸 그림 오른쪽
        if (card.iconBgImage != null)
        {
            card.iconBgImage.gameObject.SetActive(true);
            Place(card.iconBgImage.rectTransform, new Vector2(-355f, 0f), new Vector2(230f, 230f));
        }
        if (card.titleText != null)
        {
            Place(card.titleText.rectTransform, new Vector2(-25f, 55f), new Vector2(390f, 80f));
            card.titleText.alignment = TMPro.TextAlignmentOptions.MidlineLeft;
            card.titleText.text = "용사 이름";
        }
        if (card.eliteBuffText != null)
        {
            Place(card.eliteBuffText.rectTransform, new Vector2(-25f, -45f), new Vector2(390f, 110f));
            card.eliteBuffText.alignment = TMPro.TextAlignmentOptions.MidlineLeft;
            card.eliteBuffText.fontSize = 40;
            card.eliteBuffText.enableAutoSizing = false;
            card.eliteBuffText.text = "정예 버프 : 공격력 +10%";
        }
        Transform grid = t.Find("ShapeGrid");
        if (grid != null)
        {
            grid.gameObject.SetActive(true);
            SetShapeGrid((RectTransform)grid, new Vector2(330f, 0f));
            card.shapeCells = new Image[9];
            for (int i = 0; i < 9 && i < grid.childCount; i++)
                card.shapeCells[i] = grid.GetChild(i).GetComponent<Image>();
        }
        EditorUtility.SetDirty(card);
        containerGo.SetActive(false);
        levelUp.heroSelectCards = new[] { card };
        EditorUtility.SetDirty(levelUp);
        Done(containerGo, "HeroSelectContainer/HeroSelectCard");
    }

    // (2026-11-27) 레벨업 카드(LevelUpCard: 미니언 강화·용사 강화) 안을 가로형으로: 왼쪽 아이콘(또는 정예 칸 그림) · 오른쪽 이름 + 설명
    // 카드 자체가 선택 (선택하기 버튼이 남아 있으면 지움). 이후 모양은 씬에서 직접 수정
    [MenuItem("Tools/InGame/Layout LevelUp Card Horizontal")]
    public static void LayoutLevelUpCardHorizontal()
    {
        var levelUp = Object.FindFirstObjectByType<InGame.LevelUpCanvas>(FindObjectsInactive.Include);
        LevelUpStatPanel card = levelUp != null && levelUp.levelUpStatPanels != null ? System.Array.Find(levelUp.levelUpStatPanels, p => p != null) : null;
        if (card == null)
        {
            Debug.LogWarning("[InGameUiBuilders] 레벨업 카드가 없음 (InGame 씬을 열고 실행)");
            return;
        }
        Transform t = card.transform;
        foreach (var rt in t.GetComponentsInChildren<RectTransform>(true))
            Undo.RecordObject(rt, "Layout LevelUp Card");
        foreach (var tmp in t.GetComponentsInChildren<TMPro.TMP_Text>(true))
            Undo.RecordObject(tmp, "Layout LevelUp Card");
        int removed = 0;
        foreach (var b in t.GetComponentsInChildren<Button>(true))
        {
            Undo.DestroyObjectImmediate(b.gameObject);
            removed++;
        }
        Transform icon = t.Find("IconBg");
        if (icon != null)
            Place((RectTransform)icon, new Vector2(-355f, 0f), new Vector2(230f, 230f));
        Transform grid = t.Find("ShapeGrid");
        if (grid != null)
            SetShapeGrid((RectTransform)grid, new Vector2(-355f, 0f));
        if (card.titleText != null)
        {
            Place(card.titleText.rectTransform, new Vector2(105f, 55f), new Vector2(620f, 80f));
            card.titleText.alignment = TMPro.TextAlignmentOptions.MidlineLeft;
        }
        if (card.descriptionText != null)
        {
            Place(card.descriptionText.rectTransform, new Vector2(105f, -45f), new Vector2(620f, 120f));
            card.descriptionText.alignment = TMPro.TextAlignmentOptions.MidlineLeft;
        }
        // 용사 선택 카드 칸 그림도 같은 칸 크기로
        if (levelUp.heroSelectCards != null)
            foreach (var hero in levelUp.heroSelectCards)
            {
                Transform hg = hero != null ? hero.transform.Find("ShapeGrid") : null;
                if (hg == null)
                    continue;
                Undo.RecordObject(hg, "Layout LevelUp Card");
                SetShapeGrid((RectTransform)hg, ((RectTransform)hg).anchoredPosition);
            }
        EditorUtility.SetDirty(card);
        Done(card.gameObject, $"LevelUpCard 가로형 (버튼 {removed}개 삭제)");
    }

    // 정예 칸 3×3 그림: 칸 72 · 간격 10 (GridLayoutGroup이 있으면 그걸로, 없으면 직접 배치)
    static void SetShapeGrid(RectTransform grid, Vector2 pos)
    {
        const float CELL = 72f, GAP = 10f;
        Place(grid, pos, Vector2.one * (CELL * 3 + GAP * 2));
        var layout = grid.GetComponent<GridLayoutGroup>();
        if (layout != null)
        {
            Undo.RecordObject(layout, "Shape Grid");
            layout.cellSize = Vector2.one * CELL;
            layout.spacing = Vector2.one * GAP;
            layout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            layout.constraintCount = 3;
            layout.childAlignment = TextAnchor.MiddleCenter;
            return;
        }
        for (int i = 0; i < 9 && i < grid.childCount; i++)
            Place((RectTransform)grid.GetChild(i), new Vector2((i % 3 - 1) * (CELL + GAP), -(i / 3 - 1) * (CELL + GAP)), Vector2.one * CELL);
    }

    // 가운데 기준으로 자리·크기
    static void Place(RectTransform rt, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = size;
        rt.anchoredPosition = pos;
    }

    // (2026-11-28) 결과 화면: ① EXP 줄 연결(ExpValueText·ExpSlider·CurLv·LvUpText, 보상 패널 대신) ② 2배 버튼 글씨 = 번역 Result_DoubleExp
    //   ③ 피해 순위 줄 템플릿(DamageRow_Template) 칸 정리: 썸네일 | 이름 | 바(안에 왼쪽 피해량 · 오른쪽 스킬 N% · 비율) — 글씨는 모두 세로 가운데
    [MenuItem("Tools/InGame/Setup Result Exp UI")]
    public static void SetupResultExpUI()
    {
        var result = Object.FindFirstObjectByType<ResultCanvas>(FindObjectsInactive.Include);
        if (result == null)
        {
            Debug.LogWarning("[InGameUiBuilders] ResultCanvas가 없음 (InGame 씬을 열고 실행)");
            return;
        }
        Transform bg = result.transform.Find("Panel/Bg");
        if (bg == null)
        {
            Debug.LogWarning("[InGameUiBuilders] ResultCanvas/Panel/Bg가 없음");
            return;
        }
        Undo.RecordObject(result, "Setup Result Exp UI");
        string made = "";

        // ① EXP 줄 (이름이 "ExpValueText (4)"처럼 번호가 붙어 있어도 찾음)
        Transform expValue = FindChildStartsWith(bg, "ExpValueText");
        Transform slider = FindChildStartsWith(bg, "ExpSlider");
        Transform lvUp = FindChildStartsWith(bg, "LvUpText");
        if (expValue != null) result.expValueText = expValue.GetComponent<TMPro.TMP_Text>();
        if (slider != null)
        {
            result.expSlider = slider.GetComponent<Slider>();
            Transform curLv = slider.Find("CurLv");
            result.curLvText = curLv != null ? curLv.GetComponentInChildren<TMPro.TMP_Text>(true) : null;
            if (result.expSlider != null)
            {
                Undo.RecordObject(result.expSlider, "Setup Result Exp UI");
                result.expSlider.interactable = false;
                result.expSlider.minValue = 0f;
                result.expSlider.maxValue = 1f;
            }
        }
        if (lvUp != null)
        {
            result.lvUpText = lvUp.gameObject;
            Undo.RecordObject(lvUp.gameObject, "Setup Result Exp UI");
            lvUp.gameObject.SetActive(false); // 레벨이 오를 때만 켬
        }
        made += $" Exp(값 {(result.expValueText != null ? "O" : "X")} · 바 {(result.expSlider != null ? "O" : "X")} · 레벨 {(result.curLvText != null ? "O" : "X")} · LvUp {(result.lvUpText != null ? "O" : "X")})";

        // ② 2배 버튼 글씨 = 번역
        if (result.adDoubleRewardButton != null)
        {
            var label = result.adDoubleRewardButton.GetComponentInChildren<TMPro.TMP_Text>(true);
            if (label != null)
            {
                var tt = label.GetComponent<TranslateText>();
                if (tt == null)
                    tt = Undo.AddComponent<TranslateText>(label.gameObject);
                Undo.RecordObject(tt, "Setup Result Exp UI");
                Undo.RecordObject(label, "Setup Result Exp UI");
                tt.text = label;
                tt.key = "Result_DoubleExp";
                label.text = "EXP 2배";
                made += " 2배버튼";
            }
        }

        // ③ 피해 순위 줄 템플릿
        Transform row = result.statsPanel != null && result.statsPanel.damageRowTemplate != null ? result.statsPanel.damageRowTemplate.transform : null;
        if (row != null)
        {
            LayoutDamageRow((RectTransform)row);
            made += " DamageRow";
        }
        EditorUtility.SetDirty(result);
        Done(result.gameObject, $"ResultCanvas:{made}");
    }

    // (2026-11-28) 진화 선택 창: Option0을 기준 모양으로 나머지 갈래 칸(Option1 …)을 다시 만듦 (자리·이름·순서는 기존 칸 그대로)
    [MenuItem("Tools/InGame/Rebuild Evolution Options From Option0")]
    public static void RebuildEvolutionOptions()
    {
        var canvas = Object.FindFirstObjectByType<MinionEvolutionCanvas>(FindObjectsInactive.Include);
        if (canvas == null || canvas.options == null || canvas.options.Length == 0 || canvas.options[0] == null)
        {
            Debug.LogWarning("[InGameUiBuilders] MinionEvolutionCanvas 또는 options[0](Option0)이 없음");
            return;
        }
        Undo.RecordObject(canvas, "Rebuild Evolution Options");
        MinionEvolutionOption source = canvas.options[0];
        var options = new MinionEvolutionOption[canvas.options.Length];
        options[0] = source;
        for (int i = 1; i < canvas.options.Length; i++)
        {
            MinionEvolutionOption old = canvas.options[i];
            Transform parent = old != null ? old.transform.parent : source.transform.parent;
            Vector2 pos = old != null ? ((RectTransform)old.transform).anchoredPosition
                : ((RectTransform)source.transform).anchoredPosition + new Vector2(450f * i, 0f);
            int sibling = old != null ? old.transform.GetSiblingIndex() : source.transform.GetSiblingIndex() + i;
            string name = old != null ? old.name : $"Option{i}";
            if (old != null)
                Undo.DestroyObjectImmediate(old.gameObject);
            MinionEvolutionOption copy = Object.Instantiate(source, parent);
            Undo.RegisterCreatedObjectUndo(copy.gameObject, "Rebuild Evolution Options");
            copy.name = name;
            copy.transform.SetSiblingIndex(Mathf.Min(sibling, parent.childCount - 1));
            ((RectTransform)copy.transform).anchoredPosition = pos;
            options[i] = copy;
        }
        canvas.options = options;
        EditorUtility.SetDirty(canvas);
        Done(canvas.gameObject, $"MinionEvolutionCanvas: Option0 기준으로 {options.Length - 1}칸 다시 만듦");
    }

    // (2026-11-28) 카드 설명 말풍선(MinionOfferCardInfo) 모양 = Layer Lab BasicFrame_Rectangle_01_Border_Dark
    //   말풍선(panel)은 카드 위로 옮겨 다니고 글씨에 맞춰 크기가 바뀜 → 프레임을 panel 안 맨 뒤에 꽉 채워 넣음 (레이아웃 제외), panel 자체 바탕은 끔
    const string OFFER_INFO_FRAME_PREFAB = "Assets/Layer Lab/GUI Pro-MinimalGame/Theme_Dark/Prefabs/Prefabs_Frame/BasicFrame_Rectangle_01_Border_Dark.prefab";

    [MenuItem("Tools/InGame/Use Frame For Offer Card Info")]
    public static void UseFrameForOfferCardInfo()
    {
        var info = Object.FindFirstObjectByType<MinionOfferCardInfo>(FindObjectsInactive.Include);
        if (info == null || info.panel == null)
        {
            Debug.LogWarning("[InGameUiBuilders] MinionOfferCardInfo 또는 panel이 없음");
            return;
        }
        string frameName = System.IO.Path.GetFileNameWithoutExtension(OFFER_INFO_FRAME_PREFAB);
        Transform frame = FindChildStartsWith(info.transform, frameName);
        if (frame == null)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(OFFER_INFO_FRAME_PREFAB);
            if (prefab == null)
            {
                Debug.LogWarning($"[InGameUiBuilders] 프레임 프리팹 없음: {OFFER_INFO_FRAME_PREFAB}");
                return;
            }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, info.panel);
            Undo.RegisterCreatedObjectUndo(go, "Use Frame For Offer Card Info");
            frame = go.transform;
        }
        else if (frame.parent != info.panel)
            Undo.SetTransformParent(frame, info.panel, "Use Frame For Offer Card Info");

        frame.SetAsFirstSibling(); // 글씨 뒤
        var rt = (RectTransform)frame;
        Undo.RecordObject(rt, "Use Frame For Offer Card Info");
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        rt.localScale = Vector3.one;
        var le = frame.GetComponent<LayoutElement>();
        if (le == null)
            le = Undo.AddComponent<LayoutElement>(frame.gameObject);
        le.ignoreLayout = true; // 세로 레이아웃·크기 맞춤에서 빼고 배경으로만
        foreach (var g in frame.GetComponentsInChildren<Graphic>(true))
        {
            Undo.RecordObject(g, "Use Frame For Offer Card Info");
            g.raycastTarget = false; // 터치는 지금처럼 통과
        }
        var panelImage = info.panel.GetComponent<Image>();
        if (panelImage != null)
        {
            Undo.RecordObject(panelImage, "Use Frame For Offer Card Info");
            panelImage.enabled = false; // 이전 단색 바탕 대신 프레임
        }
        EditorUtility.SetDirty(info);
        Done(frame.gameObject, "MinionOfferCardInfo/Panel 배경 = " + frameName);
    }

    static Transform FindChildStartsWith(Transform root, string prefix)
    {
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            if (t != root && t.name.StartsWith(prefix))
                return t;
        return null;
    }

    // 줄(가로 885 기준) = [썸네일 48][이름 160][바: 왼쪽 피해량 ··· 오른쪽 "스킬 N%" · 비율]
    static void LayoutDamageRow(RectTransform row)
    {
        const float THUM = 48f, NAME_X = 70f, NAME_W = 160f, BAR_LEFT = 240f, BAR_RIGHT = 12f, BAR_PAD_Y = 10f;
        const float PERCENT_W = 80f, DETAIL_W = 190f, TEXT_PAD = 14f;
        void Rect(string path, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            var rt = row.Find(path) as RectTransform;
            if (rt == null) return;
            Undo.RecordObject(rt, "Layout DamageRow");
            rt.anchorMin = aMin; rt.anchorMax = aMax; rt.pivot = pivot;
            rt.anchoredPosition = pos; rt.sizeDelta = size;
        }
        void Stretch(string path, float left, float right, float padY)
        {
            var rt = row.Find(path) as RectTransform;
            if (rt == null) return;
            Undo.RecordObject(rt, "Layout DamageRow");
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(left, padY); rt.offsetMax = new Vector2(-right, -padY);
        }
        void Align(string path, TMPro.TextAlignmentOptions align)
        {
            var t = row.Find(path)?.GetComponent<TMPro.TMP_Text>();
            if (t == null) return;
            Undo.RecordObject(t, "Layout DamageRow");
            t.alignment = align;
        }
        Rect("Thum", new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(14f + THUM / 2f, 0f), new Vector2(THUM, THUM));
        Rect("NameText", new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, 0.5f), new Vector2(NAME_X, 0f), new Vector2(NAME_W, 0f));
        Stretch("Slider", BAR_LEFT, BAR_RIGHT, BAR_PAD_Y);
        // 피해량 = 바 왼쪽 ~ 스킬 칸 앞
        Stretch("DamageText", BAR_LEFT + TEXT_PAD, BAR_RIGHT + TEXT_PAD + PERCENT_W + DETAIL_W, 0f);
        Rect("PercentText", new Vector2(1, 0), new Vector2(1, 1), new Vector2(1, 0.5f), new Vector2(-(BAR_RIGHT + TEXT_PAD), 0f), new Vector2(PERCENT_W, 0f));
        Rect("DetailText", new Vector2(1, 0), new Vector2(1, 1), new Vector2(1, 0.5f), new Vector2(-(BAR_RIGHT + TEXT_PAD + PERCENT_W + 8f), 0f), new Vector2(DETAIL_W, 0f));
        Align("NameText", TMPro.TextAlignmentOptions.Left);
        Align("DamageText", TMPro.TextAlignmentOptions.Left);
        Align("DetailText", TMPro.TextAlignmentOptions.Right);
        Align("PercentText", TMPro.TextAlignmentOptions.Right);
    }

    static T FindComp<T>(Transform root, string path) where T : Component
    {
        Transform t = root.Find(path);
        return t != null ? t.GetComponent<T>() : null;
    }

    // (2026-11-26) 브레이크타임 미니언 카드 다시 뽑기 버튼: Next 버튼을 복사해 그 위에 (MinionOfferSystem.rerollButton). 이미 있으면 지우고 새로
    [MenuItem("Tools/InGame/Add Offer Reroll Button")]
    public static void AddOfferRerollButton()
    {
        var offer = Object.FindFirstObjectByType<MinionOfferSystem>(FindObjectsInactive.Include);
        if (offer == null || offer.nextButton == null)
        {
            Debug.LogWarning("[InGameUiBuilders] MinionOfferSystem(nextButton 연결)이 없음 (InGame 씬을 열고 실행)");
            return;
        }
        Undo.RecordObject(offer, "Add Offer Reroll Button");
        if (offer.rerollButton != null)
            Undo.DestroyObjectImmediate(offer.rerollButton.gameObject);
        offer.rerollButton = offer.BuildRerollButtonForEditor();
        Undo.RegisterCreatedObjectUndo(offer.rerollButton.gameObject, "Add Offer Reroll Button");
        EditorUtility.SetDirty(offer);
        Done(offer.rerollButton.gameObject, "OfferButtons/RerollButton");
    }

    // (2026-12-09) Lv.2 카드 확률 글씨 삭제 (슬라임 레벨 × 1% Lv.2 카드 폐지 → 같은 종 3장 슬롯머신 보너스)
    [MenuItem("Tools/InGame/Remove Offer LevelUp Chance Text")]
    public static void RemoveOfferLevelUpChanceText()
    {
        var offer = Object.FindFirstObjectByType<MinionOfferSystem>(FindObjectsInactive.Include);
        Transform t = offer != null && offer.cardContainer != null ? offer.cardContainer.Find("LevelUpChanceText") : null;
        if (t == null)
        {
            Debug.Log("[InGameUiBuilders] LevelUpChanceText 없음 (이미 지웠거나 InGame 씬이 아님)");
            return;
        }
        Undo.DestroyObjectImmediate(t.gameObject);
        EditorSceneManager.MarkSceneDirty(offer.gameObject.scene);
        Debug.Log("[InGameUiBuilders] MinionOfferPanel/CardContainer/LevelUpChanceText 삭제 (씬 저장 필요)");
    }

    // (2026-11-28) 슬라임 선택 정보 패널: 종족·직업 칸(RaceBadge·JobBadge) → 용사 칸 하나(HeroBadge)
    // RaceBadge를 HeroBadge로 이름만 바꾸고(모양 그대로) JobBadge는 삭제
    [MenuItem("Tools/InGame/Replace Race·Job Badge With Hero Badge")]
    public static void ReplaceRaceJobBadge()
    {
        var info = Object.FindFirstObjectByType<SlimeClassInfoPanel>(FindObjectsInactive.Include);
        if (info == null)
        {
            Debug.LogWarning("[InGameUiBuilders] SlimeClassInfoPanel이 없음 (InGame 씬을 열고 실행)");
            return;
        }
        Transform root = info.transform;
        Transform race = info.heroBadge != null ? info.heroBadge.transform : root.Find("RaceBadge");
        if (race == null)
        {
            Debug.LogWarning("[InGameUiBuilders] RaceBadge/HeroBadge가 없음");
            return;
        }
        Undo.RecordObject(info, "Hero Badge");
        Undo.RecordObject(race.gameObject, "Hero Badge");
        race.name = "HeroBadge";
        info.heroBadge = race.GetComponent<CanvasGroup>();
        if (info.heroText == null)
            info.heroText = race.Find("TitleText")?.GetComponent<TMPro.TMP_Text>();
        Transform job = root.Find("JobBadge");
        if (job != null)
            Undo.DestroyObjectImmediate(job.gameObject);
        EditorUtility.SetDirty(info);
        Done(race.gameObject, "AllySettingPanel/Root/HeroBadge (JobBadge 삭제)");
    }

    // (2026-12-18 사용자) 용사 스탯 칸 = 미니언처럼 5칸 (공격력·공격 속도·사거리·치명타 확률·배율): 마지막 칸을 복사해 채움
    [MenuItem("Tools/InGame/Hero Shortcut Stat Panels To 5")]
    public static void HeroShortcutStatPanelsTo5()
    {
        var hero = Object.FindFirstObjectByType<HeroShortcutInfoPanel>(FindObjectsInactive.Include);
        if (hero == null || hero.statPanels == null || hero.statPanels.Length == 0 || hero.statPanels[hero.statPanels.Length - 1] == null)
        {
            Debug.LogWarning("[InGameUiBuilders] HeroShortcutInfoPanel(statPanels 연결)이 없음 (InGame 씬을 열고 실행)");
            return;
        }
        int need = MinionShortcutInfoPanel.DISPLAY_STAT_TYPES.Length;
        var list = hero.statPanels.ToList();
        if (list.Count >= need)
        {
            Debug.Log($"[InGameUiBuilders] 용사 스탯 칸이 이미 {list.Count}개");
            return;
        }
        Undo.RecordObject(hero, "Hero Stat Panels");
        var last = list[list.Count - 1];
        while (list.Count < need)
        {
            var copy = Object.Instantiate(last, last.transform.parent);
            copy.name = $"StatPanel ({list.Count})";
            Undo.RegisterCreatedObjectUndo(copy.gameObject, "Hero Stat Panels");
            list.Add(copy);
        }
        hero.statPanels = list.ToArray();
        EditorUtility.SetDirty(hero);
        Done(hero.gameObject, $"HeroShortcutInfoPanel 스탯 칸 {need}개");
    }

    // (2026-12-18 사용자) 유닛 정보 이름 칸 = HeroBadge 하나: NameText·HeroBadge/Image 삭제, TitleText 왼쪽 가운데 정렬
    //   슬라임 = "슬라임", 미니언 = 미니언 이름 (SlimeClassInfoPanel.SetName)
    [MenuItem("Tools/InGame/Use Hero Badge As Ally Name")]
    public static void UseHeroBadgeAsAllyName()
    {
        var info = Object.FindFirstObjectByType<SlimeClassInfoPanel>(FindObjectsInactive.Include);
        if (info == null || info.heroBadge == null)
        {
            Debug.LogWarning("[InGameUiBuilders] SlimeClassInfoPanel/heroBadge가 없음 (InGame 씬을 열고 실행)");
            return;
        }
        Transform root = info.transform;
        Transform badge = info.heroBadge.transform;
        RectTransform badgeRt = (RectTransform)badge;

        Transform name = root.Find("NameText");
        if (name != null)
        {
            // 이름 칸 크기는 예전 NameText 크기로
            Undo.RecordObject(badgeRt, "Ally Name");
            badgeRt.sizeDelta = ((RectTransform)name).sizeDelta;
            foreach (var m in Object.FindObjectsByType<MinionShortcutInfoPanel>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (m.nameText != null && m.nameText.transform == name)
                {
                    Undo.RecordObject(m, "Ally Name");
                    m.nameText = null;
                    EditorUtility.SetDirty(m);
                }
            Undo.DestroyObjectImmediate(name.gameObject);
        }
        Transform icon = badge.Find("Image");
        if (icon != null)
            Undo.DestroyObjectImmediate(icon.gameObject);

        Undo.RecordObject(info.heroBadge, "Ally Name");
        info.heroBadge.alpha = 1f;
        if (info.heroText == null)
            info.heroText = badge.Find("TitleText")?.GetComponent<TMPro.TMP_Text>();
        if (info.heroText != null)
        {
            RectTransform t = info.heroText.rectTransform;
            Undo.RecordObject(t, "Ally Name");
            Undo.RecordObject(info.heroText, "Ally Name");
            t.anchorMin = Vector2.zero;
            t.anchorMax = Vector2.one;
            t.pivot = new Vector2(0.5f, 0.5f);
            t.offsetMin = new Vector2(20, 4);
            t.offsetMax = new Vector2(-12, -4);
            info.heroText.alignment = TMPro.TextAlignmentOptions.MidlineLeft;
            info.heroText.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
            EditorUtility.SetDirty(info.heroText);
        }
        EditorUtility.SetDirty(info);
        Done(badge.gameObject, "AllySettingPanel/Root/HeroBadge = 이름 칸 (NameText·Image 삭제, 글씨 왼쪽 가운데)");
    }

    // (2026-11-28) 스탯 변화 화면의 이전/지금 레벨 비교 칸(사용자 UI) 연결: StatChangeScreen 아래 이름으로 찾음
    //   PreLvText · CurLvText · BasicFrame_Chevron_01 · PreLvStat · CurLvStat
    [MenuItem("Tools/InGame/Connect LevelUp Stat Compare UI")]
    public static void ConnectStatCompare()
    {
        var levelUp = Object.FindFirstObjectByType<InGame.LevelUpCanvas>(FindObjectsInactive.Include);
        if (levelUp == null || levelUp.statScreenRoot == null)
        {
            Debug.LogWarning("[InGameUiBuilders] LevelUpCanvas(statScreenRoot 연결)이 없음 (InGame 씬을 열고 실행)");
            return;
        }
        Transform root = levelUp.statScreenRoot;
        Transform Find(string n) => root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == n);
        Undo.RecordObject(levelUp, "Connect Stat Compare");
        levelUp.preLvText = Find("PreLvText")?.GetComponent<TMPro.TMP_Text>();
        levelUp.curLvText = Find("CurLvText")?.GetComponent<TMPro.TMP_Text>();
        levelUp.levelChevron = Find("BasicFrame_Chevron_01")?.gameObject;
        levelUp.preStatColumn = Find("PreLvStat") as RectTransform;
        levelUp.curStatColumn = Find("CurLvStat") as RectTransform;
        EditorUtility.SetDirty(levelUp);
        EditorSceneManager.MarkSceneDirty(levelUp.gameObject.scene);
        Debug.Log($"[InGameUiBuilders] 비교 칸 연결: PreLvText={levelUp.preLvText != null} CurLvText={levelUp.curLvText != null} Chevron={levelUp.levelChevron != null} PreLvStat={levelUp.preStatColumn != null} CurLvStat={levelUp.curStatColumn != null} (씬 저장은 직접)");
    }

    // (2026-12-01) 스탯 변화 화면 정예 버프 설명 한 줄: StatChangeScreen/Contents 안 Stats 바로 아래 EliteBuffDesc (너비 = Stats, 줄바꿈, 높이 = 글씨에 맞춤)
    //   글꼴·색 = 비교 칸 글씨 복사. 이미 있으면 지우고 새로. 모양·위치는 씬에서 직접 수정
    [MenuItem("Tools/InGame/Add Elite Buff Desc To LevelUp Stat Screen")]
    public static void AddEliteBuffDesc()
    {
        var levelUp = Object.FindFirstObjectByType<InGame.LevelUpCanvas>(FindObjectsInactive.Include);
        RectTransform stats = levelUp != null && levelUp.curStatColumn != null ? levelUp.curStatColumn.parent as RectTransform : null;
        if (stats == null)
        {
            Debug.LogWarning("[InGameUiBuilders] LevelUpCanvas 비교 칸(curStatColumn)이 없음 → 먼저 Tools/InGame/Connect LevelUp Stat Compare UI");
            return;
        }
        Undo.RecordObject(levelUp, "Add Elite Buff Desc");
        if (levelUp.eliteBuffDescText != null)
            Undo.DestroyObjectImmediate(levelUp.eliteBuffDescText.gameObject);
        TMPro.TMP_Text template = levelUp.curStatColumn.GetComponentInChildren<TMPro.TMP_Text>(true);
        var go = new GameObject("EliteBuffDesc", typeof(RectTransform), typeof(CanvasRenderer), typeof(TMPro.TextMeshProUGUI), typeof(ContentSizeFitter), typeof(LayoutElement));
        Undo.RegisterCreatedObjectUndo(go, "Add Elite Buff Desc");
        var rt = (RectTransform)go.transform;
        rt.SetParent(stats.parent, false);
        rt.SetSiblingIndex(stats.GetSiblingIndex() + 1);
        rt.sizeDelta = new Vector2(stats.sizeDelta.x, 60f);
        var text = go.GetComponent<TMPro.TextMeshProUGUI>();
        if (template != null)
        {
            text.font = template.font;
            text.fontSharedMaterial = template.fontSharedMaterial;
            text.color = template.color;
        }
        text.fontSize = 34f;
        text.enableAutoSizing = false;
        text.textWrappingMode = TMPro.TextWrappingModes.Normal;
        text.alignment = TMPro.TextAlignmentOptions.Center;
        text.raycastTarget = false;
        text.text = "정예 버프 : 공격 시 10% 확률로 출혈 (4초 동안 1초에 (올림)(레벨/2)만큼의 데미지 적용)";
        go.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        go.GetComponent<LayoutElement>().preferredWidth = stats.sizeDelta.x;
        go.SetActive(false); // 정예 버프 줄이 있을 때만 코드가 켬
        levelUp.eliteBuffDescText = text;
        EditorUtility.SetDirty(levelUp);
        EditorSceneManager.MarkSceneDirty(levelUp.gameObject.scene);
        Debug.Log("[InGameUiBuilders] 정예 버프 설명 EliteBuffDesc 추가 (씬 저장은 직접)");
    }

    // (2026-11-29) 룬 선택 카드(SelectRunePanel)마다 룬 그림(thumImage) 바로 뒤에 돌 칸 바탕 TileBg(2.Sprites/Rune/Tile.png) → 벽에 새긴 무늬처럼
    // 이미 연결돼 있으면 지우고 새로. 크기·위치 = 룬 그림과 같음 (씬에서 직접 수정)
    [MenuItem("Tools/InGame/Add Rune Tile Bg To SelectRune Cards")]
    public static void AddRuneTileBg()
    {
        Sprite tileSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/2.Sprites/Rune/Tile.png");
        if (tileSprite == null)
        {
            Debug.LogWarning("[InGameUiBuilders] 2.Sprites/Rune/Tile.png 스프라이트가 없음");
            return;
        }
        var panels = Object.FindObjectsByType<SelectRunePanel>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        int count = 0;
        foreach (SelectRunePanel panel in panels)
        {
            if (panel.thumImage == null)
                continue;
            Undo.RecordObject(panel, "Add Rune Tile Bg");
            if (panel.tileBgImage != null)
                Undo.DestroyObjectImmediate(panel.tileBgImage.gameObject);
            RectTransform thum = panel.thumImage.rectTransform;
            var go = new GameObject("TileBg", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            Undo.RegisterCreatedObjectUndo(go, "Add Rune Tile Bg");
            var rt = (RectTransform)go.transform;
            rt.SetParent(thum.parent, false);
            rt.SetSiblingIndex(thum.GetSiblingIndex()); // 룬 그림 바로 뒤
            rt.anchorMin = thum.anchorMin;
            rt.anchorMax = thum.anchorMax;
            rt.pivot = thum.pivot;
            rt.anchoredPosition = thum.anchoredPosition;
            rt.sizeDelta = thum.sizeDelta;
            rt.localScale = thum.localScale;
            var img = go.GetComponent<Image>();
            img.sprite = tileSprite;
            img.preserveAspect = true;
            img.raycastTarget = false;
            panel.tileBgImage = img;
            panel.thumImage.preserveAspect = true;
            EditorUtility.SetDirty(panel);
            EditorUtility.SetDirty(panel.thumImage);
            EditorSceneManager.MarkSceneDirty(panel.gameObject.scene);
            count++;
        }
        Debug.Log($"[InGameUiBuilders] 룬 카드 돌 칸 바탕 {count}개 (씬 저장은 직접)");
    }

    // (2026-12-08) 룬 선택 창 바탕을 누르고 있으면 타일 영역만 밝게(나머지 어둡게) + 맨 아래 "타일 확인 중"
    //   SelectRuneCanvas/Panel/RunePeekFocus (룬 선택 바탕 바로 위, 꺼 둠) + 자식 Guide(바탕 + 글씨 TranslateText RunePeek_Guide)
    //   → RunePeekArea.focus 연결. 이미 있으면 지우고 새로. 모양·위치는 씬에서 직접 수정
    [MenuItem("Tools/InGame/Add Rune Peek Focus To SelectRuneCanvas")]
    public static void AddRunePeekFocus()
    {
        var select = Object.FindFirstObjectByType<SelectRuneCanvas>(FindObjectsInactive.Include);
        if (select == null || select.selectRuneContainer == null)
        {
            Debug.LogWarning("[InGameUiBuilders] SelectRuneCanvas(selectRuneContainer)가 씬에 없음");
            return;
        }
        Undo.RecordObject(select, "Add Rune Peek Focus");
        GameObject bg = select.selectRuneContainer;
        if (select.peekArea == null && !bg.TryGetComponent(out select.peekArea))
            select.peekArea = Undo.AddComponent<RunePeekArea>(bg);
        RunePeekArea peek = select.peekArea;
        Undo.RecordObject(peek, "Add Rune Peek Focus");
        if (peek.focus != null)
            Undo.DestroyObjectImmediate(peek.focus.gameObject);

        var go = new GameObject("RunePeekFocus", typeof(RectTransform), typeof(CanvasRenderer));
        Undo.RegisterCreatedObjectUndo(go, "Add Rune Peek Focus");
        var rt = (RectTransform)go.transform;
        rt.SetParent(bg.transform.parent, false);
        rt.SetSiblingIndex(bg.transform.GetSiblingIndex() + 1); // 룬 선택 바탕 위 (바탕은 누르는 동안 투명해짐)
        Stretch(rt);
        var focus = go.AddComponent<RunePeekFocus>();
        focus.color = new Color(0, 0, 0, 0.8f);
        focus.raycastTarget = false;

        // 맨 아래 안내: 반투명 띠 + 글씨
        var guide = new GameObject("Guide", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        var grt = (RectTransform)guide.transform;
        grt.SetParent(rt, false);
        grt.anchorMin = new Vector2(0, 0);
        grt.anchorMax = new Vector2(1, 0);
        grt.pivot = new Vector2(0.5f, 0);
        grt.anchoredPosition = new Vector2(0, 120);
        grt.sizeDelta = new Vector2(0, 110);
        var gimg = guide.GetComponent<Image>();
        gimg.color = new Color(0, 0, 0, 0.6f);
        gimg.raycastTarget = false;

        var textGo = new GameObject("GuideText", typeof(RectTransform));
        var trt = (RectTransform)textGo.transform;
        trt.SetParent(grt, false);
        Stretch(trt);
        var text = textGo.AddComponent<TMPro.TextMeshProUGUI>();
        TMPro.TMP_Text sample = select.GetComponentsInChildren<TMPro.TMP_Text>(true).FirstOrDefault(t => t.font != null);
        if (sample != null)
        {
            text.font = sample.font;
            text.fontSharedMaterial = sample.fontSharedMaterial;
        }
        text.fontSize = 48;
        text.alignment = TMPro.TextAlignmentOptions.Center;
        text.color = Color.white;
        text.raycastTarget = false;
        text.text = "타일 확인 중";
        var tr = textGo.AddComponent<TranslateText>();
        tr.text = text;
        tr.key = "RunePeek_Guide";

        focus.guideRoot = guide;
        peek.focus = focus;
        go.SetActive(false);
        EditorUtility.SetDirty(peek);
        EditorUtility.SetDirty(select);
        Done(go, "RunePeekFocus");
    }

    // (2026-12-26 사용자) 룬 타일 선택 안내 글씨가 잘 보이게: 글씨 뒤 노란 띠(GuideBanner) + 크고 어두운 글씨 + 천천히 커졌다 작아짐
    //   글씨는 selectTileContainer 바로 아래에 그대로 둠(SelectRuneCanvas.FixSelectedPanelRefs가 부모로 구분). 다시 실행하면 띠만 새로
    [MenuItem("Tools/InGame/Add Rune Tile Guide Banner To SelectRuneCanvas")]
    public static void AddRuneTileGuideBanner()
    {
        var select = Object.FindFirstObjectByType<SelectRuneCanvas>(FindObjectsInactive.Include);
        Transform container = select != null && select.selectTileContainer != null ? select.selectTileContainer.transform : null;
        TMPro.TMP_Text text = null;
        if (container != null)
            foreach (Transform child in container)
                if (child.TryGetComponent(out text))
                    break;
        if (text == null)
        {
            Debug.LogWarning("[InGameUiBuilders] SelectRuneCanvas 타일 선택 안내 글씨가 씬에 없음");
            return;
        }
        Transform old = container.Find("GuideBanner");
        if (old != null)
            Undo.DestroyObjectImmediate(old.gameObject);

        var textRt = text.rectTransform;
        Undo.RecordObject(textRt, "Rune Tile Guide Banner");
        Undo.RecordObject(text, "Rune Tile Guide Banner");
        textRt.pivot = new Vector2(0.5f, 0.5f);
        textRt.anchoredPosition = new Vector2(0, 210);
        textRt.sizeDelta = new Vector2(980, 110);
        text.enableAutoSizing = true;
        text.fontSizeMin = 32;
        text.fontSizeMax = 60;
        text.fontSize = 60;
        text.color = new Color(0.16f, 0.1f, 0.05f);
        text.alignment = TMPro.TextAlignmentOptions.Center;
        text.raycastTarget = false;
        text.text = "룬을 새길 타일을 선택하세요.";

        var go = new GameObject("GuideBanner", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        Undo.RegisterCreatedObjectUndo(go, "Rune Tile Guide Banner");
        go.layer = text.gameObject.layer;
        var rt = (RectTransform)go.transform;
        rt.SetParent(container, false);
        rt.SetSiblingIndex(textRt.GetSiblingIndex()); // 글씨 바로 뒤
        rt.anchorMin = textRt.anchorMin;
        rt.anchorMax = textRt.anchorMax;
        rt.pivot = textRt.pivot;
        rt.anchoredPosition = textRt.anchoredPosition;
        rt.sizeDelta = new Vector2(1060, 124);
        var img = go.GetComponent<Image>();
        img.sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/2.Sprites/UI/Frame/BasicFrame_Rectangle_R12_White.png");
        img.type = Image.Type.Sliced;
        img.color = new Color(1f, 0.82f, 0.24f);
        img.raycastTarget = false; // 뒤 타일을 눌러야 함

        foreach (GameObject o in new[] { go, text.gameObject })
        {
            if (!o.TryGetComponent(out UiBreathe breathe))
                breathe = Undo.AddComponent<UiBreathe>(o);
            breathe.amount = 0.04f;
            breathe.period = 1.4f;
            breathe.onlyWhenInteractable = false;
        }
        Undo.RecordObject(select, "Rune Tile Guide Banner");
        select.selectTileGuideText = text;
        EditorUtility.SetDirty(select);
        Done(go, "룬 타일 선택 안내 띠");
    }

    // (2026-12-01) 마지막 보스 wave 경고 연출: 씬 루트 BossWarningCanvas (오버레이 정렬 160, 켜 둔 채 저장). 이미 있으면 지우고 새로
    [MenuItem("Tools/InGame/Add BossWarningCanvas To Scene")]
    public static void AddBossWarningCanvas()
    {
        var old = Object.FindFirstObjectByType<BossWarningCanvas>(FindObjectsInactive.Include);
        if (old != null)
            Undo.DestroyObjectImmediate(old.gameObject);

        TMPro.TMP_FontAsset font = null;
        foreach (var t in Object.FindObjectsByType<TMPro.TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (t.font != null && t.font.name.Contains("Main_Regular")) { font = t.font; break; }

        var go = new GameObject("BossWarningCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        Undo.RegisterCreatedObjectUndo(go, "Add BossWarningCanvas");
        var canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 160;
        var scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080, 1920);
        scaler.matchWidthOrHeight = 0.5f;
        var comp = go.AddComponent<BossWarningCanvas>();

        RectTransform root = NewRect("Root", go.transform);
        Stretch(root);
        comp.root = root.gameObject;

        // 화면 빨간 깜빡임
        var flash = NewRect("Flash", root).gameObject.AddComponent<Image>();
        Stretch((RectTransform)flash.transform);
        flash.color = new Color(1f, 0.05f, 0.05f, 0f);
        flash.raycastTarget = false;
        comp.flashImage = flash;

        // 위·아래 띠
        comp.topBand = MakeBand(root, "TopBand", 1f, font, out comp.topBandText);
        comp.bottomBand = MakeBand(root, "BottomBand", 0f, font, out comp.bottomBandText);

        // 가운데 제목·부제 (뒤에 어두운 띠)
        RectTransform center = NewRect("Center", root);
        center.anchorMin = new Vector2(0f, 0.5f);
        center.anchorMax = new Vector2(1f, 0.5f);
        center.sizeDelta = new Vector2(0f, 340f);
        var centerBg = center.gameObject.AddComponent<Image>();
        centerBg.color = new Color(0f, 0f, 0f, 0.6f);
        centerBg.raycastTarget = false;

        comp.titleText = MakeText(center, "TitleText", font, 130, new Color(1f, 0.2f, 0.15f), "BossWarning_Title", "경고! 경고!");
        var titleRt = (RectTransform)comp.titleText.transform;
        titleRt.anchoredPosition = new Vector2(0f, 45f);
        titleRt.sizeDelta = new Vector2(1000f, 170f);
        comp.titleText.fontStyle = TMPro.FontStyles.Bold;
        comp.titleText.outlineWidth = 0.2f;
        comp.titleText.outlineColor = new Color32(60, 0, 0, 255);

        comp.subText = MakeText(center, "SubText", font, 56, Color.white, "BossWarning_Sub", "최종 보스가 나타났습니다!");
        var subRt = (RectTransform)comp.subText.transform;
        subRt.anchoredPosition = new Vector2(0f, -95f);
        subRt.sizeDelta = new Vector2(1000f, 80f);

        // (2026-12-08) Root·캔버스 모두 켜 둔 채 저장 (실행 중 Awake가 구독 후 캔버스째 끔)
        Done(go, "BossWarningCanvas");
    }

    static RectTransform MakeBand(Transform parent, string name, float anchorY, TMPro.TMP_FontAsset font, out RectTransform scrollText)
    {
        RectTransform band = NewRect(name, parent);
        band.anchorMin = new Vector2(0f, anchorY);
        band.anchorMax = new Vector2(1f, anchorY);
        band.pivot = new Vector2(0.5f, anchorY);
        band.sizeDelta = new Vector2(0f, 110f);
        band.anchoredPosition = new Vector2(0f, anchorY > 0.5f ? -260f : 260f);
        var bg = band.gameObject.AddComponent<Image>();
        bg.color = new Color(0.85f, 0.05f, 0.05f, 0.92f);
        bg.raycastTarget = false;
        band.gameObject.AddComponent<RectMask2D>();

        var text = MakeText(band, "ScrollText", font, 64, new Color(1f, 0.92f, 0.2f), null,
            string.Concat(Enumerable.Repeat("WARNING !!   ", 12)));
        text.enableWordWrapping = false;
        text.overflowMode = TMPro.TextOverflowModes.Overflow;
        text.fontStyle = TMPro.FontStyles.Bold;
        scrollText = (RectTransform)text.transform;
        scrollText.sizeDelta = new Vector2(4000f, 110f);
        return band;
    }

    static TMPro.TextMeshProUGUI MakeText(Transform parent, string name, TMPro.TMP_FontAsset font, float size, Color color, string key, string preview)
    {
        RectTransform rt = NewRect(name, parent);
        var t = rt.gameObject.AddComponent<TMPro.TextMeshProUGUI>();
        if (font != null)
            t.font = font;
        t.fontSize = size;
        t.color = color;
        t.alignment = TMPro.TextAlignmentOptions.Center;
        t.raycastTarget = false;
        t.text = preview;
        if (!string.IsNullOrEmpty(key))
        {
            var tr = rt.gameObject.AddComponent<TranslateText>();
            tr.text = t;
            tr.key = key;
        }
        return t;
    }

    static RectTransform NewRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        return rt;
    }

    static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }

    static void Done(GameObject go, string what)
    {
        EditorSceneManager.MarkSceneDirty(go.scene);
        Selection.activeGameObject = go;
        Debug.Log($"[InGameUiBuilders] 생성: {what} (씬 저장은 직접)");
    }

    // (2026-12-08 사용자) 적 정보 패널 아래에 강적 안내 글씨 (엘리트·보스를 눌렀을 때만 보임). DescText 복사, 다시 실행하면 새로
    [MenuItem("Tools/InGame/Add Strong Enemy Note To WaveEnemyInfoPanel")]
    public static void AddStrongEnemyNote()
    {
        var panel = Object.FindFirstObjectByType<WaveEnemyInfoPanel>(FindObjectsInactive.Include);
        if (panel == null || panel.obj == null || panel.defenceTypePanel == null || panel.defenceTypePanel.descText == null)
        {
            Debug.LogWarning("[InGameUiBuilders] WaveEnemyInfoPanel(Root·DescText)이 열린 씬에 없음");
            return;
        }
        Undo.RegisterFullObjectHierarchyUndo(panel.gameObject, "Add Strong Enemy Note");
        if (panel.strongEnemyNote != null)
            Object.DestroyImmediate(panel.strongEnemyNote.gameObject);
        TMPro.TMP_Text src = panel.defenceTypePanel.descText;
        GameObject go = Object.Instantiate(src.gameObject, panel.obj.transform, false);
        go.name = "StrongEnemyNote";
        foreach (var t in go.GetComponents<TranslateText>())
            Object.DestroyImmediate(t);
        var rt = (RectTransform)go.transform;
        // Root 바로 아래, Root와 같은 폭
        rt.anchorMin = new Vector2(0f, 0f);
        rt.anchorMax = new Vector2(1f, 0f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = new Vector2(0f, -8f);
        rt.sizeDelta = new Vector2(0f, 90f);
        var tmp = go.GetComponent<TMPro.TMP_Text>();
        tmp.text = "엘리트 · 체력이 매우 높음\n슬로우·스턴 등 상태 이상 효과 절반";
        tmp.fontSize = 28;
        tmp.enableAutoSizing = false;
        tmp.alignment = TMPro.TextAlignmentOptions.Center;
        tmp.color = new Color(1f, 0.82f, 0.3f);
        tmp.raycastTarget = false;
        go.SetActive(false);
        Undo.RegisterCreatedObjectUndo(go, "Add Strong Enemy Note");
        panel.strongEnemyNote = tmp;
        EditorUtility.SetDirty(panel);
        EditorSceneManager.MarkSceneDirty(panel.gameObject.scene);
        Selection.activeGameObject = go;
        Debug.Log("[InGameUiBuilders] 생성: WaveEnemyInfoPanel/Root/StrongEnemyNote (씬 저장은 직접)");
    }
}
