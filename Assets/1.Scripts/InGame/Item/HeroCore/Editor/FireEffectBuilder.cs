using System.IO;
using UnityEditor;
using UnityEngine;

// (2026-12-20 사용자) 코어 불 겁화 폭발을 더 화려하게 → 만화풍 불 폭발 (반경 1 = 크기 1, 한 번)
// - 메뉴 Tools/Item/Build Fire Inferno Effect: Resources/Effect/FireInfernoEffect (EffectType.FireInferno) 바로 만듦 + EffectMaker 칸 1 = 새 폭발, 2 = 예전 Flame
// 번쩍 → 불꽃 별(돎) → 충격 고리 → 불길 혀가 사방으로 + 불기둥 위로 + 불똥 + 그을음 연기 + 바닥 그을림
// 그림 = 2.Sprites/Effect 흰 그림(FxFlame·FxBurst8·FxCoreGlow·FxSoftRing·FxToonCloud·FxSplat)에 색을 입힘
public static class FireEffectBuilder
{
    const string PATH = "Assets/Resources/Effect/FireInfernoEffect.prefab";
    const string MATERIAL_PATH = "Assets/3.Prefabs/Effect/FireParticle.mat";
    const string SPRITE_DIR = "Assets/2.Sprites/Effect";
    const string FRONT = "OverDefault";
    const string BACK = "UnderDefault";

    static readonly Color YELLOW = new Color(1f, 0.95f, 0.55f);
    static readonly Color ORANGE = new Color(1f, 0.55f, 0.12f);
    static readonly Color RED = new Color(0.92f, 0.2f, 0.08f);
    static readonly Color SOOT = new Color(0.36f, 0.18f, 0.14f);
    static readonly Color WHITE = Color.white;

    static Sprite flame, burst, glow, ring, cloud, splat, toonFlame, toonFire, puff;
    const string DIR = "Assets/3.Prefabs/Effect/Fire";
    const int SIZE = 256;
    static readonly Color DEEP_RED = new Color(0.75f, 0.12f, 0.06f);
    // (2026-12-20 사용자) 1번(위 폭발)·예전 Flame 어색 → 만화풍 불 그림(FxToonFlame 불꽃 · FxToonFire 불 뭉치)으로 후보 4개
    public static readonly string[] NAMES = { "Fire_1_Puff", "Fire_2_Pillar", "Fire_3_Ring", "Fire_4_Pop" };
    static string PathOf(string name) => $"{DIR}/{name}.prefab";

    [MenuItem("Tools/Item/Create Fire Inferno Candidates (EffectMaker)")]
    public static void CreateCandidates()
    {
        Directory.CreateDirectory(DIR);
        LoadAll();
        System.Action<Transform>[] builds = { Puff1, Pillar2, Ring3, Pop4 };
        for (int i = 0; i < NAMES.Length; i++)
        {
            Random.InitState(1357 + i);
            SaveTo(PathOf(NAMES[i]), builds[i], EffectType.FireInferno);
        }
        AssetDatabase.SaveAssets();
        SetupCandidates();
        Debug.Log($"[FireEffectBuilder] 겁화 후보 {NAMES.Length}개 → {DIR}");
    }

    // (2026-12-20 사용자) 2 불기둥 = 들불(화염이 옮겨붙을 때)
    const string SPREAD_PATH = "Assets/Resources/Effect/FireSpreadEffect.prefab";
    [MenuItem("Tools/Item/Use Fire Spread (2 Pillar)")]
    public static void UseSpread() => CopyAs(PathOf(NAMES[1]), SPREAD_PATH, EffectType.FireSpread);

    // (2026-12-20 사용자) 폭발(화 A 폭발 · 겁화) = 파티클로 다시, 터지는 느낌 → 후보 4개
    public static readonly string[] BLAST_NAMES = { "Blast_1_Fireball", "Blast_2_Shockwave", "Blast_3_Mushroom", "Blast_4_Rays" };

