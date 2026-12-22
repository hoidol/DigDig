using UnityEditor;
using UnityEngine;
using static EvoFxKit;

// (2026-12-22 사용자 "다음") 글린트(레이 진화, RayEvolution) 이펙트 후보 → EffectMaker로 비교
//   글린트 = 발동 스킬 없음(패시브): 강적(엘리트·보스)에게 치명타 → 그 주변 적에게 피해
//   이미 있는 것 = 글린트 탄(Prism), 강적 치명타 폭발 = 레이와 같은 RayCritBurst 3배
//   빈 곳 2군데: ① 글린트 전용 강적 치명타 폭발(크기 1 = 반경 1.2) ② 폭발에 휘말린 주변 적마다(지금 = 없음)
//   주제 = 금빛 + 프리즘(하늘·분홍) = 글린트 탄과 같은 색
// - 메뉴 Tools/Minion/Create Glint Fx Candidates (EffectMaker): 3.Prefabs/Effect/Glint 에 후보 9개
//     1~5 강적 치명타 폭발 · 6~9 휘말린 적
// - 메뉴 Tools/Minion/Use Glint Fx/N
public static class GlintFxBuilder
{
    const string DIR = "Assets/3.Prefabs/Effect/Glint";

    static readonly Color WHITE = Color.white;
    static readonly Color GOLD = new Color(1f, 0.8f, 0.28f, 1f);
    static readonly Color LIGHT = new Color(1f, 0.97f, 0.82f, 1f);
    static readonly Color CYAN = new Color(0.55f, 0.95f, 1f, 1f);
    static readonly Color PINK = new Color(1f, 0.6f, 0.9f, 1f);

    public static readonly string[] NAMES =
    {
        "Crit_1_PrismNova", "Crit_2_Sunburst", "Crit_3_Crystal", "Crit_4_HaloCross", "Crit_5_Starfall",
        "Hit_6_Gleam", "Hit_7_Shards", "Hit_8_LightPin", "Hit_9_MiniStar",
    };
    static EffectType TypeOf(int i) => i < 5 ? EffectType.GlintCrit : EffectType.GlintSplashHit;
    static string PathOf(int i) => $"{DIR}/{NAMES[i]}.prefab";

    static Sprite ray, shard;

    [MenuItem("Tools/Minion/Create Glint Fx Candidates (EffectMaker)")]
    public static void CreateCandidates()
    {
        LoadCommon(DIR);
        ray = Load("FxRay");
        shard = Load("FxIceShard");
        System.Action<Transform>[] builds = { Crit1, Crit2, Crit3, Crit4, Crit5, Hit6, Hit7, Hit8, Hit9 };
        float[] holds = { 0.6f, 0.55f, 0.6f, 0.6f, 0.7f, 0.35f, 0.4f, 0.35f, 0.4f };
        for (int i = 0; i < builds.Length; i++)
            Save(PathOf(i), builds[i], holds[i]);
        AssetDatabase.SaveAssets();
        ShowCandidates();
        Debug.Log($"[GlintFxBuilder] 후보 → {DIR}. EffectMaker 칸 1~5 강적 치명타 폭발 · 6~9 휘말린 적");
    }

    [MenuItem("Tools/Minion/Show Glint Fx Candidates (EffectMaker)")]
    public static void ShowCandidates()
    {
        var paths = new string[NAMES.Length];
        var targets = new string[NAMES.Length];
        for (int i = 0; i < NAMES.Length; i++)
        {
            paths[i] = PathOf(i);
            targets[i] = i < 5 ? "NearestEnemy" : "AllEnemies";
        }
        SetCells(paths, targets, "글린트 (1~5 강적 치명타 폭발 · 6~9 폭발에 휘말린 주변 적마다)", DIR, 1.2f);
    }

    // (2026-12-22 사용자 확정) 폭발 2 햇살(확산되게) · 휘말린 적 8 빛 꽂힘 (처음엔 6 반짝 → 사용자 "2번 8번")
    [MenuItem("Tools/Minion/Create & Apply Glint Fx (Sunburst · LightPin)")]
    public static void CreateAndApplyChosen()
    {
        CreateCandidates();
        Use(1);
        Use(7);
    }

