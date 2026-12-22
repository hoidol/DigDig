using UnityEditor;
using UnityEngine;
using static EvoFxKit;

// (2026-12-22 사용자 "다음") 폴아웃(마인 진화, MineEvolution) 이펙트 후보 → EffectMaker로 비교
//   폴아웃 = 발동 스킬: 폭탄이 경로 끝 → 출발 지점으로 굴러가며 적에 부딪힐 때마다 폭발, 10번 터지면 멈춰 깜빡이다 큰 폭발
//   이미 있는 것 = 부딪힐 때 작은 폭발(SmallExplosion), 큰 폭발(RobExplosion), 깜빡임(빨간색)
//   빈 곳 4군데: ① 발동(미니언 자리, 지금 = 공용 원) ② 폭탄 등장(경로 끝, 지금 = 주황 원)
//                ③ 굴러가는 동안 꼬리(지금 = 없음) ④ 큰 폭발 직전 깜빡이는 동안(지금 = 색 깜빡임만)
//   주제 = 주황 불꽃 · 화약 연기, 경고 = 빨강
// - 메뉴 Tools/Minion/Create Fallout Fx Candidates (EffectMaker): 3.Prefabs/Effect/Fallout 에 후보 9개
//     1~2 발동 · 3~4 등장 · 5~7 꼬리(반복, 탄처럼 날아가며 보기) · 8~9 큰 폭발 직전(반복)
// - 메뉴 Tools/Minion/Use Fallout Fx/N
public static class FalloutFxBuilder
{
    const string DIR = "Assets/3.Prefabs/Effect/Fallout";

    static readonly Color WHITE = Color.white;
    static readonly Color ORANGE = new Color(1f, 0.55f, 0.2f, 1f);
    static readonly Color YELLOW = new Color(1f, 0.85f, 0.35f, 1f);
    static readonly Color RED = new Color(1f, 0.25f, 0.2f, 1f);
    static readonly Color SMOKE = new Color(0.55f, 0.45f, 0.4f, 1f); // 화약 연기 (따뜻한 갈색)

    public static readonly string[] NAMES =
    {
        "Cast_1_Ignite", "Cast_2_Warning",
        "Spawn_3_Drop", "Spawn_4_Smoke",
        "Trail_5_Sparks", "Trail_6_Dust", "Trail_7_Ember",
        "Fuse_8_Sparkle", "Fuse_9_Alarm",
    };
    static EffectType TypeOf(int i) => i < 2 ? EffectType.FalloutCast : i < 4 ? EffectType.FalloutSpawn : i < 7 ? EffectType.FalloutTrail : EffectType.FalloutFuse;
    static string PathOf(int i) => $"{DIR}/{NAMES[i]}.prefab";

    static Sprite dust, puff, flame;

