using UnityEditor;
using UnityEngine;
using static EvoFxKit;

// (2026-12-22 사용자 "빅예티 가자") 빅예티(예찌 진화, IceEvolution) 이펙트 후보 → EffectMaker로 비교
//   이미 있는 것 = 눈덩이가 적에 부딪힐 때 눈송이 터짐(SnowBurst), 눈덩이를 휘감은 이펙트(→ 스킬 동안 빅예티에게도, casterAuraScale)
//   빈 곳 4군데: ① 발동(미니언 자리, 지금 = 공용 원) ② 눈덩이 등장(경로 끝, 지금 = 고리) ③ 굴러가는 동안 꼬리(지금 = 없음) ④ 출발 지점에서 부서짐(지금 = Hit)
// - 메뉴 Tools/Minion/Create Yeti Fx Candidates (EffectMaker): 3.Prefabs/Effect/Yeti 에 후보 9개
//     1~2 발동 · 3~4 등장 · 5~7 굴러가는 꼬리(반복, 탄처럼 날아가며 보기) · 8~9 부서짐
// - 메뉴 Tools/Minion/Use Yeti Fx/N
public static class YetiFxBuilder
{
    const string DIR = "Assets/3.Prefabs/Effect/Yeti";

    static readonly Color WHITE = Color.white;
    static readonly Color ICE = new Color(0.6f, 0.88f, 1f, 1f);
    static readonly Color DEEP = new Color(0.3f, 0.65f, 1f, 1f);

    public static readonly string[] NAMES =
    {
        "Cast_1_Blizzard", "Cast_2_FrostRing",
        "Spawn_3_SnowPuff", "Spawn_4_Crystal",
        "Trail_5_Powder", "Trail_6_Frost", "Trail_7_Flakes",
        "Break_8_Chunks", "Break_9_Shatter",
    };
    static EffectType TypeOf(int i) => i < 2 ? EffectType.YetiCast : i < 4 ? EffectType.YetiSpawn : i < 7 ? EffectType.YetiTrail : EffectType.YetiBreak;
    static string PathOf(int i) => $"{DIR}/{NAMES[i]}.prefab";

    static Sprite flake, shard, crystal, puff, frost;

