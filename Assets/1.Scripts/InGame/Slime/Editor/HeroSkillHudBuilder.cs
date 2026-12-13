using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// (2026-11-24) InGame 씬 BottomGameCanvas에 wave 중 하단 UI(HeroSkillHud: 슬라임 체력·에너지·스킬 버튼)를 실제 오브젝트로 만든다
// OfferButtons 바로 옆(같은 부모)에 기본 모양으로 생성 + GameBottomUI.heroSkillHud 연결. 이미 있으면 지우고 다시 만듦
// 씬은 저장하지 않고 dirty만 표시 → 확인 후 직접 저장. 이후 모양·위치·글씨 크기는 씬에서 마음대로 고치면 됨
public static class HeroSkillHudBuilder
{
    const string LOCK_SPRITE_PATH = "Assets/2.Sprites/Rune/preparation/UI_Common_Lock_01_Silver.png";
    static Sprite Plain => AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
    static Sprite CostSprite => AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd"); // 동그라미 (용사 energyIcon이 있으면 그 그림)

    // Slider 모양 = 하단 경험치바(OfferButtons/ExpBar/ExpSlider)
    static UnityEngine.UI.Slider FindSliderTemplate(GameBottomUI bottom) =>
        bottom != null && bottom.offerButtonObject != null ? bottom.offerButtonObject.GetComponentInChildren<UnityEngine.UI.Slider>(true) : null;

    // (2026-11-24) 씬의 HUD를 새 모양으로: 체력·충전 바 → Slider(경험치바 복사), 에너지 개수 칸 삭제(숫자만), 스킬 칸 "투지 1" → 소모 아이콘 줄
    // 직접 고친 위치·글씨 등은 그대로 두고 바뀐 부분만 교체
    [MenuItem("Tools/Hero/Update HeroSkillHud (Slider·Cost)")]
    public static string UpgradeHud()
    {
        var hud = Object.FindFirstObjectByType<HeroSkillHud>(FindObjectsInactive.Include);
        if (hud == null)
            return Log("HeroSkillHud가 열린 씬에 없음");
        var bottom = Object.FindFirstObjectByType<GameBottomUI>(FindObjectsInactive.Include);
        Undo.RegisterFullObjectHierarchyUndo(hud.gameObject, "Update HeroSkillHud");
        int changed = HeroSkillHud.Upgrade(hud, Plain, CostSprite, FindSliderTemplate(bottom));
        EditorUtility.SetDirty(hud);
        EditorSceneManager.MarkSceneDirty(hud.gameObject.scene);
        return Log($"바뀐 곳 {changed}개 (씬 저장은 직접)");
    }

    // (2026-11-24) 씬에 있는 HUD의 스킬 칸에 잠김 표시(자물쇠 + 필요 레벨)만 추가 (다른 수정은 건드리지 않음). 이미 있는 칸은 건너뜀
    // (2026-12-06) 스킬 칸을 길게 눌렀을 때 말풍선 = HeroSkillHud 맨 아래 자식 SkillTooltip (꺼 둠). 다시 실행하면 지우고 새로
    [MenuItem("Tools/Hero/Add Skill Tooltip To HeroSkillHud")]
    static void AddSkillTooltip()
    {
        var hud = Object.FindFirstObjectByType<HeroSkillHud>(FindObjectsInactive.Include);
        if (hud == null)
        {
            Debug.LogWarning("[HeroSkillHud] 열린 씬에 HeroSkillHud가 없음 (InGame 씬을 열고 실행)");
            return;
        }
        Undo.RecordObject(hud, "Add Skill Tooltip");
        if (hud.tooltipRoot != null)
            Undo.DestroyObjectImmediate(hud.tooltipRoot.gameObject);
        hud.tooltipRoot = null;
        hud.BuildDefaultTooltip();
        Undo.RegisterCreatedObjectUndo(hud.tooltipRoot.gameObject, "Add Skill Tooltip");
        hud.tooltipRoot.SetAsLastSibling();
        EditorUtility.SetDirty(hud);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(hud.gameObject.scene);
        Debug.Log($"[HeroSkillHud] SkillTooltip 생성 → {GetPath(hud.tooltipRoot)}");
    }

