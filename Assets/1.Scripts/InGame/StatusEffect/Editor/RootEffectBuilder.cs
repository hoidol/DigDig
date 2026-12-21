using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

// (2026-12-08 사용자) 토리 속박(RootEffect) 표시 후보 → EffectMaker로 비교
// - 메뉴 Tools/Minion/Create Root Effect Candidates (EffectMaker): 3.Prefabs/Effect/Root 에 후보 4개 (다시 실행하면 새로 만듦)
//     그림 = 2.Sprites/Minion/Weapon/thick_green_vines (발밑에서 솟아 감싸는 넝쿨, VineGrow) + 눈에 안 띄는 따끔따끔 가시 반짝임(작은 파티클)
//   + EffectMaker 설정 (용도 "토리 속박", 칸 1~4 = 가까운 적을 따라다님)
// - (2026-12-12 사용자) 메뉴 Tools/Minion/Create Root Effect Candidates 2 (EffectMaker): 2차 후보 10~14 (칸 1 = 지금 쓰는 것, 2~6 = 새 후보)
// - 메뉴 Tools/Minion/Use Root Effect/N: 고른 후보를 Resources/Effect/RootVineEffect 로 복사 → 게임 속박 표시(RootVineView)가 이걸 씀 (없으면 예전 코드 덩굴 선)
public static class RootEffectBuilder
{
    const string DIR = "Assets/3.Prefabs/Effect/Root";
    const string MATERIAL_PATH = DIR + "/RootParticle.mat";
    const string VINE_SPRITE = "Assets/2.Sprites/Minion/Weapon/thick_green_vines.png";
    const string SPRITE_DIR = "Assets/2.Sprites/Effect";
    public const string RESOURCE_PATH = "Assets/Resources/Effect/RootVineEffect.prefab";
    const string FRONT = "OverDefault";
    const string BACK = "UnderDefault";

    static readonly Color THORN = new Color(0.85f, 1f, 0.75f, 1f);
    static readonly Color DARK = new Color(0.6f, 0.75f, 0.55f, 1f);

    public static readonly string[] NAMES = { "Root_1_Single", "Root_2_Twin", "Root_3_Ring5", "Root_4_Ring8", "Root_5_Cage",
        "Root_6_Burst", "Root_7_Squeeze", "Root_8_Glow", "Root_9_Spiral",
        "Root_10_Wrap", "Root_11_CrossBind", "Root_12_TwinSqueeze", "Root_13_Sprout", "Root_14_ThornTwin" };
    // (2026-12-12 사용자) 2차 후보 5개 (10~14) — 지금 쓰는 2 Twin(RootVineEffect)과 비교
    static readonly int[] SECOND = { 9, 10, 11, 12, 13 };
    static string PathOf(string name) => $"{DIR}/{name}.prefab";

    static Sprite vine, spark, shard, dot, glow;
    static Material mat;

    [MenuItem("Tools/Minion/Create Root Effect Candidates (EffectMaker)")]
    public static void CreateCandidates()
    {
        Directory.CreateDirectory(DIR);
        vine = LoadVine();
        spark = Load("ImmuneSpark");
        shard = Load("ImmuneShard");
        dot = Load("ImmuneDot");
        glow = Load("ImmuneGlow");
        mat = EnsureMaterial();
        System.Action<Transform>[] builds = { Build1, Build2, Build3, Build4, Build5, Build6, Build7, Build8, Build9 };
        for (int i = 0; i < builds.Length; i++)
            Save(NAMES[i], builds[i]);
        AssetDatabase.SaveAssets();
        SetupEffectMaker();
        Debug.Log($"[RootEffectBuilder] 후보 {NAMES.Length}개 → {DIR}. EffectMaker 씬을 플레이해서 비교 → Tools/Minion/Use Root Effect/N");
    }

