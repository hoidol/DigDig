using UnityEditor;
using UnityEngine;
using static EvoFxKit;

// (2026-12-22 사용자 "다음으로 가자") 노바(전디 진화, LightningEvolution) 이펙트 후보 → EffectMaker로 비교
//   빈 곳 2군데: ① 번개 선에 닿은 적 (지금 = 공용 노란 적중) → NovaHit
//                ② 피뢰침 꼭대기 (지금 = 없음) → NovaRod (계속 붙어 있음, 피뢰침마다 자식으로 복사)
// - 메뉴 Tools/Minion/Create Nova Fx Candidates (EffectMaker): 3.Prefabs/Effect/Nova 에 후보 8개
//     1~4 선에 닿은 적 (전도니처럼 피뢰침 선을 켜 두고 닿은 적에게) · 5~8 피뢰침 꼭대기 (반복, 미니언 자리에서 보기)
// - 메뉴 Tools/Minion/Use Nova Fx/N
public static class NovaFxBuilder
{
    const string DIR = "Assets/3.Prefabs/Effect/Nova";

    static readonly Color WHITE = Color.white;
    static readonly Color YELLOW = new Color(1f, 0.92f, 0.35f, 1f);
    static readonly Color GOLD = new Color(1f, 0.75f, 0.15f, 1f);
    static readonly Color CYAN = new Color(0.55f, 0.9f, 1f, 1f);

    public static readonly string[] NAMES =
    {
        "Hit_1_Zap", "Hit_2_Bolt", "Hit_3_Burst", "Hit_4_Shock",
        "Rod_5_Orb", "Rod_6_Arcs", "Rod_7_Crown", "Rod_8_Pulse",
    };
    static EffectType TypeOf(int i) => i < 4 ? EffectType.NovaHit : EffectType.NovaRod;
    static string PathOf(int i) => $"{DIR}/{NAMES[i]}.prefab";

    static Sprite bolt, burst;

