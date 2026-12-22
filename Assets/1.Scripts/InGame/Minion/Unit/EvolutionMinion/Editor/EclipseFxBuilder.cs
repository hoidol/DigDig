using UnityEditor;
using UnityEngine;
using static EvoFxKit;

// (2026-12-22 사용자 "이클립스로 가자") 이클립스(오빗 진화, OrbitEvolution) 이펙트 후보 → EffectMaker로 비교
//   빈 곳 3군데: ① 발동(미니언 자리, 지금 = 공용 원 두 개) ② 스킬 중 회전체가 닿은 곳 범위 피해(지금 = 공용 보라 폭발)
//                ③ 스킬 중 회전체마다 따라다님(지금 = 회전체 모양만 바뀜)
//   주제 = 일식: 검은 원판 + 보라·흰 코로나
// - 메뉴 Tools/Minion/Create Eclipse Fx Candidates (EffectMaker): 3.Prefabs/Effect/Eclipse 에 후보 9개
//     1~3 발동 · 4~6 닿은 곳 · 7~9 회전체 (반복, 탄처럼 날아가며 보기)
// - 메뉴 Tools/Minion/Use Eclipse Fx/N
public static class EclipseFxBuilder
{
    const string DIR = "Assets/3.Prefabs/Effect/Eclipse";

    static readonly Color WHITE = Color.white;
    static readonly Color PALE = new Color(0.95f, 0.85f, 1f, 1f);
    static readonly Color PURPLE = new Color(0.78f, 0.5f, 1f, 1f);
    static readonly Color VIOLET = new Color(0.55f, 0.28f, 1f, 1f);
    static readonly Color DARK = new Color(0.1f, 0.03f, 0.18f, 0.95f);

    public static readonly string[] NAMES =
    {
        "Cast_1_Eclipse", "Cast_2_Crescent", "Cast_3_Void",
        "Splash_4_Corona", "Splash_5_VoidBurst", "Splash_6_MoonShards",
        "Orb_7_Halo", "Orb_8_Motes", "Orb_9_Crescent",
    };
    static EffectType TypeOf(int i) => i < 3 ? EffectType.EclipseCast : i < 6 ? EffectType.EclipseSplash : EffectType.EclipseOrb;
    static string PathOf(int i) => $"{DIR}/{NAMES[i]}.prefab";

    static Sprite crescent, ray, spiral, coreGlow, moon;

