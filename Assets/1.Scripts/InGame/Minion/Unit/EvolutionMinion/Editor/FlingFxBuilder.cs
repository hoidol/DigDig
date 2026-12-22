using System.IO;
using UnityEditor;
using UnityEngine;
using static EvoFxKit;

// (2026-12-22 사용자 "snap 이펙트") 플링(스냅 진화, SnapEvolution) 이펙트 후보 → EffectMaker로 비교
//   플링 = 발동 스킬: 타겟이 있는 경로 위에 덩굴(길이 4, 15초) → 닿은 적 속박
//   이미 있는 것 = 넝쿨 그림(SnapVine 프리팹), 속박된 적 표시(RootVineEffect)
//   빈 곳 3군데: ① 발동(미니언 몸통, 지금 = 공용 파동 초록) ② 덩굴이 생기는 순간(덩굴 가운데, 지금 = 없음)
//                ③ 덩굴이 있는 동안 계속(덩굴 가운데, 지금 = 없음, 덩굴이 사라지면 Stop)
//   ②③ = +x = 길 방향, 길이 4 = 크기 1 (가로 -2 ~ 2, 판정 폭 0.8). 위로 솟는 가시는 FxKeepUpright로 늘 화면 위쪽
// (2026-12-22 사용자 "툰 느낌 빼고 다른 미니언들 참고해서, 공격하는 느낌은 나게")
//   다른 진화형(피스트·시즈·랜스 등)처럼 흰 그림(빛·고리·광선·호·불티)에 색을 칠해 빠르게 터지는 구성. 주제 = 초록 가시 찌르기 · 덩굴 채찍 · 덫 닫힘
// - 메뉴 Tools/Minion/Create Fling Fx Candidates (EffectMaker): 3.Prefabs/Effect/Fling 에 후보 9개
//     1~3 발동 · 4~6 덩굴 생김 · 7~9 덩굴 유지 중
// - 메뉴 Tools/Minion/Use Fling Fx/N
public static class FlingFxBuilder
{
    const string DIR = "Assets/3.Prefabs/Effect/Fling";
    const float HALF = 2f;      // 덩굴 길이 4의 절반
    const float WIDTH = 0.8f;   // 덩굴 판정 폭

    static readonly Color WHITE = Color.white;
    static readonly Color GREEN = new Color(0.45f, 0.9f, 0.35f, 1f);
    static readonly Color LIME = new Color(0.8f, 1f, 0.4f, 1f);
    static readonly Color DEEP = new Color(0.2f, 0.6f, 0.2f, 1f);
    static readonly Color VENOM = new Color(0.3f, 0.65f, 0.2f, 0.5f);

    public static readonly string[] NAMES =
    {
        "Cast_1_ThornBurst", "Cast_2_VineLash", "Cast_3_Snap",
        "Sprout_4_ThornEruption", "Sprout_5_Shockline", "Sprout_6_LashSweep",
        "Field_7_ThornPrick", "Field_8_Sparks", "Field_9_Venom",
    };
    static EffectType TypeOf(int i) => i < 3 ? EffectType.FlingCast : i < 6 ? EffectType.FlingSprout : EffectType.FlingField;
    static string PathOf(int i) => $"{DIR}/{NAMES[i]}.prefab";

    static Sprite ray, arc, rock;