    [MenuItem("Tools/Item/Create Fire Blast Candidates (EffectMaker)")]
    public static void CreateBlastCandidates()
    {
        Directory.CreateDirectory(DIR);
        LoadAll();
        System.Action<Transform>[] builds = { Fireball1, Shockwave2, Mushroom3, Rays4 };
        for (int i = 0; i < BLAST_NAMES.Length; i++)
        {
            Random.InitState(8642 + i);
            SaveTo(PathOf(BLAST_NAMES[i]), builds[i], EffectType.FireInferno);
        }
        AssetDatabase.SaveAssets();
        if (AssetDatabase.LoadAssetAtPath<GameObject>(PathOf(NAMES[1])) != null)
            UseSpread();
        SetupBlastCandidates();
        Debug.Log($"[FireEffectBuilder] 폭발 후보 {BLAST_NAMES.Length}개 → {DIR}");
    }

    [MenuItem("Tools/Item/Use Fire Blast/1 Fireball")] static void B1() => CopyAs(PathOf(BLAST_NAMES[0]), PATH, EffectType.FireInferno);
    [MenuItem("Tools/Item/Use Fire Blast/2 Shockwave")] static void B2() => CopyAs(PathOf(BLAST_NAMES[1]), PATH, EffectType.FireInferno);
    [MenuItem("Tools/Item/Use Fire Blast/3 Mushroom")] static void B3() => CopyAs(PathOf(BLAST_NAMES[2]), PATH, EffectType.FireInferno);
    [MenuItem("Tools/Item/Use Fire Blast/4 Rays")] static void B4() => CopyAs(PathOf(BLAST_NAMES[3]), PATH, EffectType.FireInferno);

