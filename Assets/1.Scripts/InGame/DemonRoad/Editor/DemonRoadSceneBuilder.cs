using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-28 사용자) [마계로 가는 길] 인게임 씬 오브젝트 만들기 (InGame 씬을 열고 실행)
// - DemonRoadController (씬 루트) + 마계 배경(TileManager/Background_03 복사, 붉은 보라 = 임시, 그림은 에디터에서 교체) + 문 손가락 안내(GateHint)
// - 룬 선택 창 카드 줄 맨 오른쪽 열쇠 카드(DemonKeyCard) = 룬 카드 하나를 복사 (SelectRunePanel 대신 DemonKeyCard)
// - 용 보스 자리 = Resources/DemonRoad/DragonBoss.prefab (어려움 스테이지 보스의 프리팹 변형, 크게 + 붉게 = 임시. 그림이 오면 교체)
// 이미 있는 것은 건너뜀 (다시 실행해도 안전)
public static class DemonRoadSceneBuilder
{
    const string KEY_ICON_PATH = "Assets/Layer Lab/GUI Pro-MinimalGame/Shared/Icons/UniqueIcon/256/Economy_Key_02_Red.png";
    const string TUTORIAL_PREFAB_PATH = "Assets/3.Prefabs/Tutorial/FirstPlayTutorial.prefab";
    const string DRAGON_PREFAB_PATH = "Assets/Resources/" + DemonRoad.DRAGON_BOSS_PATH + ".prefab";
    static readonly Color DEMON_BG_TINT = new Color(0.62f, 0.34f, 0.48f, 1f);

    [MenuItem("Tools/DemonRoad/Add Demon Road To InGame Scene")]
    public static void Build()
    {
        TileManager tm = Object.FindFirstObjectByType<TileManager>(FindObjectsInactive.Include);
        SelectRuneCanvas runeCanvas = Object.FindFirstObjectByType<SelectRuneCanvas>(FindObjectsInactive.Include);
        if (tm == null || runeCanvas == null)
        {
            Debug.LogWarning("[DemonRoadSceneBuilder] InGame 씬을 열고 실행 (TileManager·SelectRuneCanvas 필요)");
            return;
        }

        DemonRoadController ctrl = Object.FindFirstObjectByType<DemonRoadController>(FindObjectsInactive.Include);
        if (ctrl == null)
        {
            var go = new GameObject("DemonRoadController");
            Undo.RegisterCreatedObjectUndo(go, "Add DemonRoadController");
            ctrl = go.AddComponent<DemonRoadController>();
        }
        Undo.RecordObject(ctrl, "DemonRoad Setup");

        BuildBackground(tm, ctrl);
        BuildGateHint(ctrl);
        BuildKeyCard(runeCanvas);
        BuildDragonPlaceholder();

        EditorUtility.SetDirty(ctrl);
        EditorSceneManager.MarkSceneDirty(ctrl.gameObject.scene);
        Debug.Log("[DemonRoadSceneBuilder] 마계로 가는 길 씬 오브젝트 준비 완료 (컨트롤러·마계 배경·문 안내·열쇠 카드·용 보스 자리)");
    }

    static void BuildBackground(TileManager tm, DemonRoadController ctrl)
    {
        if (ctrl.normalBackground == null)
        {
            Transform bg = tm.transform.Find("Background_03");
            if (bg == null)
            {
                SpriteRenderer sr = tm.GetComponentsInChildren<SpriteRenderer>(true).FirstOrDefault(r => r.sortingLayerName == "Bg");
                bg = sr != null ? sr.transform : null;
            }
            if (bg == null)
            {
                Debug.LogWarning("[DemonRoadSceneBuilder] TileManager 아래 배경(Background_03) 없음 → 배경은 직접 연결");
                return;
            }
            ctrl.normalBackground = bg.gameObject;
        }
        if (ctrl.demonBackground == null)
        {
            GameObject src = ctrl.normalBackground;
            GameObject copy = Object.Instantiate(src, src.transform.parent);
            copy.name = "Background_Demon";
            copy.transform.SetSiblingIndex(src.transform.GetSiblingIndex() + 1);
            foreach (SpriteRenderer r in copy.GetComponentsInChildren<SpriteRenderer>(true))
                r.color = new Color(r.color.r * DEMON_BG_TINT.r, r.color.g * DEMON_BG_TINT.g, r.color.b * DEMON_BG_TINT.b, r.color.a);
            copy.SetActive(false);
            Undo.RegisterCreatedObjectUndo(copy, "Add Demon Background");
            ctrl.demonBackground = copy;
        }
    }