    [MenuItem("Tools/Minion/Create Fallout Fx Candidates (EffectMaker)")]
    public static void CreateCandidates()
    {
        LoadCommon(DIR);
        dust = Load("FxToonDust");
        puff = Load("FxPuff");
        flame = Load("FxFlame");
        System.Action<Transform>[] builds = { Cast1, Cast2, Spawn3, Spawn4, Trail5, Trail6, Trail7, Fuse8, Fuse9 };
        float[] holds = { 0.55f, 0.6f, 0.6f, 0.7f, 0f, 0f, 0f, 0f, 0f };
        for (int i = 0; i < builds.Length; i++)
        {
            Save(PathOf(i), builds[i], holds[i]);
            if (holds[i] <= 0f) // 따라다님 = Stop까지 유지
            {
                GameObject root = PrefabUtility.LoadPrefabContents(PathOf(i));
                try
                {
                    var fx = root.GetComponent<FxEffect>();
                    fx.fadeIn = 0.05f;
                    fx.fadeOut = 0.3f;
                    PrefabUtility.SaveAsPrefabAsset(root, PathOf(i));
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
        }
        AssetDatabase.SaveAssets();
        ShowCandidates();
        Debug.Log($"[FalloutFxBuilder] 후보 → {DIR}. EffectMaker 칸 1~2 발동 · 3~4 등장 · 5~7 꼬리 · 8~9 큰 폭발 직전");
    }

    [MenuItem("Tools/Minion/Show Fallout Fx Candidates (EffectMaker)")]
    public static void ShowCandidates()
    {
        var paths = new string[NAMES.Length];
        var targets = new string[NAMES.Length];
        for (int i = 0; i < NAMES.Length; i++)
        {
            paths[i] = PathOf(i);
            targets[i] = i < 2 ? "Caster" : i < 4 ? "NearestEnemy" : i < 7 ? "Projectile" : "NearestEnemy";
        }
        SetCells(paths, targets, "폴아웃 (1~2 발동 · 3~4 폭탄 등장 · 5~7 굴러가는 꼬리 · 8~9 큰 폭발 직전 깜빡일 때)", DIR, 1.4f);
    }

    // (2026-12-22 사용자 확정) 발동 2 경고 · 등장 3 쿵 착지 · 꼬리 6 흙먼지 · 큰 폭발 직전 8 도화선 불꽃
    [MenuItem("Tools/Minion/Create & Apply Fallout Fx (Warning · Drop · Dust · Sparkle)")]
    public static void CreateAndApplyChosen()
    {
        CreateCandidates();
        Use(1);
        Use(2);
        Use(5);
        Use(7);
    }

    [MenuItem("Tools/Minion/Use Fallout Fx/1 Ignite")] static void U1() => Use(0);
    [MenuItem("Tools/Minion/Use Fallout Fx/2 Warning")] static void U2() => Use(1);
    [MenuItem("Tools/Minion/Use Fallout Fx/3 Drop")] static void U3() => Use(2);
    [MenuItem("Tools/Minion/Use Fallout Fx/4 Smoke")] static void U4() => Use(3);
    [MenuItem("Tools/Minion/Use Fallout Fx/5 Sparks")] static void U5() => Use(4);
    [MenuItem("Tools/Minion/Use Fallout Fx/6 Dust")] static void U6() => Use(5);
    [MenuItem("Tools/Minion/Use Fallout Fx/7 Ember")] static void U7() => Use(6);
    [MenuItem("Tools/Minion/Use Fallout Fx/8 Sparkle")] static void U8() => Use(7);
    [MenuItem("Tools/Minion/Use Fallout Fx/9 Alarm")] static void U9() => Use(8);
    [MenuItem("Tools/Minion/Use Fallout Fx/None Cast")] static void N1() => Remove(EffectType.FalloutCast);
    [MenuItem("Tools/Minion/Use Fallout Fx/None Spawn")] static void N2() => Remove(EffectType.FalloutSpawn);
    [MenuItem("Tools/Minion/Use Fallout Fx/None Trail")] static void N3() => Remove(EffectType.FalloutTrail);
    [MenuItem("Tools/Minion/Use Fallout Fx/None Fuse")] static void N4() => Remove(EffectType.FalloutFuse);

    public static void Use(int i) => EvoFxKit.Use(PathOf(i), TypeOf(i));

    static ParticleSystem Scatter(Transform r, string name, Sprite s, Color from, Color to, int count, float speedMin, float speedMax, float sizeMin, float sizeMax, float life, float gravity = 0f, int order = 6)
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

    static ParticleSystem Loop(Transform r, string name, Sprite s, Color from, Color to, float rate, float life, float sizeMin, float sizeMax, float speedMin, float speedMax, float radius, int order)
    {
        var ps = NewParticles(r, name, s, from, order);
        var main = ps.main;
        main.loop = true;
        main.duration = 1f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.7f, life);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speedMin, speedMax);
        main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.maxParticles = 100;
        var em = ps.emission;
        em.rateOverTime = rate;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = radius;
        FadeColor(ps, from, to);
        return ps;
    }