    [MenuItem("Tools/Minion/Create Nova Fx Candidates (EffectMaker)")]
    public static void CreateCandidates()
    {
        LoadCommon(DIR);
        bolt = Load("FxBolt");
        burst = Load("FxBurst8");
        System.Action<Transform>[] builds = { Hit1, Hit2, Hit3, Hit4, Rod5, Rod6, Rod7, Rod8 };
        float[] holds = { 0.25f, 0.25f, 0.3f, 0.35f, 0f, 0f, 0f, 0f };
        for (int i = 0; i < builds.Length; i++)
        {
            Save(PathOf(i), builds[i], holds[i]);
            if (holds[i] <= 0f)
            {
                GameObject root = PrefabUtility.LoadPrefabContents(PathOf(i));
                try
                {
                    var fx = root.GetComponent<FxEffect>();
                    fx.fadeIn = 0.15f;
                    fx.fadeOut = 0.3f;
                    PrefabUtility.SaveAsPrefabAsset(root, PathOf(i));
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
        }
        AssetDatabase.SaveAssets();
        ShowCandidates();
        Debug.Log($"[NovaFxBuilder] 후보 → {DIR}. EffectMaker 칸 1~4 선에 닿은 적 · 5~8 피뢰침 꼭대기");
    }

    [MenuItem("Tools/Minion/Show Nova Fx Candidates (EffectMaker)")]
    public static void ShowCandidates()
    {
        var paths = new string[NAMES.Length];
        var targets = new string[NAMES.Length];
        for (int i = 0; i < NAMES.Length; i++)
        {
            paths[i] = PathOf(i);
            targets[i] = i < 4 ? "RodBolts" : "Caster";
        }
        SetCells(paths, targets, "노바 (1~4 번개 선에 닿은 적 · 5~8 피뢰침 꼭대기 전기, 반복)", DIR, 1f);
    }

    // (2026-12-22 사용자 확정) 닿은 적 2 번개 꽂힘 · 피뢰침 5 전기 구슬 (번개 선은 용사 전기 코어 모양으로, LightningEvolution.DrawBolt)
    [MenuItem("Tools/Minion/Create & Apply Nova Fx (Bolt · Orb)")]
    public static void CreateAndApplyChosen()
    {
        CreateCandidates();
        Use(1);
        Use(4);
    }

    // (2026-12-22 사용자 "변한거 EffectMaker에서 보고싶어") 1 = 플래시 기본 공격 번개(적 3기 연쇄, 맞은 적 = 공용 적중) · 2 = 노바 번개 선 + 피뢰침 전기 구슬 + 닿은 적 번개 꽂힘
    [MenuItem("Tools/Hero/Show Applied Hero Fx (EffectMaker)/7 Flash · Nova Bolts")]
    public static void ShowBolts()
    {
        SetCells(new[] { "Assets/Resources/Effect/HitEffect.prefab", "Assets/Resources/Effect/NovaHitEffect.prefab" },
            new[] { "ChainBolt", "RodBolts" },
            "번개 선 (1 플래시 기본 공격 · 2 노바 번개 선 + 피뢰침) = 용사 전기 코어 번개 모양", DIR, 1f);
    }

    [MenuItem("Tools/Minion/Use Nova Fx/1 Zap")] static void U1() => Use(0);
    [MenuItem("Tools/Minion/Use Nova Fx/2 Bolt")] static void U2() => Use(1);
    [MenuItem("Tools/Minion/Use Nova Fx/3 Burst")] static void U3() => Use(2);
    [MenuItem("Tools/Minion/Use Nova Fx/4 Shock")] static void U4() => Use(3);
    [MenuItem("Tools/Minion/Use Nova Fx/5 Orb")] static void U5() => Use(4);
    [MenuItem("Tools/Minion/Use Nova Fx/6 Arcs")] static void U6() => Use(5);
    [MenuItem("Tools/Minion/Use Nova Fx/7 Crown")] static void U7() => Use(6);
    [MenuItem("Tools/Minion/Use Nova Fx/8 Pulse")] static void U8() => Use(7);
    [MenuItem("Tools/Minion/Use Nova Fx/None Hit")] static void N1() => Remove(EffectType.NovaHit);
    [MenuItem("Tools/Minion/Use Nova Fx/None Rod")] static void N2() => Remove(EffectType.NovaRod);

    public static void Use(int i) => EvoFxKit.Use(PathOf(i), TypeOf(i));

    static ParticleSystem Sparks(Transform r, string name, int count, float speed, float life, float size)
    {
        var ps = NewParticles(r, name, spark, WHITE, 6);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.6f, life);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.6f, speed);
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size);
        Burst(ps, count);
        ConeX(ps, 180f);
        Damp(ps);
        Stretch(ps);
        FadeColor(ps, WHITE, YELLOW);
        return ps;
    }

    // 번개 조각 그림 하나가 짧게 번쩍 (회전·크기 무작위는 파티클로)
    static ParticleSystem Bolts(Transform r, string name, int count, float size, float life, bool loop, float rate = 0f)
    {
        var ps = NewParticles(r, name, bolt, YELLOW, 6);
        var main = ps.main;
        main.loop = loop;
        main.duration = loop ? 1f : 0.1f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.6f, life);
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.7f, size);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        if (loop)
        {
            var em = ps.emission;
            em.rateOverTime = rate;
        }
        else
            Burst(ps, count);
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.05f;
        FadeColor(ps, WHITE, YELLOW);
        return ps;
    }

    #region ① 선에 닿은 적 1~4
    // 1 지지직: 작은 번개 조각 2~3개가 적 몸에서 번쩍
    static void Hit1(Transform r)
    {
        Bolts(r, "Bolts", 3, 0.28f, 0.12f, false);
        Pop(r, "Flash", glow, YELLOW, 0.6f, 0.1f, 0.5f, 5);
    }

    // 2 번개 꽂힘: 위에서 짧은 번개가 꽂히며 번쩍 + 불티
    static void Hit2(Transform r)
    {
        var b = Pop(r, "Bolt", bolt, YELLOW, 0.9f, 0.14f, 0.8f, 6, new Vector3(0f, 0.3f, 0f), new Vector3(0.6f, 1f, 1f));
        b.GetComponent<FxPart>().fadeFrom = 0.4f;
        Pop(r, "Flash", glow, WHITE, 0.6f, 0.12f, 0.5f, 7);
        Sparks(r, "Sparks", 5, 3f, 0.16f, 0.07f);
    }

    // 3 전기 터짐: 8갈래 빛이 터지고 노란 불티가 튐
    static void Hit3(Transform r)
    {
        Pop(r, "Burst", burst, YELLOW, 0.8f, 0.14f, 0.4f, 6);
        Pop(r, "Flash", glow, WHITE, 0.5f, 0.1f, 0.5f, 7);
        Sparks(r, "Sparks", 7, 3.5f, 0.18f, 0.08f);
    }

    // 4 감전: 적 둘레에 하늘·노란 전기 고리 + 번개 조각이 잠깐 지지직
    static void Hit4(Transform r)
    {
        Pop(r, "Ring", softRing, CYAN, 0.8f, 0.2f, 0.5f, 5);
        var ps = Bolts(r, "Bolts", 0, 0.25f, 0.08f, true, 30f);
        var main = ps.main;
        main.duration = 0.25f;
        main.loop = false;
        Pop(r, "Flash", glow, YELLOW, 0.5f, 0.12f, 0.5f, 6);
    }
    #endregion

    #region ② 피뢰침 꼭대기 5~8 (반복)
    // 5 전기 구슬: 노란 빛 구슬이 맥박치고 둘레에 작은 번개가 튐
    static void Rod5(Transform r)
    {
        var orb = Pop(r, "Orb", glow, YELLOW, 0.5f, 0f, 1f, 5);
        var p = orb.GetComponent<FxPart>();
        p.burstTime = 0f;
        p.scalePulse = 0.2f;
        p.alphaPulse = 0.4f;
        p.pulseSpeed = 14f;
        var core = Pop(r, "Core", glow, WHITE, 0.22f, 0f, 1f, 6);
        core.GetComponent<FxPart>().burstTime = 0f;
        Bolts(r, "Bolts", 0, 0.3f, 0.08f, true, 6f);
    }

    // 6 튀는 전기: 꼭대기에서 짧은 전기 불티가 계속 사방으로 튐
    static void Rod6(Transform r)
    {
        var ps = Sparks(r, "Sparks", 0, 2.5f, 0.16f, 0.09f);
        var main = ps.main;
        main.loop = true;
        main.duration = 1f;
        var em = ps.emission;
        em.rateOverTime = 18f;
        em.SetBursts(new ParticleSystem.Burst[0]);
        var glowSr = Pop(r, "Glow", glow, YELLOW, 0.45f, 0f, 1f, 5);
        var p = glowSr.GetComponent<FxPart>();
        p.burstTime = 0f;
        p.alphaPulse = 0.5f;
        p.pulseSpeed = 20f;
    }

    // 7 번개 관: 꼭대기 둘레를 번개 조각이 빙글빙글 (회전하는 번개 2개 + 빛)
    static void Rod7(Transform r)
    {
        for (int i = 0; i < 2; i++)
        {
            var b = Pop(r, "Arc" + i, bolt, YELLOW, 0.45f, 0f, 1f, 6, Vector3.zero, new Vector3(0.6f, 1f, 1f));
            b.transform.localRotation = Quaternion.Euler(0f, 0f, i * 180f);
            var p = b.GetComponent<FxPart>();
            p.burstTime = 0f;
            p.spinSpeed = 540f;
            p.alphaPulse = 0.5f;
            p.pulseSpeed = 25f;
            p.pulsePhase = i * 1.5f;
        }
        var g = Pop(r, "Glow", glow, GOLD, 0.4f, 0f, 1f, 5);
        g.GetComponent<FxPart>().burstTime = 0f;
    }

    // 8 전기 맥박: 꼭대기에서 작은 전기 고리가 계속 퍼져 나감
    static void Rod8(Transform r)
    {
        var ps = NewParticles(r, "Rings", softRing, YELLOW, 5);
        var main = ps.main;
        main.loop = true;
        main.duration = 1f;
        main.startLifetime = 0.45f;
        main.startSpeed = 0f;
        main.startSize = 0.2f;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        var em = ps.emission;
        em.rateOverTime = 3f;
        var shape = ps.shape;
        shape.enabled = false;
        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 0.4f), new Keyframe(1, 3f)));
        FadeColor(ps, WHITE, YELLOW);
        var g = Pop(r, "Glow", glow, YELLOW, 0.35f, 0f, 1f, 6);
        var p = g.GetComponent<FxPart>();
        p.burstTime = 0f;
        p.alphaPulse = 0.4f;
        p.pulseSpeed = 12f;
    }
    #endregion
}
