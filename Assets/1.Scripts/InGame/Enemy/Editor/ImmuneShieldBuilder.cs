using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;

// (2026-12-07) 강적 면역 쉴드 에셋
// - 메뉴 Tools/Enemy/Create Immune Shield Candidates (EffectMaker): 후보 9개 3.Prefabs/Effect/ImmuneShield/Shield_1~9 (다시 실행하면 새로 만듦)
//   + EffectMaker 설정(용도 "강적 면역 쉴드", 칸 9개 = 후보, 적 따라다님) → EffectMaker 씬 플레이로 비교
// - 메뉴 Tools/Enemy/Use Immune Shield Candidate/N: 고른 후보를 게임용 Resources/Effect/ImmuneShield로 복사
// - 메뉴 Tools/Enemy/Create Immune Shield Effect: 게임용 프리팹이 없으면 후보 1로 + 큰 체력바 ImmuneText 칸
// 그림(2.Sprites/Effect/Immune*.png)은 흰색 → 실행 중 면역 색으로 칠함. 이미 있으면 그대로
public static class ImmuneShieldBuilder
{
    const string SPRITE_DIR = "Assets/2.Sprites/Effect";
    const string CANDIDATE_DIR = "Assets/3.Prefabs/Effect/ImmuneShield";
    const string MATERIAL_PATH = CANDIDATE_DIR + "/ImmuneShieldParticle.mat";
    const string GAME_PREFAB_PATH = "Assets/Resources/Effect/ImmuneShield.prefab";
    const string HP_UI_PATH = "Assets/Resources/UI/BigEnemyHpUI.prefab";
    const string SORTING = "OverDefault";
    const int SIZE = 256;

    public static readonly string[] CANDIDATE_NAMES =
    {
        "Shield_1_Bubble", "Shield_2_Hex", "Shield_3_TwinRing", "Shield_4_Orbit", "Shield_5_Pulse",
        "Shield_6_Crystal", "Shield_7_Rune", "Shield_8_Dome", "Shield_9_Flash",
    };

    static string CandidatePath(int i) => $"{CANDIDATE_DIR}/{CANDIDATE_NAMES[i]}.prefab";

    #region 메뉴
    [MenuItem("Tools/Enemy/Create Immune Shield Effect")]
    public static void Create()
    {
        if (!File.Exists(CandidatePath(0)))
            CreateCandidates();
        if (!File.Exists(GAME_PREFAB_PATH))
            UseCandidate(0);
        EnsureHpUIText();
        AssetDatabase.SaveAssets();
    }

    // 배치 모드용 (-executeMethod ImmuneShieldBuilder.BuildAll): 후보 9개 + 게임 쉴드 = 후보 1 + 체력바 글씨 칸
    public static void BuildAll()
    {
        CreateCandidates();
        UseCandidate(0);
        EnsureHpUIText();
        AssetDatabase.SaveAssets();
    }

    [MenuItem("Tools/Enemy/Create Immune Shield Candidates (EffectMaker)")]
    public static void CreateCandidates()
    {
        Directory.CreateDirectory(SPRITE_DIR);
        Directory.CreateDirectory(CANDIDATE_DIR);
        LoadSprites();
        Material mat = EnsureParticleMaterial();
        for (int i = 0; i < CANDIDATE_NAMES.Length; i++)
        {
            GameObject root = NewRoot(CANDIDATE_NAMES[i]);
            BUILDERS[i](root.transform, mat);
            PrefabUtility.SaveAsPrefabAsset(root, CandidatePath(i));
            Object.DestroyImmediate(root);
        }
        AssetDatabase.SaveAssets();
        SetupEffectMaker();
        Debug.Log($"[ImmuneShieldBuilder] 후보 {CANDIDATE_NAMES.Length}개 → {CANDIDATE_DIR}. EffectMaker 씬을 플레이해서 비교 → Tools/Enemy/Use Immune Shield Candidate/N");
    }

