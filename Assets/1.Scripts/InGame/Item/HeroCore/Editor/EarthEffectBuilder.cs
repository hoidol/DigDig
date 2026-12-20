using System.IO;
using UnityEditor;
using UnityEngine;

// (2026-12-20 사용자) 코어 대지 효과를 바람(WindBurst)처럼 만화풍(흰빛 테두리 + 채움)으로 → EffectMaker로 비교
// - 메뉴 Tools/Item/Create Earth Effect Candidates (EffectMaker): 3.Prefabs/Effect/Earth 후보 9개(다시 실행하면 새로), 칸 = 가까운 적
//   1 Quake_Dust · 2 Quake_Rock = 지진(2단계 A 충격파) / 3 Spike_Single · 4 Spike_Cluster = 대지의 가시(4단계 B)
//   5 Crack_Spread · 6 Crack_Glow = 균열(2단계 B) / 7 Fissure = 지각 붕괴(4단계 A, 경로 한 칸) / 8 Hit_Rock = 대지 스턴 적중(1단계)
//   9 Stun_Rocks = 스턴 표시(머리 위 돌 조각이 돎, 반복)
// - 아직 게임 연결 없음 → 고르면 EffectType 추가 + Resources/Effect로 복사 + 코드 연결
// 새 그림(없을 때만 만듦, 다시 그리려면 png 지우고 메뉴): 2.Sprites/Effect/FxToonDust(흙먼지 구름) · FxRockSpike(바위 가시, 피벗 아래) · FxRockChunk(돌 조각)
//   크랙 = 기존 FxCrack(대검 떨어질 때 쓰는 금)
public static class EarthEffectBuilder
{
    const string DIR = "Assets/3.Prefabs/Effect/Earth";
    const string MATERIAL_PATH = DIR + "/EarthParticle.mat";
    const string SPRITE_DIR = "Assets/2.Sprites/Effect";
    const string FRONT = "OverDefault";
    const string BACK = "UnderDefault";
    const int SIZE = 256;

    static readonly Color DUST_LIGHT = new Color(0.86f, 0.68f, 0.47f);
    static readonly Color DUST_DEEP = new Color(0.55f, 0.38f, 0.24f);
    static readonly Color RIM = new Color(1f, 0.93f, 0.8f);
    static readonly Color ROCK_LIT = new Color(0.74f, 0.57f, 0.4f);
    static readonly Color ROCK_DARK = new Color(0.47f, 0.33f, 0.23f);
    static readonly Color EARTH = new Color(0.78f, 0.55f, 0.3f);
    static readonly Color GLOW = new Color(1f, 0.72f, 0.35f);
    static readonly Color WHITE = Color.white;

    public static readonly string[] NAMES =
    {
        "Earth_1_Quake_Dust", "Earth_2_Quake_Rock", "Earth_3_Spike_Single", "Earth_4_Spike_Cluster",
        "Earth_5_Crack_Spread", "Earth_6_Crack_Glow", "Earth_7_Fissure", "Earth_8_Hit_Rock", "Earth_9_Stun_Rocks",
    };
    // (2026-12-20 사용자) 대지의 가시 다시: 작은 가시가 여러 개 촘촘하게 빠르게 찌르듯 → 칸 1~3 (EffectMaker), 고르기 = Use Earth Spike/N
    public static readonly string[] SPIKE_NAMES = { "Spike_A_Needles", "Spike_B_Rapid", "Spike_C_Ring" };
    const string SPIKE_RES_PATH = "Assets/Resources/Effect/EarthSpikeEffect.prefab";
    static string PathOf(string name) => $"{DIR}/{name}.prefab";

    static Sprite dust, spike, chunk, crack, softRing, glow;
    static Material mat;

    [MenuItem("Tools/Item/Create Earth Effect Candidates (EffectMaker)")]
    public static void CreateCandidates()
    {
        Directory.CreateDirectory(DIR);
        LoadSprites();
        mat = EnsureMaterial();
        System.Action<Transform>[] builds = { QuakeDust1, QuakeRock2, SpikeSingle3, SpikeCluster4, CrackSpread5, CrackGlow6, Fissure7, HitRock8, StunRocks9 };
        for (int i = 0; i < NAMES.Length; i++)
            Save(NAMES[i], builds[i], loop: i == 8);
        System.Action<Transform>[] spikes = { NeedlesA, RapidB, RingC };
        for (int i = 0; i < SPIKE_NAMES.Length; i++)
        {
            Random.InitState(1234 + i); // 다시 만들어도 같은 배치
            Save(SPIKE_NAMES[i], spikes[i], loop: false, hold: 0.45f);
        }
        AssetDatabase.SaveAssets();
        if (AssetDatabase.LoadAssetAtPath<GameObject>(SPIKE_RES_PATH) == null)
            UseSpike(0);
        SetupEffectMaker();
        Debug.Log($"[EarthEffectBuilder] 후보 {NAMES.Length}개 → {DIR}. EffectMaker 씬을 플레이해서 비교");
    }