    // (2026-12-06) 스킬 칸마다 쿨타임·발동 중 덮개 Cooldown (CooldownFill + CooldownText). 다시 실행하면 지우고 새로
    [MenuItem("Tools/Hero/Add Skill Cooldown To HeroSkillHud")]
    static void AddSkillCooldown()
    {
        var hud = Object.FindFirstObjectByType<HeroSkillHud>(FindObjectsInactive.Include);
        if (hud == null)
        {
            Debug.LogWarning("[HeroSkillHud] 열린 씬에 HeroSkillHud가 없음 (InGame 씬을 열고 실행)");
            return;
        }
        Undo.RegisterFullObjectHierarchyUndo(hud.gameObject, "Add Skill Cooldown");
        TMPro.TMP_FontAsset font = hud.GetComponentInChildren<TMPro.TMP_Text>(true)?.font;
        int added = 0;
        foreach (var slot in hud.slots)
        {
            if (slot == null)
                continue;
            if (slot.cooldownObject != null)
                Object.DestroyImmediate(slot.cooldownObject);
            HeroSkillHud.AddCooldown(slot, Plain, font);
            added++;
        }
        EditorUtility.SetDirty(hud);
        EditorSceneManager.MarkSceneDirty(hud.gameObject.scene);
        Debug.Log($"[HeroSkillHud] 쿨타임 표시 {added}칸 추가 (씬 저장은 직접)");
    }

    // (2026-12-08 사용자) 쿨타임 표시 모양 = 첫 칸(SkillRow/Skill0)의 Cooldown 기준 → 나머지 칸의 Cooldown을 그 복사본으로 교체 + 연결
    // 표시는 CooldownFill의 fillAmount만 (Skill0에 CooldownText가 없으면 글씨 없음). Skill0을 고치고 다시 실행하면 전부 같은 모양
    [MenuItem("Tools/Hero/Rebuild Skill Cooldown From Skill0")]
    public static string RebuildCooldownFromFirst()
    {
        var hud = Object.FindFirstObjectByType<HeroSkillHud>(FindObjectsInactive.Include);
        if (hud == null || hud.slots == null || hud.slots.Length == 0 || hud.slots[0] == null || hud.slots[0].cooldownObject == null)
            return Log("HeroSkillHud 첫 칸의 Cooldown이 없음 (InGame 씬을 열고 실행)");
        Undo.RegisterFullObjectHierarchyUndo(hud.gameObject, "Rebuild Skill Cooldown");
        GameObject src = hud.slots[0].cooldownObject;
        int idx = src.transform.GetSiblingIndex();
        int done = 0;
        for (int i = 1; i < hud.slots.Length; i++)
        {
            var slot = hud.slots[i];
            if (slot == null || slot.bg == null)
                continue;
            Transform parent = slot.cooldownObject != null ? slot.cooldownObject.transform.parent : slot.bg.transform;
            int sibling = slot.cooldownObject != null ? slot.cooldownObject.transform.GetSiblingIndex() : idx;
            if (slot.cooldownObject != null)
                Object.DestroyImmediate(slot.cooldownObject);
            GameObject copy = Object.Instantiate(src, parent, false);
            copy.name = src.name;
            copy.transform.SetSiblingIndex(Mathf.Min(sibling, parent.childCount - 1));
            Undo.RegisterCreatedObjectUndo(copy, "Rebuild Skill Cooldown");
            slot.cooldownObject = copy;
            slot.cooldownFill = FindChild<UnityEngine.UI.Image>(copy, hud.slots[0].cooldownFill);
            slot.cooldownText = FindChild<TMPro.TMP_Text>(copy, hud.slots[0].cooldownText);
            done++;
        }
        EditorUtility.SetDirty(hud);
        EditorSceneManager.MarkSceneDirty(hud.gameObject.scene);
        return Log($"쿨타임 표시 {done}칸을 Skill0 모양으로 교체 (씬 저장은 직접)");
    }