    static void BuildGateHint(DemonRoadController ctrl)
    {
        if (ctrl.gateHint != null)
            return;
        var hint = new GameObject("GateHint");
        Undo.RegisterCreatedObjectUndo(hint, "Add Gate Hint");
        hint.transform.SetParent(ctrl.transform, false);

        var fingerGo = new GameObject("Finger");
        fingerGo.transform.SetParent(hint.transform, false);
        fingerGo.transform.localScale = Vector3.one * 0.9f;
        var sr = fingerGo.AddComponent<SpriteRenderer>();
        sr.sprite = FindFingerSprite();
        sr.sortingLayerName = "Default";
        sr.sortingOrder = 200;

        var labelGo = new GameObject("Label");
        labelGo.transform.SetParent(hint.transform, false);
        labelGo.transform.localPosition = new Vector3(0f, 0.85f, 0f);
        var tmp = labelGo.AddComponent<TextMeshPro>();
        tmp.text = "마계로 들어가기";
        tmp.fontSize = 4.5f;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = new Color(1f, 0.85f, 0.35f);
        tmp.outlineWidth = 0.25f;
        tmp.outlineColor = new Color32(40, 0, 20, 255);
        tmp.rectTransform.sizeDelta = new Vector2(6f, 1.2f);
        tmp.sortingOrder = 201;
        TMP_FontAsset font = FindGameFont();
        if (font != null)
            tmp.font = font;
        var tt = labelGo.AddComponent<TranslateText>();
        tt.text = tmp;
        tt.key = "DemonRoad_GateTouch";

        hint.SetActive(false);
        ctrl.gateHint = hint.transform;
    }