    static ParticleSystem Shrink(ParticleSystem ps, float from, float to)
    {
        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, from), new Keyframe(1, to)));
        return ps;
    }

    #region ① 발동 1~2 (미니언 자리)
    // 1 점화: 주황 번쩍 + 불꽃이 사방으로 튐 + 고리
    static void Cast1(Transform r)
    {
        Pop(r, "Flash", glow, ORANGE, 1.4f, 0.22f, 0.4f, 5);
        var ps = Scatter(r, "Sparks", spark, YELLOW, ORANGE, 12, 3f, 4.5f, 0.08f, 0.13f, 0.4f, 1f);
        Stretch(ps, 0.05f, 1.4f);
        Pop(r, "Ring", ring, ORANGE, 1.9f, 0.3f, 0.2f, 4);
    }

    // 2 경고: 빨강·주황 고리가 두 번 퍼지고 가운데 번쩍
    static void Cast2(Transform r)
    {
        Pop(r, "Flash", glow, RED, 1.2f, 0.2f, 0.4f, 5);
        Pop(r, "Ring", ring, RED, 1.8f, 0.3f, 0.2f, 4);
        var r2 = Pop(r, "Ring2", ring, ORANGE, 1.8f, 0.3f, 0.2f, 4);
        r2.GetComponent<FxPart>().delay = 0.15f;
        Pop(r, "Core", glow, YELLOW, 0.6f, 0.18f, 0.5f, 6);
    }
    #endregion

    #region ② 폭탄 등장 3~4 (경로 끝)
    // 3 쿵 착지: 바닥 흙먼지 + 납작한 주황 고리 + 작은 충격
    static void Spawn3(Transform r)
    {
        var d = Scatter(r, "Dust", dust, WHITE, WHITE, 7, 1.5f, 2.2f, 0.3f, 0.42f, 0.5f, 0f, 3);
        d.transform.localPosition = new Vector3(0f, -0.15f, 0f);
        Damp(d, 0.35f, 0.6f);
        Pop(r, "Ring", ring, ORANGE, 1.6f, 0.3f, 0.2f, 4, new Vector3(0f, -0.15f, 0f), new Vector3(1f, 0.45f, 1f));
        Pop(r, "Impact", impact, YELLOW, 0.8f, 0.15f, 0.5f, 6);
    }

    // 4 화약 연기: 연기가 펑 퍼지고 불꽃 몇 개
    static void Spawn4(Transform r)
    {
        var ps = Scatter(r, "Smoke", puff, ORANGE, SMOKE, 8, 1.2f, 2f, 0.35f, 0.5f, 0.6f, -0.3f, 4);
        Damp(ps, 0.35f, 0.5f);
        Shrink(ps, 0.6f, 1.3f);
        var sp = Scatter(r, "Sparks", spark, YELLOW, ORANGE, 6, 2.5f, 3.5f, 0.07f, 0.11f, 0.35f, 1f, 6);
        Stretch(sp, 0.05f, 1.3f);
        Pop(r, "Flash", glow, ORANGE, 1f, 0.2f, 0.4f, 5);
    }
    #endregion

    #region ③ 굴러가는 꼬리 5~7 (반복, 폭탄을 따라다님)
    // 5 불꽃 튐: 굴러간 자리에 노란 불꽃이 튀었다 떨어짐
    static void Trail5(Transform r)
    {
        var ps = Loop(r, "Sparks", spark, YELLOW, ORANGE, 45f, 0.4f, 0.1f, 0.16f, 0.8f, 1.8f, 0.2f, 6);
        var main = ps.main;
        main.gravityModifier = 1.2f;
        Stretch(ps, 0.05f, 1.2f);
    }

    // 6 흙먼지: 굴러간 바닥에 흙먼지가 피어올랐다 사라짐
    static void Trail6(Transform r)
    {
        var ps = Loop(r, "Dust", dust, WHITE, WHITE, 18f, 0.55f, 0.25f, 0.38f, 0.1f, 0.4f, 0.2f, 3);
        ps.transform.localPosition = new Vector3(0f, -0.2f, 0f);
        Shrink(ps, 0.6f, 1.2f);
        var col = ps.colorOverLifetime;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(WHITE, 0f), new GradientColorKey(WHITE, 1f) },
            new[] { new GradientAlphaKey(0.8f, 0f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
    }

    // 7 불씨: 주황 불씨 빛이 남았다 작아지며 사라짐 + 가끔 불꽃
    static void Trail7(Transform r)
    {
        var ps = Loop(r, "Ember", glow, YELLOW, RED, 40f, 0.45f, 0.2f, 0.3f, 0.1f, 0.3f, 0.15f, 4);
        Shrink(ps, 1f, 0.2f);
        Loop(r, "Sparks", spark, WHITE, ORANGE, 8f, 0.3f, 0.06f, 0.1f, 0.5f, 1f, 0.15f, 6);
    }
    #endregion

    #region ④ 큰 폭발 직전 8~9 (반복, 멈춘 폭탄에 붙음)
    // 8 도화선 불꽃: 폭탄 꼭대기에서 불꽃이 칙칙 튐
    static void Fuse8(Transform r)
    {
        var ps = Loop(r, "Fuse", spark, YELLOW, ORANGE, 60f, 0.35f, 0.1f, 0.16f, 1.2f, 2.2f, 0.03f, 7);
        ps.transform.localPosition = new Vector3(0f, 0.35f, 0f);
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone; // 위쪽으로 넓게
        shape.rotation = new Vector3(-90f, 0f, 0f);
        shape.angle = 70f;
        var main = ps.main;
        main.gravityModifier = 1f;
        Stretch(ps, 0.05f, 1.2f);
        var core = Loop(r, "Glow", glow, YELLOW, ORANGE, 20f, 0.15f, 0.4f, 0.5f, 0f, 0f, 0.01f, 6);
        core.transform.localPosition = new Vector3(0f, 0.35f, 0f);
    }

    // 9 경보: 빨간 고리가 맥박 치며 퍼지기를 반복 + 빨간 빛
    static void Fuse9(Transform r)
    {
        var ps = Loop(r, "Pulse", ring, RED, RED, 3f, 0.5f, 0.9f, 0.9f, 0f, 0f, 0.01f, 3);
        Shrink(ps, 0.5f, 1.6f);
        var main = ps.main;
        main.startRotation = 0f;
        var gl = Pop(r, "Glow", glow, RED, 1.1f, 0f, 1f, 2);
        var p = gl.GetComponent<FxPart>();
        p.alphaPulse = 0.5f;
        p.scalePulse = 0.1f;
        p.pulseSpeed = 14f;
    }
    #endregion
}
