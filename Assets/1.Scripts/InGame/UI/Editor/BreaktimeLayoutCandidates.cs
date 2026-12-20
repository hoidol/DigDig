using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using static UiKit;

// (2026-12-15 사용자) 브레이크타임 하단 배치 후보 — 상점 버튼(ItemShopButton)이 들어가서 다시 배치. SingleGameUI·MultiGameUI 따로
//   - 후보 = 그 씬의 BreaktimePanel을 그대로 복사해 자식 위치·크기만 바꿈 (씬에서 고친 모양·연결 유지, 멀티는 스킬 바도 같이 그려 겹침 확인)
//   - [씬에 적용] = 열린 씬 BreaktimePanel 자식의 RectTransform(위치·크기·배율)만 후보 값으로 바꿈. 오브젝트 교체 없음 → 연결 그대로, Undo 가능, 씬 저장은 직접
//   - 씬 UI를 고친 뒤엔 [후보 다시 만들기] (씬이 안 열려 있으면 잠깐 열어 복사하고 닫음)
// (2026-12-16 사용자) 같은 방식으로 "브레이크타임 아이템 줄 위치" 후보 (BreaktimePanel/HeroCoreStatusBar = 메뉴 Tools/Hero/Add Breaktime Item Status Bar)
//   싱글 1 자원 줄 위 왼쪽(기본) · 2 START 왼쪽 빈 자리 · 3 자원 줄 오른쪽 옆 / 멀티 1 카드 창 위(wave 때와 같은 자리, 기본) · 2 카드 아래
// 비교·적용 = Tools/UI/UI Picker
public static class BreaktimeLayoutCandidates
{
    const string FOLDER_ROOT = "Assets/3.Prefabs/UI/Candidates/BreaktimeLayout";
    const string BREAK = "BreaktimePanel";
    const string HUD = "HeroSkillHud";
    const string ITEM_BAR = "ItemStatusBar";
    const string SHOP = "ItemShopButton", START = "NextWaveButton", REROLL = "RerollButton", EXP = "HeroExpBuyPanel", CARDS = "MinionOfferPanel";
    static readonly string[] RES_ROW = { "ResourceBarBg", "DiceCoinPanel", "CoinPanel", "MinionCountInfoPanel" };

    // 자식 하나 옮기기 (BreaktimePanel 가운데 기준 좌표). NaN = 원래 값 유지, dx = 원래 x에 더함
    struct Move
    {
        public string name;
        public float x, y, w, h, scale, dx;
    }

    static Move At(string name, float x, float y, float w = float.NaN, float h = float.NaN, float scale = float.NaN)
        => new Move { name = name, x = x, y = y, w = w, h = h, scale = scale, dx = 0 };
    static Move ShiftX(string name, float dx)
        => new Move { name = name, x = float.NaN, y = float.NaN, w = float.NaN, h = float.NaN, scale = float.NaN, dx = dx };
    static IEnumerable<Move> ShiftRow(float dx) => RES_ROW.Select(n => ShiftX(n, dx));

    class Variant
    {
        public string file, label;
        public Move[] moves;
    }

    // ================= 싱글 (SingleGameUI: 판 높이 550, 자원 줄 y 280, 카드 y 103, 아래 줄 y -140, 상점 아이콘이 경험치 바를 가리지 않게 후보는 -165) =================
    static readonly Variant[] SINGLE =
    {
        new() { file = "Single_0_Now", label = "0. 지금 (비교용)", moves = new Move[0] },
        new()
        {
            file = "Single_1_BottomRow", label = "1. 아래 한 줄: 상점 · START · 다시 뽑기",
            moves = new[]
            {
                At(EXP, -365, 103), At(CARDS, 115, 103),
                At(SHOP, -420, -165), At(START, 0, -165), At(REROLL, 420, -165, 240, 140),
            },
        },
        new()
        {
            file = "Single_2_BigStart", label = "2. 상점 왼쪽 + 큰 START",
            moves = new[] { At(SHOP, -440, -165), At(START, 130, -165, 580, 160) },
        },
        new()
        {
            file = "Single_3_ByGold", label = "3. 상점 = 자원 줄 오른쪽 (골드 옆)",
            moves = ShiftRow(-90).Concat(new[] { At(SHOP, 400, 280, scale: 0.75f), At(START, 0, -140, 440, 160) }).ToArray(),
        },
    };

