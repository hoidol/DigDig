using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using static UiKit;

// (2026-12-13 사용자) 멀티 하단 "한눈에": 카드 창(BreaktimePanel)과 용사 스킬 바(HeroSkillHud)를 탭 없이 함께 보여 주는 배치 후보
//   - 후보 = 열린 MultiGameUI 씬의 BreaktimePanel·HeroSkillHud를 그대로 복사해 위치·크기만 바꿈 (씬에서 조정한 모양·연결 유지)
//     → 씬 UI를 고친 뒤엔 [후보 다시 만들기]로 다시 복사
//   - 부분 교체(parts): BottomGameCanvas/Panel 아래 BreaktimePanel + HeroSkillHud
//   - [씬에 적용] = 교체 + GameBottomUI.multiShowBoth 켬 (0번 후보 = 지금처럼 탭 전환, multiShowBoth 끔)
//   0_Tabs     : 지금 (탭 전환, 비교용)
//   1_SkillTop : 카드 창을 바닥까지 내리고 그 위에 스킬 바
//   2_SkillBottom : 스킬 바를 바닥에, 그 위에 카드 창
//   3_Compact  : 둘 다 80%로 줄여 쌓기 (판을 가장 덜 가림)
// 비교·적용 = Tools/UI/UI Picker (MultiGameUI 씬을 열고)
public static class MultiBottomUiCandidates
{
    public const string FOLDER = "Assets/3.Prefabs/UI/Candidates/MultiBottomUi";
    const string SCENE_PATH = "BottomGameCanvas/Panel";
    const string BREAK = "BreaktimePanel";
    const string HUD = "HeroSkillHud";

    static readonly (string file, string label)[] FILES =
    {
        ("MultiBottom_0_Tabs", "0. 지금 (탭으로 전환)"),
        ("MultiBottom_1_SkillTop", "1. 카드 창 아래 + 스킬 바 위"),
        ("MultiBottom_2_SkillBottom", "2. 스킬 바 아래 + 카드 창 위"),
        ("MultiBottom_3_Compact", "3. 둘 다 80% 쌓기 (판을 덜 가림)"),
    };

    public static readonly UiPickerWindow.Target Target = new()
    {
        title = "멀티 하단 한눈에 (카드 창 + 스킬 바, MultiGameUI)",
        id = "MultiBottomUi",
        scenes = new[] { "MultiGameUI" },
        scenePath = SCENE_PATH,
        parts = new[] { BREAK, HUD },
        folder = FOLDER,
        candidates = FILES,
        build = BuildAll,
        fillSample = FillSample,
        apply = Apply,
        applyHelp = "MultiGameUI 씬을 열고 [씬에 적용] = 카드 창·스킬 바 교체 + 탭 없이 함께 보이게(GameBottomUI.multiShowBoth). 0번 = 탭 전환으로 되돌림. 후보는 열린 씬의 지금 모양을 복사해 만듦 → 씬을 고친 뒤엔 [후보 다시 만들기]",
    };

    // 화면 바닥 기준 배치 (1242x2208 캔버스). breakY = BreaktimePanel 중심 y(높이 550, 중심 기준), hudY = HeroSkillHud 바닥 y
    struct Layout
    {
        public float breakY, breakScale, hudY, hudScale;
    }

    // 지금 씬 기준 내용 위치(바닥에서): 카드 줄 158~408, 주사위 코인 줄 ~500 / 스킬 바 내용 = 바닥 +20 ~ +304
    static readonly Layout[] LAYOUTS =
    {
        new Layout { breakY = 275f, breakScale = 1f, hudY = 124f, hudScale = 1f },  // 0: 그대로 (실행 중엔 탭이 둘 중 하나만 보여 줌)
        new Layout { breakY = 135f, breakScale = 1f, hudY = 370f, hudScale = 1f },  // 1: 카드 줄 18~268, 코인 줄 ~360, 스킬 바 390~674
        new Layout { breakY = 450f, breakScale = 1f, hudY = -10f, hudScale = 1f },  // 2: 스킬 바 판 -10~313, 카드 줄 333~583, 코인 줄 ~675
        new Layout { breakY = 368f, breakScale = 0.8f, hudY = 0f, hudScale = 0.8f }, // 3: 스킬 바 판 0~258, 카드 줄 274~474, 코인 줄 ~548
    };

