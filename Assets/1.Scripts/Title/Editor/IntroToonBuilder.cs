using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-25 사용자) 게임 소개 툰 씬 오브젝트 만들기 — Title 씬을 열고 메뉴 실행 (다시 실행하면 IntroToonCanvas를 새로 = 씬에서 고친 것 사라짐)
//   그림 = Assets/2.Sprites/Title/Intro/{번호}.png (가져오기 설정을 Single·최대 2048로 맞춤)
//   컷 = CUTS (한 컷에 여러 장이면 위아래로 같이 나옴), 글씨 = Translate.csv IntroToon_*
//   만드는 것: IntroToonCanvas(정렬 20, CanvasGroup, IntroToon) / Bg(화면 누르기) / Cuts/Cut01… / Caption / SafeArea/SkipButton
//   TitleManager.introToon 연결
public static class IntroToonBuilder
{
    const string SPRITE_FOLDER = "Assets/2.Sprites/Title/Intro";
    const float IMAGE_WIDTH = 1142f;   // 기준 해상도 1242 (가로 맞춤)
    const float IMAGE_GAP = 28f;
    const float SINGLE_Y = 60f;        // 그림 1장 = 가운데 높이
    const float DOUBLE_Y = 190f;       // 그림 2장 = 묶음 가운데 높이
    const float CAPTION_Y = -620f;

    // (그림 번호들, 글씨 key, 속도 배율)
    static readonly (int[] images, string key, float speed)[] CUTS =
    {
        (new[] { 2 }, "IntroToon_1", 1f),
        (new[] { 3, 4 }, "IntroToon_2", 1f),
        (new[] { 5 }, "IntroToon_3", 1f),
        (new[] { 6 }, "IntroToon_Peace", 1f),
        (new[] { 7 }, "IntroToon_Peace", 1f),
        (new[] { 8 }, "IntroToon_4", 1.5f),
        (new[] { 9 }, "IntroToon_4", 1.5f),
        (new[] { 10 }, "IntroToon_4", 1.5f),
        (new[] { 11 }, "IntroToon_5", 1f),
        (new[] { 11 }, "IntroToon_Dream", 1f), // 앞 컷과 같은 그림 = 글씨만 바뀜
        (new[] { 12 }, "IntroToon_6", 1f),
    };