    // ================= 멀티 (MultiGameUI: 판 80%, 아래 스킬 바. 자원 줄 y 185, 카드 y 8 → 아래로는 자리가 없음) =================
    static readonly Variant[] MULTI =
    {
        new() { file = "Multi_0_Now", label = "0. 지금 (비교용, 스킬 바와 겹침)", moves = new Move[0] },
        new()
        {
            file = "Multi_1_ByGold", label = "1. 상점 = 자원 줄 오른쪽 (골드 옆)",
            moves = ShiftRow(-90).Concat(new[] { At(SHOP, 400, 185, scale: 0.75f) }).ToArray(),
        },
        new()
        {
            file = "Multi_2_AboveExp", label = "2. 상점 = 경험치 위 (왼쪽 성장 기둥)",
            moves = new[] { At(SHOP, -485, 192, scale: 0.7f) },
        },
        new()
        {
            file = "Multi_3_AboveReroll", label = "3. 상점 = 다시 뽑기 위",
            moves = new[] { At(SHOP, 485, 172, scale: 0.85f) },
        },
    };

    // ================= (2026-12-16 사용자) 브레이크타임 아이템 줄(BreaktimePanel/HeroCoreStatusBar) 위치 =================
    //   좌표 = BreaktimePanel 가운데 기준. 줄 원래 크기 616×112 (칩 6칸), 빈 칸은 숨고 왼쪽부터 채움
    static readonly Variant[] SINGLE_ITEM =
    {
        new() { file = "SingleItem_0_Now", label = "0. 지금 (비교용)", moves = new Move[0] },
        new()
        {
            file = "SingleItem_1_AboveRes", label = "1. 자원 줄 위 왼쪽 (wave 때 크기, 기본)",
            moves = new[] { At(ITEM_BAR, -289, 390, scale: 1f) },
        },
        new()
        {
            file = "SingleItem_2_LeftOfStart", label = "2. START 왼쪽 빈 자리 (0.62배, 판을 안 가림)",
            moves = new[] { At(ITEM_BAR, -418, -140, scale: 0.62f) },
        },
        new()
        {
            file = "SingleItem_3_ByRes", label = "3. 자원 줄 오른쪽 옆 (자원 줄을 왼쪽으로, 0.72배)",
            moves = ShiftRow(-360).Concat(new[] { At(ITEM_BAR, 380, 280, scale: 0.72f) }).ToArray(),
        },
    };

    static readonly Variant[] MULTI_ITEM =
    {
        new() { file = "MultiItem_0_Now", label = "0. 지금 (비교용)", moves = new Move[0] },
        new()
        {
            file = "MultiItem_1_AboveCards", label = "1. 카드 창 위 (wave 때와 같은 자리)",
            moves = new[] { At(ITEM_BAR, -289, 341, scale: 1f) },
        },
        new()
        {
            file = "MultiItem_2_BelowCards", label = "2. 카드 아래 (wave 때 스킬 바 자리, 브레이크엔 비어 있음)",
            moves = new[] { At(ITEM_BAR, 0, -190, scale: 1f) },
        },
    };

    public static readonly UiPickerWindow.Target SingleTarget = MakeTarget("Single", "SingleGameUI", SINGLE);
    public static readonly UiPickerWindow.Target MultiTarget = MakeTarget("Multi", "MultiGameUI", MULTI);
    public static readonly UiPickerWindow.Target SingleItemTarget = MakeTarget("SingleItem", "SingleGameUI", SINGLE_ITEM,
        "브레이크타임 아이템 줄 위치 · 싱글", "아이템 줄(BreaktimePanel/ItemStatusBar, 없으면 메뉴 Tools/Hero/Add Breaktime Item Status Bar)", withHud: false);
    public static readonly UiPickerWindow.Target MultiItemTarget = MakeTarget("MultiItem", "MultiGameUI", MULTI_ITEM,
        "브레이크타임 아이템 줄 위치 · 멀티", "아이템 줄(BreaktimePanel/ItemStatusBar, 없으면 메뉴 Tools/Hero/Add Breaktime Item Status Bar)", withHud: false);