    [MenuItem("Tools/UI/MultiBottomUi/Create Candidates (4)")]
    public static void BuildAll()
    {
        ClearCache();
        Transform source = FindSourcePanel();
        if (source == null)
        {
            Debug.LogWarning("[MultiBottomUi] 열린 씬에 멀티 하단 UI 없음 → MultiGameUI 씬을 열고 다시 (BottomGameCanvas/Panel의 BreaktimePanel·HeroSkillHud를 복사해 후보를 만듦)");
            return;
        }
        Transform srcBreak = source.Find(BREAK), srcHud = source.Find(HUD);
        if (srcBreak == null || srcHud == null)
        {
            Debug.LogWarning($"[MultiBottomUi] {SCENE_PATH} 아래 {BREAK}/{HUD} 없음");
            return;
        }
        if (!AssetDatabase.IsValidFolder(FOLDER))
        {
            Directory.CreateDirectory(FOLDER);
            AssetDatabase.Refresh();
        }
        Scene scene = EditorSceneManager.NewPreviewScene();
        try
        {
            for (int i = 0; i < FILES.Length; i++)
            {
                Layout l = LAYOUTS[i];
                SavePart(scene, $"{FOLDER}/{FILES[i].file}.prefab", "MultiBottomUi", root =>
                {
                    root.Stretch();
                    var br = (RectTransform)Object.Instantiate(srcBreak.gameObject, root, false).transform;
                    br.name = BREAK;
                    br.gameObject.SetActive(true);
                    br.anchoredPosition = new Vector2(br.anchoredPosition.x, l.breakY);
                    br.localScale = Vector3.one * l.breakScale;
                    var hud = (RectTransform)Object.Instantiate(srcHud.gameObject, root, false).transform;
                    hud.name = HUD;
                    hud.gameObject.SetActive(true);
                    hud.anchoredPosition = new Vector2(hud.anchoredPosition.x, l.hudY);
                    hud.localScale = Vector3.one * l.hudScale;
                });
            }
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(scene);
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"[MultiBottomUi] 후보 {FILES.Length}개 → {FOLDER} (원본 = {source.gameObject.scene.name} 씬, 비교·적용 = Tools/UI/UI Picker)");
    }

    // 원본 = 열린 씬 중 멀티 탭이 있는 GameBottomUI(MultiGameUI)의 Panel, 없으면 아무 GameBottomUI
    static Transform FindSourcePanel()
    {
        var all = Resources.FindObjectsOfTypeAll<GameBottomUI>()
            .Where(b => b.gameObject.scene.IsValid() && !EditorUtility.IsPersistent(b)).ToList();
        GameBottomUI bottom = all.FirstOrDefault(b => b.multiTabBar != null) ?? all.FirstOrDefault();
        return bottom != null ? bottom.transform.Find("Panel") : null;
    }

    static void Apply(string file)
    {
        UiPickerWindow.ApplyToScene(Target, file);
        bool both = file != FILES[0].file;
        GameObject panel = UiPickerWindow.FindInScene(Target);
        GameBottomUI bottom = panel != null ? panel.GetComponentInParent<GameBottomUI>(true) : null;
        if (bottom == null)
            return;
        Undo.RecordObject(bottom, "UI Picker MultiBottomUi");
        bottom.multiShowBoth = both;
        EditorUtility.SetDirty(bottom);
        if (bottom.multiTabBar != null) // 씬에서도 보이는 모습 맞춤 (실행 중엔 코드가 다시 정함)
        {
            Undo.RecordObject(bottom.multiTabBar, "UI Picker MultiBottomUi");
            bottom.multiTabBar.SetActive(!both);
        }
        EditorSceneManager.MarkSceneDirty(bottom.gameObject.scene);
        Debug.Log($"[MultiBottomUi] GameBottomUI.multiShowBoth = {both} ({(both ? "탭 없이 함께" : "탭 전환")}, 씬 저장은 직접)");
    }

    // 미리보기: 예시 카드·스킬 바 + 판 자리(위쪽) 표시
    public static void FillSample(GameObject go)
    {
        Transform br = go.transform.Find(BREAK), hud = go.transform.Find(HUD);
        if (br != null)
            BreaktimePanelCandidates.FillSample(br.gameObject);
        if (hud != null)
        {
            HeroSkillHudCandidates.FillSample(hud.gameObject);
            hud.SetAsLastSibling();
        }
        // 실행 중 숨겨지는 것(카드 설명·대박 연출·+3 글씨)은 미리보기에서도 숨김
        foreach (string n in new[] { "MinionOfferCardInfo", "JackpotFx", "GainText", "SkillTooltip", "MinionOfferCard_Template" })
            foreach (Transform t in go.GetComponentsInChildren<Transform>(true).Where(t => t.name == n).ToList())
                t.gameObject.SetActive(false);
        if (go.name.StartsWith(FILES[0].file) && hud != null) // 0 = 탭 전환: 기본 [성장] 탭 화면 (스킬 바는 [용사] 탭에서만)
            hud.gameObject.SetActive(false);
    }
}