    [MenuItem("Tools/Item/Setup EffectMaker For Earth Effect")]
    static void SetupOnly() => SetupEffectMaker();

    // (2026-12-20 사용자) 5 Crack_Spread = 땅 갈라짐, 8 Hit_Rock = 돌 튐 → 게임에 연결
    [MenuItem("Tools/Item/Use Earth Effects (5 Crack + 8 Hit)")]
    public static void UseChosen()
    {
        Use(4, "Assets/Resources/Effect/EarthCrackEffect.prefab", EffectType.EarthCrack);
        Use(7, "Assets/Resources/Effect/EarthHitEffect.prefab", EffectType.EarthHit);
    }

    // (2026-12-20 사용자) 지각 붕괴에 흙먼지 → 흙먼지 구름이 뭉게뭉게 피어올라 퍼짐 (반경 1 = 크기 1)
    [MenuItem("Tools/Item/Build Earth Dust Effect")]
    public static void BuildDust()
    {
        Directory.CreateDirectory(DIR);
        LoadSprites();
        mat = EnsureMaterial();
        Random.InitState(5555);
        Save("Earth_Dust", QuakeDustCloud, loop: false, hold: 1f);
        AssetDatabase.SaveAssets();
        UsePath(PathOf("Earth_Dust"), "Assets/Resources/Effect/EarthDustEffect.prefab", EffectType.EarthDust);
    }

