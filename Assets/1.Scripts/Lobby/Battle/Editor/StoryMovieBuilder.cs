using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.UI;
using UnityEngine.Video;

// (2026-12-26 사용자) 첫 플레이 동영상 씬 오브젝트 만들기 — Lobby 씬을 열고 메뉴 실행 (다시 실행하면 새로 = 씬에서 고친 것 사라짐)
//   StoryMovieCanvas(정렬 3000, StoryMovie, VideoPlayer, AudioSource) / Bg / Screen(동영상) / Caption / SafeArea/SkipButton
//   BattleCanvas.storyMovie 연결
public static class StoryMovieBuilder
{
    const string CLIP_PATH = "Assets/Movie/comingevil.mp4";
    const float WIDTH = 1242f; // 기준 해상도 가로 꽉 채움

    static readonly (float start, float end, string key)[] LINES =
    {
        (0f, 3.5f, "StoryMovie_1"),
        (3.5f, 7f, "StoryMovie_2"),
        (7f, 10f, "StoryMovie_3"),
    };

    [MenuItem("Tools/Lobby/Add Story Movie To Lobby Scene")]
    public static void Build()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("[StoryMovieBuilder] Play를 끄고 실행");
            return;
        }
        BattleCanvas battle = Object.FindFirstObjectByType<BattleCanvas>(FindObjectsInactive.Include);
        if (battle == null)
        {
            Debug.LogWarning("[StoryMovieBuilder] Lobby 씬(BattleCanvas)을 열고 실행");
            return;
        }
        var clip = AssetDatabase.LoadAssetAtPath<VideoClip>(CLIP_PATH);
        if (clip == null)
        {
            Debug.LogWarning($"[StoryMovieBuilder] 동영상 없음: {CLIP_PATH}");
            return;
        }
        if (battle.storyMovie != null)
            Object.DestroyImmediate(battle.storyMovie.gameObject);

        var root = new GameObject("StoryMovieCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, battle.gameObject.scene);
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 3000; // 로비 UI 위, FadeCanvas(32767) 아래
        var scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1242f, 2208f);
        scaler.matchWidthOrHeight = 0f;

        var audio = root.AddComponent<AudioSource>();
        audio.playOnAwake = false;
        audio.outputAudioMixerGroup = FindBgmGroup(); // BGM 볼륨 설정을 따름
        var player = root.AddComponent<VideoPlayer>();
        player.playOnAwake = false;
        player.isLooping = false;
        player.waitForFirstFrame = true;
        player.skipOnDrop = true;
        player.source = VideoSource.VideoClip;
        player.clip = clip;
        player.renderMode = VideoRenderMode.RenderTexture;
        player.audioOutputMode = VideoAudioOutputMode.AudioSource;
        player.controlledAudioTrackCount = 1;
        player.EnableAudioTrack(0, true);
        player.SetTargetAudioSource(0, audio);

        var movie = root.AddComponent<StoryMovie>();
        movie.player = player;
        foreach ((float start, float end, string key) in LINES)
            movie.lines.Add(new StoryMovie.Line { start = start, end = end, key = key });

        RectTransform bg = NewRect("Bg", root.transform);
        Stretch(bg);
        bg.gameObject.AddComponent<Image>().color = Color.black; // 뒤 로비 UI 터치도 막음

        RectTransform screen = NewRect("Screen", root.transform);
        screen.anchoredPosition = new Vector2(0f, 60f);
        screen.sizeDelta = new Vector2(WIDTH, WIDTH * clip.height / clip.width);
        movie.screen = screen.gameObject.AddComponent<RawImage>();
        movie.screen.raycastTarget = false;

        RectTransform cap = NewRect("Caption", root.transform);
        cap.anchoredPosition = new Vector2(0f, -470f);
        cap.sizeDelta = new Vector2(1120f, 260f);
        var caption = cap.gameObject.AddComponent<TextMeshProUGUI>();
        StyleText(caption, 58f);
        caption.text = TranslateManager.GetText(LINES[0].key);
        movie.caption = caption;

        RectTransform safe = NewRect("SafeArea", root.transform);
        Stretch(safe);
        safe.gameObject.AddComponent<SafeAreaAdjuster>();
        RectTransform skip = NewRect("SkipButton", safe);
        skip.anchorMin = skip.anchorMax = skip.pivot = new Vector2(1f, 1f);
        skip.anchoredPosition = new Vector2(-40f, -40f);
        skip.sizeDelta = new Vector2(260f, 100f);
        var skipImg = skip.gameObject.AddComponent<Image>();
        Sprite round = Find<Sprite>("Button_01_White_Bg t:Sprite");
        if (round != null)
        {
            skipImg.sprite = round;
            skipImg.type = Image.Type.Sliced;
        }
        skipImg.color = new Color(1f, 1f, 1f, 0.2f);
        movie.skipButton = skip.gameObject.AddComponent<Button>();
        RectTransform skipTextRt = NewRect("Text", skip);
        Stretch(skipTextRt);
        var skipText = skipTextRt.gameObject.AddComponent<TextMeshProUGUI>();
        StyleText(skipText, 40f);
        skipText.text = TranslateManager.GetText("IntroToon_Skip");
        skipTextRt.gameObject.AddComponent<TranslateText>().key = "IntroToon_Skip";

        root.SetActive(false); // BattleCanvas가 첫 플레이 때만 켬
        battle.storyMovie = movie;
        EditorUtility.SetDirty(battle);
        EditorSceneManager.MarkSceneDirty(battle.gameObject.scene);
        Selection.activeGameObject = root;
        Debug.Log($"[StoryMovieBuilder] StoryMovieCanvas 생성 + BattleCanvas.storyMovie 연결 (믹서 {(audio.outputAudioMixerGroup != null ? audio.outputAudioMixerGroup.name : "없음")}) — 씬 저장 필요");
    }

    // SoundManager 프리팹에 연결된 BGM 믹서 그룹
    static AudioMixerGroup FindBgmGroup()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/Init/SoundManager.prefab");
        var manager = prefab != null ? prefab.GetComponentInChildren<SoundManager>(true) : null;
        var group = manager != null ? new SerializedObject(manager).FindProperty("bgmGroup").objectReferenceValue as AudioMixerGroup : null;
        if (group == null)
            Debug.LogWarning("[StoryMovieBuilder] BGM 믹서 그룹 없음 → 동영상 소리가 볼륨 설정을 안 따름");
        return group;
    }

    static T Find<T>(string filter) where T : Object
        => AssetDatabase.FindAssets(filter).Select(g => AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(g))).FirstOrDefault(a => a != null);

    static void StyleText(TMP_Text t, float size)
    {
        var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Font/Main_Regular SDF.asset");
        var mat = Find<Material>("Main_Regular Outline t:Material");
        if (font != null) t.font = font;
        if (mat != null) t.fontSharedMaterial = mat;
        t.fontSize = size;
        t.alignment = TextAlignmentOptions.Center;
        t.color = Color.white;
        t.textWrappingMode = TextWrappingModes.Normal;
        t.raycastTarget = false;
    }

    static RectTransform NewRect(string name, Transform parent)
    {
        var rt = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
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
