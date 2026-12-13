using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;
using UnityEngine.UI;

// (2026-12-13 사용자) Title 씬 인트로 Timeline 만들기 — Title 씬을 열고 메뉴 실행 (다시 실행하면 Timeline·애니를 새로)
//   기준 = 씬 TitleIntroCanvas 하위 Slime · Heros · Title (지금 놓인 위치·크기가 "다 커진 모양")
//   ① Slime: 제자리에서 0 → 말랑하게 출렁이며 지금 크기
//   ② 슬라임이 다 커지면 바로 Heros: 0 → 살짝 크게 → 지금 크기 "짠"
//   ③ Title: 3배·투명 → 0.12초 만에 가속하며 0.85배로 "쾅" 찍힘 → 1.08 → 0.97 → 지금 크기 (찍힐 때 슬라임·용사 들썩임) → 끝 = 접속·로그인(TitleManager)
//   소리 = Timeline 소리 표시(SoundMarker: TitleSlimeAppear·TitleHeroAppear, 타이틀은 소리 없음), 받는 쪽 SoundMarkerReceiver
//     소리 파일은 Sound Picker "타이틀 ·" 칸에서 고름, 시점은 Timeline 창 마커 줄에서 드래그
//   (2026-12-13 사용자) 이펙트는 뺌 → 다시 실행하면 예전 Fx_* 오브젝트를 지움
//   만드는 것: Assets/5.Animation/Title/(TitleIntro.playable + Intro_*.anim) · Slime/Heros/Title에 Animator(트랙 연결용)
//     · TitleIntroCanvas에 PlayableDirector + TitleIntro(TitleManager.intro 연결)
//   이후 타이밍·크기는 Timeline 창에서 직접
public static class TitleIntroBuilder
{
    const string ANIM_FOLDER = "Assets/5.Animation/Title";
    const string TIMELINE_PATH = ANIM_FOLDER + "/TitleIntro.playable";

    // 타이밍(초)
    const float START = 0.3f;            // 화면 페이드 인 뒤
    const float SLIME_LEN = 0.6f;        // 슬라임 다 커지는 데
    const float HERO_LEN = 0.5f;         // 용사 "짠"
    const float TITLE_GAP = 0.05f;
    const float TITLE_LEN = 0.5f;
    const float TITLE_IMPACT = 0.12f;    // (2026-12-13 사용자 "쾅 찍는 느낌") 타이틀이 떨어져 찍히는 순간 = 시작 + 0.12초 (소리·흔들림 시점)
    const float SHAKE_LEN = 0.3f;        // 찍힐 때 슬라임·용사 들썩임 길이
    const float SHAKE_PX = 14f;          // 들썩임 세기(UI 단위)
    const float END_HOLD = 0.6f;         // 타이틀이 다 보인 뒤 잠깐 멈춤 → 접속·로그인

    [MenuItem("Tools/Title/Build Title Intro Timeline")]
    public static void Build()
    {
        // Play 중에 실행하면 새 Timeline이 실행 중인 씬에만 연결되고, Play를 끄면 원래 씬은 지워진 Timeline을 가리킴 → 막음
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("[TitleIntroBuilder] Play를 끄고 실행");
            return;
        }
        GameObject canvas = GameObject.Find("TitleIntroCanvas");
        if (canvas == null)
        {
            Debug.LogWarning("[TitleIntroBuilder] Title 씬(TitleIntroCanvas)을 열고 실행");
            return;
        }
        RectTransform slime = Child(canvas, "Slime");
        RectTransform heros = Child(canvas, "Heros");
        RectTransform title = Child(canvas, "Title");
        if (slime == null || heros == null || title == null)
        {
            Debug.LogWarning("[TitleIntroBuilder] TitleIntroCanvas 하위에 Slime · Heros · Title 이 있어야 함");
            return;
        }