    // (2026-12-12 사용자) 2차 후보 10~14만 새로 만들고 EffectMaker 칸 1 = 지금 쓰는 것(RootVineEffect), 2~6 = 새 후보
    [MenuItem("Tools/Minion/Create Root Effect Candidates 2 (EffectMaker)")]
    public static void CreateSecondCandidates()
    {
        Directory.CreateDirectory(DIR);
        vine = LoadVine();
        spark = Load("ImmuneSpark");
        shard = Load("ImmuneShard");
        dot = Load("ImmuneDot");
        glow = Load("ImmuneGlow");
        mat = EnsureMaterial();
        System.Action<Transform>[] builds = { Build10, Build11, Build12, Build13, Build14 };
        for (int i = 0; i < builds.Length; i++)
            Save(NAMES[SECOND[i]], builds[i]);
        AssetDatabase.SaveAssets();
        var cells = new List<string> { RESOURCE_PATH };
        foreach (int i in SECOND)
            cells.Add(PathOf(NAMES[i]));
        SetupEffectMaker(cells.ToArray());
        Debug.Log("[RootEffectBuilder] 2차 후보 5개 → EffectMaker 칸 1 = 지금, 2~6 = 10 Wrap · 11 CrossBind · 12 TwinSqueeze · 13 Sprout · 14 ThornTwin → Tools/Minion/Use Root Effect/N");
    }

    [MenuItem("Tools/Minion/Use Root Effect/10 Wrap")] static void U10() => Use(9);
    [MenuItem("Tools/Minion/Use Root Effect/11 CrossBind")] static void U11() => Use(10);
    [MenuItem("Tools/Minion/Use Root Effect/12 TwinSqueeze")] static void U12() => Use(11);
    [MenuItem("Tools/Minion/Use Root Effect/13 Sprout")] static void U13() => Use(12);
    [MenuItem("Tools/Minion/Use Root Effect/14 ThornTwin")] static void U14() => Use(13);

    [MenuItem("Tools/Minion/Use Root Effect/1 Single")] static void U1() => Use(0);
    [MenuItem("Tools/Minion/Use Root Effect/2 Twin")] static void U2() => Use(1);
    [MenuItem("Tools/Minion/Use Root Effect/3 Ring5")] static void U3() => Use(2);
    [MenuItem("Tools/Minion/Use Root Effect/4 Ring8")] static void U4() => Use(3);
    [MenuItem("Tools/Minion/Use Root Effect/5 Cage")] static void U5() => Use(4);
    [MenuItem("Tools/Minion/Use Root Effect/6 Burst")] static void U6() => Use(5);
    [MenuItem("Tools/Minion/Use Root Effect/7 Squeeze")] static void U7() => Use(6);
    [MenuItem("Tools/Minion/Use Root Effect/8 Glow")] static void U8() => Use(7);
    [MenuItem("Tools/Minion/Use Root Effect/9 Spiral")] static void U9() => Use(8);

    public static void Use(int i)
    {
        string path = PathOf(NAMES[i]);
        if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
        {
            Debug.LogWarning($"[RootEffectBuilder] 후보 없음: {path} → Create Root Effect Candidates 먼저");
            return;
        }
        AssetDatabase.DeleteAsset(RESOURCE_PATH);
        AssetDatabase.CopyAsset(path, RESOURCE_PATH);
        AssetDatabase.SaveAssets();
        Debug.Log($"[RootEffectBuilder] 속박 표시 = {NAMES[i]} → {RESOURCE_PATH} (모양은 이 프리팹에서 수정)");
    }

    #region 후보
    // 1 Single: 넝쿨 하나가 앞에서 솟아 감쌈 + 가끔 작은 가시 반짝
    static void Build1(Transform r)
    {
        Vine(r, "Vine", FRONT, 5, 0.75f, Color.white, 0f, 0f);
        Thorns(r, "Thorns", spark, rate: 3f, size: 0.07f, alpha: 0.55f);
    }

    // 2 Twin: 뒤(좌우 반전·조금 크게) + 앞 넝쿨이 차례로 솟음 = 몸을 앞뒤로 감싸는 느낌 + 가시 반짝
    // (2026-12-08 사용자 선택) 두 가닥 색 = 흰색(그림 원래 색), 가로로 조금 모음(GATHER)
    static void Build2(Transform r)
    {
        const float GATHER = 0.8f;
        var back = Vine(r, "VineBack", BACK, 0, 0.85f, Color.white, 0f, 1.3f);
        back.transform.localScale = new Vector3(-back.transform.localScale.x * GATHER, back.transform.localScale.y, 1f);
        var front = Vine(r, "VineFront", FRONT, 5, 0.65f, Color.white, 0.08f, 0f);
        front.transform.localScale = new Vector3(front.transform.localScale.x * GATHER, front.transform.localScale.y, 1f);
        Thorns(r, "Thorns", spark, rate: 4f, size: 0.06f, alpha: 0.5f);
    }