    [MenuItem("Tools/Title/Build Intro Toon")]
    public static void Build()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("[IntroToonBuilder] Play를 끄고 실행");
            return;
        }
        TitleManager manager = Object.FindFirstObjectByType<TitleManager>(FindObjectsInactive.Include);
        if (manager == null)
        {
            Debug.LogWarning("[IntroToonBuilder] Title 씬(TitleManager)을 열고 실행");
            return;
        }

        FixImports();

        GameObject old = GameObject.Find("IntroToonCanvas");
        if (old == null && manager.introToon != null)
            old = manager.introToon.gameObject;
        if (old != null)
            Object.DestroyImmediate(old);

        var root = new GameObject("IntroToonCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(CanvasGroup));
        SceneManagerMove(root, manager.gameObject);
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 20; // 인트로(0)·TitleCanvas(10) 위
        var scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1242f, 2208f);
        scaler.matchWidthOrHeight = 0f;
        var toon = root.AddComponent<IntroToon>();
        toon.group = root.GetComponent<CanvasGroup>();

        // 배경 = 화면 누르기
        RectTransform bg = NewRect("Bg", root.transform);
        Stretch(bg);
        var bgImg = bg.gameObject.AddComponent<Image>();
        bgImg.color = new Color(0.06f, 0.06f, 0.08f, 1f);
        var tap = bg.gameObject.AddComponent<Button>();
        tap.transition = Selectable.Transition.None;
        toon.tapArea = tap;

        RectTransform cutsRoot = NewRect("Cuts", root.transform);
        Stretch(cutsRoot);
        for (int i = 0; i < CUTS.Length; i++)
        {
            (int[] nums, string key, float speed) = CUTS[i];
            if (i > 0 && nums.SequenceEqual(CUTS[i - 1].images))
            {
                toon.cuts.Add(new IntroToon.Cut { root = toon.cuts[i - 1].root, captionKey = key, speed = speed });
                continue;
            }
            RectTransform cut = NewRect($"Cut{i + 1:00}", cutsRoot);
            Stretch(cut);
            cut.gameObject.AddComponent<CanvasGroup>();

            Sprite[] sprites = nums.Select(LoadSprite).ToArray();
            float[] heights = sprites.Select(s => s != null ? IMAGE_WIDTH * s.rect.height / s.rect.width : IMAGE_WIDTH * 0.56f).ToArray();
            float total = heights.Sum() + IMAGE_GAP * (heights.Length - 1);
            float top = (nums.Length > 1 ? DOUBLE_Y : SINGLE_Y) + total * 0.5f;
            for (int j = 0; j < nums.Length; j++)
            {
                RectTransform img = NewRect($"Image_{nums[j]}", cut);
                img.anchorMin = img.anchorMax = new Vector2(0.5f, 0.5f);
                img.sizeDelta = new Vector2(IMAGE_WIDTH, heights[j]);
                img.anchoredPosition = new Vector2(0f, top - heights[j] * 0.5f);
                top -= heights[j] + IMAGE_GAP;
                var image = img.gameObject.AddComponent<Image>();
                image.sprite = sprites[j];
                image.preserveAspect = true;
                image.raycastTarget = false;
                img.gameObject.AddComponent<CanvasGroup>();
                if (sprites[j] == null)
                    Debug.LogWarning($"[IntroToonBuilder] 그림 없음: {SPRITE_FOLDER}/{nums[j]}.png");
            }
            toon.cuts.Add(new IntroToon.Cut { root = cut, captionKey = key, speed = speed });
            cut.gameObject.SetActive(i == 0);
        }

        // 글씨 (컷마다 코드가 key로 바꿈)
        RectTransform capRt = NewRect("Caption", root.transform);
        capRt.anchorMin = capRt.anchorMax = new Vector2(0.5f, 0.5f);
        capRt.anchoredPosition = new Vector2(0f, CAPTION_Y);
        capRt.sizeDelta = new Vector2(1120f, 260f);
        var caption = capRt.gameObject.AddComponent<TextMeshProUGUI>();
        StyleText(caption, 58f);
        caption.text = TranslateManager.GetText(CUTS[0].key);
        toon.caption = caption;

        // 건너뛰기 (노치 피함)
        RectTransform safe = NewRect("SafeArea", root.transform);
        Stretch(safe);
        safe.gameObject.AddComponent<SafeAreaAdjuster>();
        RectTransform skip = NewRect("SkipButton", safe);
        skip.anchorMin = skip.anchorMax = skip.pivot = new Vector2(1f, 1f);
        skip.anchoredPosition = new Vector2(-40f, -40f);
        skip.sizeDelta = new Vector2(260f, 100f);
        var skipImg = skip.gameObject.AddComponent<Image>();
        Sprite round = RoundSprite;
        if (round != null)
        {
            skipImg.sprite = round;
            skipImg.type = Image.Type.Sliced;
        }
        skipImg.color = new Color(0f, 0f, 0f, 0.45f);
        toon.skipButton = skip.gameObject.AddComponent<Button>();
        RectTransform skipTextRt = NewRect("Text", skip);
        Stretch(skipTextRt);
        var skipText = skipTextRt.gameObject.AddComponent<TextMeshProUGUI>();
        StyleText(skipText, 40f);
        skipText.text = TranslateManager.GetText("IntroToon_Skip");
        skipTextRt.gameObject.AddComponent<TranslateText>().key = "IntroToon_Skip";

        manager.introToon = toon;
        root.SetActive(false); // TitleManager가 처음 실행 때만 켬
        EditorUtility.SetDirty(manager);
        EditorSceneManager.MarkSceneDirty(manager.gameObject.scene);
        Selection.activeGameObject = root;
        Debug.Log($"[IntroToonBuilder] IntroToonCanvas 생성 (컷 {CUTS.Length}개) + TitleManager.introToon 연결 — 씬 저장 필요");
    }

    // 그림 가져오기 설정: Sprite(Single) · 최대 2048 (기본값 512면 흐림)
    static void FixImports()
    {
        foreach (int n in CUTS.SelectMany(c => c.images).Distinct())
        {
            string path = $"{SPRITE_FOLDER}/{n}.png";
            if (AssetImporter.GetAtPath(path) is not TextureImporter ti)
                continue;
            bool changed = false;
            if (ti.textureType != TextureImporterType.Sprite) { ti.textureType = TextureImporterType.Sprite; changed = true; }
            if (ti.spriteImportMode != SpriteImportMode.Single) { ti.spriteImportMode = SpriteImportMode.Single; changed = true; }
            if (ti.mipmapEnabled) { ti.mipmapEnabled = false; changed = true; }
            if (ti.maxTextureSize < 2048) { ti.maxTextureSize = 2048; changed = true; }
            if (changed)
                ti.SaveAndReimport();
        }
    }

    static Sprite LoadSprite(int n) => AssetDatabase.LoadAssetAtPath<Sprite>($"{SPRITE_FOLDER}/{n}.png");

    static TMP_FontAsset Font => AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Font/Main_Regular SDF.asset");
    static Material FontMat => AssetDatabase.FindAssets("Main_Regular Outline t:Material").Select(g => AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(g))).FirstOrDefault();
    static Sprite RoundSprite => AssetDatabase.FindAssets("Button_01_White_Bg t:Sprite").Select(g => AssetDatabase.LoadAssetAtPath<Sprite>(AssetDatabase.GUIDToAssetPath(g))).FirstOrDefault();

    static void StyleText(TMP_Text t, float size)
    {
        if (Font != null) t.font = Font;
        if (FontMat != null) t.fontSharedMaterial = FontMat;
        t.fontSize = size;
        t.alignment = TextAlignmentOptions.Center;
        t.color = Color.white;
        t.textWrappingMode = TextWrappingModes.Normal;
        t.raycastTarget = false;
    }

    static void SceneManagerMove(GameObject go, GameObject sameSceneAs)
        => UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, sameSceneAs.scene);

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
}