    static UiPickerWindow.Target MakeTarget(string kind, string sceneName, Variant[] variants,
        string title = null, string what = "상점·START·다시 뽑기·경험치·카드·자원 줄", bool withHud = true)
    {
        string folder = $"{FOLDER_ROOT}/{kind}";
        return new UiPickerWindow.Target
        {
            title = title ?? $"브레이크타임 배치 + 상점 버튼 ({sceneName})",
            id = $"BreaktimeLayout_{kind}",
            scenePath = $"BottomGameCanvas/Panel/{BREAK}#Layout{kind}", // Key 구분용 (적용은 apply가 직접)
            folder = folder,
            candidates = variants.Select(v => (v.file, v.label)).ToArray(),
            build = () => BuildAll(sceneName, folder, variants, withHud),
            fillSample = FillSample,
            apply = file => Apply(sceneName, folder, file),
            scenes = new[] { sceneName },
            applyLabel = "씬에 적용 (위치만)",
            applyHelp = $"{sceneName} 씬을 열고 [씬에 적용 (위치만)] = BreaktimePanel 자식({what}) 위치·크기만 바꿈, 연결 그대로 (Undo 가능, 씬 저장은 직접). 후보는 씬의 지금 모양을 복사 → 씬을 고친 뒤엔 [후보 다시 만들기]",
        };
    }

    [MenuItem("Tools/UI/BreaktimeLayout/Create Candidates (Single)")]
    static void BuildSingleMenu() => SingleTarget.build();

    [MenuItem("Tools/UI/BreaktimeLayout/Create Candidates (Multi)")]
    static void BuildMultiMenu() => MultiTarget.build();

    static string ScenePath(string sceneName) => $"Assets/4.Scenes/{sceneName}.unity";

    [MenuItem("Tools/UI/BreaktimeLayout/Create Item Bar Candidates (Single + Multi)")]
    static void BuildItemMenu()
    {
        SingleItemTarget.build();
        MultiItemTarget.build();
    }

