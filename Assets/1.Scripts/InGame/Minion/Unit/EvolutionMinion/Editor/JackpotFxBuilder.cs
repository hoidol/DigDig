using UnityEditor;
using UnityEngine;
using static EvoFxKit;

// (2026-12-22 사용자 "다음 미니언") 잭팟(뭉치 진화, RandomEvolution) 이펙트 후보 → EffectMaker로 비교
//   이미 있는 것 = 발동 중 빠른 빛 줄(RandomFrenzy). 빈 곳 2군데:
//   ① 스킬 발동 순간 (지금 = 없음) → JackpotCast (미니언 자리)
//   ② 스킬 중 부채꼴로 여러 발 쏠 때 (지금 = 가운데 탄의 공용 발사만) → JackpotFan (FirePoint, +x = 쏘는 방향)
// - 메뉴 Tools/Minion/Create Jackpot Fx Candidates (EffectMaker): 3.Prefabs/Effect/Jackpot 에 후보 8개
//     1~4 발동 · 5~8 부채꼴 발사
// - 메뉴 Tools/Minion/Use Jackpot Fx/N
public static class JackpotFxBuilder
{
    const string DIR = "Assets/3.Prefabs/Effect/Jackpot";
    const string COIN = "Assets/2.Sprites/Icons/InGame_Coin.png";

    static readonly Color GOLD = new Color(1f, 0.82f, 0.25f, 1f);
    static readonly Color LIGHT = new Color(1f, 0.96f, 0.7f, 1f);
    static readonly Color ORANGE = new Color(1f, 0.55f, 0.15f, 1f);

    public static readonly string[] NAMES =
    {
        "Cast_1_Coins", "Cast_2_Stars", "Cast_3_GoldRing", "Cast_4_Gleam",
        "Fan_5_Spread", "Fan_6_Gold", "Fan_7_Shells", "Fan_8_Stars",
    };
    static EffectType TypeOf(int i) => i < 4 ? EffectType.JackpotCast : EffectType.JackpotFan;
    static string PathOf(int i) => $"{DIR}/{NAMES[i]}.prefab";

    static Sprite coin;

    [MenuItem("Tools/Minion/Create Jackpot Fx Candidates (EffectMaker)")]
    public static void CreateCandidates()
    {
        LoadCommon(DIR);
        coin = AssetDatabase.LoadAssetAtPath<Sprite>(COIN);
        System.Action<Transform>[] builds = { Cast1, Cast2, Cast3, Cast4, Fan5, Fan6, Fan7, Fan8 };
        float[] holds = { 0.8f, 0.6f, 0.5f, 0.5f, 0.25f, 0.25f, 0.5f, 0.3f };
        for (int i = 0; i < builds.Length; i++)
            Save(PathOf(i), builds[i], holds[i]);
        AssetDatabase.SaveAssets();
        ShowCandidates();
        Debug.Log($"[JackpotFxBuilder] 후보 → {DIR}. EffectMaker 칸 1~4 발동 · 5~8 부채꼴 발사");
    }

    [MenuItem("Tools/Minion/Show Jackpot Fx Candidates (EffectMaker)")]
    public static void ShowCandidates()
    {
        var paths = new string[NAMES.Length];
        var targets = new string[NAMES.Length];
        for (int i = 0; i < NAMES.Length; i++)
        {
            paths[i] = PathOf(i);
            targets[i] = i < 4 ? "Caster" : "CasterToEnemy";
        }
        SetCells(paths, targets, "잭팟 (1~4 스킬 발동 · 5~8 스킬 중 부채꼴 발사)", DIR, 0.8f);
    }

    [MenuItem("Tools/Minion/Use Jackpot Fx/1 Coins")] static void U1() => Use(0);
    [MenuItem("Tools/Minion/Use Jackpot Fx/2 Stars")] static void U2() => Use(1);
    [MenuItem("Tools/Minion/Use Jackpot Fx/3 GoldRing")] static void U3() => Use(2);
    [MenuItem("Tools/Minion/Use Jackpot Fx/4 Gleam")] static void U4() => Use(3);
    [MenuItem("Tools/Minion/Use Jackpot Fx/5 Spread")] static void U5() => Use(4);
    [MenuItem("Tools/Minion/Use Jackpot Fx/6 Gold")] static void U6() => Use(5);
    [MenuItem("Tools/Minion/Use Jackpot Fx/7 Shells")] static void U7() => Use(6);
    [MenuItem("Tools/Minion/Use Jackpot Fx/8 Stars")] static void U8() => Use(7);
    [MenuItem("Tools/Minion/Use Jackpot Fx/None Cast")] static void N1() => Remove(EffectType.JackpotCast);
    [MenuItem("Tools/Minion/Use Jackpot Fx/None Fan")] static void N2() => Remove(EffectType.JackpotFan);

    public static void Use(int i) => EvoFxKit.Use(PathOf(i), TypeOf(i));

    #region ① 발동 1~4 (미니언 자리)
    // 1 코인 분수: 금화가 위로 쏟아져 올랐다 떨어짐 + 금빛 번쩍
    static void Cast1(Transform r)
    {
        Pop(r, "Flash", glow, GOLD, 1.3f, 0.18f, 0.4f, 5);
        var ps = NewParticles(r, "Coins", coin, Color.white, 6);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 0.8f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(3f, 4.5f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.26f);
        main.gravityModifier = 1.4f;
        Burst(ps, 12);
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 35f;
        shape.radius = 0.05f;
        shape.rotation = new Vector3(-90f, 0f, 0f); // 위로
        Spin(ps, 6f);
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.8f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
    }

