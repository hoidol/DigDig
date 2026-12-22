using UnityEditor;
using UnityEngine;
using static EvoFxKit;

// (2026-12-22 사용자 "다음") 페블(바운스 진화, BounceEvolution) 이펙트 후보 → EffectMaker로 비교
//   이미 있는 것 = 스킬 동안 미니언에 빠른 빛 줄 초록(BounceFrenzy)
//   빈 곳 3군데: ① 발동(미니언 자리, 지금 = 없음) ② 스킬 중 돌이 맞은 자리 범위 피해(지금 = 공용 파동 초록 0.6)
//                ③ 스킬 스턴이 걸린 적(지금 = 노란 별빛 폭발 RayCritFlare)
//   주제 = 초록 기운 + 조약돌·흙먼지, 스턴 = 노란 별
// - 메뉴 Tools/Minion/Create Pebble Fx Candidates (EffectMaker): 3.Prefabs/Effect/Pebble 에 후보 9개
//     1~3 발동 · 4~6 맞은 자리(반경 1 = 크기 1) · 7~9 스턴
// - 메뉴 Tools/Minion/Use Pebble Fx/N
public static class PebbleFxBuilder
{
    const string DIR = "Assets/3.Prefabs/Effect/Pebble";

    static readonly Color WHITE = Color.white;
    static readonly Color GREEN = new Color(0.5f, 1f, 0.55f, 1f);
    static readonly Color LIME = new Color(0.8f, 1f, 0.45f, 1f);
    static readonly Color DEEP = new Color(0.25f, 0.85f, 0.4f, 1f);
    static readonly Color YELLOW = new Color(1f, 0.92f, 0.35f, 1f);

    // (2026-12-22 사용자 "1번 쓰고 맞은 자리 다시 만들자, 스킬 스턴은 일반 스턴으로") 발동 1~3 그대로, 맞은 자리 = 새 후보 6개(4~9), 스턴 전용 이펙트 없음
    public static readonly string[] NAMES =
    {
        "Cast_1_GreenBurst", "Cast_2_Pebbles", "Cast_3_Hop",
        "Hit_1_Crater", "Hit_2_Stomp", "Hit_3_Pow",
        "Hit_4_Ripple", "Hit_5_Shatter", "Hit_6_DustPuff",
    };
    static EffectType TypeOf(int i) => i < 3 ? EffectType.PebbleCast : EffectType.PebbleSplash;
    static string PathOf(int i) => $"{DIR}/{NAMES[i]}.prefab";

    static Sprite rock, dust, ray, crack, cloud, spike, splat;
    static readonly string[] OLD = { "Splash_4_Shockwave", "Splash_5_RockBurst", "Splash_6_GreenSpray", "Stun_7_Stars", "Stun_8_Bonk", "Stun_9_StarRing" };

    [MenuItem("Tools/Minion/Create Pebble Fx Candidates (EffectMaker)")]
    public static void CreateCandidates()
    {
        LoadCommon(DIR);
        rock = Load("FxRockChunk");
        dust = Load("FxToonDust");
        ray = Load("FxRay");
        crack = Load("FxCrack");
        cloud = Load("FxToonCloud");
        spike = Load("FxRockSpike");
        splat = Load("FxSplat");
        foreach (string o in OLD)
            AssetDatabase.DeleteAsset($"{DIR}/{o}.prefab");
        System.Action<Transform>[] builds = { Cast1, Cast2, Cast3, Hit1, Hit2, Hit3, Hit4, Hit5, Hit6 };
        float[] holds = { 0.6f, 0.7f, 0.6f, 0.7f, 0.6f, 0.45f, 0.6f, 0.6f, 0.6f };
        for (int i = 0; i < builds.Length; i++)
            Save(PathOf(i), builds[i], holds[i]);
        AssetDatabase.SaveAssets();
        ShowCandidates();
        Debug.Log($"[PebbleFxBuilder] 후보 → {DIR}. EffectMaker 칸 1~6 = 돌이 맞은 자리 새 후보");
    }

    // 칸 1~6 = 맞은 자리 새 후보 (발동은 1번 확정이라 뺌)
    [MenuItem("Tools/Minion/Show Pebble Fx Candidates (EffectMaker)")]
    public static void ShowCandidates()
    {
        var paths = new string[6];
        var targets = new string[6];
        for (int i = 0; i < 6; i++)
        {
            paths[i] = PathOf(i + 3);
            targets[i] = "NearestEnemy";
        }
        SetCells(paths, targets, "페블 · 스킬 중 돌이 맞은 자리 범위 피해 (1~6, 반경 1 = 크기 1)", DIR, 1.2f);
    }

    // (2026-12-22 사용자 확정) 발동 1 초록 기운 · 맞은 자리 1 움푹 패임
    [MenuItem("Tools/Minion/Create & Apply Pebble Fx (GreenBurst · Crater)")]
    public static void CreateAndApplyChosen()
    {
        CreateCandidates();
        Use(0);
        Use(3);
    }