        // 혹시 Timeline 미리보기 중이면 크기가 0일 수 있음 → 정지 후 읽음
        var oldDirector = canvas.GetComponent<PlayableDirector>();
        if (oldDirector != null)
            oldDirector.Stop();
        if (slime.localScale.x < 0.01f || heros.localScale.x < 0.01f || title.localScale.x < 0.01f)
        {
            Debug.LogWarning("[TitleIntroBuilder] Slime·Heros·Title 중 크기 0인 것이 있음(Timeline 미리보기 값이 남았을 수 있음) → 다 커진 크기로 맞춘 뒤 실행");
            return;
        }

        float slimeStart = START;
        float heroStart = slimeStart + SLIME_LEN;
        float titleStart = heroStart + HERO_LEN + TITLE_GAP;
        float end = titleStart + TITLE_LEN + END_HOLD;

        EnsureFolder(ANIM_FOLDER);
        float impact = titleStart + TITLE_IMPACT;
        var slimeCurves = SlimeCurves(slime.localScale, slimeStart, end);
        slimeCurves.AddRange(ShakeCurves(slime.anchoredPosition, impact, end, 1f));
        var heroCurves = PopCurves(heros.localScale, heroStart, HERO_LEN, end);
        heroCurves.AddRange(ShakeCurves(heros.anchoredPosition, impact, end, -0.8f)); // 반대 방향으로 조금 약하게
        AnimationClip slimeClip = SaveClip("Intro_Slime", slimeCurves);
        AnimationClip heroClip = SaveClip("Intro_Heros", heroCurves);
        Image titleImage = title.GetComponent<Image>();
        AnimationClip titleClip = SaveClip("Intro_Title", TitleCurves(title.localScale, titleImage != null ? titleImage.color.a : 1f, titleImage != null, titleStart, end));

        // 예전 이펙트 오브젝트 정리
        foreach (string fxName in new[] { "Fx_SlimeAppear", "Fx_HeroAppear", "Fx_TitleAppear" })
        {
            Transform old = canvas.transform.Find(fxName);
            if (old != null)
                Undo.DestroyObjectImmediate(old.gameObject);
        }

        // Timeline
        AssetDatabase.DeleteAsset(TIMELINE_PATH);
        var timeline = ScriptableObject.CreateInstance<TimelineAsset>();
        AssetDatabase.CreateAsset(timeline, TIMELINE_PATH);
        var director = GetOrAdd<PlayableDirector>(canvas);
        director.playableAsset = timeline;
        director.playOnAwake = false;
        director.extrapolationMode = DirectorWrapMode.Hold;
        director.timeUpdateMode = DirectorUpdateMode.GameTime;

        AddAnimTrack(timeline, director, "Slime", slime, slimeClip);
        AddAnimTrack(timeline, director, "Heros", heros, heroClip);
        AddAnimTrack(timeline, director, "Title", title, titleClip);
        timeline.CreateMarkerTrack();
        AddSound(timeline, slimeStart, SFXType.TitleSlimeAppear);
        AddSound(timeline, heroStart, SFXType.TitleHeroAppear);
        // (2026-12-13 사용자) 타이틀이 찍힐 때는 소리 없음 (다시 넣으려면: AddSound(timeline, impact, SFXType.TitleLogoAppear))
        GetOrAdd<SoundMarkerReceiver>(canvas);
        timeline.fixedDuration = end;
        timeline.durationMode = TimelineAsset.DurationMode.FixedLength;
        EditorUtility.SetDirty(timeline);
        AssetDatabase.SaveAssets();

        var intro = GetOrAdd<TitleIntro>(canvas);
        intro.director = director;
        EditorUtility.SetDirty(intro);

        var manager = Object.FindFirstObjectByType<TitleManager>(FindObjectsInactive.Include);
        if (manager != null)
        {
            Undo.RecordObject(manager, "Title Intro");
            manager.intro = intro;
            EditorUtility.SetDirty(manager);
        }
        else
            Debug.LogWarning("[TitleIntroBuilder] TitleManager 없음 → intro 연결 못 함");

