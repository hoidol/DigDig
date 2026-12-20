using System.Collections.Generic;
using System.Linq;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-19) UI 생동감 효과(UiPressScale·UiBreathe·UiShine·UiPopIn·UiDimFade·UiTextPunch·코인 날아오기)를 씬/프리팹에 붙이는 메뉴.
// 여러 번 실행해도 됨(이미 붙은 건 건너뜀). 사용자가 지운 효과는 다시 실행하면 다시 붙으니, 빼고 싶은 곳은 컴포넌트를 지운 뒤 이 메뉴를 다시 돌리지 말거나 SKIP 목록에 추가.
public static class UiJuiceBuilder
{
    const string MAT_PATH = "Assets/4.Materials/UI/UiShine.mat";
    const string SHADER_NAME = "UI/Juice/Shine";

    // 눌러야 할 큰 버튼 = 숨쉬기 + 빛줄기
    static readonly HashSet<string> CTA_NAMES = new()
    {
        "NextWaveButton", "AdRetryButton", "adDoubleRewardButton", "CoreReopenButton", "LootReopenButton",
        "ReadyButton", "PlayButton", "StatChangeConfirmButton", "UpdateButton",
    };

    // 창 상자 = 켜질 때 튀어나오기 (경로 끝부분)
    static readonly string[] POP_PATHS =
    {
        // Lobby
        "AchievementCanvas/Box", "HeroInfoCanvas/Sheet", "LanguageSelectCanvas/Panel", "LevelUpCanvas/Panel/Bg (1)",
        "MinionEquipCanvas/Box", "MinionInfoCanvas/Sheet", "MultiMenuCanvas/Box", "MultiCodeInputPanel/Box",
        "NicknameChangePanel/Box", "RankingCanvas/Panel/Bg", "SelectDifficultyCanvas/Panel", "SettingCanvas/Panel/Bg",
        "UnlockedCanvas/Panel/Bg (1)",
        // InGame
        "DefenceTableCanvas/Panel", "MinionEvolutionCanvas/Dim/Box", "CoreOwnedInfo/Panel", "WaveEnemyInfoPanel/Root",
        "DarknessTransformPopup/Panel",
        // MultiGameUI
        "ResultPanel/Box", "ReadyPanel/Box",
        // Title
        "NicknamePanel/Sheet", "UpdatePopup/Box",
    };

    // 순서대로 튀어나오기 (경로 끝부분, 지연 초)
    static readonly (string path, float delay)[] STAGGER_PATHS =
    {
        ("MinionEvolutionCanvas/Dim/Box/Option0", 0.10f),
        ("MinionEvolutionCanvas/Dim/Box/Option1", 0.18f),
    };

    // 숫자 글씨 = 바뀌면 튀기 (컴포넌트 이름, 필드 이름, 튀는 세기)
    static readonly (string type, string field, float punch)[] PUNCH_TEXTS =
    {
        ("CurrencyPanel", "currencyText", 0.22f),
        ("GoldPanel", "currencyText", 0.22f),
        ("DiceCoinPanel", "coinText", 0.25f),
        ("CoinPanel", "coinText", 0.12f),
        ("GameCanvas", "waveText", 0.18f),
    };

    // 효과를 붙이지 않을 버튼(경로 끝부분)
    static readonly string[] SKIP_PRESS = { };

    // 프리팹(실행 중 생성되는 창)
    static readonly string[] PREFABS =
    {
        "Assets/3.Prefabs/UI/MergeRecommendButton.prefab",
        "Assets/3.Prefabs/Lobby/DrawChanceInfoCanvas.prefab",
        "Assets/3.Prefabs/Lobby/DrawMinionResultCanvas.prefab",
        "Assets/Resources/Init/YesOrNoCanvas.prefab",
        "Assets/Resources/UI/MergeBulletPanel.prefab",
        "Assets/3.Prefabs/Tutorial/SkillTutorial.prefab",
        "Assets/3.Prefabs/Tutorial/EliteTutorial.prefab",
        "Assets/3.Prefabs/Tutorial/FirstPlayTutorial.prefab",
        "Assets/3.Prefabs/Tutorial/RuneTutorial.prefab",
    };

    [MenuItem("Tools/UI/Juice/Apply To Open Scene")]
    public static void ApplyToOpenScene()
    {
        var scene = EditorSceneManager.GetActiveScene();
        var log = new StringBuilder();
        int n = 0;
        foreach (GameObject root in scene.GetRootGameObjects())
            n += Apply(root, log, true);
        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log($"[UiJuice] {scene.name}: {n}개 추가\n{log}");
    }