    [MenuItem("Tools/Minion/Create Fling Fx Candidates (EffectMaker)")]
    public static void CreateCandidates()
    {
        LoadCommon(DIR);
        ray = Load("FxRay");        // 세로 광선 (가는 가시·할퀸 줄)
        arc = Load("ImmuneArc");    // 꼬리가 흐려지는 호 두 개 (채찍이 휘두른 자국)
        rock = Load("FxRockChunk");
        foreach (string f in Directory.GetFiles(DIR, "*.prefab")) // 이름 바뀐 예전 후보 정리
            AssetDatabase.DeleteAsset(f.Replace('\\', '/'));
        System.Action<Transform>[] builds = { Cast1, Cast2, Cast3, Sprout4, Sprout5, Sprout6, Field7, Field8, Field9 };
        float[] holds = { 0.45f, 0.4f, 0.5f, 0.6f, 0.5f, 0.55f, 0f, 0f, 0f };
        for (int i = 0; i < builds.Length; i++)
        {
            Save(PathOf(i), builds[i], holds[i]);
            if (holds[i] <= 0f) // 덩굴 유지 = Stop까지
            {
                GameObject root = PrefabUtility.LoadPrefabContents(PathOf(i));
                try
                {
                    var fx = root.GetComponent<FxEffect>();
                    fx.fadeIn = 0.2f;
                    fx.fadeOut = 0.4f;
                    PrefabUtility.SaveAsPrefabAsset(root, PathOf(i));
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
        }
        AssetDatabase.SaveAssets();
        ShowCandidates();
        Debug.Log($"[FlingFxBuilder] 후보 → {DIR}. EffectMaker 칸 1~3 발동 · 4~6 덩굴 생김 · 7~9 덩굴 유지 중 (가로 = 길 방향, 길이 4)");
    }

    [MenuItem("Tools/Minion/Show Fling Fx Candidates (EffectMaker)")]
    public static void ShowCandidates()
    {
        var paths = new string[NAMES.Length];
        var targets = new string[NAMES.Length];
        for (int i = 0; i < NAMES.Length; i++)
        {
            paths[i] = PathOf(i);
            targets[i] = i < 3 ? "Caster" : "NearestEnemy";
        }
        SetCells(paths, targets, "플링 (1~3 발동 · 4~6 덩굴 생김 · 7~9 덩굴 유지 중, 가로 = 길 방향 길이 4)", DIR, 1.3f);
    }

    // (2026-12-22 사용자 확정) 발동 1 가시 폭발 · 덩굴 생김 4 가시 분출 · 덩굴 유지 중 8 초록 불티
    [MenuItem("Tools/Minion/Create & Apply Fling Fx (ThornBurst · ThornEruption · Sparks)")]
    public static void CreateAndApplyChosen()
    {
        CreateCandidates();
        Use(0);
        Use(3);
        Use(7);
    }

    [MenuItem("Tools/Minion/Use Fling Fx/1 ThornBurst")] static void U1() => Use(0);
    [MenuItem("Tools/Minion/Use Fling Fx/2 VineLash")] static void U2() => Use(1);
    [MenuItem("Tools/Minion/Use Fling Fx/3 Snap")] static void U3() => Use(2);
    [MenuItem("Tools/Minion/Use Fling Fx/4 ThornEruption")] static void U4() => Use(3);
    [MenuItem("Tools/Minion/Use Fling Fx/5 Shockline")] static void U5() => Use(4);
    [MenuItem("Tools/Minion/Use Fling Fx/6 LashSweep")] static void U6() => Use(5);
    [MenuItem("Tools/Minion/Use Fling Fx/7 ThornPrick")] static void U7() => Use(6);
    [MenuItem("Tools/Minion/Use Fling Fx/8 Sparks")] static void U8() => Use(7);
    [MenuItem("Tools/Minion/Use Fling Fx/9 Venom")] static void U9() => Use(8);
    [MenuItem("Tools/Minion/Use Fling Fx/None Cast")] static void N1() => Remove(EffectType.FlingCast);
    [MenuItem("Tools/Minion/Use Fling Fx/None Sprout")] static void N2() => Remove(EffectType.FlingSprout);
    [MenuItem("Tools/Minion/Use Fling Fx/None Field")] static void N3() => Remove(EffectType.FlingField);

    public static void Use(int i) => EvoFxKit.Use(PathOf(i), TypeOf(i));

    #region 부품
    static ParticleSystem Spray(Transform r, string name, Sprite s, Color from, Color to, int count, float speedMin, float speedMax, float sizeMin, float sizeMax, float life, float arcDeg, float gravity = 0f, int order = 6, float delay = 0f)
    {
        var ps = NewParticles(r, name, s, from, order);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.7f, life);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speedMin, speedMax);
        main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.gravityModifier = gravity;
        Burst(ps, count, delay);
        ConeX(ps, arcDeg);
        Damp(ps, 0.3f, 0.8f);
        FadeColor(ps, from, to);
        return ps;
    }