    static Sprite FindFingerSprite()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(TUTORIAL_PREFAB_PATH);
        TutorialCanvas tc = prefab != null ? prefab.GetComponentInChildren<TutorialCanvas>(true) : null;
        Image img = tc != null && tc.finger != null ? tc.finger.GetComponentInChildren<Image>(true) : null;
        if (img == null || img.sprite == null)
            Debug.LogWarning("[DemonRoadSceneBuilder] 튜토리얼 손가락 그림을 못 찾음 → GateHint/Finger 그림은 직접 넣기");
        return img != null ? img.sprite : null;
    }

    // 게임에서 쓰는 TMP 폰트 = 룬 창 제목 글씨 폰트
    static TMP_FontAsset FindGameFont()
    {
        SelectRuneCanvas rc = Object.FindFirstObjectByType<SelectRuneCanvas>(FindObjectsInactive.Include);
        TMP_Text t = rc != null ? rc.GetComponentInChildren<TMP_Text>(true) : null;
        return t != null ? t.font : null;
    }

    static void BuildKeyCard(SelectRuneCanvas canvas)
    {
        if (canvas.demonKeyCard != null)
            return;
        SelectRunePanel[] panels = canvas.selectRuneContainer != null
            ? canvas.selectRuneContainer.GetComponentsInChildren<SelectRunePanel>(true)
            : new SelectRunePanel[0];
        if (panels.Length == 0)
        {
            Debug.LogWarning("[DemonRoadSceneBuilder] 룬 카드(SelectRunePanel)가 없음 → 열쇠 카드 못 만듦");
            return;
        }
        Undo.RegisterFullObjectHierarchyUndo(canvas.gameObject, "Add Demon Key Card");
        SelectRunePanel src = panels[panels.Length - 1];
        GameObject copy = Object.Instantiate(src.gameObject, src.transform.parent);
        copy.name = "DemonKeyCard";
        copy.transform.SetAsLastSibling();
        SelectRunePanel clonePanel = copy.GetComponent<SelectRunePanel>();

        var card = copy.AddComponent<DemonKeyCard>();
        card.nameText = clonePanel.nameText;
        card.descText = clonePanel.descText;
        card.gradeText = clonePanel.gradeText;
        card.gradeImage = clonePanel.gradeImage;
        card.iconImage = clonePanel.thumImage;
        card.cardRow = src.transform.parent as RectTransform;
        if (card.iconImage != null)
        {
            Sprite key = AssetDatabase.LoadAssetAtPath<Sprite>(KEY_ICON_PATH);
            if (key != null)
                card.iconImage.sprite = key;
            card.iconImage.preserveAspect = true;
        }
        if (clonePanel.tileBgImage != null)
            clonePanel.tileBgImage.gameObject.SetActive(false); // 룬 돌 칸은 열쇠엔 안 씀
        if (card.nameText != null) card.nameText.text = "마계로 가는 열쇠(1/2)";
        if (card.descText != null) card.descText.text = "열쇠를 모두 모으면 마계로 가는 문이 열립니다.";
        if (card.gradeText != null) card.gradeText.text = "열쇠";
        Object.DestroyImmediate(clonePanel);

        Button button = copy.GetComponentInChildren<Button>(true);
        if (button != null)
        {
            for (int i = button.onClick.GetPersistentEventCount() - 1; i >= 0; i--)
                UnityEventTools.RemovePersistentListener(button.onClick, i);
            UnityEventTools.AddPersistentListener(button.onClick, card.OnClickedButton);
            card.button = button;
        }
        copy.SetActive(false);
        canvas.demonKeyCard = card;
        EditorUtility.SetDirty(canvas);
    }

    static void BuildDragonPlaceholder()
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(DRAGON_PREFAB_PATH) != null)
            return;
        StageData hard = AssetDatabase.FindAssets("t:StageData")
            .Select(g => AssetDatabase.LoadAssetAtPath<StageData>(AssetDatabase.GUIDToAssetPath(g)))
            .Where(d => d != null && d.boss != null && !d.isMultiGame)
            .OrderBy(d => d.difficulty == DifficultyType.Hard ? 0 : 1).ThenBy(d => d.order)
            .FirstOrDefault();
        if (hard == null)
        {
            Debug.LogWarning("[DemonRoadSceneBuilder] 보스가 있는 StageData 없음 → 용 보스 자리 못 만듦");
            return;
        }
        string dir = System.IO.Path.GetDirectoryName(DRAGON_PREFAB_PATH);
        if (!AssetDatabase.IsValidFolder(dir))
        {
            System.IO.Directory.CreateDirectory(dir);
            AssetDatabase.Refresh();
        }
        var inst = (GameObject)PrefabUtility.InstantiatePrefab(hard.boss.gameObject);
        inst.name = "DragonBoss";
        inst.transform.localScale = inst.transform.localScale * 1.4f;
        foreach (SpriteRenderer r in inst.GetComponentsInChildren<SpriteRenderer>(true))
            r.color = new Color(1f, 0.55f, 0.45f, r.color.a);
        PrefabUtility.SaveAsPrefabAsset(inst, DRAGON_PREFAB_PATH);
        Object.DestroyImmediate(inst);
        Debug.Log($"[DemonRoadSceneBuilder] 용 보스 자리 = {DRAGON_PREFAB_PATH} ({hard.boss.name} 변형, 그림이 오면 교체)");
    }
}