    // 3 Ring5: 빙결처럼 발밑 둘레에서 작은 넝쿨 5가닥이 차례로 솟아 바깥으로 살짝 기울어 감쌈 (앞 = 몸 앞, 뒤 = 몸 뒤)
    static void Build3(Transform r)
    {
        Ring(r, count: 5, radius: 0.3f, scale: 0.42f, lean: 18f, step: 0.04f);
        Thorns(r, "Thorns", spark, rate: 3f, size: 0.06f, alpha: 0.5f);
    }

    // 4 Ring8: 더 촘촘한 8가닥, 작고 빠르게 → 덤불에 갇힌 느낌
    static void Build4(Transform r)
    {
        Ring(r, count: 8, radius: 0.34f, scale: 0.34f, lean: 25f, step: 0.025f, growTime: 0.16f);
        Thorns(r, "Thorns", spark, rate: 4f, size: 0.055f, alpha: 0.45f);
    }

    // 5 Cage: 4가닥이 안쪽으로 기울어 몸 위에서 모이는 새장 모양
    static void Build5(Transform r)
    {
        Ring(r, count: 4, radius: 0.36f, scale: 0.5f, lean: -22f, step: 0.05f, startAngle: 45f);
        Thorns(r, "Thorns", shard, rate: 2.5f, size: 0.07f, alpha: 0.5f);
    }