    [MenuItem("Tools/Minion/Create Yeti Fx Candidates (EffectMaker)")]
    public static void CreateCandidates()
    {
        LoadCommon(DIR);
        flake = Load("FxSnowflake");
        shard = Load("FxIceShard");
        crystal = Load("FxIceCrystal");
        puff = Load("FxPuff");
        frost = Load("FxToonFrost");
        System.Action<Transform>[] builds = { Cast1, Cast2, Spawn3, Spawn4, Trail5, Trail6, Trail7, Break8, Break9 };
        float[] holds = { 0.7f, 0.5f, 0.7f, 0.7f, 0f, 0f, 0f, 0.8f, 0.6f };
        for (int i = 0; i < builds.Length; i++)
        {
            Save(PathOf(i), builds[i], holds[i]);
            if (holds[i] <= 0f) // 꼬리 = Stop까지 유지, 사라질 때 남은 눈이 떨어지게
            {
                GameObject root = PrefabUtility.LoadPrefabContents(PathOf(i));
                try
                {
                    var fx = root.GetComponent<FxEffect>();
                    fx.fadeIn = 0.05f;
                    fx.fadeOut = 0.4f;
                    PrefabUtility.SaveAsPrefabAsset(root, PathOf(i));
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
        }
        AssetDatabase.SaveAssets();
        ShowCandidates();
        Debug.Log($"[YetiFxBuilder] 후보 → {DIR}. EffectMaker 칸 1~2 발동 · 3~4 등장 · 5~7 꼬리 · 8~9 부서짐");
    }

    [MenuItem("Tools/Minion/Show Yeti Fx Candidates (EffectMaker)")]
    public static void ShowCandidates()
    {
        var paths = new string[NAMES.Length];
        var targets = new string[NAMES.Length];
        for (int i = 0; i < NAMES.Length; i++)
        {
            paths[i] = PathOf(i);
            targets[i] = i < 2 ? "Caster" : i < 4 ? "NearestEnemy" : i < 7 ? "Projectile" : "NearestEnemy";
        }
        SetCells(paths, targets, "빅예티 (1~2 발동 · 3~4 눈덩이 등장 · 5~7 굴러가는 꼬리 · 8~9 부서짐)", DIR, 1.4f);
    }

    // (2026-12-22 사용자 확정) 발동 1 눈보라 · 등장 3 눈 뭉게 · 꼬리 5 눈가루 · 부서짐 8 눈덩이 부서짐
    [MenuItem("Tools/Minion/Create & Apply Yeti Fx (Blizzard · SnowPuff · Powder · Chunks)")]
    public static void CreateAndApplyChosen()
    {
        CreateCandidates();
        Use(0);
        Use(2);
        Use(4);
        Use(7);
    }

    [MenuItem("Tools/Minion/Use Yeti Fx/1 Blizzard")] static void U1() => Use(0);
    [MenuItem("Tools/Minion/Use Yeti Fx/2 FrostRing")] static void U2() => Use(1);
    [MenuItem("Tools/Minion/Use Yeti Fx/3 SnowPuff")] static void U3() => Use(2);
    [MenuItem("Tools/Minion/Use Yeti Fx/4 Crystal")] static void U4() => Use(3);
    [MenuItem("Tools/Minion/Use Yeti Fx/5 Powder")] static void U5() => Use(4);
    [MenuItem("Tools/Minion/Use Yeti Fx/6 Frost")] static void U6() => Use(5);
    [MenuItem("Tools/Minion/Use Yeti Fx/7 Flakes")] static void U7() => Use(6);
    [MenuItem("Tools/Minion/Use Yeti Fx/8 Chunks")] static void U8() => Use(7);
    [MenuItem("Tools/Minion/Use Yeti Fx/9 Shatter")] static void U9() => Use(8);
    [MenuItem("Tools/Minion/Use Yeti Fx/None Cast")] static void N1() => Remove(EffectType.YetiCast);
    [MenuItem("Tools/Minion/Use Yeti Fx/None Spawn")] static void N2() => Remove(EffectType.YetiSpawn);
    [MenuItem("Tools/Minion/Use Yeti Fx/None Trail")] static void N3() => Remove(EffectType.YetiTrail);
    [MenuItem("Tools/Minion/Use Yeti Fx/None Break")] static void N4() => Remove(EffectType.YetiBreak);

    public static void Use(int i) => EvoFxKit.Use(PathOf(i), TypeOf(i));

    // 사방으로 퍼지는 그림 조각 (눈송이·얼음 조각)
    static ParticleSystem Scatter(Transform r, string name, Sprite s, Color c, int count, float speedMin, float speedMax, float sizeMin, float sizeMax, float life, float gravity, int order = 6)
    {
        var ps = NewParticles(r, name, s, c, order);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.7f, life);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speedMin, speedMax);
        main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.gravityModifier = gravity;
        Burst(ps, count);
        ConeX(ps, 180f);
        Damp(ps, 0.2f, 1f);
        Spin(ps, 4f);
        FadeColor(ps, WHITE, c);
        return ps;
    }

    #region ① 발동 1~2 (미니언 자리)
    // 1 눈보라: 미니언 둘레로 눈송이가 휘몰아치며 퍼짐 + 하늘빛 번쩍
    static void Cast1(Transform r)
    {
        Pop(r, "Flash", glow, ICE, 1.3f, 0.18f, 0.4f, 5);
        Scatter(r, "Flakes", flake, ICE, 14, 2.5f, 4f, 0.12f, 0.22f, 0.6f, 0f);
        Pop(r, "Ring", softRing, ICE, 1.8f, 0.3f, 0.2f, 4);
    }

    // 2 서리 고리: 발밑에 납작한 얼음 고리 두 겹 + 얼음 결정 반짝
    static void Cast2(Transform r)
    {
        Pop(r, "Ring", ring, ICE, 2.2f, 0.3f, 0.15f, 3, new Vector3(0f, -0.15f, 0f), new Vector3(1f, 0.45f, 1f));
        var r2 = Pop(r, "Ring2", ring, WHITE, 1.4f, 0.26f, 0.15f, 4, new Vector3(0f, -0.15f, 0f), new Vector3(1f, 0.45f, 1f));
        r2.GetComponent<FxPart>().delay = 0.06f;
        Pop(r, "Crystal", crystal, WHITE, 0.6f, 0.3f, 0.4f, 6, new Vector3(0f, 0.25f, 0f), Vector3.one);
    }
    #endregion