    [MenuItem("Tools/Minion/Create Eclipse Fx Candidates (EffectMaker)")]
    public static void CreateCandidates()
    {
        LoadCommon(DIR);
        crescent = Load("FxMoonCrescent"); // 흰 초승달 (색은 칠함)
        moon = Load("FxMoonDisc"); // 꽉 찬 원 (검은 달)
        ray = Load("FxRay");
        spiral = Load("FxSpiral");
        coreGlow = Load("FxCoreGlow");
        System.Action<Transform>[] builds = { Cast1, Cast2, Cast3, Splash4, Splash5, Splash6, Orb7, Orb8, Orb9 };
        float[] holds = { 0.8f, 0.7f, 0.7f, 0.5f, 0.55f, 0.55f, 0f, 0f, 0f };
        for (int i = 0; i < builds.Length; i++)
        {
            Save(PathOf(i), builds[i], holds[i]);
            if (holds[i] <= 0f) // 회전체 = Stop까지 유지
            {
                GameObject root = PrefabUtility.LoadPrefabContents(PathOf(i));
                try
                {
                    var fx = root.GetComponent<FxEffect>();
                    fx.fadeIn = 0.1f;
                    fx.fadeOut = 0.3f;
                    PrefabUtility.SaveAsPrefabAsset(root, PathOf(i));
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
        }
        AssetDatabase.SaveAssets();
        ShowCandidates();
        Debug.Log($"[EclipseFxBuilder] 후보 → {DIR}. EffectMaker 칸 1~3 발동 · 4~6 닿은 곳 · 7~9 회전체");
    }

    [MenuItem("Tools/Minion/Show Eclipse Fx Candidates (EffectMaker)")]
    public static void ShowCandidates()
    {
        var paths = new string[NAMES.Length];
        var targets = new string[NAMES.Length];
        for (int i = 0; i < NAMES.Length; i++)
        {
            paths[i] = PathOf(i);
            targets[i] = i < 3 ? "Caster" : i < 6 ? "NearestEnemy" : "Projectile";
        }
        SetCells(paths, targets, "이클립스 (1~3 발동 · 4~6 회전체가 닿은 곳 · 7~9 스킬 중 회전체)", DIR, 1.2f);
    }

    // (2026-12-22 사용자 확정) 발동 1 일식 · 닿은 곳 6 달 조각 · 회전체 8 보라 꼬리
    [MenuItem("Tools/Minion/Create & Apply Eclipse Fx (Eclipse · MoonShards · Motes)")]
    public static void CreateAndApplyChosen()
    {
        CreateCandidates();
        Use(0);
        Use(5);
        Use(7);
    }

    [MenuItem("Tools/Minion/Use Eclipse Fx/1 Eclipse")] static void U1() => Use(0);
    [MenuItem("Tools/Minion/Use Eclipse Fx/2 Crescent")] static void U2() => Use(1);
    [MenuItem("Tools/Minion/Use Eclipse Fx/3 Void")] static void U3() => Use(2);
    [MenuItem("Tools/Minion/Use Eclipse Fx/4 Corona")] static void U4() => Use(3);
    [MenuItem("Tools/Minion/Use Eclipse Fx/5 VoidBurst")] static void U5() => Use(4);
    [MenuItem("Tools/Minion/Use Eclipse Fx/6 MoonShards")] static void U6() => Use(5);
    [MenuItem("Tools/Minion/Use Eclipse Fx/7 Halo")] static void U7() => Use(6);
    [MenuItem("Tools/Minion/Use Eclipse Fx/8 Motes")] static void U8() => Use(7);
    [MenuItem("Tools/Minion/Use Eclipse Fx/9 Crescent")] static void U9() => Use(8);
    [MenuItem("Tools/Minion/Use Eclipse Fx/None Cast")] static void N1() => Remove(EffectType.EclipseCast);
    [MenuItem("Tools/Minion/Use Eclipse Fx/None Splash")] static void N2() => Remove(EffectType.EclipseSplash);
    [MenuItem("Tools/Minion/Use Eclipse Fx/None Orb")] static void N3() => Remove(EffectType.EclipseOrb);

    public static void Use(int i) => EvoFxKit.Use(PathOf(i), TypeOf(i));

    // 사방으로 퍼지는 조각
    static ParticleSystem Scatter(Transform r, string name, Sprite s, Color c, int count, float speedMin, float speedMax, float sizeMin, float sizeMax, float life, int order = 6)
    {
        var ps = NewParticles(r, name, s, c, order);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.7f, life);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speedMin, speedMax);
        main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        Burst(ps, count);
        ConeX(ps, 180f);
        Damp(ps, 0.25f, 1f);
        FadeColor(ps, WHITE, c);
        return ps;
    }

    // 검은 원판(달) + 뒤의 코로나 빛
    static void EclipseCore(Transform r, float size, float time, int order)
    {
        Pop(r, "Corona", glow, PURPLE, size * 1.9f, time, 0.5f, order);
        Pop(r, "CoronaRing", softRing, PALE, size * 1.25f, time, 0.6f, order + 1);
        Pop(r, "Moon", moon, DARK, size * 0.8f, time, 0.7f, order + 2);
    }

    #region ① 발동 1~3 (미니언 자리)
    // 1 일식: 검은 달이 해를 가리며 보라 코로나가 번쩍 + 빛줄기 퍼짐
    static void Cast1(Transform r)
    {
        EclipseCore(r, 1f, 0.55f, 4);
        var rays = Scatter(r, "Rays", ray != null ? ray : spark, PURPLE, 10, 3f, 4.5f, 0.3f, 0.45f, 0.35f, 3);
        Stretch(rays, 0.08f, 1.5f);
        Pop(r, "Ring", ring, VIOLET, 2.2f, 0.4f, 0.2f, 3);
    }

    // 2 초승달: 보라 초승달 두 개가 돌며 커지고 + 고리
    static void Cast2(Transform r)
    {
        var a = Pop(r, "CrescentA", crescent, PURPLE, 1.4f, 0.55f, 0.4f, 6);
        a.GetComponent<FxPart>().spinSpeed = 540f;
        var b = Pop(r, "CrescentB", crescent, PALE, 1.4f, 0.55f, 0.4f, 6);
        b.transform.localRotation = Quaternion.Euler(0f, 0f, 180f);
        b.GetComponent<FxPart>().spinSpeed = 540f;
        Pop(r, "Flash", glow, VIOLET, 1.4f, 0.25f, 0.4f, 5);
        Pop(r, "Ring", softRing, PURPLE, 2f, 0.4f, 0.2f, 4);
    }