    // 6 Burst: 감길 때 초록 알갱이가 한 번 퍼지고 6가닥 고리 + 가시 반짝
    static void Build6(Transform r)
    {
        Ring(r, count: 6, radius: 0.32f, scale: 0.4f, lean: 15f, step: 0.03f);
        var ps = Thorns(r, "Leaves", dot, rate: 0f, size: 0.08f, alpha: 0.7f, outward: 1.6f);
        ps.transform.localPosition = new Vector3(0f, 0.08f, 0f);
        var main = ps.main;
        main.loop = false;
        main.startColor = new Color(0.55f, 0.95f, 0.4f, 0.7f);
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.4f);
        ps.GetComponent<ParticleSystemRenderer>().alignment = ParticleSystemRenderSpace.View;
        var em = ps.emission;
        em.SetBursts(new[] { new ParticleSystem.Burst(0.05f, 10) });
        Thorns(r, "Thorns", spark, rate: 3f, size: 0.06f, alpha: 0.5f);
    }

    // 7 Squeeze: 큰 넝쿨 하나가 1초마다 살짝 조임 + 조일 때만 가시 반짝 몇 개
    static void Build7(Transform r)
    {
        var v = Vine(r, "Vine", FRONT, 5, 0.75f, Color.white, 0f, 0f);
        var grow = v.GetComponent<VineGrow>();
        grow.squeezeInterval = 1f;
        grow.squeezeAmount = 0.1f;
        var ps = Thorns(r, "Thorns", spark, rate: 0f, size: 0.07f, alpha: 0.6f);
        var em = ps.emission;
        em.SetBursts(new[] { new ParticleSystem.Burst(0.22f, 2, 3, 0, 1f) { repeatInterval = 1f, cycleCount = 0 } });
    }

    // 8 Glow: 넝쿨 + 발밑 옅은 초록 빛 + 가시 조각이 살짝 튀어나왔다 사라짐
    static void Build8(Transform r)
    {
        var g = new GameObject("FeetGlow");
        g.transform.SetParent(r, false);
        g.transform.localScale = new Vector3(0.9f, 0.35f, 1f);
        var sr = g.AddComponent<SpriteRenderer>();
        sr.sprite = glow;
        sr.color = new Color(0.4f, 1f, 0.35f, 0.22f);
        sr.sortingLayerName = BACK;
        var p = g.AddComponent<FxPart>();
        p.alphaPulse = 0.35f;
        p.pulseSpeed = 3f;
        Vine(r, "Vine", FRONT, 5, 0.75f, Color.white, 0f, 0f);
        Thorns(r, "Thorns", shard, rate: 2.5f, size: 0.08f, alpha: 0.5f, outward: 0.35f);
    }

    // 9 Spiral: 뒤 큰 넝쿨 하나 + 둘레 5가닥이 한 바퀴 돌며 차례로 (느리게) 솟음 → 감겨 올라가는 느낌
    static void Build9(Transform r)
    {
        var back = Vine(r, "VineBack", BACK, 0, 0.8f, DARK, 0f, 1.1f);
        back.transform.localScale = new Vector3(-back.transform.localScale.x, back.transform.localScale.y, 1f);
        Ring(r, count: 5, radius: 0.28f, scale: 0.36f, lean: 10f, step: 0.07f, startAngle: -90f);
        Thorns(r, "Thorns", spark, rate: 3f, size: 0.06f, alpha: 0.45f);
    }

    // ── (2026-12-12 사용자) 2차 후보: 지금 쓰는 2 Twin(흰 두 가닥, 가로로 모음)을 바탕으로 ──
    // 10 Wrap: 넝쿨을 눕혀 몸통을 가로로 두 번 휘감음 (옆에서 자라 감기는 띠, 앞 띠 = 몸 앞, 뒤 띠 = 몸 뒤) + 1초마다 조임
    static void Build10(Transform r)
    {
        var low = Vine(r, "BandLowFront", FRONT, 5, 0.42f, Color.white, 0f, 0f);
        low.transform.localPosition = new Vector3(-0.3f, 0.12f, 0f);
        low.transform.localRotation = Quaternion.Euler(0f, 0f, -80f); // 왼쪽 뿌리 → 오른쪽으로 자라며 감김
        var high = Vine(r, "BandHighBack", BACK, 0, 0.38f, DARK, 0.1f, 1.1f);
        high.transform.localPosition = new Vector3(0.28f, 0.34f, 0f);
        high.transform.localRotation = Quaternion.Euler(0f, 0f, 100f); // 반대로 감김
        var top = Vine(r, "BandMidFront", FRONT, 6, 0.36f, Color.white, 0.18f, 2.2f);
        top.transform.localPosition = new Vector3(-0.26f, 0.45f, 0f);
        top.transform.localRotation = Quaternion.Euler(0f, 0f, -95f);
        foreach (var v in new[] { low, high, top })
        {
            var g = v.GetComponent<VineGrow>();
            g.swayAngle = 1.5f;
            g.squeezeInterval = 1f;
            g.squeezeAmount = 0.12f;
        }
        Thorns(r, "Thorns", spark, rate: 3f, size: 0.06f, alpha: 0.5f);
    }

    // 11 CrossBind: 두 가닥이 X자로 교차해 몸을 가로질러 묶음 (뒤 가닥 = 몸 뒤) + 교차점 가시 반짝
    static void Build11(Transform r)
    {
        var back = Vine(r, "VineBack", BACK, 0, 0.8f, Color.white, 0f, 1.3f);
        back.transform.localPosition = new Vector3(-0.18f, 0f, 0f);
        back.transform.localRotation = Quaternion.Euler(0f, 0f, -24f);
        back.transform.localScale = new Vector3(-back.transform.localScale.x * 0.8f, back.transform.localScale.y, 1f);
        var front = Vine(r, "VineFront", FRONT, 5, 0.72f, Color.white, 0.1f, 0f);
        front.transform.localPosition = new Vector3(0.18f, 0f, 0f);
        front.transform.localRotation = Quaternion.Euler(0f, 0f, 24f);
        front.transform.localScale = new Vector3(front.transform.localScale.x * 0.8f, front.transform.localScale.y, 1f);
        var ps = Thorns(r, "Thorns", shard, rate: 3f, size: 0.07f, alpha: 0.55f);
        ps.transform.localPosition = new Vector3(0f, 0.4f, 0f);
        var shape = ps.shape;
        shape.radius = 0.12f;
    }

    // 12 TwinSqueeze: 지금(2 Twin) 그대로 + 1초마다 두 가닥이 번갈아 꽉 조임 + 조일 때 가시 몇 개 튐
    static void Build12(Transform r)
    {
        const float GATHER = 0.8f;
        var back = Vine(r, "VineBack", BACK, 0, 0.85f, Color.white, 0f, 1.3f);
        back.transform.localScale = new Vector3(-back.transform.localScale.x * GATHER, back.transform.localScale.y, 1f);
        var front = Vine(r, "VineFront", FRONT, 5, 0.65f, Color.white, 0.08f, 0f);
        front.transform.localScale = new Vector3(front.transform.localScale.x * GATHER, front.transform.localScale.y, 1f);
        var gb = back.GetComponent<VineGrow>();
        gb.squeezeInterval = 1f;
        gb.squeezeAmount = 0.14f;
        var gf = front.GetComponent<VineGrow>();
        gf.squeezeInterval = 1f;
        gf.squeezeAmount = 0.14f;
        gf.delay = 0.5f; // 앞 가닥은 반 박자 늦게 → 번갈아 조임
        var ps = Thorns(r, "Thorns", spark, rate: 0f, size: 0.07f, alpha: 0.6f, outward: 0.4f);
        var em = ps.emission;
        em.SetBursts(new[] { new ParticleSystem.Burst(0.25f, 2, 3, 0, 0.5f) { repeatInterval = 0.5f, cycleCount = 0 } });
    }

    // 13 Sprout: 지금 두 가닥 + 발밑 초록 고리(빛) + 감길 때 잎 알갱이가 사방으로 퍼짐 → 땅에서 솟은 느낌이 강함
    static void Build13(Transform r)
    {
        var g = new GameObject("FeetRing");
        g.transform.SetParent(r, false);
        g.transform.localScale = new Vector3(0.8f, 0.3f, 1f);
        var sr = g.AddComponent<SpriteRenderer>();
        sr.sprite = glow;
        sr.color = new Color(0.45f, 1f, 0.35f, 0.3f);
        sr.sortingLayerName = BACK;
        var p = g.AddComponent<FxPart>();
        p.alphaPulse = 0.3f;
        p.pulseSpeed = 2.5f;
        const float GATHER = 0.8f;
        var back = Vine(r, "VineBack", BACK, 0, 0.8f, Color.white, 0.04f, 1.3f);
        back.transform.localScale = new Vector3(-back.transform.localScale.x * GATHER, back.transform.localScale.y, 1f);
        var front = Vine(r, "VineFront", FRONT, 5, 0.62f, Color.white, 0.1f, 0f);
        front.transform.localScale = new Vector3(front.transform.localScale.x * GATHER, front.transform.localScale.y, 1f);
        var leaves = Thorns(r, "Leaves", dot, rate: 0f, size: 0.08f, alpha: 0.8f, outward: 1.4f);
        leaves.transform.localPosition = new Vector3(0f, 0.05f, 0f);
        var main = leaves.main;
        main.loop = false;
        main.startColor = new Color(0.5f, 0.95f, 0.35f, 0.8f);
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.4f);
        main.gravityModifier = 0.6f;
        leaves.GetComponent<ParticleSystemRenderer>().alignment = ParticleSystemRenderSpace.View;
        var em = leaves.emission;
        em.SetBursts(new[] { new ParticleSystem.Burst(0.06f, 12) });
    }

    // 14 ThornTwin: 지금 두 가닥 + 넝쿨을 따라 박힌 가시가 계속 깜빡 (따끔따끔 = 지속 피해 느낌), 넝쿨 약간 어둡게
    static void Build14(Transform r)
    {
        const float GATHER = 0.8f;
        var tint = new Color(0.9f, 1f, 0.88f, 1f);
        var back = Vine(r, "VineBack", BACK, 0, 0.85f, DARK, 0f, 1.3f);
        back.transform.localScale = new Vector3(-back.transform.localScale.x * GATHER, back.transform.localScale.y, 1f);
        var front = Vine(r, "VineFront", FRONT, 5, 0.65f, tint, 0.08f, 0f);
        front.transform.localScale = new Vector3(front.transform.localScale.x * GATHER, front.transform.localScale.y, 1f);
        var ps = Thorns(r, "Thorns", shard, rate: 7f, size: 0.07f, alpha: 0.7f);
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(0.35f, 0.55f, 0f);
        Thorns(r, "Sparks", spark, rate: 3f, size: 0.06f, alpha: 0.5f);
    }

    // 발밑 타원 둘레에 넝쿨 count가닥: 아래 반(몸 앞) = OverDefault, 위 반(몸 뒤) = UnderDefault·어둡게. 가운데일수록 크게, 바깥으로 lean도 기울어짐(음수 = 안쪽)
    static void Ring(Transform r, int count, float radius, float scale, float lean, float step, float startAngle = 0f, float growTime = 0.22f)
    {
        const float FLATTEN = 0.4f;
        for (int i = 0; i < count; i++)
        {
            float a = (startAngle + 360f * i / count) * Mathf.Deg2Rad;
            Vector2 pos = new Vector2(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius * FLATTEN);
            bool front = pos.y < 0f;
            float center = 1f - Mathf.Abs(pos.x) / radius;
            var v = Vine(r, $"Vine{i}", front ? FRONT : BACK, front ? 5 : 0, scale * Mathf.Lerp(0.8f, 1.1f, center),
                front ? new Color(1f, 1f, 1f, 0.92f) : DARK, step * i, i * 1.3f);
            v.transform.localPosition = pos;
            v.transform.localRotation = Quaternion.Euler(0f, 0f, -Mathf.Sign(pos.x) * lean * (1f - center));
            if (i % 2 == 1) // 좌우 반전으로 모양 섞기
                v.transform.localScale = new Vector3(-v.transform.localScale.x, v.transform.localScale.y, 1f);
            v.GetComponent<VineGrow>().growTime = growTime;
        }
    }
    #endregion

    #region 부품
    static void Save(string name, System.Action<Transform> build)
    {
        var root = new GameObject(name);
        try
        {
            build(root.transform);
            PrefabUtility.SaveAsPrefabAsset(root, PathOf(name));
        }
        finally { Object.DestroyImmediate(root); }
    }

    static SpriteRenderer Vine(Transform parent, string name, string layer, int order, float scale, Color color, float delay, float phase)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localScale = Vector3.one * scale;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = vine;
        sr.color = color;
        sr.sortingLayerName = layer;
        sr.sortingOrder = order;
        var g = go.AddComponent<VineGrow>();
        g.delay = delay;
        g.phase = phase;
        return sr;
    }

    // 넝쿨 둘레에서 작게 반짝이는 가시 (눈에 안 띄게: 작고 흐리고 드물게)
    static ParticleSystem Thorns(Transform parent, string name, Sprite sprite, float rate, float size, float alpha, float outward = 0f)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(0f, 0.3f, 0f);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.playOnAwake = true;
        main.loop = true;
        main.duration = 1f;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.18f, 0.28f);
        main.startSpeed = outward;
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = new Color(THORN.r, THORN.g, THORN.b, alpha);
        main.maxParticles = 20;
        var em = ps.emission;
        em.rateOverTime = rate;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.3f;
        shape.radiusThickness = 0.3f;
        var sol = ps.sizeOverLifetime;
        sol.enabled = true; // 번쩍 커졌다 줄어듦
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.3f), new Keyframe(0.25f, 1f), new Keyframe(1f, 0f)));
        var sheet = ps.textureSheetAnimation;
        sheet.enabled = true;
        sheet.mode = ParticleSystemAnimationMode.Sprites;
        sheet.SetSprite(0, sprite);
        var rend = go.GetComponent<ParticleSystemRenderer>();
        rend.sharedMaterial = mat;
        rend.sortingLayerName = FRONT;
        rend.sortingOrder = 8;
        if (outward > 0f)
            rend.alignment = ParticleSystemRenderSpace.Velocity;
        return ps;
    }

    static Sprite LoadVine()
    {
        foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(VINE_SPRITE))
            if (o is Sprite s)
                return s;
        Debug.LogWarning($"[RootEffectBuilder] 넝쿨 그림 없음: {VINE_SPRITE}");
        return null;
    }

    static Sprite Load(string name)
    {
        var s = AssetDatabase.LoadAssetAtPath<Sprite>($"{SPRITE_DIR}/{name}.png");
        if (s == null)
            Debug.LogWarning($"[RootEffectBuilder] 그림 없음: {SPRITE_DIR}/{name}.png");
        return s;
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

    static void SetupEffectMaker() => SetupEffectMaker(null);

    static void SetupEffectMaker(string[] cellList)
    {
        System.Type type = System.Type.GetType("EffectMaker.EffectMakerSettings, Slime.EffectMaker");
        if (type == null)
        {
            Debug.LogWarning("[RootEffectBuilder] EffectMaker 설정 타입을 못 찾음 → EffectMaker 창에서 직접 칸을 고를 것");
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
            cells[i] = cellList != null ? (i < cellList.Length ? cellList[i] : "") : (i < NAMES.Length ? PathOf(NAMES[i]) : "");
            targets[i] = enemy;
        }
        Set("cellPaths", cells);
        Set("cellTargets", targets);
        Set("usage", "토리 속박");
        Set("nameFilter", "");
        Set("casterType", Enum("casterType", "Minion"));
        Set("minionKey", "Snap");
        Set("spawnTarget", Enum("spawnTarget", "NearestEnemy"));
        Set("followTarget", true);
        Set("interval", 2.5f);
        Set("loopTime", 2f);   // 2초 감았다 다시 (솟는 모습이 반복해서 보이게)
        Set("maxLife", 2.2f);
        Set("effectScale", 1f);
        Set("offsetY", -0.3f); // 적 발밑
        Set("enemySpeed", 20f);
        string folders = (string)type.GetField("folders").GetValue(s);
        if (!folders.Contains(DIR) && !folders.Contains("Assets/3.Prefabs/Effect"))
            Set("folders", folders + ";" + DIR);
        type.GetMethod("Save").Invoke(s, null);
    }
    #endregion
}