    // 가시 한 줄기: 밑동(at)에서 angle 방향으로 길이 len만큼 찌름 (가는 광선 + 흰 심)
    //   upright = 화면 기준 angle (가로 길) / verticalAngle = 세로 길일 때 이펙트 기준 각도 (null = 세로여도 화면 기준)
    static void Thorn(Transform r, string name, Vector3 at, float angle, float len, float width, float time, float delay, int order, bool upright = false, float? verticalAngle = null)
    {
        var holder = new GameObject(name).transform;
        holder.SetParent(r, false);
        holder.localPosition = at;
        holder.localRotation = Quaternion.Euler(0f, 0f, angle - 90f); // 위(+y) = angle 방향
        if (upright)
        {
            var keep = holder.gameObject.AddComponent<FxKeepUpright>();
            keep.angle = angle - 90f;
            keep.useLocalWhenVertical = verticalAngle.HasValue;
            keep.verticalLocalAngle = (verticalAngle ?? 0f) - 90f;
        }
        var outer = Pop(holder, "Ray", ray, GREEN, len, time, 0.2f, order, new Vector3(0f, len * 0.5f, 0f), new Vector3(width, 1f, 1f));
        var core = Pop(holder, "Core", ray, LIME, len * 0.85f, time, 0.2f, order + 1, new Vector3(0f, len * 0.45f, 0f), new Vector3(width * 0.4f, 1f, 1f));
        foreach (var sr in new[] { outer, core })
        {
            var p = sr.GetComponent<FxPart>();
            p.delay = delay;
            p.fadeFrom = 0.45f;
            p.moveFrom = new Vector3(0f, -len * 0.4f, 0f); // 밑에서 확 찌르고 올라옴
            p.moveTime = time * 0.25f;
        }
    }

    // 채찍 자국: 꼬리가 흐려지는 호가 휙 돌며 사라짐
    static SpriteRenderer Lash(Transform r, string name, Vector3 at, float size, float angle, float spin, float time, float delay, Color c, int order)
    {
        var sr = Pop(r, name, arc, c, size, time, 0.75f, order, at, Vector3.one);
        sr.transform.localRotation = Quaternion.Euler(0f, 0f, angle);
        var p = sr.GetComponent<FxPart>();
        p.delay = delay;
        p.spinSpeed = spin;
        p.fadeFrom = 0.35f;
        return sr;
    }

    // 맞은 자리: 흰 번쩍 + 초록 충격 + 고리
    static void Hit(Transform r, string name, Vector3 at, float size, float delay, int order)
    {
        foreach (var sr in new[]
        {
            Pop(r, name + "Flash", glow, WHITE, size * 0.7f, 0.12f, 0.4f, order + 1, at, Vector3.one),
            Pop(r, name + "Impact", impact, LIME, size, 0.2f, 0.5f, order, at, Vector3.one),
            Pop(r, name + "Ring", ring, GREEN, size * 1.2f, 0.25f, 0.3f, order - 1, at, Vector3.one),
        })
            sr.GetComponent<FxPart>().delay = delay;
    }

    static ParticleSystem Streaks(Transform r, string name, int count, float speed, float size, float life, float arcDeg, float delay = 0f, int order = 8)
    {
        var ps = Spray(r, name, spark, LIME, GREEN, count, speed * 0.6f, speed, size * 0.7f, size, life, arcDeg, 0.5f, order, delay);
        Stretch(ps, 0.06f, 1.4f);
        return ps;
    }

    // 덩굴 줄(가로 4 × 폭 0.8) 안에서 나오게. 상자는 z로 쏘므로 처음 속도 0 → 움직임은 Drift로
    static void AlongVine(ParticleSystem ps, float widthMul = 1f)
    {
        var main = ps.main;
        main.startSpeed = 0f;
        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(HALF * 2f, WIDTH * widthMul, 0f);
        shape.rotation = Vector3.zero;
    }