    // 원본 칸의 부품과 같은 이름의 복사본 부품
    static T FindChild<T>(GameObject root, T srcPart) where T : Component
    {
        if (srcPart == null)
            return null;
        foreach (T c in root.GetComponentsInChildren<T>(true))
            if (c.name == srcPart.name)
                return c;
        return null;
    }

    [MenuItem("Tools/Hero/Add Skill Lock To HeroSkillHud")]
    public static string AddLocks()
    {
        var hud = Object.FindFirstObjectByType<HeroSkillHud>(FindObjectsInactive.Include);
        if (hud == null)
            return Log("HeroSkillHud가 열린 씬에 없음");
        Undo.RegisterFullObjectHierarchyUndo(hud.gameObject, "Add Skill Lock");
        Sprite lockSprite = AssetDatabase.LoadAssetAtPath<Sprite>(LOCK_SPRITE_PATH);
        TMPro.TMP_FontAsset font = hud.GetComponentInChildren<TMPro.TMP_Text>(true)?.font;
        int added = 0;
        for (int i = 0; i < hud.slots.Length; i++)
        {
            var slot = hud.slots[i];
            if (slot == null || slot.lockObject != null)
                continue;
            HeroSkillHud.AddLock(slot, i, lockSprite, font);
            added++;
        }
        EditorUtility.SetDirty(hud);
        EditorSceneManager.MarkSceneDirty(hud.gameObject.scene);
        return Log($"잠김 표시 추가 {added}칸 (씬 저장은 직접)");
    }

    [MenuItem("Tools/Hero/Add HeroSkillHud To InGame Scene")]
    public static string Build()
    {
        var bottom = Object.FindFirstObjectByType<GameBottomUI>(FindObjectsInactive.Include);
        if (bottom == null)
            return Log("BottomGameCanvas가 열린 씬에 없음 (InGame 씬을 열고 실행)");
        if (bottom.offerButtonObject == null)
            return Log("GameBottomUI.offerButtonObject(OfferButtons) 연결 없음 (SingleGameUI·MultiGameUI 씬의 GameBottomUI)");

        Undo.RecordObject(bottom, "Add HeroSkillHud");
        var old = Object.FindFirstObjectByType<HeroSkillHud>(FindObjectsInactive.Include);
        if (old != null)
            Undo.DestroyObjectImmediate(old.gameObject);

        RectTransform reference = (RectTransform)bottom.offerButtonObject.transform;
        Sprite box = HeroSkillHud.FindSprite(reference.root, "Button_01_White_Bg");
        HeroSkillHud hud = HeroSkillHud.Build(reference, Plain, box, AssetDatabase.LoadAssetAtPath<Sprite>(LOCK_SPRITE_PATH), CostSprite, FindSliderTemplate(bottom));
        Undo.RegisterCreatedObjectUndo(hud.gameObject, "Add HeroSkillHud");
        bottom.heroSkillHud = hud;
        EditorUtility.SetDirty(bottom);
        EditorSceneManager.MarkSceneDirty(bottom.gameObject.scene);
        Selection.activeGameObject = hud.gameObject;
        return Log($"생성: {GetPath(hud.transform)} (씬 저장은 직접)");
    }

    // (2026-11-28) 체력(HpRow)·에너지(EnergyRow) Slider를 Layer Lab Slider_01 모양으로 교체 (사용자 요청: 너무 밋밋함)
    // 체력 = Slider_01_Red, 에너지 = Slider_01_Orange(채움 색은 실행 중 용사 에너지 색으로 바뀜). 위치·크기·순서는 기존 Slider 그대로
    // 다시 실행하면 지금 Slider를 다시 교체. 씬은 저장하지 않음(dirty만)
    const string SLIDER_DIR = "Assets/Layer Lab/GUI Pro-MinimalGame/Theme_Dark/Prefabs/Prefabs_Popup/Prefabs_Slider/";