    static void CopyAs(string src, string dst, EffectType type)
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(src) == null)
        {
            Debug.LogWarning($"[FireEffectBuilder] 후보 없음: {src}");
            return;
        }
        AssetDatabase.DeleteAsset(dst);
        AssetDatabase.CopyAsset(src, dst);
        var root = PrefabUtility.LoadPrefabContents(dst);
        root.GetComponent<FxEffect>().effectType = type;
        PrefabUtility.SaveAsPrefabAsset(root, dst);
        PrefabUtility.UnloadPrefabContents(root);
        AssetDatabase.SaveAssets();
        Debug.Log($"[FireEffectBuilder] {Path.GetFileNameWithoutExtension(src)} → {dst} ({type})");
    }

    #region 폭발 후보 (반경 1 = 크기 1)
    // 1 불덩이: 하얀 번쩍 → 불 뭉치 12개가 사방으로 확 터져 커졌다 사그라듦 + 검은 연기가 뒤이어 + 불똥 줄
    static void Fireball1(Transform b)
    {
        Burst(b, "Flash", glow, WHITE, 1f, FRONT, 18, 1.4f, time: 0.12f, from: 0.3f, to: 1f, fade: 0.15f);
        Burst(b, "Core", toonFire, WHITE, 1f, FRONT, 16, 0.8f, time: 0.3f, from: 0.2f, to: 1f, fade: 0.4f);
        Fireballs(b, "Fireballs", count: 12, speed: 5f, size: 0.5f, life: 0.5f, order: 15);
        Smoke(b, count: 6, delay: 0.12f, size: 0.55f);
        Embers(b, 16);
    }

    // 2 충격파: 땅을 훑는 충격 고리 2겹 + 흙먼지 고리 + 가운데 불덩이 + 멀리 튀는 불똥
    static void Shockwave2(Transform b)
    {
        Burst(b, "Flash", glow, YELLOW, 1f, FRONT, 18, 1.3f, time: 0.12f, from: 0.3f, to: 1f, fade: 0.15f);
        var w1 = Burst(b, "Wave", ring, WHITE, 1f, BACK, 21, 2.4f, time: 0.3f, from: 0.1f, to: 1f, fade: 0.2f);
        w1.transform.localScale = new Vector3(2.4f, 1.5f, 1f); // 땅 위로 납작
        var w2 = Burst(b, "Wave2", ring, ORANGE, 0.9f, BACK, 20, 2f, time: 0.4f, from: 0.1f, to: 1f, fade: 0.3f, delay: 0.05f);
        w2.transform.localScale = new Vector3(2f, 1.25f, 1f);
        Fireballs(b, "Fireballs", count: 7, speed: 2.5f, size: 0.55f, life: 0.45f, order: 15);
        var dust = Fireballs(b, "GroundFire", count: 12, speed: 6f, size: 0.3f, life: 0.35f, order: 14);
        dust.transform.localScale = new Vector3(1f, 0.55f, 1f); // 땅을 훑으며 퍼짐
        Smoke(b, count: 5, delay: 0.1f, size: 0.5f);
        Embers(b, 20);
    }

    // 3 버섯구름: 불덩이가 위로 솟구쳐 머리에서 뭉게뭉게 + 발밑 고리 + 연기 기둥
    static void Mushroom3(Transform b)
    {
        Burst(b, "Flash", glow, WHITE, 1f, FRONT, 18, 1.2f, time: 0.12f, from: 0.3f, to: 1f, fade: 0.15f);
        var g = Burst(b, "Ground", ring, ORANGE, 0.9f, BACK, 20, 1.8f, time: 0.35f, from: 0.2f, to: 1f, fade: 0.3f);
        g.transform.localScale = new Vector3(1.8f, 1.1f, 1f);
        var stem = Fireballs(b, "Stem", count: 6, speed: 0f, size: 0.4f, life: 0.5f, order: 15);
        var main = stem.main;
        main.startSpeed = new ParticleSystem.MinMaxCurve(2.5f, 3.5f);
        var shape = stem.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 8f;
        shape.radius = 0.1f;
        shape.rotation = new Vector3(-90f, 0f, 0f);
        var head = Fireballs(b, "Head", count: 9, speed: 2.4f, size: 0.5f, life: 0.55f, order: 16);
        head.transform.localPosition = new Vector3(0f, 0.75f, 0f);
        main = head.main;
        main.startDelay = 0.1f;
        Smoke(b, count: 5, delay: 0.2f, size: 0.55f).transform.localPosition = new Vector3(0f, 0.7f, 0f);
        Embers(b, 12);
    }

    // 4 빛살: 날카로운 빛살 8줄기가 사방으로 확 뻗음 + 불덩이 + 불똥 많이
    static void Rays4(Transform b)
    {
        Burst(b, "Flash", glow, WHITE, 1f, FRONT, 19, 1.3f, time: 0.12f, from: 0.3f, to: 1f, fade: 0.15f);
        var star = Burst(b, "Star", burst, YELLOW, 1f, FRONT, 17, 1.9f, time: 0.2f, from: 0.2f, to: 1f, fade: 0.25f);
        star.GetComponent<FxPart>().spinSpeed = 120f;
        var star2 = Burst(b, "Star2", burst, ORANGE, 1f, FRONT, 16, 2.3f, time: 0.25f, from: 0.2f, to: 1f, fade: 0.25f);
        star2.transform.localRotation = Quaternion.Euler(0, 0, 22.5f);
        Fireballs(b, "Fireballs", count: 8, speed: 3.5f, size: 0.45f, life: 0.45f, order: 15);
        Smoke(b, count: 4, delay: 0.12f, size: 0.45f);
        Embers(b, 24);
    }

    // 불 뭉치가 사방으로 확 터져 나가며 커졌다 사그라듦
    static ParticleSystem Fireballs(Transform b, string name, int count, float speed, float size, float life, int order)
    {
        var ps = NewParticles(b, name, toonFire, order);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.8f, life);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.6f, speed);
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.7f, size);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        var em = ps.emission;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.1f;
        Slow(ps, 0.35f, speed * 0.1f);
        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 0.3f), new Keyframe(0.25f, 1.1f), new Keyframe(1, 0f)));
        var rot = ps.rotationOverLifetime;
        rot.enabled = true;
        rot.z = new ParticleSystem.MinMaxCurve(-2f, 2f);
        return ps;
    }

    // 뒤이어 피어오르는 검은 연기
    static ParticleSystem Smoke(Transform b, int count, float delay, float size)
    {
        var smoke = NewParticles(b, "Smoke", puff, 12);
        var main = smoke.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 0.8f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 1.6f);
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.7f, size);
        main.startColor = new Color(0.28f, 0.18f, 0.17f, 0.8f);
        main.startDelay = delay;
        main.gravityModifier = -0.2f;
        var em = smoke.emission;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
        var shape = smoke.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.25f;
        Slow(smoke, 0.3f, 0.3f);
        Grow(smoke, 0.5f, 1.3f);
        Fade(smoke, 0.3f);
        return smoke;
    }
    #endregion

    static void SetupBlastCandidates()
    {
        System.Type type = System.Type.GetType("EffectMaker.EffectMakerSettings, Slime.EffectMaker");
        if (type == null)
            return;
        object s = type.GetMethod("Load").Invoke(null, null);
        int enemy = (int)System.Enum.Parse(type.Assembly.GetType("EffectMaker.SpawnTarget"), "NearestEnemy");
        var cells = new string[9];
        var targets = new int[9];
        for (int i = 0; i < 9; i++)
            targets[i] = enemy;
        for (int i = 0; i < BLAST_NAMES.Length; i++)
            cells[i] = PathOf(BLAST_NAMES[i]);
        cells[4] = SPREAD_PATH; // 들불 (2 불기둥, 게임 적용)
        type.GetField("cellPaths").SetValue(s, cells);
        type.GetField("cellTargets").SetValue(s, targets);
        type.GetField("usage").SetValue(s, "코어 불 폭발 후보 (1 불덩이 · 2 충격파 · 3 버섯구름 · 4 빛살) · 5 들불(게임 적용)");
        type.GetField("interval").SetValue(s, 1.2f);
        type.GetField("effectScale").SetValue(s, 1f);
        type.GetMethod("Save").Invoke(s, null);
    }

    static void LoadAll()
    {
        flame = Load("FxFlame");
        burst = Load("FxBurst8");
        glow = Load("FxCoreGlow");
        ring = Load("FxSoftRing");
        cloud = Load("FxToonCloud");
        splat = Load("FxSplat");
        puff = Load("FxPuff");
        toonFlame = EnsureSprite("FxToonFlame", FlamePixel);
        toonFire = EnsureSprite("FxToonFire", FirePuffPixel);
        mat = EnsureMaterial();
    }

    static void SaveTo(string path, System.Action<Transform> build, EffectType type)
    {
        var root = new GameObject(Path.GetFileNameWithoutExtension(path));
        try
        {
            var body = new GameObject("Body").transform;
            body.SetParent(root.transform, false);
            root.AddComponent<FxTint>().color = WHITE;
            build(body);
            var fx = root.AddComponent<FxEffect>();
            fx.effectType = type;
            fx.fadeIn = 0f;
            fx.hold = 0.8f;
            fx.fadeOut = 0.25f;
            fx.body = body;
            fx.appearFrom = 1f;
            PrefabUtility.SaveAsPrefabAsset(root, path);
        }
        finally { Object.DestroyImmediate(root); }
    }

    #region 후보 (반경 1 = 크기 1)
    // 1 불 뭉치 폭발: 가운데 큰 불 뭉치가 퐁 + 둘레로 불 뭉치 8개가 퍼지며 커졌다 작아짐 + 노란 별 + 불똥
    static void Puff1(Transform b)
    {
        Burst(b, "Star", burst, YELLOW, 1f, BACK, 20, 1.5f, time: 0.2f, from: 0.3f, to: 1f, fade: 0.3f);
        Burst(b, "Core", toonFire, WHITE, 1f, FRONT, 16, 0.9f, time: 0.45f, from: 0.3f, to: 1f, fade: 0.55f);
        var ps = NewParticles(b, "Puffs", toonFire, 15);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.55f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(2.4f, 3.2f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.4f, 0.55f);
        main.startRotation = new ParticleSystem.MinMaxCurve(-0.4f, 0.4f);
        var em = ps.emission;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, 8) });
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.15f;
        Slow(ps, 0.3f, 0.4f);
        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 0.4f), new Keyframe(0.35f, 1.1f), new Keyframe(1, 0f)));
        Embers(b, 12);
    }

    // 2 불기둥: 불꽃이 위로 확 솟구침 + 발밑 불꽃 고리 퍼짐 + 불똥
    static void Pillar2(Transform b)
    {
        Burst(b, "Ground", ring, ORANGE, 0.9f, BACK, 20, 1.8f, time: 0.35f, from: 0.2f, to: 1f, fade: 0.3f);
        var ps = NewParticles(b, "Pillar", toonFlame, 15);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.5f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(2.5f, 4f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.45f, 0.7f);
        var em = ps.emission;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, 6), new ParticleSystem.Burst(0.06f, 5), new ParticleSystem.Burst(0.12f, 4) });
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 12f;
        shape.radius = 0.12f;
        shape.rotation = new Vector3(-90f, 0f, 0f);
        Slow(ps, 0.15f, 1f);
        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 0.5f), new Keyframe(0.3f, 1f), new Keyframe(1, 0.2f)));
        var base1 = NewParticles(b, "BaseFlames", toonFlame, 14);
        main = base1.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.45f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 2.2f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.3f, 0.4f);
        em = base1.emission;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, 8) });
        shape = base1.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.1f;
        Slow(base1, 0.3f, 0.3f);
        base1.transform.localScale = new Vector3(1f, 0.5f, 1f); // 땅 위로 납작하게
        Embers(b, 10);
    }

    // 3 불꽃 고리: 둘레(반경 0.75)에 불꽃 10개가 차례로 솟았다 꺼짐 + 가운데 불 뭉치 퐁
    static void Ring3(Transform b)
    {
        Burst(b, "Core", toonFire, WHITE, 1f, FRONT, 16, 0.7f, time: 0.35f, from: 0.3f, to: 1f, fade: 0.5f);
        Burst(b, "Ground", ring, ORANGE, 0.85f, BACK, 20, 1.7f, time: 0.3f, from: 0.2f, to: 1f, fade: 0.4f);
        for (int i = 0; i < 10; i++)
        {
            float a = i * 36f * Mathf.Deg2Rad;
            var p = new Vector3(Mathf.Cos(a) * 0.75f, Mathf.Sin(a) * 0.75f * 0.8f, 0f);
            var f = Burst(b, $"Flame{i}", toonFlame, WHITE, 1f, FRONT, 12 + Mathf.RoundToInt(-p.y * 10f), Random.Range(0.4f, 0.5f), time: 0.5f, from: 0.2f, to: 1f, fade: 0.5f, delay: 0.02f * i);
            f.transform.localPosition = p + new Vector3(0f, 0.15f, 0f); // 불꽃 그림 아래 = 바닥
        }
        Embers(b, 8);
    }

    // 4 퐁: 불 뭉치가 크게 퐁 터지고 작은 불꽃이 튀어 떨어짐 + 검은 연기 한 번
    static void Pop4(Transform b)
    {
        Burst(b, "Flash", glow, YELLOW, 0.9f, FRONT, 18, 1.2f, time: 0.14f, from: 0.3f, to: 1f, fade: 0.2f);
        Burst(b, "Core", toonFire, WHITE, 1f, FRONT, 16, 1.2f, time: 0.35f, from: 0.25f, to: 1f, fade: 0.45f);
        var ps = NewParticles(b, "Sparks", toonFlame, 15);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.6f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(2.5f, 4f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.28f);
        main.gravityModifier = 0.9f;
        var em = ps.emission;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, 8) });
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.1f;
        shape.arc = 160f;
        shape.rotation = new Vector3(0f, 0f, 10f);
        Fade(ps, 0.6f);
        var smoke = NewParticles(b, "Smoke", puff, 13);
        main = smoke.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 0.7f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.35f, 0.5f);
        main.startColor = new Color(0.3f, 0.2f, 0.2f, 0.75f);
        main.startDelay = 0.15f;
        main.gravityModifier = -0.2f;
        em = smoke.emission;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, 4) });
        shape = smoke.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.2f;
        Slow(smoke, 0.3f, 0.3f);
        Grow(smoke, 0.6f, 1.2f);
        Fade(smoke, 0.3f);
    }

    static void Embers(Transform b, int count)
    {
        var embers = NewParticles(b, "Embers", glow, 19);
        var main = embers.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.6f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(3.5f, 6f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.09f);
        main.startColor = new ParticleSystem.MinMaxGradient(YELLOW, ORANGE);
        main.gravityModifier = 0.6f;
        var em = embers.emission;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
        var shape = embers.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.1f;
        Slow(embers, 0.12f, 1.5f);
        var rend = embers.GetComponent<ParticleSystemRenderer>();
        rend.renderMode = ParticleSystemRenderMode.Stretch;
        rend.velocityScale = 0.05f;
        rend.lengthScale = 2f;
        Fade(embers, 0.5f);
    }
    #endregion

    #region 그림
    static float R(float x, float y) => Mathf.Sqrt(x * x + y * y);

    // 불꽃 모양 거리 (음수 = 안): 아래 동그랗고 위로 뾰족, k = 크기 비율, dy = 아래로 내림
    static float FlameDist(float x, float y, float k, float dy)
    {
        x /= k;
        y = (y + dy) / k;
        const float BASE_Y = -0.4f, R0 = 0.5f, TIP = 0.95f;
        if (y <= BASE_Y)
            return (R(x, y - BASE_Y) - R0) * k;
        float t = (y - BASE_Y) / (TIP - BASE_Y);
        if (t >= 1f)
            return (y - TIP) * k;
        float w = R0 * Mathf.Pow(1f - t, 0.9f) * (1f + 0.15f * Mathf.Sin(t * 6f)); // 살짝 일렁임
        return (Mathf.Abs(x) - w) * k;
    }

    // 만화풍 불꽃: 빨강 테두리 → 주황 → 노랑 → 흰 심 (겹 3개)
    static Color FlamePixel(float x, float y)
    {
        float d0 = FlameDist(x, y, 1f, 0f);
        if (d0 > 0.03f)
            return Color.clear;
        if (d0 > 0f)
            return new Color(RED.r, RED.g, RED.b, (1f - d0 / 0.03f) * 0.5f);
        Color c = d0 > -0.05f ? DEEP_RED : ORANGE;
        if (FlameDist(x, y, 0.68f, 0.18f) < 0f)
            c = YELLOW;
        if (FlameDist(x, y, 0.36f, 0.35f) < 0f)
            c = WHITE;
        return new Color(c.r, c.g, c.b, 1f);
    }

    static readonly Vector3[] LUMPS = { new Vector3(0f, 0f, 0.55f), new Vector3(-0.42f, -0.2f, 0.4f), new Vector3(0.42f, -0.18f, 0.42f), new Vector3(-0.28f, 0.36f, 0.38f), new Vector3(0.3f, 0.32f, 0.4f) };

    // 만화풍 불 뭉치: 뭉게뭉게 둥근 덩어리, 가운데 노랑 → 주황 → 빨강 테두리 + 왼쪽 위 밝은 반짝
    static Color FirePuffPixel(float x, float y)
    {
        float d = float.MaxValue;
        foreach (var l in LUMPS)
            d = Mathf.Min(d, R(x - l.x, y - l.y) - l.z);
        if (d > 0.03f)
            return Color.clear;
        if (d > 0f)
            return new Color(RED.r, RED.g, RED.b, (1f - d / 0.03f) * 0.5f);
        float inner = Mathf.Clamp01(-d / 0.35f);
        Color c = d > -0.05f ? DEEP_RED : inner < 0.45f ? ORANGE : YELLOW;
        if (R(x + 0.18f, y - 0.15f) < 0.16f)
            c = Color.Lerp(c, WHITE, 0.75f);
        return new Color(c.r, c.g, c.b, 1f);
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
            importer.spritePixelsPerUnit = SIZE;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }
    #endregion

    static void SetupCandidates()
    {
        System.Type type = System.Type.GetType("EffectMaker.EffectMakerSettings, Slime.EffectMaker");
        if (type == null)
            return;
        object s = type.GetMethod("Load").Invoke(null, null);
        int enemy = (int)System.Enum.Parse(type.Assembly.GetType("EffectMaker.SpawnTarget"), "NearestEnemy");
        var cells = new string[9];
        var targets = new int[9];
        for (int i = 0; i < 9; i++)
            targets[i] = enemy;
        for (int i = 0; i < NAMES.Length; i++)
            cells[i] = PathOf(NAMES[i]);
        cells[4] = "Assets/Resources/Effect/WindTyphoonEffect.prefab"; // 태풍 (크기 확인용)
        type.GetField("cellPaths").SetValue(s, cells);
        type.GetField("cellTargets").SetValue(s, targets);
        type.GetField("usage").SetValue(s, "코어 불 겁화 후보 (1 불 뭉치 · 2 불기둥 · 3 불꽃 고리 · 4 퐁) · 5 태풍");
        type.GetField("interval").SetValue(s, 1.2f);
        type.GetField("effectScale").SetValue(s, 1f);
        type.GetMethod("Save").Invoke(s, null);
    }
    static Material mat;

    [MenuItem("Tools/Item/Build Fire Inferno Effect")]
    public static void Build()
    {
        flame = Load("FxFlame");
        burst = Load("FxBurst8");
        glow = Load("FxCoreGlow");
        ring = Load("FxSoftRing");
        cloud = Load("FxToonCloud");
        splat = Load("FxSplat");
        mat = EnsureMaterial();
        Random.InitState(2468);
        var root = new GameObject("FireInfernoEffect");
        try
        {
            var body = new GameObject("Body").transform;
            body.SetParent(root.transform, false);
            root.AddComponent<FxTint>().color = WHITE;
            Inferno(body);
            var fx = root.AddComponent<FxEffect>();
            fx.effectType = EffectType.FireInferno;
            fx.fadeIn = 0f;
            fx.hold = 0.9f;
            fx.fadeOut = 0.25f;
            fx.body = body;
            fx.appearFrom = 1f;
            PrefabUtility.SaveAsPrefabAsset(root, PATH);
        }
        finally { Object.DestroyImmediate(root); }
        AssetDatabase.SaveAssets();
        SetupEffectMaker();
        Debug.Log($"[FireEffectBuilder] 겁화 폭발 → {PATH}");
    }

    static void Inferno(Transform b)
    {
        // 바닥 그을림 (늦게 사라짐)
        var scorch = Burst(b, "Scorch", splat, SOOT, 0.55f, BACK, 5, 1.3f, time: 0.9f, from: 0.5f, to: 1f, fade: 0.6f);
        scorch.transform.localRotation = Quaternion.Euler(0, 0, Random.Range(0f, 360f));
        // 충격 고리 2겹
        Burst(b, "Ring", ring, ORANGE, 0.95f, BACK, 20, 2.3f, time: 0.35f, from: 0.15f, to: 1f, fade: 0.35f);
        Burst(b, "Ring2", ring, YELLOW, 0.8f, BACK, 21, 1.7f, time: 0.3f, from: 0.1f, to: 1f, fade: 0.3f, delay: 0.04f);
        // 불꽃 별 (돌며 커짐) + 하얀 번쩍
        var star = Burst(b, "Star", burst, ORANGE, 1f, FRONT, 12, 1.7f, time: 0.32f, from: 0.2f, to: 1f, fade: 0.35f);
        star.GetComponent<FxPart>().spinSpeed = 220f;
        var star2 = Burst(b, "Star2", burst, YELLOW, 1f, FRONT, 13, 1.2f, time: 0.28f, from: 0.2f, to: 1f, fade: 0.3f);
        star2.transform.localRotation = Quaternion.Euler(0, 0, 22.5f);
        star2.GetComponent<FxPart>().spinSpeed = -260f;
        Burst(b, "Flash", glow, WHITE, 0.95f, FRONT, 18, 1.5f, time: 0.16f, from: 0.3f, to: 1f, fade: 0.2f);
        Burst(b, "Core", glow, YELLOW, 0.9f, FRONT, 17, 1.1f, time: 0.4f, from: 0.6f, to: 1f, fade: 0.3f);

        // 불길 혀: 사방으로 튀어나가 느려지며 커짐 (노랑 → 주황 → 빨강)
        var tongues = NewParticles(b, "Tongues", flame, 15);
        var main = tongues.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.6f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(3f, 4.5f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.35f, 0.55f);
        main.startRotation = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f);
        var em = tongues.emission;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, 14) });
        var shape = tongues.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.1f;
        Slow(tongues, 0.2f, 0.6f);
        Grow(tongues, 0.6f, 1.3f);
        FireColor(tongues);

        // 불기둥: 가운데서 위로 솟음
        var pillar = NewParticles(b, "Pillar", flame, 16);
        main = pillar.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.7f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.6f, 2.6f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.5f, 0.8f);
        main.startDelay = 0.03f;
        em = pillar.emission;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, 8), new ParticleSystem.Burst(0.08f, 5) });
        shape = pillar.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 18f;
        shape.radius = 0.12f;
        shape.rotation = new Vector3(-90f, 0f, 0f); // 위로
        Slow(pillar, 0.15f, 0.8f);
        Grow(pillar, 0.7f, 1.2f);
        FireColor(pillar);

        // 불똥: 빠르게 튀어 떨어짐
        var embers = NewParticles(b, "Embers", glow, 19);
        main = embers.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.7f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(4f, 7f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.11f);
        main.startColor = new ParticleSystem.MinMaxGradient(YELLOW, ORANGE);
        main.gravityModifier = 0.6f;
        em = embers.emission;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, 18) });
        shape = embers.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.1f;
        Slow(embers, 0.12f, 1.5f);
        var rend = embers.GetComponent<ParticleSystemRenderer>();
        rend.renderMode = ParticleSystemRenderMode.Stretch;
        rend.velocityScale = 0.05f;
        rend.lengthScale = 2f;
        Fade(embers, 0.5f);

        // 그을음 연기: 조금 늦게 피어올라 천천히 사라짐
        var smoke = NewParticles(b, "Smoke", cloud, 11);
        main = smoke.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 0.9f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.2f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.4f, 0.6f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = new Color(SOOT.r, SOOT.g, SOOT.b, 0.7f);
        main.startDelay = 0.12f;
        main.gravityModifier = -0.15f; // 위로
        em = smoke.emission;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, 6) });
        shape = smoke.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.35f;
        Slow(smoke, 0.2f, 0.4f);
        Grow(smoke, 0.5f, 1.3f);
        Fade(smoke, 0.3f);
    }

    #region 부품
    static SpriteRenderer Burst(Transform parent, string name, Sprite sprite, Color color, float alpha, string layer, int order, float size,
        float time, float from, float to, float fade, float delay = 0f)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localScale = Vector3.one * size;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.color = new Color(color.r, color.g, color.b, alpha);
        sr.sortingLayerName = layer;
        sr.sortingOrder = order;
        var p = go.AddComponent<FxPart>();
        p.burstTime = time;
        p.startScale = from;
        p.endScale = to;
        p.fadeFrom = fade;
        p.delay = delay;
        return sr;
    }

    static ParticleSystem NewParticles(Transform parent, string name, Sprite sprite, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.playOnAwake = true;
        main.loop = false;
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

    static void Slow(ParticleSystem ps, float dampen, float limit)
    {
        var lim = ps.limitVelocityOverLifetime;
        lim.enabled = true;
        lim.dampen = dampen;
        lim.limit = limit;
    }

    static void Grow(ParticleSystem ps, float from, float to)
    {
        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, from), new Keyframe(0.3f, 1f), new Keyframe(1, to)));
    }

    // 노랑 → 주황 → 빨강, 끝에 사라짐
    static void FireColor(ParticleSystem ps)
    {
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(YELLOW, 0f), new GradientColorKey(ORANGE, 0.35f), new GradientColorKey(RED, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.55f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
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

    static Material EnsureMaterial()
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>(MATERIAL_PATH);
        if (m != null)
            return m;
        m = new Material(Shader.Find("Sprites/Default"));
        AssetDatabase.CreateAsset(m, MATERIAL_PATH);
        return m;
    }

    static Sprite Load(string name)
    {
        var s = AssetDatabase.LoadAssetAtPath<Sprite>($"{SPRITE_DIR}/{name}.png");
        if (s == null)
            Debug.LogWarning($"[FireEffectBuilder] 그림 없음: {SPRITE_DIR}/{name}.png");
        return s;
    }
    #endregion

    static void SetupEffectMaker()
    {
        System.Type type = System.Type.GetType("EffectMaker.EffectMakerSettings, Slime.EffectMaker");
        if (type == null)
            return;
        object s = type.GetMethod("Load").Invoke(null, null);
        void Set(string field, object value) => type.GetField(field).SetValue(s, value);
        int enemy = (int)System.Enum.Parse(type.Assembly.GetType("EffectMaker.SpawnTarget"), "NearestEnemy");
        var cells = new string[9];
        var targets = new int[9];
        cells[0] = PATH;
        cells[1] = "Assets/Resources/Effect/FlameEffect.prefab";
        for (int i = 0; i < 9; i++)
            targets[i] = enemy;
        Set("cellPaths", cells);
        Set("cellTargets", targets);
        Set("usage", "코어 불 겁화 (1 새 폭발 · 2 예전 Flame)");
        Set("interval", 1.2f);
        Set("effectScale", 1f);
        type.GetMethod("Save").Invoke(s, null);
    }
}