        // 로그인 UI(TitleCanvas)가 인트로 그림 위에 그려지게
        var introCanvas = canvas.GetComponent<Canvas>();
        GameObject loginRoot = GameObject.Find("TitleCanvas");
        var loginCanvas = loginRoot != null ? loginRoot.GetComponent<Canvas>() : null;
        if (introCanvas != null && loginCanvas != null && loginCanvas.sortingOrder <= introCanvas.sortingOrder)
        {
            Undo.RecordObject(loginCanvas, "Title Intro");
            loginCanvas.sortingOrder = introCanvas.sortingOrder + 10;
        }

        // 편집 모드에서 Evaluate하면 크기 0이 씬 값에 남음 → 하지 않음 (미리보기는 Timeline 창에서)
        EditorSceneManager.MarkSceneDirty(canvas.scene);
        Selection.activeGameObject = canvas;
        Debug.Log($"[TitleIntroBuilder] 완료: {TIMELINE_PATH} ({end:0.00}초) — 씬 저장 필요. 수정은 Timeline 창에서");
    }

    static T GetOrAdd<T>(GameObject go) where T : Component
    {
        T c = go.GetComponent<T>();
        return c != null ? c : Undo.AddComponent<T>(go);
    }

    static RectTransform Child(GameObject parent, string name)
    {
        Transform t = parent.transform.Find(name);
        return t as RectTransform;
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path))
            return;
        string parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
    }

    // ---------- 애니메이션 ----------

    struct Curve
    {
        public System.Type type;
        public string prop;
        public AnimationCurve curve;
    }

    static AnimationCurve Keys(params (float t, float v)[] keys)
    {
        var c = new AnimationCurve();
        foreach (var k in keys)
            c.AddKey(new Keyframe(k.t, k.v));
        for (int i = 0; i < c.length; i++)
        {
            AnimationUtility.SetKeyLeftTangentMode(c, i, AnimationUtility.TangentMode.ClampedAuto);
            AnimationUtility.SetKeyRightTangentMode(c, i, AnimationUtility.TangentMode.ClampedAuto);
        }
        return c;
    }

    static Curve Scale(string axis, AnimationCurve c) =>
        new Curve { type = typeof(RectTransform), prop = "m_LocalScale." + axis, curve = c };

    // 슬라임: 0 → 가로로 퍼졌다가(1.18 × 0.88) 세로로 늘었다가(0.92 × 1.1) → 지금 크기 (말랑)
    static List<Curve> SlimeCurves(Vector3 s, float t0, float end)
    {
        float L = SLIME_LEN;
        AnimationCurve X(float a, float b, float c, float d) => Keys((0, 0), (t0, 0), (t0 + L * 0.5f, a), (t0 + L * 0.7f, b), (t0 + L * 0.85f, c), (t0 + L, d), (end, d));
        return new List<Curve>
        {
            Scale("x", X(s.x * 1.18f, s.x * 0.92f, s.x * 1.04f, s.x)),
            Scale("y", X(s.y * 0.88f, s.y * 1.10f, s.y * 0.97f, s.y)),
            Scale("z", Keys((0, s.z), (end, s.z))),
        };
    }

    // 용사: 0 → 1.15 → 0.95 → 지금 크기 ("짠")
    static List<Curve> PopCurves(Vector3 s, float t0, float len, float end)
    {
        AnimationCurve A(float v) => Keys((0, 0), (t0, 0), (t0 + len * 0.5f, v * 1.15f), (t0 + len * 0.75f, v * 0.95f), (t0 + len, v), (end, v));
        return new List<Curve> { Scale("x", A(s.x)), Scale("y", A(s.y)), Scale("z", Keys((0, s.z), (end, s.z))) };
    }

    // 타이틀: 1.6배·투명 → 0.92 → 1.05 → 지금 크기, 알파 0 → 지금 알파
    // 타이틀 "쾅": 3배·투명 → (가속) 0.85배 찍힘 → 1.08 → 0.97 → 지금 크기, 알파는 처음 0.06초에 다 보임
    static List<Curve> TitleCurves(Vector3 s, float alpha, bool hasImage, float t0, float end)
    {
        float hit = t0 + TITLE_IMPACT;
        AnimationCurve A(float v)
        {
            AnimationCurve c = Keys((0, 0), (t0 - 0.001f, 0), (t0, v * 3f), (t0 + TITLE_IMPACT * 0.6f, v * 1.9f), (hit, v * 0.85f),
                (hit + 0.1f, v * 1.08f), (hit + 0.2f, v * 0.97f), (hit + 0.3f, v), (end, v));
            // 떨어지는 구간(t0 → 찍힘)은 직선: 뒤 구간이 더 가팔라서 끝으로 갈수록 빨라짐
            for (int i = 1; i <= 4; i++)
            {
                if (i < 4) AnimationUtility.SetKeyRightTangentMode(c, i, AnimationUtility.TangentMode.Linear);
                if (i > 1) AnimationUtility.SetKeyLeftTangentMode(c, i, AnimationUtility.TangentMode.Linear);
            }
            AnimationUtility.SetKeyRightTangentMode(c, 0, AnimationUtility.TangentMode.Constant); // 시작 전엔 0 그대로
            AnimationUtility.SetKeyRightTangentMode(c, 1, AnimationUtility.TangentMode.Constant);
            return c;
        }
        var list = new List<Curve> { Scale("x", A(s.x)), Scale("y", A(s.y)), Scale("z", Keys((0, s.z), (end, s.z))) };
        if (hasImage)
            list.Add(new Curve { type = typeof(Image), prop = "m_Color.a", curve = Keys((0, 0), (t0, 0), (t0 + 0.06f, alpha), (end, alpha)) });
        return list;
    }

    // 찍히는 순간 들썩임: 지금 위치 기준으로 좌우·위아래 흔들렸다가 제자리 (dir = 방향·세기 배율)
    static List<Curve> ShakeCurves(Vector2 p, float hit, float end, float dir)
    {
        float k = SHAKE_PX * dir, L = SHAKE_LEN;
        AnimationCurve C(float b, float a1, float a2, float a3, float a4) =>
            Keys((0, b), (hit, b), (hit + L * 0.15f, b + a1 * k), (hit + L * 0.35f, b + a2 * k), (hit + L * 0.6f, b + a3 * k), (hit + L * 0.8f, b + a4 * k), (hit + L, b), (end, b));
        return new List<Curve>
        {
            new Curve { type = typeof(RectTransform), prop = "m_AnchoredPosition.x", curve = C(p.x, 0.6f, -0.8f, 0.4f, -0.2f) },
            new Curve { type = typeof(RectTransform), prop = "m_AnchoredPosition.y", curve = C(p.y, -1f, 0.7f, -0.4f, 0.15f) },
        };
    }

    static AnimationClip SaveClip(string name, List<Curve> curves)
    {
        string path = $"{ANIM_FOLDER}/{name}.anim";
        AssetDatabase.DeleteAsset(path);
        var clip = new AnimationClip { name = name, frameRate = 60f };
        foreach (Curve c in curves)
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", c.type, c.prop), c.curve);
        AssetDatabase.CreateAsset(clip, path);
        return clip;
    }

    static void AddSound(TimelineAsset timeline, float time, SFXType sfx)
    {
        var marker = timeline.markerTrack.CreateMarker<SoundMarker>(time);
        marker.sfx = sfx;
        marker.name = sfx.ToString();
    }

    static void AddAnimTrack(TimelineAsset timeline, PlayableDirector director, string name, RectTransform target, AnimationClip clip)
    {
        var animator = GetOrAdd<Animator>(target.gameObject);
        var track = timeline.CreateTrack<AnimationTrack>(null, name);
        TimelineClip tc = track.CreateClip(clip);
        tc.start = 0;
        tc.duration = clip.length;
        director.SetGenericBinding(track, animator);
    }
}