    [MenuItem("Tools/Minion/Use Glint Fx/1 PrismNova")] static void U1() => Use(0);
    [MenuItem("Tools/Minion/Use Glint Fx/2 Sunburst")] static void U2() => Use(1);
    [MenuItem("Tools/Minion/Use Glint Fx/3 Crystal")] static void U3() => Use(2);
    [MenuItem("Tools/Minion/Use Glint Fx/4 HaloCross")] static void U4() => Use(3);
    [MenuItem("Tools/Minion/Use Glint Fx/5 Starfall")] static void U5() => Use(4);
    [MenuItem("Tools/Minion/Use Glint Fx/6 Gleam")] static void U6() => Use(5);
    [MenuItem("Tools/Minion/Use Glint Fx/7 Shards")] static void U7() => Use(6);
    [MenuItem("Tools/Minion/Use Glint Fx/8 LightPin")] static void U8() => Use(7);
    [MenuItem("Tools/Minion/Use Glint Fx/9 MiniStar")] static void U9() => Use(8);
    [MenuItem("Tools/Minion/Use Glint Fx/None Crit")] static void N1() => Remove(EffectType.GlintCrit);
    [MenuItem("Tools/Minion/Use Glint Fx/None SplashHit")] static void N2() => Remove(EffectType.GlintSplashHit);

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

    #region ① 강적 치명타 폭발 1~5 (크기 1 = 반경 1.2 → 지름 2.4)
    // 1 프리즘 폭발: 금빛 번쩍 + 4갈래 반짝임 + 하늘·분홍 고리가 엇갈려 퍼짐
    static void Crit1(Transform r)
    {
        Pop(r, "Flash", glow, GOLD, 2.2f, 0.25f, 0.4f, 4);
        Pop(r, "Gleam", gleam, LIGHT, 1.6f, 0.3f, 0.4f, 7);
        Pop(r, "RingCyan", softRing, CYAN, 2.4f, 0.4f, 0.2f, 5);
        var p = Pop(r, "RingPink", softRing, PINK, 2f, 0.4f, 0.2f, 5);
        p.GetComponent<FxPart>().delay = 0.06f;
        Scatter(r, "Dust", glow, WHITE, GOLD, 14, 3f, 5f, 0.08f, 0.14f, 0.45f);
    }