    // 2 잭팟 별: 금빛 별이 사방으로 터져 돌며 사라짐 + 고리
    static void Cast2(Transform r)
    {
        Pop(r, "Ring", ring, GOLD, 1.8f, 0.25f, 0.2f, 4);
        var ps = NewParticles(r, "Stars", star, GOLD, 6);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.6f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(3f, 4.5f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.15f, 0.25f);
        Burst(ps, 10);
        ConeX(ps, 180f);
        Damp(ps, 0.25f, 0.6f);
        Spin(ps, 8f);
        FadeColor(ps, LIGHT, GOLD);
        Pop(r, "Flash", glow, LIGHT, 0.9f, 0.14f, 0.4f, 5);
    }

    // 3 황금 고리: 금빛 고리 두 겹이 빠르게 퍼짐 + 번쩍
    static void Cast3(Transform r)
    {
        Pop(r, "Ring", ring, GOLD, 2f, 0.25f, 0.15f, 4);
        var r2 = Pop(r, "Ring2", softRing, LIGHT, 1.4f, 0.22f, 0.15f, 5);
        r2.GetComponent<FxPart>().delay = 0.06f;
        Pop(r, "Flash", glow, GOLD, 1f, 0.15f, 0.4f, 6);
    }

    // 4 번쩍 섬광: 큰 4갈래 별빛이 돌며 번쩍 + 불티
    static void Cast4(Transform r)
    {
        var g = Pop(r, "Gleam", gleam, GOLD, 1.8f, 0.3f, 0.3f, 6);
        g.GetComponent<FxPart>().spinSpeed = 220f;
        Pop(r, "Core", glow, LIGHT, 0.8f, 0.2f, 0.5f, 7);
        var ps = NewParticles(r, "Sparks", spark, LIGHT, 6);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.2f, 0.3f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(4f, 6f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.1f);
        Burst(ps, 10);
        ConeX(ps, 180f);
        Damp(ps);
        Stretch(ps);
        FadeColor(ps, LIGHT, GOLD);
    }
    #endregion

    #region ② 부채꼴 발사 5~8 (FirePoint, +x = 쏘는 방향)
    // 5 부채꼴 불티: 쏘는 방향으로 넓게 퍼지는 금빛 불티 + 번쩍
    static void Fan5(Transform r)
    {
        Pop(r, "Flash", glow, GOLD, 0.7f, 0.1f, 0.5f, 5, new Vector3(0.1f, 0f, 0f), Vector3.one);
        var ps = NewParticles(r, "Sparks", spark, LIGHT, 6);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.1f, 0.16f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(5f, 8f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.08f);
        Burst(ps, 8);
        ConeX(ps, 25f);
        Damp(ps, 0.25f, 1f);
        Stretch(ps);
        FadeColor(ps, LIGHT, GOLD);
    }

    // 6 금빛 총구: 앞으로 길쭉한 금빛 섬광 + 둥근 번쩍 — (2026-12-22 사용자) 3배 크게
    const float FAN6_SCALE = 3f;
    static void Fan6(Transform r)
    {
        Pop(r, "Gleam", gleam, GOLD, 0.8f * FAN6_SCALE, 0.12f, 0.5f, 5, new Vector3(0.15f * FAN6_SCALE, 0f, 0f), new Vector3(1.5f, 0.6f, 1f));
        Pop(r, "Flash", glow, LIGHT, 0.55f * FAN6_SCALE, 0.1f, 0.5f, 6, new Vector3(0.05f * FAN6_SCALE, 0f, 0f), Vector3.one);
    }

    // (2026-12-22 사용자 확정) 발동 4 번쩍 섬광 · 부채꼴 6 금빛 총구(3배)
    [MenuItem("Tools/Minion/Create & Apply Jackpot Fx (Gleam · Gold x3)")]
    public static void CreateAndApplyChosen()
    {
        CreateCandidates();
        Use(3);
        Use(5);
    }

    // 7 탄피: 작은 번쩍 + 금빛 탄피가 뒤·위로 튀었다 떨어짐
    static void Fan7(Transform r)
    {
        Pop(r, "Flash", glow, GOLD, 0.6f, 0.1f, 0.5f, 5, new Vector3(0.08f, 0f, 0f), Vector3.one);
        var ps = NewParticles(r, "Shells", disc, GOLD, 6);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.45f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.8f, 2.6f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.07f);
        main.gravityModifier = 1.2f;
        Burst(ps, 3);
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 20f;
        shape.radius = 0.01f;
        shape.rotation = new Vector3(-90f, 0f, 0f); // 위로 (탄피)
        FadeColor(ps, GOLD, ORANGE);
    }

    // 8 별 발사: 작은 금빛 별 몇 개가 쏘는 방향으로 퍼지며 돎
    static void Fan8(Transform r)
    {
        Pop(r, "Flash", glow, GOLD, 0.6f, 0.1f, 0.5f, 5, new Vector3(0.08f, 0f, 0f), Vector3.one);
        var ps = NewParticles(r, "Stars", star, GOLD, 6);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.2f, 0.28f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(3f, 4.5f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.1f, 0.15f);
        Burst(ps, 4);
        ConeX(ps, 30f);
        Damp(ps, 0.3f, 0.8f);
        Spin(ps, 8f);
        FadeColor(ps, LIGHT, GOLD);
    }
    #endregion
}