    [MenuItem("Tools/Enemy/Use Immune Shield Candidate/1 Bubble")] static void Use1() => UseCandidate(0);
    [MenuItem("Tools/Enemy/Use Immune Shield Candidate/2 Hex")] static void Use2() => UseCandidate(1);
    [MenuItem("Tools/Enemy/Use Immune Shield Candidate/3 TwinRing")] static void Use3() => UseCandidate(2);
    [MenuItem("Tools/Enemy/Use Immune Shield Candidate/4 Orbit")] static void Use4() => UseCandidate(3);
    [MenuItem("Tools/Enemy/Use Immune Shield Candidate/5 Pulse")] static void Use5() => UseCandidate(4);
    [MenuItem("Tools/Enemy/Use Immune Shield Candidate/6 Crystal")] static void Use6() => UseCandidate(5);
    [MenuItem("Tools/Enemy/Use Immune Shield Candidate/7 Rune")] static void Use7() => UseCandidate(6);
    [MenuItem("Tools/Enemy/Use Immune Shield Candidate/8 Dome")] static void Use8() => UseCandidate(7);
    [MenuItem("Tools/Enemy/Use Immune Shield Candidate/9 Flash")] static void Use9() => UseCandidate(8);

    public static void UseCandidate(int i)
    {
        string src = CandidatePath(i);
        if (!File.Exists(src))
        {
            Debug.LogWarning($"[ImmuneShieldBuilder] 후보 없음: {src} → Create Immune Shield Candidates 먼저");
            return;
        }
        GameObject root = PrefabUtility.LoadPrefabContents(src);
        try
        {
            root.name = "ImmuneShield";
            root.SetActive(false); // 쉴드를 켤 때 Show가 켬
            PrefabUtility.SaveAsPrefabAsset(root, GAME_PREFAB_PATH);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        AssetDatabase.SaveAssets();
        Debug.Log($"[ImmuneShieldBuilder] 게임 쉴드 = {CANDIDATE_NAMES[i]}");
    }
    #endregion

    #region 후보 9개
    static readonly System.Action<Transform, Material>[] BUILDERS =
    {
        // 1 Bubble: 반투명 구체 + 반대로 도는 원호 2개 + 반짝이
        (r, m) =>
        {
            Part(r, "Bubble", bubble, 0.55f, 5);
            Part(r, "Arc", arc, 0.95f, 6, spin: -220f, white: 0.35f);
            Part(r, "Arc2", arc, 0.8f, 6, spin: 160f, white: 0.35f, scale: 0.86f);
            Sparkles(r, m, "Sparkle", spark, rate: 6f, radius: 0.48f, size: 0.09f, life: 0.6f);
        },
        // 2 Hex (2026-12-07 사용자 선택 → 게임 쉴드): 육각형 테두리 + 그 안을 채운 육각 격자(숨쉬듯 깜빡) + 테두리 빛 점
        (r, m) =>
        {
            Part(r, "Hex", hexShell, 0.85f, 5, alphaPulse: 0.25f, speed: 3f);
            Part(r, "Ring", hexRing, 0.95f, 6, white: 0.4f, scalePulse: 0.015f, speed: 3f);
            Sparkles(r, m, "RimDots", dot, rate: 10f, radius: 0.45f, size: 0.06f, life: 0.5f);
        },
        // 3 TwinRing: 안쪽 은은한 빛 + 점선 링 2개가 서로 반대로
        (r, m) =>
        {
            Part(r, "Glow", glow, 0.35f, 5, alphaPulse: 0.3f, speed: 3f);
            Part(r, "DashOuter", dash, 0.95f, 6, spin: 90f, white: 0.3f);
            Part(r, "DashInner", dash, 0.75f, 6, spin: -140f, white: 0.5f, scale: 0.78f);
            Sparkles(r, m, "Sparkle", spark, rate: 3f, radius: 0.4f, size: 0.07f, life: 0.5f);
        },
        // 4 Orbit: 밝은 테두리 + 빛 구슬이 테두리를 따라 빙빙
        (r, m) =>
        {
            Part(r, "Bubble", bubble, 0.35f, 5);
            Part(r, "Ring", ring, 1f, 6, white: 0.5f);
            Orbiters(r, m, "Orbiters", dot, count: 14, radius: 0.5f, size: 0.09f, orbit: 4f);
        },
        // 5 Pulse: 구체 + 바깥으로 퍼지는 고리 파동
        (r, m) =>
        {
            Part(r, "Bubble", bubble, 0.45f, 5, scalePulse: 0.04f, speed: 5f);
            Waves(r, m, "Wave", ring, rate: 2.5f, life: 0.8f);
        },
        // 6 Crystal: 옅은 구체 + 바깥을 향한 결정 6개가 돌며 반짝
        (r, m) =>
        {
            Part(r, "Bubble", bubble, 0.3f, 5);
            var spinner = new GameObject("Shards").transform;
            spinner.SetParent(r, false);
            spinner.gameObject.AddComponent<ShieldPart>().spinSpeed = 45f; // 결정 6개를 한꺼번에 돌림
            for (int i = 0; i < 6; i++)
            {
                float ang = i * 60f;
                var s = Part(spinner, $"Shard{i}", shard, 0.95f, 6, white: 0.45f, scale: 0.28f, alphaPulse: 0.35f, speed: 4f, phase: i);
                s.transform.localPosition = Quaternion.Euler(0, 0, ang) * Vector3.up * 0.47f;
                s.transform.localRotation = Quaternion.Euler(0, 0, ang);
            }
            Sparkles(r, m, "Sparkle", spark, rate: 5f, radius: 0.5f, size: 0.08f, life: 0.5f);
        },
        // 7 Rune: 점선 링(마법진 느낌) + 원호 + 안쪽 링 반대로
        (r, m) =>
        {
            Part(r, "Glow", glow, 0.25f, 5);
            Part(r, "Dash", dash, 0.9f, 6, spin: 60f, white: 0.2f, scale: 1.02f);
            Part(r, "Arc", arc, 0.9f, 7, spin: -200f, white: 0.5f, scale: 0.9f);
            Part(r, "InnerRing", ring, 0.6f, 6, spin: 0f, white: 0.3f, scale: 0.7f, alphaPulse: 0.4f, speed: 5f);
        },
        // 8 Dome: 구체 + 위로 떠오르는 빛 알갱이 + 테두리
        (r, m) =>
        {
            Part(r, "Bubble", bubble, 0.5f, 5);
            Part(r, "Ring", ring, 0.7f, 6, white: 0.3f);
            Rising(r, m, "Rising", dot, rate: 14f, radius: 0.42f, size: 0.07f, life: 0.9f);
        },
        // 9 Flash: 굵게 깜빡이는 테두리 + 맥박 치는 안쪽 빛 + 별 반짝
        (r, m) =>
        {
            Part(r, "Glow", glow, 0.5f, 5, scalePulse: 0.06f, alphaPulse: 0.5f, speed: 6f);
            Part(r, "Ring", ring, 1f, 6, white: 0.6f, scalePulse: 0.03f, speed: 6f);
            Part(r, "Ring2", ring, 0.6f, 6, white: 0.2f, scale: 1.08f, alphaPulse: 0.8f, speed: 6f, phase: 1.5f);
            Sparkles(r, m, "Stars", spark, rate: 8f, radius: 0.5f, size: 0.13f, life: 0.4f);
        },
    };
    #endregion

    #region 부품
    static Sprite bubble, arc, ring, hex, hexShell, hexRing, dash, glow, dot, shard, spark;

    static GameObject NewRoot(string name)
    {
        var root = new GameObject(name);
        root.AddComponent<ImmuneShieldView>();
        return root;
    }

    static SpriteRenderer Part(Transform parent, string name, Sprite sprite, float alpha, int order,
        float spin = 0f, float white = 0f, float scale = 1f, float scalePulse = 0f, float alphaPulse = 0f, float speed = 4f, float phase = 0f)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localScale = Vector3.one * scale;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.color = new Color(1f, 1f, 1f, alpha);
        sr.sortingLayerName = SORTING;
        sr.sortingOrder = order;
        var part = go.AddComponent<ShieldPart>();
        part.spinSpeed = spin;
        part.whiteMix = white;
        part.scalePulse = scalePulse;
        part.alphaPulse = alphaPulse;
        part.pulseSpeed = speed;
        part.pulsePhase = phase;
        return sr;
    }