    [MenuItem("Tools/Hero/Restyle HeroSkillHud Sliders (Slider_01)")]
    public static string RestyleSliders()
    {
        var hud = Object.FindFirstObjectByType<HeroSkillHud>(FindObjectsInactive.Include);
        if (hud == null)
            return Log("HeroSkillHud가 열린 씬에 없음 (InGame 씬을 열고 실행)");
        Undo.RecordObject(hud, "Restyle HeroSkillHud Sliders");
        string result = "";
        hud.hpSlider = ReplaceSlider(hud.hpSlider, "Slider_01_Red", ref result);
        hud.energySlider = ReplaceSlider(hud.energySlider, "Slider_01_Orange", ref result);
        EditorUtility.SetDirty(hud);
        EditorSceneManager.MarkSceneDirty(hud.gameObject.scene);
        return Log($"{result}(씬 저장은 직접)");
    }

    // (2026-11-28) 하단 경험치바(OfferButtons/ExpBar/ExpSlider)도 같은 Slider_01 모양, 채움 색 #6FAB3D. 글씨(ExpText)는 새 Slider로 옮김
    [MenuItem("Tools/InGame/Restyle ExpSlider (Slider_01, 6FAB3D)")]
    public static string RestyleExpSlider()
    {
        var bottom = Object.FindFirstObjectByType<GameBottomUI>(FindObjectsInactive.Include);
        ExpBar bar = bottom != null && bottom.offerButtonObject != null ? bottom.offerButtonObject.GetComponentInChildren<ExpBar>(true) : null;
        if (bar == null || bar.slider == null)
            return Log("OfferButtons 아래 ExpBar(slider 연결)가 없음 (InGame 씬을 열고 실행)");
        Undo.RecordObject(bar, "Restyle ExpSlider");
        string result = "";
        ColorUtility.TryParseHtmlString("#6FAB3D", out Color green);
        bar.slider = ReplaceSlider(bar.slider, "Slider_01_Orange", ref result, green, true);
        EditorUtility.SetDirty(bar);
        EditorSceneManager.MarkSceneDirty(bar.gameObject.scene);
        return Log($"{result}(씬 저장은 직접)");
    }

    // (2026-11-28) 유저 경험치 바 파랑 = 결과 화면 ExpSlider가 쓰던 채움 색
    static readonly Color RESULT_EXP_BLUE = new Color(0.145f, 0.591f, 0.934f, 1f);

    // (2026-11-28) 결과 화면 경험치 바(ResultCanvas/Panel/Bg/ExpSlider, 레벨 동그라미 CurLv 포함)도 같은 모양, 파랑
    [MenuItem("Tools/InGame/Restyle Result ExpSlider (Slider_01, Blue)")]
    public static string RestyleResultExpSlider()
    {
        var result = Object.FindFirstObjectByType<ResultCanvas>(FindObjectsInactive.Include);
        if (result == null || result.expSlider == null)
            return Log("ResultCanvas(expSlider 연결)가 없음 (InGame 씬을 열고 실행)");
        Undo.RecordObject(result, "Restyle Result ExpSlider");
        string msg = "";
        result.expSlider = ReplaceSlider(result.expSlider, "Slider_01_Orange", ref msg, RESULT_EXP_BLUE, true);
        EditorUtility.SetDirty(result);
        EditorSceneManager.MarkSceneDirty(result.gameObject.scene);
        return Log($"{msg}(씬 저장은 직접)");
    }

    // (2026-11-28) 로비 위쪽 내 정보(LobbyCanvas/Panel/Top/MyInfoPanel/ExpSlider) = 결과 화면 경험치 바와 같은 모양·파랑 (유저 경험치)
    [MenuItem("Tools/Lobby/Restyle MyInfo ExpSlider (Slider_01, Blue)")]
    public static string RestyleLobbyExpSlider()
    {
        var info = Object.FindFirstObjectByType<MyInfoPanel>(FindObjectsInactive.Include);
        if (info == null || info.expSlider == null)
            return Log("MyInfoPanel(expSlider 연결)이 없음 (Lobby 씬을 열고 실행)");
        Undo.RecordObject(info, "Restyle MyInfo ExpSlider");
        string result = "";
        info.expSlider = ReplaceSlider(info.expSlider, "Slider_01_Orange", ref result, RESULT_EXP_BLUE, true);
        EditorUtility.SetDirty(info);
        EditorSceneManager.MarkSceneDirty(info.gameObject.scene);
        return Log($"{result}(씬 저장은 직접)");
    }