    [MenuItem("Tools/Minion/Use Pebble Fx/Cast 1 GreenBurst")] static void U1() => Use(0);
    [MenuItem("Tools/Minion/Use Pebble Fx/Cast 2 Pebbles")] static void U2() => Use(1);
    [MenuItem("Tools/Minion/Use Pebble Fx/Cast 3 Hop")] static void U3() => Use(2);
    [MenuItem("Tools/Minion/Use Pebble Fx/Hit 1 Crater")] static void H1() => Use(3);
    [MenuItem("Tools/Minion/Use Pebble Fx/Hit 2 Stomp")] static void H2() => Use(4);
    [MenuItem("Tools/Minion/Use Pebble Fx/Hit 3 Pow")] static void H3() => Use(5);
    [MenuItem("Tools/Minion/Use Pebble Fx/Hit 4 Ripple")] static void H4() => Use(6);
    [MenuItem("Tools/Minion/Use Pebble Fx/Hit 5 Shatter")] static void H5() => Use(7);
    [MenuItem("Tools/Minion/Use Pebble Fx/Hit 6 DustPuff")] static void H6() => Use(8);
    [MenuItem("Tools/Minion/Use Pebble Fx/None Cast")] static void N1() => Remove(EffectType.PebbleCast);
    [MenuItem("Tools/Minion/Use Pebble Fx/None Splash")] static void N2() => Remove(EffectType.PebbleSplash);

    public static void Use(int i) => EvoFxKit.Use(PathOf(i), TypeOf(i));