    // 화면 기준 속도 (y+ = 화면 위, 길 방향과 상관없이)
    static void Drift(ParticleSystem ps, float xMin, float xMax, float yMin, float yMax)
    {
        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.World;
        vel.x = new ParticleSystem.MinMaxCurve(xMin, xMax);
        vel.y = new ParticleSystem.MinMaxCurve(yMin, yMax);
        vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
    }

    // 계속 반복 방출 (Stop까지), 덩굴 줄 안에서
    static ParticleSystem Loop(Transform r, string name, Sprite s, Color from, Color to, float rate, float life, float sizeMin, float sizeMax, int order)
    {
        var ps = NewParticles(r, name, s, from, order);
        var main = ps.main;
        main.loop = true;
        main.duration = 1f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.7f, life);
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
        main.maxParticles = 120;
        var em = ps.emission;
        em.rateOverTime = rate;
        AlongVine(ps);
        FadeColor(ps, from, to);
        return ps;
    }

    // 세로로 긴 파티클 (가시가 위로 쏙)
    static void Tall(ParticleSystem ps, float wMin, float wMax, float hMin, float hMax)
    {
        var main = ps.main;
        main.startSize3D = true;
        main.startSizeX = new ParticleSystem.MinMaxCurve(wMin, wMax);
        main.startSizeY = new ParticleSystem.MinMaxCurve(hMin, hMax);
        main.startSizeZ = 1f;
    }

    static FxPart Hold(Transform r, string name, Sprite s, Color c, Vector3 shape, int order, float alphaPulse, float pulseSpeed, bool back)
    {
        var sr = Pop(r, name, s, c, 1f, 0f, 1f, order, Vector3.zero, shape);
        if (back)
            sr.sortingLayerName = BACK;
        var p = sr.GetComponent<FxPart>();
        p.alphaPulse = alphaPulse;
        p.pulseSpeed = pulseSpeed;
        return p;
    }

    static Vector3 VineSpot(int i, int count, float yJitter) =>
        new Vector3(Mathf.Lerp(-HALF * 0.9f, HALF * 0.9f, count > 1 ? i / (float)(count - 1) : 0.5f), (i % 2 == 0 ? 1f : -1f) * yJitter, 0f);
    #endregion

    #region ① 발동 1~3 (미니언 몸통)
    // 1 가시 폭발: 초록 가시 8줄기가 사방으로 확 찌르고 번쩍 + 고리 + 불티
    static void Cast1(Transform r)
    {
        for (int i = 0; i < 8; i++)
            Thorn(r, "Thorn" + i, Vector3.zero, i * 45f + 22.5f, i % 2 == 0 ? 1f : 0.75f, 0.22f, 0.35f, 0f, 6);
        Pop(r, "Flash", glow, LIME, 1.2f, 0.18f, 0.4f, 5);
        Pop(r, "Ring", ring, GREEN, 2f, 0.3f, 0.25f, 4);
        Streaks(r, "Sparks", 10, 5f, 0.12f, 0.3f, 180f);
    }

    // 2 덩굴 채찍: 초록 채찍 자국 두 번이 엇갈려 휙휙 + 맞은 듯 번쩍 + 불티
    static void Cast2(Transform r)
    {
        Lash(r, "LashA", Vector3.zero, 1.6f, 20f, -540f, 0.3f, 0f, GREEN, 6);
        Lash(r, "LashB", Vector3.zero, 1.4f, 160f, 540f, 0.3f, 0.06f, LIME, 7);
        Hit(r, "Hit", Vector3.zero, 1f, 0.08f, 6);
        Streaks(r, "Sparks", 10, 5f, 0.12f, 0.28f, 180f, 0.08f);
    }

    // 3 덫 닫힘: 위아래 초록 고리 반쪽이 가운데로 탁 닫히고 → 충격 + 불티
    static void Cast3(Transform r)
    {
        const float SNAP = 0.1f;
        for (int k = 0; k < 2; k++)
        {
            float sign = k == 0 ? 1f : -1f;
            var j = Pop(r, k == 0 ? "JawTop" : "JawBottom", softRing, GREEN, 1.3f, 0.35f, 1f, 6, new Vector3(0f, sign * 0.2f, 0f), new Vector3(1f, 0.55f, 1f));
            var p = j.GetComponent<FxPart>();
            p.moveFrom = new Vector3(0f, sign * 0.5f, 0f);
            p.moveTime = SNAP;
            p.fadeFrom = 0.5f;
        }
        Hit(r, "Hit", Vector3.zero, 1.2f, SNAP, 7);
        Streaks(r, "Sparks", 12, 6f, 0.13f, 0.3f, 180f, SNAP);
    }
    #endregion

    #region ② 덩굴 생김 4~6 (덩굴 가운데, +x = 길 방향, 가로 4)
    // 4 가시 분출: 가운데부터 양끝으로 가시가 땅을 뚫고 찌름 + 돌 조각 + 불티
    //   가로 길 = 화면 위로 / 세로 길 = 길 양옆 바깥으로 번갈아 (밑동이 길 가운데 양옆 ±0.12에 번갈아 있음)
    static void Sprout4(Transform r)
    {
        const int N = 9;
        for (int i = 0; i < N; i++)
        {
            float side = i % 2 == 0 ? 1f : -1f;
            Vector3 p = VineSpot(i, N, 0.12f);
            float tilt = side * 12f;
            Thorn(r, "Thorn" + i, p, 90f + tilt, i % 3 == 1 ? 0.85f : 0.6f, 0.26f, 0.45f, Mathf.Abs(p.x) * 0.05f, 6,
                upright: true, verticalAngle: (side > 0f ? 90f : -90f) + tilt);
        }
        var line = Pop(r, "Line", glow, GREEN, 1f, 0.3f, 0.6f, 4, Vector3.zero, new Vector3(HALF * 2.2f, 0.6f, 1f));
        line.sortingLayerName = BACK;
        var rocks = Spray(r, "Rocks", rock, WHITE, WHITE, 10, 0f, 0f, 0.1f, 0.16f, 0.5f, 180f, 2.5f, 5);
        AlongVine(rocks, 0.5f);
        Drift(rocks, -1f, 1f, 2f, 3.2f);
        var s = Streaks(r, "Sparks", 10, 0f, 0.12f, 0.35f, 180f);
        AlongVine(s, 0.5f);
        Drift(s, -0.3f, 0.3f, 2.5f, 4f);
    }

    // 5 충격선: 덩굴 줄이 흰빛으로 확 번쩍이며 초록 충격이 퍼짐 + 세 군데 충격 + 불티
    static void Sprout5(Transform r)
    {
        Pop(r, "Core", glow, WHITE, 1f, 0.15f, 0.3f, 7, Vector3.zero, new Vector3(HALF * 2.1f, 0.25f, 1f));
        Pop(r, "Band", glow, LIME, 1f, 0.3f, 0.2f, 6, Vector3.zero, new Vector3(HALF * 2.3f, 0.8f, 1f));
        var w = Pop(r, "Wave", softRing, GREEN, 1f, 0.35f, 0.5f, 5, Vector3.zero, new Vector3(HALF * 2.5f, 1.4f, 1f));
        w.GetComponent<FxPart>().fadeFrom = 0.2f;
        for (int i = 0; i < 3; i++)
            Hit(r, "Hit" + i, new Vector3((i - 1) * 1.3f, 0f, 0f), 0.6f, i == 1 ? 0f : 0.05f, 8);
        var s = Streaks(r, "Sparks", 16, 0f, 0.12f, 0.3f, 180f);
        AlongVine(s, 0.3f);
        Drift(s, -1f, 1f, -2.5f, 2.5f);
    }

    // 6 채찍 휩쓸기: 채찍 자국이 길을 따라 한쪽 끝에서 반대쪽까지 휙휙휙 + 맞은 자리마다 번쩍
    static void Sprout6(Transform r)
    {
        float[] xs = { -1.3f, 0f, 1.3f };
        for (int i = 0; i < 3; i++)
        {
            float delay = i * 0.07f;
            Lash(r, "Lash" + i, new Vector3(xs[i], 0f, 0f), 1.3f, i * 60f, i % 2 == 0 ? -600f : 600f, 0.28f, delay, i == 1 ? LIME : GREEN, 7);
            Hit(r, "Hit" + i, new Vector3(xs[i], 0f, 0f), 0.6f, delay + 0.05f, 8);
        }
        var s = Streaks(r, "Sparks", 14, 0f, 0.12f, 0.3f, 180f, 0.05f);
        AlongVine(s, 0.5f);
        Drift(s, -3f, 3f, -1f, 2f);
    }
    #endregion

    #region ③ 덩굴 유지 중 7~9 (Stop까지, 덩굴 가운데, +x = 길 방향, 가로 4)
    // 7 가시 찌르기: 덩굴 여기저기서 가는 가시가 위로 쏙쏙 찌름 + 연두 불티 + 발밑 옅은 초록 빛
    static void Field7(Transform r)
    {
        var t = Loop(r, "Thorns", ray, LIME, GREEN, 8f, 0.3f, 1f, 1f, 6);
        Tall(t, 0.12f, 0.16f, 0.5f, 0.75f);
        var sol = t.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.2f), new Keyframe(0.25f, 1f), new Keyframe(1f, 0.8f)));
        Drift(t, 0f, 0f, 0.6f, 1f);
        var s = Loop(r, "Sparks", spark, LIME, GREEN, 5f, 0.35f, 0.08f, 0.12f, 7);
        Drift(s, -0.4f, 0.4f, 1.5f, 2.5f);
        Stretch(s, 0.06f, 1.3f);
        Hold(r, "Under", glow, new Color(0.45f, 0.9f, 0.35f, 0.35f), new Vector3(HALF * 2.2f, 0.9f, 1f), 1, 0.3f, 4f, true);
    }

    // 8 초록 불티: 덩굴 위로 연두 불티가 계속 튀어 오르고 반짝 + 발밑 초록 빛 맥박
    static void Field8(Transform r)
    {
        var s = Loop(r, "Sparks", spark, LIME, GREEN, 12f, 0.5f, 0.08f, 0.13f, 7);
        Drift(s, -0.5f, 0.5f, 1.2f, 2.4f);
        Stretch(s, 0.06f, 1.3f);
        var g = Loop(r, "Glints", gleam, WHITE, LIME, 3f, 0.4f, 0.2f, 0.3f, 8);
        var sol = g.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.2f), new Keyframe(0.3f, 1f), new Keyframe(1f, 0f)));
        Hold(r, "Under", glow, new Color(0.45f, 0.9f, 0.35f, 0.45f), new Vector3(HALF * 2.2f, 1f, 1f), 1, 0.5f, 6f, true);
    }

    // 9 독기: 어두운 초록 기운이 덩굴 위에 깔려 꿈틀대고 독 거품이 피어오름 + 가끔 가시 찌름
    static void Field9(Transform r)
    {
        Hold(r, "Venom", disc, VENOM, new Vector3(HALF * 2.2f, 1.1f, 1f), 1, 0.35f, 3f, true);
        Hold(r, "Edge", glow, new Color(0.6f, 1f, 0.35f, 0.35f), new Vector3(HALF * 2.4f, 1.2f, 1f), 2, 0.5f, 5f, true);
        var b = Loop(r, "Bubbles", softRing, LIME, DEEP, 6f, 0.8f, 0.12f, 0.22f, 6);
        Drift(b, -0.1f, 0.1f, 0.4f, 0.8f);
        var sol = b.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.3f), new Keyframe(1f, 1.2f)));
        var t = Loop(r, "Thorns", ray, LIME, GREEN, 2.5f, 0.3f, 1f, 1f, 7);
        Tall(t, 0.12f, 0.15f, 0.55f, 0.7f);
        Drift(t, 0f, 0f, 0.6f, 1f);
    }
    #endregion
}