    // fillColor: 채움·Fill_Bg = 그 색, 빛 줄 = 밝은 톤 / keepTexts: 기존 Slider 안 글씨를 새 Slider로 옮김
    static UnityEngine.UI.Slider ReplaceSlider(UnityEngine.UI.Slider old, string prefabName, ref string result, Color? fillColor = null, bool keepTexts = false)
    {
        if (old == null)
        {
            result += $"{prefabName}: 연결된 Slider 없음 · ";
            return null;
        }
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SLIDER_DIR + prefabName + ".prefab");
        if (prefab == null)
        {
            result += $"{prefabName} 프리팹 없음 · ";
            return old;
        }
        var oldRt = (RectTransform)old.transform;
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, oldRt.parent);
        PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        Undo.RegisterCreatedObjectUndo(go, "Restyle Slider");
        go.name = old.name;
        go.layer = old.gameObject.layer;
        var rt = (RectTransform)go.transform;
        rt.anchorMin = oldRt.anchorMin;
        rt.anchorMax = oldRt.anchorMax;
        rt.pivot = oldRt.pivot;
        rt.anchoredPosition = oldRt.anchoredPosition;
        rt.sizeDelta = oldRt.sizeDelta;
        rt.localScale = oldRt.localScale;
        rt.SetSiblingIndex(oldRt.GetSiblingIndex());

        foreach (var t in go.GetComponentsInChildren<TMPro.TMP_Text>(true))
            Object.DestroyImmediate(t.gameObject);
        var s = go.GetComponent<UnityEngine.UI.Slider>();
        s.interactable = false;
        s.transition = UnityEngine.UI.Selectable.Transition.None;
        s.navigation = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.None };
        s.minValue = 0f;
        s.maxValue = 1f;
        s.wholeNumbers = false;
        s.SetValueWithoutNotify(old.value);
        if (fillColor.HasValue && s.fillRect != null)
        {
            Color c = fillColor.Value;
            if (s.fillRect.TryGetComponent(out UnityEngine.UI.Image fill))
                fill.color = c;
            foreach (Transform child in s.fillRect)
                if (child.TryGetComponent(out UnityEngine.UI.Image img))
                    img.color = child.name == "Fill_Bg" ? c : Color.Lerp(c, Color.white, child.name == "Fill_HightLight" ? 0.35f : 0.2f);
        }
        foreach (var g in go.GetComponentsInChildren<UnityEngine.UI.Graphic>(true))
            g.raycastTarget = false;
        if (keepTexts) // (2026-11-28) 글씨뿐 아니라 바탕·채움이 아닌 자식 전부(예: 결과 화면 레벨 동그라미 CurLv)를 원래 순서대로 맨 위에
        {
            var extras = new System.Collections.Generic.List<Transform>();
            foreach (Transform c in old.transform)
                if (c.name != "Bg" && c.name != "Background" && c.name != "Fill Area")
                    extras.Add(c);
            foreach (Transform c in extras)
            {
                Undo.SetTransformParent(c, rt, "Restyle Slider");
                c.SetAsLastSibling();
            }
            if (old.handleRect != null && extras.Contains(old.handleRect))
                s.handleRect = old.handleRect;
        }

        Undo.DestroyObjectImmediate(old.gameObject);
        result += $"{GetPath(rt)} → {prefabName} · ";
        return s;
    }

    static string GetPath(Transform t) => t.parent == null ? t.name : $"{GetPath(t.parent)}/{t.name}";

    static string Log(string msg)
    {
        Debug.Log($"[HeroSkillHudBuilder] {msg}");
        return msg;
    }
}