    static void BuildAll(string sceneName, string folder, Variant[] variants, bool withHud = true)
    {
        ClearCache();
        Scene src = SceneManager.GetSceneByPath(ScenePath(sceneName));
        bool opened = false;
        if (!src.IsValid() || !src.isLoaded)
        {
            src = EditorSceneManager.OpenScene(ScenePath(sceneName), OpenSceneMode.Additive);
            opened = true;
        }
        try
        {
            Transform panel = FindPanel(src);
            Transform srcBreak = panel != null ? panel.Find(BREAK) : null;
            if (srcBreak == null)
            {
                Debug.LogWarning($"[BreaktimeLayout] {sceneName}에 BottomGameCanvas/Panel/{BREAK} 없음");
                return;
            }
            Transform srcHud = withHud && sceneName == "MultiGameUI" ? panel.Find(HUD) : null;
            if (!AssetDatabase.IsValidFolder(folder))
            {
                Directory.CreateDirectory(folder);
                AssetDatabase.Refresh();
            }
            Scene preview = EditorSceneManager.NewPreviewScene();
            try
            {
                foreach (Variant v in variants)
                {
                    SavePart(preview, $"{folder}/{v.file}.prefab", "BreaktimeLayout", root =>
                    {
                        root.Stretch();
                        if (srcHud != null)
                        {
                            GameObject hud = Object.Instantiate(srcHud.gameObject, root, false);
                            hud.name = HUD;
                            hud.SetActive(true);
                        }
                        GameObject br = Object.Instantiate(srcBreak.gameObject, root, false);
                        br.name = BREAK;
                        br.SetActive(true);
                        foreach (Move m in v.moves)
                        {
                            var rt = br.transform.Find(m.name) as RectTransform;
                            if (rt == null)
                                Debug.LogWarning($"[BreaktimeLayout] {sceneName} {BREAK}/{m.name} 없음 ({v.file})");
                            else
                                ApplyMove(rt, m);
                        }
                    });
                }
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(preview);
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[BreaktimeLayout] {sceneName} 후보 {variants.Length}개 → {folder} (비교·적용 = Tools/UI/UI Picker)");
        }
        finally
        {
            if (opened)
                EditorSceneManager.CloseScene(src, true);
        }
    }

    static void ApplyMove(RectTransform rt, Move m)
    {
        Vector2 p = rt.anchoredPosition;
        if (!float.IsNaN(m.x)) p.x = m.x;
        if (!float.IsNaN(m.y)) p.y = m.y;
        p.x += m.dx;
        rt.anchoredPosition = p;
        Vector2 s = rt.sizeDelta;
        if (!float.IsNaN(m.w)) s.x = m.w;
        if (!float.IsNaN(m.h)) s.y = m.h;
        rt.sizeDelta = s;
        if (!float.IsNaN(m.scale))
            rt.localScale = Vector3.one * m.scale;
    }

    static Transform FindPanel(Scene scene) => scene.GetRootGameObjects()
        .Select(r => r.transform.name == "BottomGameCanvas" ? r.transform : r.transform.Find("BottomGameCanvas"))
        .Where(t => t != null).Select(t => t.Find("Panel")).FirstOrDefault(t => t != null);

    // 열린 씬의 BreaktimePanel 자식 RectTransform을 후보 값으로 (자식 이름이 같은 것만)
    static void Apply(string sceneName, string folder, string file)
    {
        Scene scene = SceneManager.GetSceneByPath(ScenePath(sceneName));
        if (!scene.IsValid() || !scene.isLoaded)
        {
            EditorUtility.DisplayDialog("UI Picker", $"{sceneName} 씬을 먼저 열어 주세요.", "확인");
            return;
        }
        Transform panel = FindPanel(scene);
        Transform dst = panel != null ? panel.Find(BREAK) : null;
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{folder}/{file}.prefab");
        Transform srcBreak = prefab != null ? prefab.transform.Find(BREAK) : null;
        if (dst == null || srcBreak == null)
        {
            Debug.LogWarning($"[BreaktimeLayout] 적용 실패: 씬 {BREAK} {(dst != null)} / 후보 {(srcBreak != null)}");
            return;
        }
        int moved = 0;
        foreach (Transform c in srcBreak)
        {
            var from = (RectTransform)c;
            var to = dst.Find(c.name) as RectTransform;
            if (to == null)
                continue;
            if (to.anchoredPosition == from.anchoredPosition && to.sizeDelta == from.sizeDelta && to.localScale == from.localScale
                && to.anchorMin == from.anchorMin && to.anchorMax == from.anchorMax && to.pivot == from.pivot)
                continue;
            Undo.RecordObject(to, $"UI Picker {file}");
            to.anchorMin = from.anchorMin;
            to.anchorMax = from.anchorMax;
            to.pivot = from.pivot;
            to.anchoredPosition = from.anchoredPosition;
            to.sizeDelta = from.sizeDelta;
            to.localScale = from.localScale;
            moved++;
        }
        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log($"[BreaktimeLayout] {sceneName} ← {file}: {moved}개 옮김 (씬 저장은 직접)");
    }

    // 미리보기: 예시 카드·스킬 바 (실행 중 숨는 카드 설명·연출은 숨김)
    static void FillSample(GameObject go)
    {
        Transform br = go.transform.Find(BREAK), hud = go.transform.Find(HUD);
        if (br != null)
            BreaktimePanelCandidates.FillSample(br.gameObject);
        if (hud != null)
            HeroSkillHudCandidates.FillSample(hud.gameObject);
        // (2026-12-16) 브레이크타임 아이템 줄 = 예시 칸
        if (br != null && br.Find(ITEM_BAR) is Transform itemBar)
            HeroCoreStatusBarCandidates.FillSlots(itemBar.GetComponent<HeroCoreStatusBar>());
        foreach (string n in new[] { "MinionOfferCardInfo", "JackpotFx", "GainText", "SkillTooltip", "MinionOfferCard_Template" })
            foreach (Transform t in go.GetComponentsInChildren<Transform>(true).Where(t => t.name == n).ToList())
                t.gameObject.SetActive(false);
    }
}