    // 2 햇살: 금빛 빛줄기가 사방으로 길게 뻗음 + 고리
    static void Crit2(Transform r)
    {
        // (2026-12-22 사용자 "빨려 들어가는 느낌 말고 확산되는 느낌") 빛줄기 = 감속 없이 같은 속도로 밖으로 뻗어 나가며 길어짐 (이전: 감속 + 속도 비례 늘림 → 줄어들며 안으로 당겨지는 듯 보임)
        Pop(r, "Flash", glow, LIGHT, 1.6f, 0.2f, 0.4f, 5);
        var rays = NewParticles(r, "Rays", ray != null ? ray : spark, WHITE, 4);
        var main = rays.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.24f, 0.3f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(5f, 6f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.24f);
        Burst(rays, 14);
        ConeX(rays, 180f);
        var shape = rays.shape;
        shape.radius = 0.6f; // 가운데에서 떨어진 곳부터 (줄기가 가운데를 지나가 보이지 않게)
        FadeColor(rays, WHITE, GOLD);
        var sol = rays.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 0.6f), new Keyframe(1, 1.3f)));
        Stretch(rays, 0f, 2.2f); // 길이 고정 (속도와 무관)
        var wave = Pop(r, "Ring", ring, GOLD, 2.6f, 0.3f, 0.1f, 4);
        wave.GetComponent<FxPart>().fadeFrom = 0.2f;
        Pop(r, "Wave", softRing, LIGHT, 2.2f, 0.28f, 0.1f, 3);
    }

    // 3 수정 깨짐: 금·하늘·분홍 수정 조각이 사방으로 튐 + 번쩍
    static void Crit3(Transform r)
    {
        Pop(r, "Flash", glow, GOLD, 2f, 0.22f, 0.4f, 4);
        Pop(r, "Impact", impact, WHITE, 1.4f, 0.16f, 0.5f, 7);
        foreach (var (n, c) in new[] { ("Gold", GOLD), ("Cyan", CYAN), ("Pink", PINK) })
        {
            var ps = Scatter(r, "Shards" + n, shard, WHITE, c, 5, 4f, 6f, 0.16f, 0.26f, 0.45f, 0.6f);
            Spin(ps, 6f);
        }
        Pop(r, "Ring", softRing, LIGHT, 2.4f, 0.3f, 0.2f, 5);
    }

    // 4 후광 십자: 큰 반짝임이 돌며 커지고 금·하늘 두 겹 고리
    static void Crit4(Transform r)
    {
        var g = Pop(r, "Gleam", gleam, GOLD, 2.2f, 0.4f, 0.3f, 7);
        g.GetComponent<FxPart>().spinSpeed = 180f;
        var g2 = Pop(r, "Gleam2", gleam, WHITE, 1.2f, 0.35f, 0.3f, 8);
        g2.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
        g2.GetComponent<FxPart>().spinSpeed = -180f;
        Pop(r, "Ring", ring, GOLD, 2.4f, 0.35f, 0.2f, 5);
        var c = Pop(r, "Ring2", ring, CYAN, 1.7f, 0.35f, 0.2f, 5);
        c.GetComponent<FxPart>().delay = 0.08f;
    }

    // 5 별빛 쏟아짐: 금빛 별이 사방으로 튀었다 떨어짐 + 번쩍 + 고리
    static void Crit5(Transform r)
    {
        Pop(r, "Flash", glow, GOLD, 2f, 0.25f, 0.4f, 4);
        var ps = Scatter(r, "Stars", star, WHITE, GOLD, 12, 3f, 5f, 0.16f, 0.26f, 0.6f, 1f, 7);
        Spin(ps, 5f);
        Scatter(r, "Prism", glow, CYAN, PINK, 10, 2f, 4f, 0.1f, 0.16f, 0.5f);
        Pop(r, "Ring", softRing, GOLD, 2.4f, 0.35f, 0.2f, 5);
    }
    #endregion

    #region ② 휘말린 적마다 6~9 (작게)
    // 6 반짝: 작은 4갈래 금빛 반짝
    static void Hit6(Transform r)
    {
        var g = Pop(r, "Gleam", gleam, GOLD, 0.7f, 0.22f, 0.3f, 7);
        g.GetComponent<FxPart>().spinSpeed = 200f;
        Pop(r, "Flash", glow, LIGHT, 0.6f, 0.18f, 0.4f, 6);
    }

    // 7 조각: 하늘·분홍 작은 수정 조각이 튐
    static void Hit7(Transform r)
    {
        Pop(r, "Flash", glow, CYAN, 0.6f, 0.18f, 0.4f, 6);
        var a = Scatter(r, "ShardsC", shard, WHITE, CYAN, 3, 2f, 3f, 0.1f, 0.15f, 0.35f, 0.5f);
        Spin(a, 6f);
        var b = Scatter(r, "ShardsP", shard, WHITE, PINK, 3, 2f, 3f, 0.1f, 0.15f, 0.35f, 0.5f);
        Spin(b, 6f);
    }

    // 8 빛 꽂힘: 위에서 금빛 줄기가 꽂히며 번쩍
    static void Hit8(Transform r)
    {
        var pin = Pop(r, "Pin", ray != null ? ray : glow, LIGHT, 1.1f, 0.25f, 1f, 7, new Vector3(0f, 0.35f, 0f), new Vector3(1.6f, 0.35f, 1f));
        pin.transform.localRotation = Quaternion.Euler(0f, 0f, 90f); // 가로 빛줄기 → 세로
        var p = pin.GetComponent<FxPart>();
        p.moveFrom = new Vector3(0f, 0.6f, 0f);
        p.moveTime = 0.08f;
        Pop(r, "Flash", glow, GOLD, 0.8f, 0.2f, 0.4f, 6);
        Pop(r, "Ring", softRing, GOLD, 0.8f, 0.22f, 0.2f, 5);
    }

    // 9 작은 별: 금빛 별이 돌며 커졌다 사라짐
    static void Hit9(Transform r)
    {
        var s = Pop(r, "Star", star, GOLD, 0.45f, 0.3f, 1.5f, 7);
        s.GetComponent<FxPart>().spinSpeed = 360f;
        Pop(r, "Flash", glow, LIGHT, 0.6f, 0.18f, 0.4f, 6);
    }
    #endregion
}