    static void QuakeDustCloud(Transform b)
    {
        // 땅 위로 낮게 퍼지는 흙먼지 (납작)
        var low = Dust(b, "LowDust", count: 7, speed: 2.4f, size: 0.6f, life: 0.9f, arc: 360f, radius: 0.25f);
        low.transform.localScale = new Vector3(1f, 0.55f, 1f);
        // 위로 뭉게뭉게 피어오르는 큰 흙먼지 (조금 늦게, 천천히)
        var up = Dust(b, "RiseDust", count: 6, speed: 1.4f, size: 0.75f, life: 1.1f, arc: 120f, radius: 0.3f);
        var main = up.main;
        main.startDelay = 0.06f;
        main.gravityModifier = -0.12f;
        var col = up.colorOverLifetime;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(WHITE, 0f), new GradientColorKey(WHITE, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.9f, 0.15f), new GradientAlphaKey(0.75f, 0.55f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        Debris(b, count: 5, speed: 3f, size: 0.12f);
    }

    // (2026-12-20 사용자) 대지 스턴 = 후보 9 머리 위에서 돌 조각 3개가 빙빙 (스턴 동안 적을 따라다님)
    const string STUN_RES_PATH = "Assets/Resources/Effect/EarthStunEffect.prefab";
    [MenuItem("Tools/Item/Use Earth Stun (9 Stun Rocks)")]
    public static void UseStun()
    {
        UsePath(PathOf(NAMES[8]), STUN_RES_PATH, EffectType.EarthStun);
        SetupStunPreview();
    }

    // EffectMaker: 1 스턴(게임 적용, 적을 따라다님) · 2 균열 · 3 돌 튐 · 4 흙먼지 · 5 가시
    static void SetupStunPreview()
    {
        System.Type type = System.Type.GetType("EffectMaker.EffectMakerSettings, Slime.EffectMaker");
        if (type == null)
            return;
        object s = type.GetMethod("Load").Invoke(null, null);
        int enemy = (int)System.Enum.Parse(type.Assembly.GetType("EffectMaker.SpawnTarget"), "NearestEnemy");
        string R = "Assets/Resources/Effect/";
        var cells = new[] { STUN_RES_PATH, R + "EarthCrackEffect.prefab", R + "EarthHitEffect.prefab", R + "EarthDustEffect.prefab", SPIKE_RES_PATH, "", "", "", "" };
        var targets = new int[9];
        for (int i = 0; i < 9; i++)
            targets[i] = enemy;
        type.GetField("cellPaths").SetValue(s, cells);
        type.GetField("cellTargets").SetValue(s, targets);
        type.GetField("usage").SetValue(s, "코어 대지 (1 스턴 돌 · 2 균열 · 3 돌 튐 · 4 흙먼지 · 5 가시)");
        type.GetField("followTarget").SetValue(s, true);
        type.GetField("interval").SetValue(s, 1.5f);
        type.GetField("maxLife").SetValue(s, 1.2f);
        type.GetField("effectScale").SetValue(s, 1f);
        type.GetMethod("Save").Invoke(s, null);
    }

    [MenuItem("Tools/Item/Use Earth Spike/A Needles")] static void S1() => UseSpike(0);
    [MenuItem("Tools/Item/Use Earth Spike/B Rapid")] static void S2() => UseSpike(1);
    [MenuItem("Tools/Item/Use Earth Spike/C Ring")] static void S3() => UseSpike(2);
    static void UseSpike(int i) => UsePath(PathOf(SPIKE_NAMES[i]), SPIKE_RES_PATH, EffectType.EarthSpike);

    static void Use(int i, string dst, EffectType type) => UsePath(PathOf(NAMES[i]), dst, type);

    static void UsePath(string src, string dst, EffectType type)
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(src) == null)
        {
            Debug.LogWarning($"[EarthEffectBuilder] 후보 없음: {src} → Create Earth Effect Candidates 먼저");
            return;
        }
        AssetDatabase.DeleteAsset(dst);
        AssetDatabase.CopyAsset(src, dst);
        var root = PrefabUtility.LoadPrefabContents(dst);
        root.GetComponent<FxEffect>().effectType = type;
        PrefabUtility.SaveAsPrefabAsset(root, dst);
        PrefabUtility.UnloadPrefabContents(root);
        AssetDatabase.SaveAssets();
        Debug.Log($"[EarthEffectBuilder] {Path.GetFileNameWithoutExtension(src)} → {dst} ({type})");
    }

    #region 후보 (반경 약 1 = 크기 1)
    // 1 지진 (흙먼지): 바닥 금 + 퍼지는 흙 고리 + 흙먼지 구름이 사방으로 + 돌 조각이 튀어 떨어짐
    static void QuakeDust1(Transform b)
    {
        Burst(b, "Crack", crack, WHITE, 0.9f, BACK, 20, 1.6f, time: 0.7f, from: 0.4f, to: 1f, fade: 0.55f);
        Burst(b, "Ring", softRing, EARTH, 0.85f, BACK, 21, 2f, time: 0.35f, from: 0.2f, to: 1f, fade: 0.3f);
        Burst(b, "Flash", glow, RIM, 0.7f, FRONT, 14, 1f, time: 0.2f, from: 0.4f, to: 1.6f, fade: 0.2f);
        var d = Dust(b, "Dust", count: 8, speed: 2.6f, size: 0.55f, life: 0.7f, arc: 360f, radius: 0.3f);
        d.transform.localScale = new Vector3(1f, 0.6f, 1f); // 땅 위로 납작하게 퍼짐
        Debris(b, count: 8, speed: 4f, size: 0.16f);
    }

    // 2 지진 (바위): 둘레에 바위 가시 5개가 솟음 + 흙 고리 + 가운데 흙먼지
    static void QuakeRock2(Transform b)
    {
        Burst(b, "Crack", crack, WHITE, 0.8f, BACK, 20, 1.5f, time: 0.7f, from: 0.4f, to: 1f, fade: 0.55f);
        Burst(b, "Ring", softRing, EARTH, 0.8f, BACK, 21, 2f, time: 0.35f, from: 0.2f, to: 1f, fade: 0.3f);
        for (int i = 0; i < 5; i++)
        {
            float a = (90f + i * 72f) * Mathf.Deg2Rad;
            var sp = Spike(b, $"Spike{i}", new Vector2(Mathf.Cos(a) * 0.65f, Mathf.Sin(a) * 0.4f), 0.45f + 0.1f * (i % 2), delay: 0.03f * i);
            sp.sortingOrder = Mathf.Sin(a) > 0f ? 8 : 12; // 뒤쪽 가시는 뒤로
        }
        Dust(b, "Dust", count: 5, speed: 1.6f, size: 0.5f, life: 0.6f, arc: 360f, radius: 0.15f).transform.localScale = new Vector3(1f, 0.6f, 1f);
        Debris(b, count: 6, speed: 3.5f, size: 0.14f);
    }

    // 3 가시 하나: 발밑에서 큰 바위 가시 + 양옆 작은 가시 + 밑동 흙먼지
    static void SpikeSingle3(Transform b)
    {
        Burst(b, "Crack", crack, WHITE, 0.7f, BACK, 20, 0.9f, time: 0.5f, from: 0.4f, to: 1f, fade: 0.5f);
        Spike(b, "SpikeL", new Vector2(-0.2f, -0.05f), 0.4f, delay: 0.04f).sortingOrder = 9;
        Spike(b, "SpikeR", new Vector2(0.22f, -0.04f), 0.45f, delay: 0.06f).sortingOrder = 9;
        Spike(b, "Spike", new Vector2(0f, -0.12f), 0.75f, delay: 0f).sortingOrder = 11;
        Dust(b, "Dust", count: 4, speed: 1.2f, size: 0.38f, life: 0.55f, arc: 180f, radius: 0.15f, y: -0.12f);
        Debris(b, count: 4, speed: 3f, size: 0.12f);
    }

    // 4 가시 무더기: 둥글게 모인 가시 5개(키 들쭉날쭉) + 바닥 금 + 흙먼지
    static void SpikeCluster4(Transform b)
    {
        Burst(b, "Crack", crack, WHITE, 0.8f, BACK, 20, 1.1f, time: 0.55f, from: 0.4f, to: 1f, fade: 0.5f);
        Vector2[] pos = { new Vector2(0f, 0.08f), new Vector2(-0.24f, 0f), new Vector2(0.24f, 0.02f), new Vector2(-0.12f, -0.14f), new Vector2(0.14f, -0.15f) };
        float[] h = { 0.7f, 0.5f, 0.55f, 0.42f, 0.46f };
        for (int i = 0; i < pos.Length; i++)
            Spike(b, $"Spike{i}", pos[i], h[i], delay: 0.025f * i).sortingOrder = 8 + Mathf.RoundToInt(-pos[i].y * 20f) + 4;
        Dust(b, "Dust", count: 5, speed: 1.4f, size: 0.42f, life: 0.6f, arc: 200f, radius: 0.25f, y: -0.12f);
        Debris(b, count: 6, speed: 3.2f, size: 0.13f);
    }

    // 5 균열: 금이 빠르게 퍼짐 + 작은 돌 조각 + 흙먼지 조금
    static void CrackSpread5(Transform b)
    {
        Burst(b, "Crack", crack, WHITE, 1f, BACK, 20, 1.1f, time: 0.45f, from: 0.15f, to: 1f, fade: 0.55f);
        Burst(b, "Crack2", crack, EARTH, 0.7f, BACK, 19, 1.3f, time: 0.5f, from: 0.1f, to: 1f, fade: 0.5f).transform.localRotation = Quaternion.Euler(0, 0, 60f);
        Dust(b, "Dust", count: 3, speed: 1f, size: 0.3f, life: 0.5f, arc: 360f, radius: 0.2f).transform.localScale = new Vector3(1f, 0.6f, 1f);
        Debris(b, count: 5, speed: 2.5f, size: 0.1f);
    }

    // 6 균열 (빛): 금 아래로 뜨거운 빛이 새어 나옴(맥박) + 떠오르는 흙 알갱이
    static void CrackGlow6(Transform b)
    {
        var g = Burst(b, "Glow", glow, GLOW, 0.75f, BACK, 19, 1.4f, time: 0.6f, from: 0.5f, to: 1f, fade: 0.6f);
        g.transform.localScale = new Vector3(1.4f, 0.8f, 1f);
        Burst(b, "Crack", crack, WHITE, 1f, BACK, 20, 1.1f, time: 0.45f, from: 0.15f, to: 1f, fade: 0.6f);
        var ps = NewParticles(b, "Motes", chunk, loop: false, order: 12);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.7f);
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.1f);
        main.startColor = GLOW;
        var em = ps.emission;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, 8) });
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.35f;
        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.x = new ParticleSystem.MinMaxCurve(0f, 0f);
        vel.y = new ParticleSystem.MinMaxCurve(0.6f, 1.2f);
        vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
        Fade(ps, 0.5f);
    }

    // 7 지각 붕괴 한 칸: 길쭉한 금(경로 방향 = 오른쪽) + 금을 따라 흙먼지 3개 + 돌 조각
    static void Fissure7(Transform b)
    {
        var c = Burst(b, "Crack", crack, WHITE, 1f, BACK, 20, 1f, time: 0.4f, from: 0.2f, to: 1f, fade: 0.6f);
        c.transform.localScale = new Vector3(1.8f, 0.7f, 1f);
        var d = Dust(b, "Dust", count: 4, speed: 1.2f, size: 0.42f, life: 0.6f, arc: 360f, radius: 0.2f);
        var shape = d.shape;
        shape.shapeType = ParticleSystemShapeType.SingleSidedEdge; // 금을 따라 한 줄
        shape.radius = 0.7f;
        Debris(b, count: 6, speed: 3f, size: 0.13f);
    }

    // 8 스턴 적중: 돌 조각이 튀고 작은 흙먼지 + 번쩍 (작게)
    static void HitRock8(Transform b)
    {
        Burst(b, "Flash", glow, RIM, 0.8f, FRONT, 14, 1f, time: 0.18f, from: 0.3f, to: 0.9f, fade: 0.2f);
        Dust(b, "Dust", count: 3, speed: 1.2f, size: 0.3f, life: 0.45f, arc: 360f, radius: 0.1f);
        Debris(b, count: 7, speed: 3.2f, size: 0.12f);
    }

    // 9 스턴 표시 (반복): 머리 위에서 돌 조각 3개가 빙빙 (스턴 별처럼)
    static void StunRocks9(Transform b)
    {
        var holder = new GameObject("Orbit").transform;
        holder.SetParent(b, false);
        holder.localPosition = new Vector3(0f, 0.75f, 0f);
        for (int i = 0; i < 3; i++)
        {
            var sr = Sprite(holder, $"Rock{i}", chunk, WHITE, 1f, FRONT, 15, 0.24f + 0.04f * i);
            var o = sr.gameObject.AddComponent<FxOrbit>();
            o.radiusX = 0.3f;
            o.radiusY = 0.1f;
            o.speed = 260f;
            o.phase = i * 120f;
            o.selfSpin = 220f;
        }
        var dust = Sprite(holder, "Dust", glow, DUST_LIGHT, 0.35f, FRONT, 13, 0.7f);
        dust.transform.localScale = new Vector3(0.8f, 0.3f, 1f);
    }
    #endregion

    #region 대지의 가시 (작게·촘촘하게·빠르게 찌름, 적 발밑 반경 약 0.35)
    // 가는 가시 하나: 0.28초 안에 확 솟고(0.2 → 1) 45%부터 사라짐
    static void Needle(Transform b, string name, Vector2 pos, float h, float delay, float tilt = 0f)
    {
        var sr = Burst(b, name, spike, WHITE, 1f, FRONT, 10, 1f, time: 0.28f, from: 0.2f, to: 1f, fade: 0.45f, delay: delay);
        h *= 1.3f; // (2026-12-20) 화면에서 잘 보이게
        sr.transform.localScale = new Vector3(h * 0.5f, h, 1f); // 가늘게
        sr.transform.localPosition = pos;
        sr.transform.localRotation = Quaternion.Euler(0, 0, tilt + Random.Range(-10f, 10f));
        sr.sortingOrder = 10 + Mathf.RoundToInt(-pos.y * 30f); // 앞(아래)쪽 가시가 위에
    }

    static void SmallBits(Transform b)
    {
        Burst(b, "Crack", crack, WHITE, 0.6f, BACK, 20, 0.6f, time: 0.35f, from: 0.3f, to: 1f, fade: 0.5f);
        Dust(b, "Dust", count: 3, speed: 0.9f, size: 0.22f, life: 0.35f, arc: 180f, radius: 0.2f, y: -0.05f);
        Debris(b, count: 4, speed: 2.4f, size: 0.08f);
    }

    // A 바늘: 가는 가시 12개가 거의 동시에(0~0.08초) 빽빽하게
    static void NeedlesA(Transform b)
    {
        SmallBits(b);
        for (int i = 0; i < 12; i++)
        {
            Vector2 p = Random.insideUnitCircle * 0.32f;
            p.y *= 0.55f;
            Needle(b, $"Needle{i}", p, Random.Range(0.22f, 0.4f), Random.Range(0f, 0.08f));
        }
    }

    // B 연속 찌르기: 8개씩 3번(0 · 0.1 · 0.2초), 자리를 바꿔 가며 콕콕콕
    static void RapidB(Transform b)
    {
        SmallBits(b);
        for (int w = 0; w < 3; w++)
            for (int i = 0; i < 8; i++)
            {
                Vector2 p = Random.insideUnitCircle * 0.3f;
                p.y *= 0.55f;
                Needle(b, $"Needle{w}_{i}", p, Random.Range(0.2f, 0.36f), w * 0.1f + Random.Range(0f, 0.03f));
            }
    }

    // C 고리: 발밑 둘레에서 바깥으로 기운 가시 10개가 돌아가며 + 가운데 3개
    static void RingC(Transform b)
    {
        SmallBits(b);
        for (int i = 0; i < 10; i++)
        {
            float a = i * 36f * Mathf.Deg2Rad;
            var p = new Vector2(Mathf.Cos(a) * 0.3f, Mathf.Sin(a) * 0.16f);
            Needle(b, $"Ring{i}", p, Random.Range(0.25f, 0.36f), i * 0.012f, tilt: -Mathf.Cos(a) * 25f);
        }
        for (int i = 0; i < 3; i++)
            Needle(b, $"Center{i}", new Vector2((i - 1) * 0.08f, 0f), 0.42f - 0.06f * Mathf.Abs(i - 1), 0.06f + i * 0.02f);
    }
    #endregion

    #region 부품
    static void Save(string name, System.Action<Transform> build, bool loop, float hold = 0.8f)
    {
        var root = new GameObject(name);
        try
        {
            var body = new GameObject("Body").transform;
            body.SetParent(root.transform, false);
            var tint = root.AddComponent<FxTint>();
            tint.color = WHITE; // 색은 그림에 들어 있음
            build(body);
            var fx = root.AddComponent<FxEffect>();
            fx.effectType = EffectType.StoneBreak; // 후보용 (게임에 연결할 때 새 EffectType으로 바꿈)
            fx.fadeIn = loop ? 0.12f : 0f;
            fx.hold = loop ? 0f : hold;
            fx.fadeOut = 0.25f;
            fx.body = body;
            fx.appearFrom = loop ? 0.6f : 1f;
            PrefabUtility.SaveAsPrefabAsset(root, PathOf(name));
        }
        finally { Object.DestroyImmediate(root); }
    }

    static SpriteRenderer Sprite(Transform parent, string name, Sprite sprite, Color color, float alpha, string layer, int order, float size)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localScale = Vector3.one * size;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.color = new Color(color.r, color.g, color.b, alpha);
        sr.sortingLayerName = layer;
        sr.sortingOrder = order;
        return sr;
    }

    // 한 번 커지며 사라지는 그림
    static SpriteRenderer Burst(Transform parent, string name, Sprite sprite, Color color, float alpha, string layer, int order, float size,
        float time, float from, float to, float fade, float delay = 0f)
    {
        var sr = Sprite(parent, name, sprite, color, alpha, layer, order, size);
        var p = sr.gameObject.AddComponent<FxPart>();
        p.burstTime = time;
        p.startScale = from;
        p.endScale = to;
        p.fadeFrom = fade;
        p.delay = delay;
        return sr;
    }

    // 바위 가시: 피벗이 아래라 땅에서 솟아오름 (빠르게 솟고 잠깐 있다 사라짐)
    static SpriteRenderer Spike(Transform parent, string name, Vector2 pos, float height, float delay)
    {
        // 0.9초 중 앞쪽에서 거의 다 솟고(0.35 → 1, 빠르게 커졌다 느려짐) 75%부터 사라짐. 키 ×1.6
        var sr = Burst(parent, name, spike, WHITE, 1f, FRONT, 10, height * 1.6f, time: 0.9f, from: 0.35f, to: 1f, fade: 0.75f, delay: delay);
        sr.transform.localPosition = pos;
        sr.transform.localRotation = Quaternion.Euler(0, 0, Random.Range(-12f, 12f));
        return sr;
    }

    static ParticleSystem NewParticles(Transform parent, string name, Sprite sprite, bool loop, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.playOnAwake = true;
        main.loop = loop;
        main.duration = 1f;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        main.startColor = WHITE;
        main.maxParticles = 60;
        var em = ps.emission;
        em.rateOverTime = 0f;
        var sheet = ps.textureSheetAnimation;
        sheet.enabled = true;
        sheet.mode = ParticleSystemAnimationMode.Sprites;
        sheet.SetSprite(0, sprite);
        var rend = go.GetComponent<ParticleSystemRenderer>();
        rend.sharedMaterial = mat;
        rend.sortingLayerName = FRONT;
        rend.sortingOrder = order;
        return ps;
    }

    static void Fade(ParticleSystem ps, float holdUntil)
    {
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(WHITE, 0f), new GradientColorKey(WHITE, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, holdUntil), new GradientAlphaKey(0f, 1f) });
        col.color = g;
    }

    // 흙먼지 구름: 퍼지며 느려지고 커짐
    static ParticleSystem Dust(Transform b, string name, int count, float speed, float size, float life, float arc, float radius, float y = 0f)
    {
        var ps = NewParticles(b, name, dust, false, 13);
        ps.transform.localPosition = new Vector3(0f, y, 0f);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.8f, life);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.6f, speed);
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.7f, size);
        main.startRotation = new ParticleSystem.MinMaxCurve(-0.4f, 0.4f);
        var em = ps.emission;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = radius;
        shape.arc = arc;
        shape.rotation = new Vector3(0f, 0f, arc >= 360f ? 0f : 90f - arc * 0.5f); // 호 가운데가 위
        var lim = ps.limitVelocityOverLifetime;
        lim.enabled = true;
        lim.dampen = 0.25f;
        lim.limit = speed * 0.12f;
        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 0.3f), new Keyframe(0.35f, 1f), new Keyframe(1, 1.2f)));
        Fade(ps, 0.5f);
        return ps;
    }

    // 돌 조각: 위로 튀었다가 떨어짐 (돌며)
    static void Debris(Transform b, int count, float speed, float size)
    {
        var ps = NewParticles(b, "Debris", chunk, false, 14);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.7f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.5f, speed);
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.gravityModifier = 1.1f;
        main.simulationSpace = ParticleSystemSimulationSpace.World; // 튄 조각은 제자리에서 떨어짐
        var em = ps.emission;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.15f;
        shape.arc = 140f;
        shape.rotation = new Vector3(0f, 0f, 20f); // 위쪽 140°
        var rot = ps.rotationOverLifetime;
        rot.enabled = true;
        rot.z = new ParticleSystem.MinMaxCurve(-8f, 8f);
        Fade(ps, 0.7f);
    }

    static Material EnsureMaterial()
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>(MATERIAL_PATH);
        if (m != null)
            return m;
        m = new Material(Shader.Find("Sprites/Default"));
        AssetDatabase.CreateAsset(m, MATERIAL_PATH);
        return m;
    }
    #endregion

    #region 그림
    static void LoadSprites()
    {
        dust = EnsureSprite("FxToonDust", DustPixel, new Vector2(0.5f, 0.5f));
        spike = EnsureSprite("FxRockSpike", SpikePixel, new Vector2(0.5f, 0.02f)); // 피벗 = 아래 (땅에서 솟음)
        chunk = EnsureSprite("FxRockChunk", ChunkPixel, new Vector2(0.5f, 0.5f));
        crack = Load("FxCrack");
        softRing = Load("FxSoftRing");
        glow = Load("FxCoreGlow");
    }

    static float R(float x, float y) => Mathf.Sqrt(x * x + y * y);

    static readonly Vector3[] LOBES =
    {
        new Vector3(0f, -0.15f, 0.5f), new Vector3(-0.45f, -0.3f, 0.34f), new Vector3(0.44f, -0.28f, 0.36f),
        new Vector3(-0.2f, 0.25f, 0.4f), new Vector3(0.26f, 0.22f, 0.38f),
    };

    // 흙먼지 구름 (민트 구름과 같은 모양, 흙색 + 밝은 베이지 테두리)
    static Color DustPixel(float x, float y)
    {
        float d = float.MaxValue;
        foreach (var l in LOBES)
            d = Mathf.Min(d, R(x - l.x, y - l.y) - l.z);
        if (d > 0.06f)
            return Color.clear;
        if (d > 0f)
            return new Color(RIM.r, RIM.g, RIM.b, (1f - d / 0.06f) * 0.5f);
        if (d > -0.08f)
        {
            float k = 1f + d / 0.08f;
            Color c = Color.Lerp(DUST_LIGHT, RIM, k);
            return new Color(c.r, c.g, c.b, Mathf.Lerp(0.85f, 1f, k));
        }
        float inner = Mathf.Clamp01(-d / 0.45f);
        Color f = Color.Lerp(DUST_LIGHT, DUST_DEEP, inner * 0.7f);
        return new Color(f.r, f.g, f.b, Mathf.Lerp(0.85f, 0.6f, inner));
    }

    static readonly Vector2[] SPIKE =
    {
        new Vector2(-0.42f, -0.98f), new Vector2(0.46f, -0.98f), new Vector2(0.36f, -0.35f), new Vector2(0.2f, 0.3f),
        new Vector2(0.03f, 0.97f), new Vector2(-0.18f, 0.25f), new Vector2(-0.36f, -0.4f),
    };

    static readonly Vector2[] CHUNK =
    {
        new Vector2(-0.7f, -0.45f), new Vector2(0.1f, -0.85f), new Vector2(0.75f, -0.35f), new Vector2(0.65f, 0.45f),
        new Vector2(-0.05f, 0.8f), new Vector2(-0.75f, 0.3f),
    };

    // 바위 가시: 각진 뾰족 바위, 왼쪽 면 밝게 · 오른쪽 면 어둡게 (만화 면 나눔) + 밝은 테두리 + 가운데 금 한 줄
    static Color SpikePixel(float x, float y) => Rock(SPIKE, x, y, splitX: Mathf.Lerp(0.03f, 0.05f, (y + 1f) * 0.5f));

    static Color ChunkPixel(float x, float y) => Rock(CHUNK, x, y, splitX: 0.1f - y * 0.3f);

    static Color Rock(Vector2[] poly, float x, float y, float splitX)
    {
        var p = new Vector2(x, y);
        float dist = float.MaxValue;
        bool inside = false;
        for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
        {
            Vector2 a = poly[j], b = poly[i];
            if ((b.y > y) != (a.y > y) && x < (a.x - b.x) * (y - b.y) / (a.y - b.y) + b.x)
                inside = !inside;
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            dist = Mathf.Min(dist, Vector2.Distance(p, a + ab * t));
        }
        if (!inside)
            return dist < 0.05f ? new Color(RIM.r, RIM.g, RIM.b, (1f - dist / 0.05f) * 0.5f) : Color.clear; // 바깥 번짐
        if (dist < 0.07f)
        {
            float k = 1f - dist / 0.07f;
            Color c = Color.Lerp(ROCK_LIT, RIM, k);
            return new Color(c.r, c.g, c.b, 1f);
        }
        Color face = x < splitX ? ROCK_LIT : ROCK_DARK;
        if (Mathf.Abs(x - splitX) < 0.015f)
            face = Color.Lerp(face, ROCK_DARK * 0.8f, 0.6f); // 면 사이 금
        return new Color(face.r, face.g, face.b, 1f);
    }

    static Sprite EnsureSprite(string name, System.Func<float, float, Color> pixel, Vector2 pivot)
    {
        string path = $"{SPRITE_DIR}/{name}.png";
        if (!File.Exists(path))
        {
            var tex = new Texture2D(SIZE, SIZE, TextureFormat.RGBA32, false);
            for (int py = 0; py < SIZE; py++)
                for (int px = 0; px < SIZE; px++)
                    tex.SetPixel(px, py, pixel((px + 0.5f) / SIZE * 2f - 1f, (py + 0.5f) / SIZE * 2f - 1f));
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = SIZE;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            var ts = new TextureImporterSettings();
            importer.ReadTextureSettings(ts);
            ts.spriteAlignment = (int)SpriteAlignment.Custom;
            ts.spritePivot = pivot;
            importer.SetTextureSettings(ts);
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    static Sprite Load(string name)
    {
        var s = AssetDatabase.LoadAssetAtPath<Sprite>($"{SPRITE_DIR}/{name}.png");
        if (s == null)
            Debug.LogWarning($"[EarthEffectBuilder] 그림 없음: {SPRITE_DIR}/{name}.png");
        return s;
    }
    #endregion

    static void SetupEffectMaker()
    {
        System.Type type = System.Type.GetType("EffectMaker.EffectMakerSettings, Slime.EffectMaker");
        if (type == null)
        {
            Debug.LogWarning("[EarthEffectBuilder] EffectMaker 설정 타입을 못 찾음");
            return;
        }
        object s = type.GetMethod("Load").Invoke(null, null);
        void Set(string field, object value) => type.GetField(field).SetValue(s, value);
        object Enum(string field, string v) => System.Enum.Parse(type.GetField(field).FieldType, v);
        int enemy = (int)System.Enum.Parse(type.Assembly.GetType("EffectMaker.SpawnTarget"), "NearestEnemy");
        var cells = new string[9];
        var targets = new int[9];
        for (int i = 0; i < 9; i++)
        {
            // (2026-12-20 사용자) 칸 1~3 = 대지의 가시 새 후보, 4 = 지금 쓰는 5 균열, 5 = 지금 쓰는 8 돌 튐
            cells[i] = i < SPIKE_NAMES.Length ? PathOf(SPIKE_NAMES[i]) : i == 3 ? PathOf(NAMES[4]) : i == 4 ? PathOf(NAMES[7]) : "";
            targets[i] = enemy;
        }
        Set("cellPaths", cells);
        Set("cellTargets", targets);
        Set("usage", "코어 대지 (1~3 대지의 가시 새 후보 · 4 균열 · 5 돌 튐)");
        Set("nameFilter", "");
        Set("casterType", Enum("casterType", "Slime"));
        Set("spawnTarget", Enum("spawnTarget", "NearestEnemy"));
        Set("followTarget", true);
        Set("interval", 1f);
        Set("loopTime", 2f);
        Set("maxLife", 2.5f);
        Set("effectScale", 1f);
        Set("offsetY", 0f);
        Set("enemySpeed", 30f);
        string folders = (string)type.GetField("folders").GetValue(s);
        if (!folders.Contains(DIR) && !folders.Contains("Assets/3.Prefabs/Effect"))
            Set("folders", folders + ";" + DIR);
        type.GetMethod("Save").Invoke(s, null);
    }
}