    [MenuItem("Tools/UI/Juice/Apply To UI Prefabs")]
    public static void ApplyToPrefabs()
    {
        var log = new StringBuilder();
        int total = 0;
        foreach (string path in PREFABS)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
            {
                log.AppendLine($"(없음) {path}");
                continue;
            }
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            int n = Apply(root, log, false);
            if (n > 0)
                PrefabUtility.SaveAsPrefabAsset(root, path);
            PrefabUtility.UnloadPrefabContents(root);
            total += n;
            log.AppendLine($"{path}: {n}");
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"[UiJuice] 프리팹 {total}개 추가\n{log}");
    }

    [MenuItem("Tools/UI/Juice/Remove From Open Scene")]
    public static void RemoveFromOpenScene()
    {
        var scene = EditorSceneManager.GetActiveScene();
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(MAT_PATH);
        int n = 0;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (var c in root.GetComponentsInChildren<UiShine>(true))
            {
                var g = c.GetComponent<Graphic>();
                if (g != null && mat != null && g.material == mat)
                {
                    Undo.RecordObject(g, "UiJuice");
                    g.material = null;
                }
                Undo.DestroyObjectImmediate(c);
                n++;
            }
            foreach (var c in root.GetComponentsInChildren<UiBreathe>(true)) { Undo.DestroyObjectImmediate(c); n++; }
            foreach (var c in root.GetComponentsInChildren<UiPressScale>(true)) { Undo.DestroyObjectImmediate(c); n++; }
            foreach (var c in root.GetComponentsInChildren<UiPopIn>(true)) { Undo.DestroyObjectImmediate(c); n++; }
            foreach (var c in root.GetComponentsInChildren<UiDimFade>(true)) { Undo.DestroyObjectImmediate(c); n++; }
            foreach (var c in root.GetComponentsInChildren<UiTextPunch>(true)) { Undo.DestroyObjectImmediate(c); n++; }
            foreach (var p in root.GetComponentsInChildren<DiceCoinPanel>(true))
            {
                if (p.flyIconTemplate != null)
                    Undo.DestroyObjectImmediate(p.flyIconTemplate.gameObject);
                n++;
            }
        }
        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log($"[UiJuice] {scene.name}: {n}개 제거");
    }

    static T Add<T>(GameObject go, bool undo) where T : Component
    {
        return undo ? Undo.AddComponent<T>(go) : go.AddComponent<T>();
    }

    static string PathOf(Transform t)
    {
        var parts = new List<string>();
        for (; t != null; t = t.parent)
            parts.Add(t.name);
        parts.Reverse();
        return string.Join("/", parts);
    }

    static bool EndsWithPath(Transform t, string suffix)
    {
        string p = PathOf(t);
        return p == suffix || p.EndsWith("/" + suffix);
    }

    // 화면 전체를 덮는 판(배경·Dim) = 튀기면 이상함
    static bool IsFullScreen(RectTransform rt)
    {
        if (rt == null)
            return false;
        bool stretched = rt.anchorMin.x <= 0.01f && rt.anchorMin.y <= 0.01f && rt.anchorMax.x >= 0.99f && rt.anchorMax.y >= 0.99f;
        if (stretched && rt.sizeDelta.x > -200f && rt.sizeDelta.y > -300f)
            return true;
        Canvas c = rt.GetComponentInParent<Canvas>(true);
        if (c == null)
            return false;
        Rect cr = ((RectTransform)c.rootCanvas.transform).rect;
        Rect r = rt.rect;
        return cr.width > 1f && r.width >= cr.width * 0.95f && r.height >= cr.height * 0.9f;
    }

    static bool IsDim(Transform t) => t.name == "Dim" || t.name.StartsWith("Dim ") || t.name == "DimBg" || t.name == "Dimmed";

    static Material GetShineMaterial()
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(MAT_PATH);
        if (mat != null)
            return mat;
        Shader sh = Shader.Find(SHADER_NAME);
        if (sh == null)
        {
            Debug.LogWarning($"[UiJuice] 셰이더 {SHADER_NAME} 없음");
            return null;
        }
        System.IO.Directory.CreateDirectory("Assets/4.Materials/UI");
        mat = new Material(sh) { name = "UiShine" };
        AssetDatabase.CreateAsset(mat, MAT_PATH);
        AssetDatabase.SaveAssets();
        return mat;
    }

    static int Apply(GameObject root, StringBuilder log, bool undo)
    {
        int n = 0;
        Material shineMat = null;
        int shineIndex = 0;

        // 1) 모든 버튼 = 눌림 반응
        foreach (Button b in root.GetComponentsInChildren<Button>(true))
        {
            Transform t = b.transform;
            if (b.GetComponent<UiPressScale>() != null || b.GetComponent<Animator>() != null)
                continue;
            if (IsDim(t) || IsFullScreen(t as RectTransform))
                continue;
            if (SKIP_PRESS.Any(s => EndsWithPath(t, s)))
                continue;
            Add<UiPressScale>(b.gameObject, undo);
            n++;
        }

        // 2) 큰 버튼 = 숨쉬기 + 빛줄기, 상점 결제 버튼 = 빛줄기
        foreach (Button b in root.GetComponentsInChildren<Button>(true))
        {
            bool cta = CTA_NAMES.Contains(b.name);
            bool shop = b.GetComponent("ProductPurchaseButton") != null;
            if (!cta && !shop)
                continue;
            if (cta && b.GetComponent<UiBreathe>() == null)
            {
                var br = Add<UiBreathe>(b.gameObject, undo);
                // 이미 있던 UiPressScale보다 늦게 붙으면 Awake 순서가 달라도 상관없게 서로 GetComponent로 찾음
                n++;
                log.AppendLine($"숨쉬기 {PathOf(b.transform)}");
            }
            if (b.GetComponent<UiShine>() == null && b.targetGraphic is Image img && img.material == img.defaultMaterial)
            {
                shineMat ??= GetShineMaterial();
                if (shineMat == null)
                    continue;
                if (undo) Undo.RecordObject(img, "UiJuice");
                img.material = shineMat;
                var sh = Add<UiShine>(img.gameObject, undo);
                sh.phase = (shineIndex++ * 1.1f) % 3.2f;
                n++;
                log.AppendLine($"빛줄기 {PathOf(b.transform)}");
            }
        }
        // 빛줄기 셰이더가 위치값(TEXCOORD1)을 받게
        foreach (Canvas c in root.GetComponentsInChildren<Canvas>(true))
        {
            if (c.GetComponentInChildren<UiShine>(true) == null)
                continue;
            if ((c.additionalShaderChannels & AdditionalCanvasShaderChannels.TexCoord1) == 0)
            {
                if (undo) Undo.RecordObject(c, "UiJuice");
                c.additionalShaderChannels |= AdditionalCanvasShaderChannels.TexCoord1;
            }
        }

        // 3) Dim = 스르륵 어두워짐
        foreach (Image img in root.GetComponentsInChildren<Image>(true))
        {
            if (!IsDim(img.transform) || img.GetComponent<UiDimFade>() != null)
                continue;
            Add<UiDimFade>(img.gameObject, undo);
            n++;
        }

        // 4) 창 상자 = 튀어나오기
        foreach (RectTransform rt in root.GetComponentsInChildren<RectTransform>(true))
        {
            if (rt.GetComponent<UiPopIn>() != null)
                continue;
            float delay = -1f;
            if (POP_PATHS.Any(p => EndsWithPath(rt, p)))
                delay = 0f;
            else
            {
                foreach (var (path, d) in STAGGER_PATHS)
                    if (EndsWithPath(rt, path))
                        delay = d;
            }
            if (delay < 0f)
                continue;
            if (IsFullScreen(rt))
            {
                log.AppendLine($"(화면 전체라 건너뜀) {PathOf(rt)}");
                continue;
            }
            var pop = Add<UiPopIn>(rt.gameObject, undo);
            pop.delay = delay;
            if (delay > 0f)
            {
                pop.startScale = 0.7f;
                pop.riseFrom = 40f;
            }
            n++;
            log.AppendLine($"튀어나오기 {PathOf(rt)}");
        }

        // 5) 숫자 글씨 = 바뀌면 튀기
        foreach (MonoBehaviour mb in root.GetComponentsInChildren<MonoBehaviour>(true))
        {
            if (mb == null)
                continue;
            string typeName = mb.GetType().Name;
            foreach (var (type, field, punch) in PUNCH_TEXTS)
            {
                if (typeName != type)
                    continue;
                var prop = new SerializedObject(mb).FindProperty(field);
                if (prop == null || !(prop.objectReferenceValue is TMP_Text txt) || txt.GetComponent<UiTextPunch>() != null)
                    continue;
                var tp = Add<UiTextPunch>(txt.gameObject, undo);
                tp.punch = punch;
                n++;
                log.AppendLine($"숫자 튀기 {PathOf(txt.transform)}");
            }
        }

        // 6) 주사위 코인 칸 = 받은 코인이 날아 들어옴 (템플릿 1개를 같은 캔버스 맨 위에 꺼 둔 채로)
        foreach (DiceCoinPanel p in root.GetComponentsInChildren<DiceCoinPanel>(true))
        {
            if (p.flyIconTemplate != null)
                continue;
            Image icon = p.GetComponentsInChildren<Image>(true).FirstOrDefault(i => i.gameObject != p.gameObject && i.name.ToLower().Contains("icon"))
                         ?? p.GetComponentsInChildren<Image>(true).FirstOrDefault(i => i.gameObject != p.gameObject && i.sprite != null);
            Canvas canvas = p.GetComponentInParent<Canvas>(true);
            if (canvas == null)
                continue;
            var go = new GameObject("DiceCoinFlyIcon", typeof(RectTransform), typeof(Image));
            if (undo) Undo.RegisterCreatedObjectUndo(go, "UiJuice");
            go.transform.SetParent(canvas.rootCanvas.transform, false);
            go.transform.SetAsLastSibling();
            var img = go.GetComponent<Image>();
            img.sprite = icon != null ? icon.sprite : Resources.Load<Sprite>("Icons/Currency/DiceCoin");
            img.preserveAspect = true;
            img.raycastTarget = false;
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = new Vector2(72f, 72f);
            go.SetActive(false);
            if (undo) Undo.RecordObject(p, "UiJuice");
            p.flyIconTemplate = img;
            p.flyTarget = icon != null ? icon.rectTransform : (RectTransform)p.transform;
            EditorUtility.SetDirty(p);
            n++;
            log.AppendLine($"코인 날아오기 {PathOf(p.transform)} → {(icon != null ? icon.name : "패널")}");
        }
        return n;
    }
}