    // 3 공허: 검은 소용돌이가 돌며 빨아들였다가 보라 빛이 터짐
    static void Cast3(Transform r)
    {
        var sp = Pop(r, "Spiral", spiral != null ? spiral : softRing, VIOLET, 1.6f, 0.5f, 1.4f, 5);
        sp.GetComponent<FxPart>().endScale = 0.4f; // 안으로 말려 들어감
        sp.GetComponent<FxPart>().spinSpeed = -720f;
        var core = Pop(r, "Moon", moon, DARK, 0.6f, 0.5f, 0.2f, 6);
        core.GetComponent<FxPart>().delay = 0.1f;
        var burst = Pop(r, "Burst", glow, PURPLE, 2f, 0.35f, 0.3f, 4);
        burst.GetComponent<FxPart>().delay = 0.25f;
        var sparks = Scatter(r, "Sparks", spark, PURPLE, 12, 3f, 4.5f, 0.08f, 0.14f, 0.4f);
        Burst(sparks, 12, 0.25f);
    }
    #endregion

    #region ② 회전체가 닿은 곳 4~6 (반경 0.6 = 크기 1)
    // 4 코로나: 작은 일식 + 보라 고리
    static void Splash4(Transform r)
    {
        EclipseCore(r, 0.55f, 0.35f, 5);
        Pop(r, "Ring", softRing, PURPLE, 1.3f, 0.3f, 0.2f, 4);
    }

    // 5 공허 폭발: 보라 빛이 터지고 검은 점이 남았다 사라짐 + 조각
    static void Splash5(Transform r)
    {
        Pop(r, "Flash", glow, PURPLE, 1.3f, 0.22f, 0.3f, 4);
        Pop(r, "Impact", impact, PALE, 0.9f, 0.18f, 0.4f, 6);
        var core = Pop(r, "Moon", moon, DARK, 0.35f, 0.4f, 0.5f, 5);
        core.GetComponent<FxPart>().delay = 0.05f;
        Scatter(r, "Sparks", spark, VIOLET, 8, 2.5f, 3.5f, 0.07f, 0.12f, 0.35f);
    }

    // 6 달 조각: 작은 초승달 조각이 사방으로 튐 + 번쩍
    static void Splash6(Transform r)
    {
        Pop(r, "Flash", glow, VIOLET, 1.1f, 0.2f, 0.4f, 4);
        var ps = Scatter(r, "Shards", crescent, PURPLE, 7, 2.5f, 3.5f, 0.15f, 0.22f, 0.4f);
        Spin(ps, 6f);
        Pop(r, "Ring", ring, PALE, 1.2f, 0.25f, 0.2f, 5);
    }
    #endregion

    #region ③ 스킬 중 회전체 7~9 (반복, 회전체를 따라다님)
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
        main.maxParticles = 80;
        var em = ps.emission;
        em.rateOverTime = rate;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.15f;
        return ps;
    }

    // 맥박 치며 계속 남는 그림 (burstTime 0 = 반복)
    static FxPart Hold(Transform r, string name, Sprite s, Color c, float size, int order, float spin, float scalePulse, float alphaPulse)
    {
        var sr = Pop(r, name, s, c, size, 0f, 1f, order);
        var p = sr.GetComponent<FxPart>();
        p.spinSpeed = spin;
        p.scalePulse = scalePulse;
        p.alphaPulse = alphaPulse;
        p.pulseSpeed = 8f;
        return p;
    }

    // 7 작은 일식: 회전체가 검은 달이 되고 둘레에 보라 코로나가 맥박 침
    static void Orb7(Transform r)
    {
        Hold(r, "Corona", glow, PURPLE, 1f, 3, 0f, 0.12f, 0.3f);
        Hold(r, "Ring", softRing, PALE, 0.62f, 4, 0f, 0.08f, 0.2f);
        Hold(r, "Moon", moon, DARK, 0.42f, 5, 0f, 0f, 0f);
    }

    // 8 보라 꼬리: 지나간 자리에 보라 빛 알갱이가 남았다 사라짐
    static void Orb8(Transform r)
    {
        var ps = Loop(r, "Motes", glow, PURPLE, 40f, 0.45f, 0.12f, 0.22f, 3);
        FadeColor(ps, PALE, VIOLET);
        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 1f), new Keyframe(1, 0.2f)));
        Loop(r, "Sparkle", spark, WHITE, 10f, 0.3f, 0.05f, 0.09f, 5);
    }

    // 9 초승달 회전: 회전체 둘레를 보라 초승달이 빙글빙글 + 옅은 후광
    static void Orb9(Transform r)
    {
        Hold(r, "Glow", glow, VIOLET, 0.7f, 3, 0f, 0.1f, 0.25f);
        Hold(r, "Crescent", crescent, PURPLE, 0.75f, 5, -600f, 0f, 0f);
    }
    #endregion
}