    static ParticleSystem NewParticles(Transform parent, string name, Material mat, Sprite sprite, float alpha = 1f)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.playOnAwake = false;
        main.loop = true;
        main.duration = 1f;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        main.startSpeed = 0f;
        main.startColor = new Color(1f, 1f, 1f, alpha);
        main.maxParticles = 60;
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        var sheet = ps.textureSheetAnimation;
        sheet.enabled = true;
        sheet.mode = ParticleSystemAnimationMode.Sprites;
        sheet.SetSprite(0, sprite);
        var rend = go.GetComponent<ParticleSystemRenderer>();
        rend.sharedMaterial = mat;
        rend.sortingLayerName = SORTING;
        rend.sortingOrder = 9;
        return ps;
    }

    // 테두리 근처에 생겼다 사라지는 반짝이
    static void Sparkles(Transform parent, Material mat, string name, Sprite sprite, float rate, float radius, float size, float life)
    {
        var ps = NewParticles(parent, name, mat, sprite);
        var main = ps.main;
        main.startLifetime = life;
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        var em = ps.emission;
        em.rateOverTime = rate;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = radius;
        shape.radiusThickness = 0.15f;
        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 0.3f), new Keyframe(0.3f, 1f), new Keyframe(1, 0f)));
    }

    // 테두리를 따라 도는 빛 구슬
    static void Orbiters(Transform parent, Material mat, string name, Sprite sprite, int count, float radius, float size, float orbit)
    {
        var ps = NewParticles(parent, name, mat, sprite);
        var main = ps.main;
        main.startLifetime = 1.2f;
        main.startSize = size;
        var em = ps.emission;
        em.rateOverTime = count / 1.2f;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = radius;
        shape.radiusThickness = 0f;
        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.Local;
        vel.x = vel.y = vel.z = 0f;
        vel.orbitalZ = orbit;
        var trail = ps.trails;
        trail.enabled = false;
    }

    // 바깥으로 퍼지는 고리
    static void Waves(Transform parent, Material mat, string name, Sprite sprite, float rate, float life)
    {
        var ps = NewParticles(parent, name, mat, sprite, 0.8f);
        var main = ps.main;
        main.startLifetime = life;
        main.startSize = 1f;
        var em = ps.emission;
        em.rateOverTime = rate;
        var shape = ps.shape;
        shape.enabled = false;
        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 0.85f), new Keyframe(1, 1.35f)));
        var col = ps.colorOverLifetime;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
    }

    // 아래에서 위로 떠오르는 알갱이
    static void Rising(Transform parent, Material mat, string name, Sprite sprite, float rate, float radius, float size, float life)
    {
        var ps = NewParticles(parent, name, mat, sprite);
        var main = ps.main;
        main.startLifetime = life;
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.5f, size);
        main.startSpeed = 0f;
        var em = ps.emission;
        em.rateOverTime = rate;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = radius;
        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.Local;
        vel.x = 0f;
        vel.z = 0f;
        vel.y = new ParticleSystem.MinMaxCurve(0.35f, 0.7f);
    }
    #endregion

    #region 그림 (흰색, 지름 1 유닛)
    static void LoadSprites()
    {
        bubble = EnsureSprite("ImmuneBubble", BubblePixel);
        arc = EnsureSprite("ImmuneArc", ArcPixel);
        ring = EnsureSprite("ImmuneRing", RingPixel);
        hex = EnsureSprite("ImmuneHex", HexPixel);
        hexShell = EnsureSprite("ImmuneHexShell", HexShellPixel);
        hexRing = EnsureSprite("ImmuneHexRing", HexRingPixel);
        dash = EnsureSprite("ImmuneDashRing", DashPixel);
        glow = EnsureSprite("ImmuneGlow", GlowPixel);
        dot = EnsureSprite("ImmuneDot", DotPixel);
        shard = EnsureSprite("ImmuneShard", ShardPixel);
        spark = EnsureSprite("ImmuneSpark", SparkPixel);
    }

    static float R(float x, float y) => Mathf.Sqrt(x * x + y * y);
    static float Band(float r, float center, float half) => Mathf.Clamp01(1f - Mathf.Abs(r - center) / half);

    // 반투명 구체: 가운데 옅고 테두리가 진함 + 왼쪽 위 하이라이트
    static Color BubblePixel(float x, float y)
    {
        float r = R(x, y);
        if (r > 1f) return Color.clear;
        float a = (0.12f + 0.88f * Mathf.Pow(r, 5f)) * Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(0.93f, 1f, r));
        float hx = x + 0.38f, hy = y - 0.42f;
        float highlight = Mathf.Clamp01(1f - Mathf.Sqrt(hx * hx * 1.6f + hy * hy * 4f) / 0.35f);
        return new Color(1f, 1f, 1f, Mathf.Max(a, highlight * 0.7f));
    }

    // 원호 2개 (각 110°, 머리가 진하고 꼬리가 흐려짐)
    static Color ArcPixel(float x, float y)
    {
        float band = Band(R(x, y), 0.92f, 0.06f);
        if (band <= 0f) return Color.clear;
        float ang = Mathf.Repeat(Mathf.Atan2(y, x) * Mathf.Rad2Deg, 360f) % 180f;
        if (ang > 110f) return Color.clear;
        return new Color(1f, 1f, 1f, band * Mathf.Pow(ang / 110f, 1.5f));
    }

    // 얇은 링 + 바깥 빛 번짐
    static Color RingPixel(float x, float y)
    {
        float r = R(x, y);
        float core = Band(r, 0.93f, 0.035f);
        float halo = Band(r, 0.93f, 0.12f) * 0.35f;
        return new Color(1f, 1f, 1f, Mathf.Max(core, halo));
    }

    // 육각 격자 (테두리로 갈수록 진함)
    static Color HexPixel(float x, float y)
    {
        float r = R(x, y);
        if (r > 0.98f) return Color.clear;
        float line = HexLattice(x, y, 0.16f);
        float rim = Mathf.Pow(r, 3f);
        float edge = Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(0.9f, 0.98f, r));
        return new Color(1f, 1f, 1f, (line * (0.25f + 0.75f * rim) + 0.08f) * edge);
    }

    // 육각 격자 선 (칸 크기 cell, 꼭짓점이 위·아래인 칸): 선 위 1, 칸 안 0
    static float HexLattice(float x, float y, float cell)
    {
        Vector2 p = new Vector2(x / cell, y / cell);
        Vector2 a = new Vector2(Mathf.Repeat(p.x, 1.732f) - 0.866f, Mathf.Repeat(p.y, 3f) - 1.5f);
        Vector2 b = new Vector2(Mathf.Repeat(p.x - 0.866f, 1.732f) - 0.866f, Mathf.Repeat(p.y - 1.5f, 3f) - 1.5f);
        Vector2 h = a.sqrMagnitude < b.sqrMagnitude ? a : b;
        Vector2 ah = new Vector2(Mathf.Abs(h.x), Mathf.Abs(h.y));
        float d = Mathf.Max(ah.x, ah.x * 0.5f + ah.y * 0.866f); // 칸 중심에서 거리 (0 ~ 0.866)
        return Mathf.Clamp01((d - 0.72f) / 0.12f);
    }

    // 육각형 거리 (꼭짓점이 위·아래인 육각형, 꼭짓점까지 1 = 테두리): 1 이하면 안쪽
    static float HexDist(float x, float y)
    {
        float ax = Mathf.Abs(x), ay = Mathf.Abs(y);
        return Mathf.Max(ax / 0.866f, (0.5f * ax + 0.866f * ay) / 0.866f);
    }

    // 육각형 테두리 + 바깥 빛 번짐
    static Color HexRingPixel(float x, float y)
    {
        float d = HexDist(x, y);
        float core = Band(d, 0.93f, 0.035f);
        float halo = Band(d, 0.93f, 0.12f) * 0.35f;
        return new Color(1f, 1f, 1f, Mathf.Max(core, halo));
    }

    // 육각형 안에 잘린 육각 격자 (테두리로 갈수록 진함)
    static Color HexShellPixel(float x, float y)
    {
        float d = HexDist(x, y);
        if (d > 0.93f) return Color.clear;
        float line = HexLattice(x, y, 0.15f);
        float rim = Mathf.Pow(d, 3f);
        float edge = Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(0.86f, 0.93f, d));
        return new Color(1f, 1f, 1f, Mathf.Clamp01(line * (0.4f + 1.2f * rim) + 0.06f + 0.25f * rim) * edge);
    }

    // 점선 링 16칸
    static Color DashPixel(float x, float y)
    {
        float band = Band(R(x, y), 0.9f, 0.045f);
        if (band <= 0f) return Color.clear;
        float ang = Mathf.Repeat(Mathf.Atan2(y, x) * Mathf.Rad2Deg, 360f);
        float seg = Mathf.Repeat(ang, 22.5f) / 22.5f;
        return new Color(1f, 1f, 1f, seg < 0.6f ? band : 0f);
    }

    // 안쪽 은은한 빛 (가운데 옅음, 가장자리 쪽 밝음, 바깥은 0)
    static Color GlowPixel(float x, float y)
    {
        float r = R(x, y);
        if (r > 1f) return Color.clear;
        return new Color(1f, 1f, 1f, Mathf.Pow(r, 2f) * Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(0.75f, 1f, r)));
    }

    static Color DotPixel(float x, float y)
    {
        float r = R(x, y);
        return new Color(1f, 1f, 1f, Mathf.Clamp01(1f - r) * Mathf.Clamp01(1f - r) + (r < 0.25f ? 0.5f : 0f));
    }

    // 결정 (위를 향한 마름모)
    static Color ShardPixel(float x, float y)
    {
        float d = Mathf.Abs(x) / 0.35f + Mathf.Abs(y) / 0.95f;
        if (d > 1f) return Color.clear;
        float core = Mathf.Clamp01(1f - d) * 1.5f;
        return new Color(1f, 1f, 1f, Mathf.Clamp01(0.45f + core));
    }

    // 4방향 별
    static Color SparkPixel(float x, float y)
    {
        float ax = Mathf.Abs(x), ay = Mathf.Abs(y);
        float star = Mathf.Clamp01(1f - (ax * ay * 40f + Mathf.Min(ax, ay) * 3f)) * Mathf.Clamp01(1f - R(x, y));
        float core = Mathf.Clamp01(1f - R(x, y) / 0.25f);
        return new Color(1f, 1f, 1f, Mathf.Max(star, core));
    }

    static Sprite EnsureSprite(string name, System.Func<float, float, Color> pixel)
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
            importer.spritePixelsPerUnit = SIZE; // 지름 1 유닛
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    static Material EnsureParticleMaterial()
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(MATERIAL_PATH);
        if (mat != null)
            return mat;
        mat = new Material(Shader.Find("Sprites/Default"));
        AssetDatabase.CreateAsset(mat, MATERIAL_PATH);
        return mat;
    }
    #endregion

    #region EffectMaker 설정 (EffectMaker 어셈블리는 게임 코드를 모르므로 이름으로 찾아 설정)
    [MenuItem("Tools/Enemy/Setup EffectMaker For Immune Shield")]
    static void SetupEffectMaker()
    {
        System.Type type = System.Type.GetType("EffectMaker.EffectMakerSettings, Slime.EffectMaker");
        if (type == null)
        {
            Debug.LogWarning("[ImmuneShieldBuilder] EffectMaker 설정 타입을 못 찾음 → EffectMaker 창에서 직접 후보 폴더를 고를 것");
            return;
        }
        object s = type.GetMethod("Load").Invoke(null, null);
        void Set(string field, object value) => type.GetField(field).SetValue(s, value);
        string[] cells = new string[CANDIDATE_NAMES.Length];
        for (int i = 0; i < cells.Length; i++)
            cells[i] = CandidatePath(i);
        Set("cellPaths", cells);
        Set("usage", "강적 면역 쉴드");
        Set("nameFilter", "Shield_");
        Set("casterType", System.Enum.Parse(type.GetField("casterType").FieldType, "Minion"));
        Set("spawnTarget", System.Enum.Parse(type.GetField("spawnTarget").FieldType, "NearestEnemy"));
        Set("followTarget", true);
        Set("interval", 3f);
        Set("loopTime", 2.6f);
        Set("maxLife", 3f);
        Set("effectScale", 1f);
        Set("offsetY", 0f);
        Set("enemySpeed", 25f);
        string folders = (string)type.GetField("folders").GetValue(s);
        if (!folders.Contains(CANDIDATE_DIR) && !folders.Contains("Assets/3.Prefabs/Effect"))
            Set("folders", folders + ";" + CANDIDATE_DIR);
        type.GetMethod("Save").Invoke(s, null);
    }
    #endregion

    static void EnsureHpUIText()
    {
        GameObject root = PrefabUtility.LoadPrefabContents(HP_UI_PATH);
        try
        {
            EnemyHpUI ui = root.GetComponent<EnemyHpUI>();
            if (ui == null || ui.immuneText != null)
                return;
            TMP_Text src = ui.hpText != null ? ui.hpText : root.GetComponentInChildren<TMP_Text>(true);
            var go = new GameObject("ImmuneText", typeof(RectTransform), typeof(TextMeshProUGUI));
            var rt = (RectTransform)go.transform;
            rt.SetParent(root.transform, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.sizeDelta = new Vector2(400f, 60f);
            rt.anchoredPosition = new Vector2(0f, 4f);
            var t = go.GetComponent<TextMeshProUGUI>();
            if (src != null)
            {
                t.font = src.font;
                t.fontSharedMaterial = src.fontSharedMaterial;
                t.fontSize = src.fontSize * 1.1f;
            }
            else
                t.fontSize = 36;
            t.fontStyle = FontStyles.Bold;
            t.alignment = TextAlignmentOptions.Bottom;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.raycastTarget = false;
            t.text = "마법 면역";
            go.SetActive(false);
            ui.immuneText = t;
            PrefabUtility.SaveAsPrefabAsset(root, HP_UI_PATH);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }
}