    static ParticleSystem Scatter(Transform r, string name, Sprite s, Color from, Color to, int count, float speedMin, float speedMax, float sizeMin, float sizeMax, float life, float gravity, int order = 6)
    {
        var ps = NewParticles(r, name, s, from, order);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.7f, life);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speedMin, speedMax);
        main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.gravityModifier = gravity;
        Burst(ps, count);
        ConeX(ps, 180f);
        Damp(ps, 0.25f, 1f);
        FadeColor(ps, from, to);
        return ps;
    }

    #region ① 발동 1~3 (미니언 자리)
    // 1 초록 기운: 초록 빛이 번쩍 + 고리 두 겹 + 빛줄기
    static void Cast1(Transform r)
    {
        Pop(r, "Flash", glow, GREEN, 1.4f, 0.22f, 0.4f, 5);
        Pop(r, "Ring", softRing, LIME, 1.8f, 0.35f, 0.2f, 4);
        var r2 = Pop(r, "Ring2", ring, GREEN, 1.2f, 0.3f, 0.2f, 4);
        r2.GetComponent<FxPart>().delay = 0.08f;
        var rays = Scatter(r, "Rays", ray != null ? ray : spark, WHITE, GREEN, 8, 3f, 4f, 0.25f, 0.35f, 0.3f, 0f, 3);
        Stretch(rays, 0.08f, 1.5f);
    }

    // 2 조약돌: 둘레로 조약돌이 튀어 오르며 떨어짐 + 초록 고리
    static void Cast2(Transform r)
    {
        Pop(r, "Flash", glow, GREEN, 1.1f, 0.2f, 0.4f, 5);
        var ps = Scatter(r, "Pebbles", rock, WHITE, WHITE, 8, 2.5f, 3.5f, 0.14f, 0.22f, 0.6f, 1.5f);
        Spin(ps, 6f);
        Pop(r, "Ring", softRing, GREEN, 1.7f, 0.35f, 0.2f, 4, new Vector3(0f, -0.15f, 0f), new Vector3(1f, 0.5f, 1f));
    }

    // 3 깡충: 발밑 흙먼지 + 납작 고리 + 위로 솟는 초록 알갱이
    static void Cast3(Transform r)
    {
        Pop(r, "Ring", ring, LIME, 1.8f, 0.3f, 0.2f, 3, new Vector3(0f, -0.2f, 0f), new Vector3(1f, 0.4f, 1f));
        var d = Scatter(r, "Dust", dust, WHITE, WHITE, 6, 1.2f, 2f, 0.25f, 0.4f, 0.45f, 0f, 2);
        d.transform.localPosition = new Vector3(0f, -0.2f, 0f);
        var up = Scatter(r, "Up", glow, WHITE, GREEN, 10, 1.5f, 3f, 0.1f, 0.18f, 0.5f, -0.8f, 5);
        var shape = up.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.4f;
        shape.rotation = Vector3.zero;
        shape.arc = 360f;
        var vel = up.velocityOverLifetime;
        vel.enabled = true;
        vel.y = 1.5f;
    }
    #endregion

    #region ② 돌이 맞은 자리 (새 후보 1~6, 반경 1 = 크기 1 → 지름 2)
    static SpriteRenderer Floor(Transform r, string name, Sprite s, Color c, float size, float time, float from, int order)
    {
        var sr = Pop(r, name, s, c, size, time, from, order, new Vector3(0f, -0.1f, 0f), new Vector3(1f, 0.5f, 1f));
        sr.sortingLayerName = BACK;
        sr.GetComponent<FxPart>().fadeFrom = 0.5f;
        return sr;
    }

    // 1 움푹 패임: 땅이 갈라지며 초록 빛이 새어 나옴 + 조약돌 파편 + 흙먼지
    static void Hit1(Transform r)
    {
        Floor(r, "Crack", crack, new Color(0.22f, 0.14f, 0.08f, 1f), 2f, 0.6f, 0.6f, 3); // (2026-12-22) 갈라짐 진하게, 초록 빛 위로
        Floor(r, "Glow", glow, GREEN, 1.6f, 0.4f, 0.5f, 2);
        Pop(r, "Impact", impact, WHITE, 0.8f, 0.15f, 0.5f, 6);
        var ps = Scatter(r, "Rocks", rock, WHITE, WHITE, 7, 2.5f, 3.5f, 0.12f, 0.18f, 0.5f, 1.6f);
        Spin(ps, 6f);
        var d = Scatter(r, "Dust", dust, WHITE, WHITE, 5, 1f, 1.6f, 0.3f, 0.45f, 0.5f, 0f, 3);
        d.transform.localPosition = new Vector3(0f, -0.1f, 0f);
    }

    // 2 쿵: 바닥으로 납작하게 흙먼지 고리가 퍼짐 + 초록 테두리
    static void Hit2(Transform r)
    {
        Floor(r, "Wave", softRing, GREEN, 2.1f, 0.35f, 0.2f, 2);
        var ps = NewParticles(r, "DustRing", dust, WHITE, 4);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.55f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(2.5f, 3f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.3f, 0.45f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        Burst(ps, 14);
        ConeX(ps, 180f);
        Damp(ps, 0.35f, 0.6f);
        ps.transform.localScale = new Vector3(1f, 0.5f, 1f); // 바닥으로 납작
        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 0.6f), new Keyframe(1, 1.2f)));
        Pop(r, "Flash", glow, LIME, 0.9f, 0.18f, 0.4f, 5);
    }

    // 3 퍽: 만화풍 별 모양 충격 초록 + 흰 섬광 + 짧고 날카로운 빛줄기
    static void Hit3(Transform r)
    {
        Pop(r, "Splat", splat, GREEN, 1.5f, 0.22f, 0.5f, 4);
        Pop(r, "Impact", impact, WHITE, 1.1f, 0.15f, 0.5f, 6);
        var rays = Scatter(r, "Rays", ray != null ? ray : spark, WHITE, LIME, 8, 4f, 5.5f, 0.25f, 0.35f, 0.22f, 0f, 5);
        Stretch(rays, 0.07f, 1.5f);
    }

    // 4 물결: 초록 물결 고리가 두세 번 이어서 퍼짐 (바닥)
    static void Hit4(Transform r)
    {
        for (int i = 0; i < 3; i++)
        {
            var w = Floor(r, "Ripple" + i, ring, i == 0 ? LIME : GREEN, 2f - i * 0.35f, 0.45f, 0.1f, 2);
            w.GetComponent<FxPart>().delay = i * 0.1f;
        }
        Pop(r, "Flash", glow, GREEN, 1f, 0.2f, 0.4f, 5);
        Scatter(r, "Drops", glow, WHITE, GREEN, 8, 2f, 3f, 0.08f, 0.14f, 0.45f, 1.2f);
    }

    // 5 돌 깨짐: 큰 돌이 깨지며 뾰족한 돌 조각이 사방으로 + 초록 충격파
    static void Hit5(Transform r)
    {
        var big = Pop(r, "Rock", rock, WHITE, 0.55f, 0.15f, 1.3f, 6);
        big.GetComponent<FxPart>().endScale = 1.2f;
        var ps = Scatter(r, "Shards", spike, WHITE, WHITE, 8, 3.5f, 5f, 0.12f, 0.2f, 0.45f, 1.4f, 7);
        Spin(ps, 8f);
        Pop(r, "Wave", ring, GREEN, 2f, 0.3f, 0.15f, 4);
        Pop(r, "Flash", glow, LIME, 1.1f, 0.18f, 0.4f, 5);
    }

    // 6 흙구름: 뭉게뭉게 흙구름(초록빛 섞임)이 둥글게 퍼짐 + 조약돌
    static void Hit6(Transform r)
    {
        var ps = Scatter(r, "Cloud", cloud, new Color(0.85f, 1f, 0.8f, 1f), new Color(0.55f, 0.85f, 0.5f, 1f), 9, 1.8f, 2.6f, 0.4f, 0.6f, 0.55f, 0f, 4);
        Damp(ps, 0.35f, 0.6f);
        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 0.5f), new Keyframe(1, 1.2f)));
        var rk = Scatter(r, "Rocks", rock, WHITE, WHITE, 5, 2f, 3f, 0.1f, 0.16f, 0.5f, 1.5f, 6);
        Spin(rk, 6f);
    }
    #endregion
}