    #region ② 눈덩이 등장 3~4 (경로 끝)
    // 3 눈 뭉게: 눈 구름이 펑 하고 퍼짐 + 눈송이
    static void Spawn3(Transform r)
    {
        var ps = NewParticles(r, "Puff", puff, WHITE, 5);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.6f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 2f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.35f, 0.55f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        Burst(ps, 8);
        ConeX(ps, 180f);
        Damp(ps, 0.3f, 0.5f);
        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 0.6f), new Keyframe(1, 1.3f)));
        FadeColor(ps, WHITE, ICE);
        Scatter(r, "Flakes", flake, ICE, 8, 2f, 3f, 0.1f, 0.16f, 0.5f, 0f);
    }

    // 4 얼음 결정: 얼음 결정이 솟으며 번쩍 + 얼음 조각
    static void Spawn4(Transform r)
    {
        var c = Pop(r, "Crystal", crystal, WHITE, 1.2f, 0.45f, 0.3f, 6, new Vector3(0f, 0.3f, 0f), Vector3.one);
        c.GetComponent<FxPart>().moveFrom = new Vector3(0f, -0.4f, 0f);
        c.GetComponent<FxPart>().moveTime = 0.2f;
        Pop(r, "Flash", glow, ICE, 1.4f, 0.2f, 0.4f, 5);
        Scatter(r, "Shards", shard, ICE, 8, 2.5f, 3.5f, 0.1f, 0.18f, 0.5f, 1f);
    }
    #endregion

    #region ③ 굴러가는 꼬리 5~7 (반복, 눈덩이를 따라다님)
    static ParticleSystem Loop(Transform r, string name, Sprite s, Color c, float rate, float life, float sizeMin, float sizeMax, int order)
    {
        var ps = NewParticles(r, name, s, c, order);
        var main = ps.main;
        main.loop = true;
        main.duration = 1f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.7f, life);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.1f, 0.4f);
        main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.maxParticles = 120;
        var em = ps.emission;
        em.rateOverTime = rate;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.35f;
        return ps;
    }

    // 5 눈가루: 굴러간 자리에 흰 눈가루가 흩날리다 사라짐
    static void Trail5(Transform r)
    {
        var ps = Loop(r, "Powder", glow, WHITE, 45f, 0.5f, 0.12f, 0.22f, 4);
        FadeColor(ps, WHITE, ICE);
        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 1f), new Keyframe(1, 0.3f)));
    }

    // 6 서리 자국: 굴러간 바닥에 하늘색 서리가 남았다 녹음
    static void Trail6(Transform r)
    {
        var ps = Loop(r, "Frost", frost != null ? frost : softRing, ICE, 18f, 0.8f, 0.35f, 0.5f, 2);
        var main = ps.main;
        main.startSpeed = 0f;
        var rend = ps.GetComponent<ParticleSystemRenderer>();
        rend.sortingLayerName = BACK;
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(WHITE, 0f), new GradientColorKey(ICE, 1f) },
            new[] { new GradientAlphaKey(0.7f, 0f), new GradientAlphaKey(0.5f, 0.5f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        var shape = ps.shape;
        shape.radius = 0.2f;
        Loop(r, "Sparkle", spark, WHITE, 12f, 0.35f, 0.06f, 0.1f, 5);
    }

    // 7 눈송이: 굴러가며 눈송이가 튀어 흩날림
    static void Trail7(Transform r)
    {
        var ps = Loop(r, "Flakes", flake, ICE, 22f, 0.6f, 0.1f, 0.18f, 5);
        var main = ps.main;
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.4f);
        Spin(ps, 4f);
        FadeColor(ps, WHITE, ICE);
        var ps2 = Loop(r, "Powder", glow, WHITE, 20f, 0.4f, 0.1f, 0.18f, 4);
        FadeColor(ps2, WHITE, ICE);
    }
    #endregion

    #region ④ 부서짐 8~9 (출발 지점)
    // 8 눈덩이 부서짐: 흰 눈 덩어리가 사방으로 튀어 떨어짐 + 눈 구름
    static void Break8(Transform r)
    {
        Spawn3(r);
        Scatter(r, "Chunks", disc, WHITE, 10, 2.5f, 4f, 0.12f, 0.2f, 0.6f, 1.5f, 7);
    }

    // 9 얼음 산산조각: 얼음 조각이 사방으로 튐 + 번쩍
    static void Break9(Transform r)
    {
        Pop(r, "Flash", glow, ICE, 1.5f, 0.16f, 0.4f, 5);
        Scatter(r, "Shards", shard, ICE, 12, 3f, 4.5f, 0.12f, 0.22f, 0.5f, 1.2f);
        Pop(r, "Impact", impact, WHITE, 0.9f, 0.14f, 0.5f, 6);
    }
    #endregion
}
