using System.IO;
using UnityEditor;
using UnityEngine;

// (2026-12-20 사용자) 코어 금 효과를 바람·대지·얼음처럼 만화풍(흰 테두리 + 금색 채움)으로 → EffectMaker로 비교
// - 메뉴 Tools/Item/Create Metal Effect Candidates (EffectMaker): 3.Prefabs/Effect/Metal 후보 9개(다시 실행하면 새로)
//   1 Pierce_Star · 2 Pierce_Slash = 관통당한 적(1단계) / 3 Destroy_Burst = 파괴(2단계 A) / 4 Bleed_Splash = 핏빛(2단계 B)
//   5 Pierce_Lance = 관통 줄기(오른쪽 = 앞, 게임에선 용사→적 방향으로 돌림) / 6 Heaven_Sword · 7 Heaven_Cross = 천검(4단계 A, 시작 자리 · 맞은 적)
//   8 Storm_Slashes · 9 Storm_Swords = 칼날 폭풍(4단계 B, 반복, 용사 중심 반경 1 = 공격 범위)
// - 아직 게임 연결 없음 → 고르면 EffectType 추가 + Resources/Effect로 복사 + 코드 연결
// 새 그림(없을 때만): 2.Sprites/Effect/FxToonSlash(초승달 칼자국) · FxMetalShard(마름모 금속 조각, 길게 늘이면 창) · FxToonBlood(핏방울)
//   칼 = 2.Sprites/Hero/Weapon/Knight_Sword, 반짝 = FxGleam
public static class MetalEffectBuilder
{
    const string DIR = "Assets/3.Prefabs/Effect/Metal";
    const string MATERIAL_PATH = DIR + "/MetalParticle.mat";
    const string SPRITE_DIR = "Assets/2.Sprites/Effect";
    const string SWORD_PATH = "Assets/2.Sprites/Hero/Weapon/Knight_Sword.png";
    const string FRONT = "OverDefault";
    const string BACK = "UnderDefault";
    const int SIZE = 256;

    static readonly Color GOLD_LIGHT = new Color(1f, 0.88f, 0.45f);
    static readonly Color GOLD_DEEP = new Color(0.92f, 0.62f, 0.15f);
    static readonly Color RIM = new Color(1f, 0.98f, 0.88f);
    static readonly Color GOLD = new Color(1f, 0.85f, 0.35f);
    static readonly Color BLOOD_LIGHT = new Color(0.95f, 0.25f, 0.28f);
    static readonly Color BLOOD_DEEP = new Color(0.6f, 0.05f, 0.1f);
    static readonly Color WHITE = Color.white;

    public static readonly string[] NAMES =
    {
        "Metal_1_Pierce_Star", "Metal_2_Pierce_Slash", "Metal_3_Destroy_Burst", "Metal_4_Bleed_Splash", "Metal_5_Pierce_Lance",
        "Metal_6_Heaven_Sword", "Metal_7_Heaven_Cross", "Metal_8_Storm_Crescent", "Metal_9_Storm_Swords",
    };
    static string PathOf(string name) => $"{DIR}/{name}.prefab";

    static Sprite slash, shard, blood, gleam, glow, softRing, sword, sharpBlade, sharpCrescent;
    static Material mat;

    [MenuItem("Tools/Item/Create Metal Effect Candidates (EffectMaker)")]
    public static void CreateCandidates()
    {
        Directory.CreateDirectory(DIR);
        LoadSprites();
        mat = EnsureMaterial();
        System.Action<Transform>[] builds = { PierceStar1, PierceSlash2, DestroyBurst3, BleedSplash4, PierceLance5, HeavenSword6, HeavenCross7, StormCrescent8, StormSwords9 };
        for (int i = 0; i < NAMES.Length; i++)
        {
            Random.InitState(777 + i);
            Save(NAMES[i], builds[i], loop: i == 5 || i == 7 || i == 8);
        }
        AssetDatabase.SaveAssets();
        SetupEffectMaker();
        Debug.Log($"[MetalEffectBuilder] 후보 {NAMES.Length}개 → {DIR}. EffectMaker 씬을 플레이해서 비교");
    }

    [MenuItem("Tools/Item/Setup EffectMaker For Metal Effect")]
    static void SetupOnly() => SetupEffectMaker();

    // (2026-12-20 사용자 선택) 관통 = 1 · 파괴 = 3 · 핏빛 = 4 · 천검 = 6 파티클 칼(날아감) + 7 X자 베기 · 칼날 폭풍 = 8 날카로운 초승달이 용사 둘레를 돎
    [MenuItem("Tools/Item/Use Metal Effects (1 Pierce · 3 Destroy · 4 Bleed · 6+7 Heaven · 8 Storm)")]
    public static void UseChosen()
    {
        UsePath(PathOf(NAMES[0]), "Assets/Resources/Effect/MetalPierceEffect.prefab", EffectType.MetalPierce);
        UsePath(PathOf(NAMES[2]), "Assets/Resources/Effect/MetalDestroyEffect.prefab", EffectType.MetalDestroy);
        UsePath(PathOf(NAMES[3]), "Assets/Resources/Effect/MetalBleedEffect.prefab", EffectType.MetalBleed);
        UsePath(PathOf(NAMES[5]), "Assets/Resources/Effect/MetalHeavenSwordEffect.prefab", EffectType.MetalHeavenSword);
        UsePath(PathOf(NAMES[6]), "Assets/Resources/Effect/MetalCrossEffect.prefab", EffectType.MetalCross);
        UsePath(PathOf(NAMES[7]), "Assets/Resources/Effect/MetalBladeStormEffect.prefab", EffectType.MetalBladeStorm);
        AssetDatabase.DeleteAsset("Assets/Resources/Effect/MetalCrossLanceEffect.prefab"); // (2026-12-20) 칼날 폭풍 X자 → 초승달로 바뀌어 안 씀
        AssetDatabase.SaveAssets();
    }

    static void UsePath(string src, string dst, EffectType type)
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(src) == null)
        {
            Debug.LogWarning($"[MetalEffectBuilder] 후보 없음: {src} → Create Metal Effect Candidates 먼저");
            return;
        }
        AssetDatabase.DeleteAsset(dst);
        AssetDatabase.CopyAsset(src, dst);
        var root = PrefabUtility.LoadPrefabContents(dst);
        root.GetComponent<FxEffect>().effectType = type;
        PrefabUtility.SaveAsPrefabAsset(root, dst);
        PrefabUtility.UnloadPrefabContents(root);
        Debug.Log($"[MetalEffectBuilder] {Path.GetFileNameWithoutExtension(src)} → {dst} ({type})");
    }

    #region 후보
    // 1 관통 (별빛): 금빛 4갈래 반짝이 돌며 커짐 + 금속 조각 튐 (2026-12-20 사용자: 동그란 번쩍 뺌)
    static void PierceStar1(Transform b)
    {
        var g = Burst(b, "Gleam", gleam, GOLD_LIGHT, 1f, FRONT, 15, 0.9f, time: 0.3f, from: 0.2f, to: 1f, fade: 0.4f);
        g.GetComponent<FxPart>().spinSpeed = 200f;
        Shards(b, count: 6, speed: 3f, size: 0.12f, color: GOLD_LIGHT);
    }

    // 2 관통 (베기): 금빛 초승달 칼자국이 적을 가로지름(빠르게 커짐) + 흰 칼자국 겹침 + 불티
    static void PierceSlash2(Transform b)
    {
        var s1 = Burst(b, "Slash", slash, WHITE, 1f, FRONT, 15, 0.8f, time: 0.22f, from: 0.4f, to: 1f, fade: 0.35f);
        s1.transform.localRotation = Quaternion.Euler(0, 0, 20f);
        var s2 = Burst(b, "Slash2", slash, GOLD_LIGHT, 0.8f, FRONT, 14, 0.6f, time: 0.22f, from: 0.4f, to: 1f, fade: 0.35f, delay: 0.04f);
        s2.transform.localRotation = Quaternion.Euler(0, 0, -150f);
        Sparks(b, count: 8, color: GOLD_LIGHT);
    }

    // 3 파괴: 큰 반짝 + 금속 조각이 사방으로 + 불티 (2026-12-20 사용자: 동그란 번쩍·고리 뺌)
    static void DestroyBurst3(Transform b)
    {
        var g = Burst(b, "Gleam", gleam, WHITE, 1f, FRONT, 16, 1.4f, time: 0.32f, from: 0.2f, to: 1f, fade: 0.35f);
        g.GetComponent<FxPart>().spinSpeed = 120f;
        Shards(b, count: 10, speed: 4.5f, size: 0.15f, color: GOLD_LIGHT);
        Sparks(b, count: 10, color: GOLD_LIGHT);
    }

    // 4 핏빛: 붉은 핏방울이 튀어 떨어짐 + 작은 금빛 칼자국
    static void BleedSplash4(Transform b)
    {
        var s = Burst(b, "Slash", slash, WHITE, 0.9f, FRONT, 15, 0.55f, time: 0.2f, from: 0.4f, to: 1f, fade: 0.35f);
        s.transform.localRotation = Quaternion.Euler(0, 0, 35f);
        var ps = NewParticles(b, "Blood", blood, 14);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.65f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.6f, 3.2f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.1f, 0.2f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.gravityModifier = 0.9f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var em = ps.emission;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, 9) });
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.1f;
        shape.arc = 160f;
        shape.rotation = new Vector3(0f, 0f, 10f);
        Fade(ps, 0.6f);
    }

    // 5 관통 줄기: 오른쪽(앞)으로 길게 뻗는 금빛 창 + 흰 심 + 끝 반짝 (게임에선 용사→적 방향으로 돌림, 길이 1 = 크기 1)
    static void PierceLance5(Transform b)
    {
        var lance = Burst(b, "Lance", shard, WHITE, 1f, FRONT, 14, 1f, time: 0.28f, from: 0.3f, to: 1f, fade: 0.4f);
        lance.transform.localScale = new Vector3(1.2f, 0.16f, 1f);
        lance.transform.localPosition = new Vector3(0.55f, 0f, 0f);
        var core = Burst(b, "Core", glow, GOLD_LIGHT, 0.8f, FRONT, 13, 1f, time: 0.28f, from: 0.3f, to: 1f, fade: 0.3f);
        core.transform.localScale = new Vector3(1.4f, 0.35f, 1f);
        core.transform.localPosition = new Vector3(0.55f, 0f, 0f);
        var tip = Burst(b, "Tip", gleam, WHITE, 1f, FRONT, 16, 0.4f, time: 0.25f, from: 0.3f, to: 1f, fade: 0.4f, delay: 0.05f);
        tip.transform.localPosition = new Vector3(1.15f, 0f, 0f);
    }

    // 6 천검 칼 (2026-12-20 사용자): 그림 대신 파티클로 날카로운 칼날 — 칼날 조각이 빠르게 계속 겹쳐 그려져 칼 한 자루처럼 보임 + 금빛 꼬리
    //   칼끝 = 오른쪽 = 나아가는 쪽 (게임에서 코드가 움직이고 돌림, 끝나면 바로 꺼짐)
    static void HeavenSword6(Transform b)
    {
        // 칼날 본체: Local 공간·Local 정렬이라 루트가 돌면 같이 돎
        var blade = NewParticles(b, "Blade", sharpBlade, 16);
        var main = blade.main;
        main.loop = true;
        main.startLifetime = 0.07f;
        main.startSpeed = 0f;
        main.startSize3D = true;
        main.startSizeX = new ParticleSystem.MinMaxCurve(1.1f, 1.2f);
        main.startSizeY = new ParticleSystem.MinMaxCurve(0.9f, 1.1f);
        main.startSizeZ = 1f;
        main.maxParticles = 30;
        var em = blade.emission;
        em.rateOverTime = 160f;
        var shape = blade.shape;
        shape.enabled = false;
        blade.GetComponent<ParticleSystemRenderer>().alignment = ParticleSystemRenderSpace.Local;
        blade.transform.localPosition = new Vector3(-0.5f, 0f, 0f); // 칼끝(그림 오른쪽 끝)이 루트 자리
        // 칼날 둘레 금빛 기운 (뒤)
        var aura = NewParticles(b, "Aura", sharpBlade, 15);
        main = aura.main;
        main.loop = true;
        main.startLifetime = 0.1f;
        main.startSpeed = 0f;
        main.startSize3D = true;
        main.startSizeX = 1.35f;
        main.startSizeY = 2f;
        main.startSizeZ = 1f;
        main.startColor = new Color(GOLD.r, GOLD.g, GOLD.b, 0.45f);
        em = aura.emission;
        em.rateOverTime = 60f;
        shape = aura.shape;
        shape.enabled = false;
        aura.GetComponent<ParticleSystemRenderer>().alignment = ParticleSystemRenderSpace.Local;
        aura.transform.localPosition = new Vector3(-0.58f, 0f, 0f);
        // 꼬리: 지나간 자리에 가는 칼날 조각이 남아 흐려짐 (World)
        var trail = NewParticles(b, "Trail", sharpBlade, 14);
        main = trail.main;
        main.loop = true;
        main.startLifetime = 0.18f;
        main.startSpeed = 0f;
        main.startSize3D = true;
        main.startSizeX = 0.9f;
        main.startSizeY = 0.5f;
        main.startSizeZ = 1f;
        main.startColor = GOLD_LIGHT;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 80;
        em = trail.emission;
        em.rateOverTime = 90f;
        shape = trail.shape;
        shape.enabled = false;
        trail.GetComponent<ParticleSystemRenderer>().alignment = ParticleSystemRenderSpace.World;
        trail.transform.localPosition = new Vector3(-0.6f, 0f, 0f);
        var sol = trail.sizeOverLifetime;
        sol.enabled = true;
        sol.separateAxes = true;
        sol.x = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 1f), new Keyframe(1, 0.6f)));
        sol.y = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 1f), new Keyframe(1, 0f)));
        sol.z = 1f;
        Fade(trail, 0f);
    }

    // 7 천검 (맞은 적): 금빛 X자 베기 + 반짝
    static void HeavenCross7(Transform b)
    {
        var s1 = Burst(b, "Slash1", slash, WHITE, 1f, FRONT, 15, 0.7f, time: 0.22f, from: 0.4f, to: 1f, fade: 0.35f);
        s1.transform.localRotation = Quaternion.Euler(0, 0, 45f);
        var s2 = Burst(b, "Slash2", slash, GOLD_LIGHT, 1f, FRONT, 15, 0.7f, time: 0.22f, from: 0.4f, to: 1f, fade: 0.35f, delay: 0.06f);
        s2.transform.localRotation = Quaternion.Euler(0, 0, 135f);
        Burst(b, "Gleam", gleam, GOLD_LIGHT, 1f, FRONT, 16, 0.5f, time: 0.25f, from: 0.3f, to: 1f, fade: 0.4f, delay: 0.06f);
    }

    // 8 칼날 폭풍 (2026-12-20 사용자): 날카로운 초승달 칼날이 용사 둘레를 빠르게 돎 (반복, 반경 1 = 공격 범위)
    //   바깥 4개(시계, 잔상 2겹) + 안쪽 3개(반시계) + 금빛 불티
    static void StormCrescent8(Transform b)
    {
        CrescentRing(b, "Outer", count: 4, radius: 0.78f, size: 1.05f, spin: -560f, clockwise: true);
        CrescentRing(b, "Inner", count: 3, radius: 0.42f, size: 0.7f, spin: 420f, clockwise: false);
        GoldDust(b);
    }

    static void CrescentRing(Transform b, string name, int count, float radius, float size, float spin, bool clockwise)
    {
        var ring = new GameObject(name).transform;
        ring.SetParent(b, false);
        ring.gameObject.AddComponent<FxPart>().spinSpeed = spin;
        float trailSign = clockwise ? 1f : -1f; // 잔상은 지나온 쪽
        for (int i = 0; i < count; i++)
        {
            float a0 = i * 360f / count;
            for (int g = 0; g < 3; g++) // 0 = 본체, 1·2 = 잔상
            {
                float a = a0 + trailSign * g * 11f;
                Color c = g == 0 ? (i % 2 == 0 ? WHITE : GOLD_LIGHT) : GOLD;
                var sr = Sprite(ring, $"{name}{i}_{g}", sharpCrescent, c, g == 0 ? 1f : 0.45f - 0.15f * g, FRONT, 15 - g, size * (1f - 0.06f * g));
                sr.transform.localScale = new Vector3(sr.transform.localScale.x * 1.3f, sr.transform.localScale.y * 0.75f, 1f); // (2026-12-20 사용자) 옆으로 길고 얇게 = 더 뾰족
                sr.transform.localPosition = Quaternion.Euler(0, 0, a) * new Vector3(radius, 0f, 0f);
                // 초승달 볼록한 쪽(그림 위)이 바깥, 날 끝이 도는 방향
                sr.transform.localRotation = Quaternion.Euler(0, 0, a - 90f);
            }
        }
    }

    // 9 칼날 폭풍 (칼): 칼 4자루가 범위 끝을 빠르게 돎 + 칼자국 조금(초당 10개)
    static void StormSwords9(Transform b)
    {
        var spin = new GameObject("Swords").transform;
        spin.SetParent(b, false);
        spin.gameObject.AddComponent<FxPart>().spinSpeed = -360f;
        for (int i = 0; i < 4; i++)
        {
            float a = i * 90f;
            var s = Sprite(spin, $"Sword{i}", sword, i % 2 == 0 ? WHITE : GOLD_LIGHT, 1f, FRONT, 14, 0.6f);
            s.transform.localPosition = Quaternion.Euler(0, 0, a) * new Vector3(0.8f, 0f, 0f);
            s.transform.localRotation = Quaternion.Euler(0, 0, a - 90f); // 칼끝이 도는 방향(시계)
        }
        var ps = NewParticles(b, "Slashes", slash, 13);
        var main = ps.main;
        main.loop = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.15f, 0.22f);
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.3f, 0.5f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.maxParticles = 30;
        var em = ps.emission;
        em.rateOverTime = 10f;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.9f;
        Fade(ps, 0.35f);
        GoldDust(b);
    }
    #endregion

    #region 부품
    static void Save(string name, System.Action<Transform> build, bool loop)
    {
        var root = new GameObject(name);
        try
        {
            var body = new GameObject("Body").transform;
            body.SetParent(root.transform, false);
            var tint = root.AddComponent<FxTint>();
            tint.color = WHITE;
            build(body);
            var fx = root.AddComponent<FxEffect>();
            fx.effectType = EffectType.HitSpark; // 후보용 (게임에 연결할 때 새 EffectType으로 바꿈)
            fx.fadeIn = loop ? 0.05f : 0f;
            fx.hold = loop ? 0f : 0.7f;
            fx.fadeOut = 0.25f;
            fx.body = body;
            fx.appearFrom = 1f;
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

    static void Fade(ParticleSystem ps, float holdUntil)
    {
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(WHITE, 0f), new GradientColorKey(WHITE, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, holdUntil), new GradientAlphaKey(0f, 1f) });
        col.color = g;
    }

    // 금속 조각 (튀었다가 떨어지며 돎)
    static void Shards(Transform b, int count, float speed, float size, Color color)
    {
        var ps = NewParticles(b, "Shards", shard, 14);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.6f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.5f, speed);
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = color;
        main.gravityModifier = 0.8f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var em = ps.emission;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.1f;
        var rot = ps.rotationOverLifetime;
        rot.enabled = true;
        rot.z = new ParticleSystem.MinMaxCurve(-10f, 10f);
        Fade(ps, 0.6f);
    }

    // 빠르게 튀는 가는 불티 줄
    static ParticleSystem Sparks(Transform b, int count, Color color)
    {
        var ps = NewParticles(b, "Sparks", glow, 13);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.2f, 0.35f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(3.5f, 6f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.09f);
        main.startColor = color;
        var em = ps.emission;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.1f;
        var lim = ps.limitVelocityOverLifetime;
        lim.enabled = true;
        lim.dampen = 0.15f;
        lim.limit = 1.2f;
        var rend = ps.GetComponent<ParticleSystemRenderer>();
        rend.renderMode = ParticleSystemRenderMode.Stretch;
        rend.velocityScale = 0.06f;
        rend.lengthScale = 2f;
        Fade(ps, 0.4f);
        return ps;
    }

    // 범위 안에 떠다니는 금빛 반짝이 (반복)
    static void GoldDust(Transform b)
    {
        var ps = NewParticles(b, "GoldDust", gleam, 12);
        var main = ps.main;
        main.loop = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.7f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.1f, 0.4f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.14f);
        main.startColor = GOLD_LIGHT;
        var em = ps.emission;
        em.rateOverTime = 14f;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 1f;
        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 0f), new Keyframe(0.3f, 1f), new Keyframe(1, 0f)));
        Fade(ps, 0.6f);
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
        slash = EnsureSprite("FxToonSlash", SlashPixel);
        shard = EnsureSprite("FxMetalShard", ShardPixel);
        blood = EnsureSprite("FxToonBlood", BloodPixel);
        gleam = Load($"{SPRITE_DIR}/FxGleam.png");
        glow = Load($"{SPRITE_DIR}/FxCoreGlow.png");
        softRing = Load($"{SPRITE_DIR}/FxSoftRing.png");
        sword = Load(SWORD_PATH);
        sharpBlade = EnsureSprite("FxSharpBlade", BladePixel);
        sharpCrescent = EnsureSprite("FxSharpCrescent", CrescentPixel);
    }

    static float R(float x, float y) => Mathf.Sqrt(x * x + y * y);

    // 초승달 칼자국: 큰 원 - 아래로 비낀 원 (양끝 가늘게), 흰 심 → 바깥 금빛
    static Color SlashPixel(float x, float y)
    {
        float d1 = R(x, y + 0.35f) - 0.95f;
        float d2 = 0.88f - R(x, y + 0.55f);
        float d = Mathf.Max(d1, d2);
        if (d > 0.05f)
            return Color.clear;
        if (d > 0f)
            return new Color(GOLD_LIGHT.r, GOLD_LIGHT.g, GOLD_LIGHT.b, (1f - d / 0.05f) * 0.6f);
        float inner = Mathf.Clamp01(-d / 0.08f); // 0 가장자리 → 1 안쪽
        Color c = Color.Lerp(GOLD_LIGHT, WHITE, inner);
        return new Color(c.r, c.g, c.b, 1f);
    }

    static readonly Vector2[] SHARD = { new Vector2(-0.95f, 0f), new Vector2(0f, -0.45f), new Vector2(0.95f, 0f), new Vector2(0f, 0.45f) };

    // 마름모 금속 조각: 위 면 밝은 금 · 아래 면 진한 금 + 흰 테두리
    static Color ShardPixel(float x, float y)
    {
        var p = new Vector2(x, y);
        float dist = float.MaxValue;
        bool inside = false;
        for (int i = 0, j = SHARD.Length - 1; i < SHARD.Length; j = i++)
        {
            Vector2 a = SHARD[j], b = SHARD[i];
            if ((b.y > y) != (a.y > y) && x < (a.x - b.x) * (y - b.y) / (a.y - b.y) + b.x)
                inside = !inside;
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            dist = Mathf.Min(dist, Vector2.Distance(p, a + ab * t));
        }
        if (!inside)
            return dist < 0.05f ? new Color(RIM.r, RIM.g, RIM.b, (1f - dist / 0.05f) * 0.5f) : Color.clear;
        if (dist < 0.06f)
            return new Color(RIM.r, RIM.g, RIM.b, 1f);
        Color face = y > 0f ? GOLD_LIGHT : GOLD_DEEP;
        return new Color(face.r, face.g, face.b, 1f);
    }

    // 핏방울: 동그란 방울 + 위로 꼬리, 진한 빨강 → 밝은 빨강 + 하이라이트
    static Color BloodPixel(float x, float y)
    {
        float d = Mathf.Min(R(x, y + 0.2f) - 0.6f, R(x * 2.2f, y - 0.45f) - 0.5f);
        if (d > 0.04f)
            return Color.clear;
        if (d > 0f)
            return new Color(BLOOD_LIGHT.r, BLOOD_LIGHT.g, BLOOD_LIGHT.b, (1f - d / 0.04f) * 0.5f);
        float inner = Mathf.Clamp01(-d / 0.5f);
        Color c = Color.Lerp(BLOOD_LIGHT, BLOOD_DEEP, inner);
        if (R(x + 0.2f, y + 0.05f) < 0.14f)
            c = Color.Lerp(c, WHITE, 0.7f); // 반짝
        return new Color(c.r, c.g, c.b, 1f);
    }

    // 날카로운 칼날: 왼쪽(뿌리) → 오른쪽 끝이 뾰족, 가운데 흰 날 · 가장자리 금 · 흰 테두리 (가로 -0.95~0.95, 두께 최대 0.2)
    static Color BladePixel(float x, float y)
    {
        if (x < -0.95f || x > 0.95f)
            return Color.clear;
        float k = (x + 0.95f) / 1.9f;                     // 0 뿌리 → 1 끝
        float half = 0.2f * (k < 0.15f ? Mathf.Lerp(0.55f, 1f, k / 0.15f) : 1f - Mathf.Pow((k - 0.15f) / 0.85f, 1.6f));
        float d = Mathf.Abs(y) - half;
        if (d > 0.025f)
            return Color.clear;
        if (d > 0f)
            return new Color(RIM.r, RIM.g, RIM.b, (1f - d / 0.025f) * 0.6f);
        float inner = Mathf.Clamp01(-d / Mathf.Max(0.01f, half)); // 0 가장자리 → 1 가운데
        Color c = inner > 0.75f ? WHITE : Color.Lerp(GOLD_DEEP, GOLD_LIGHT, inner / 0.75f);
        if (-d < 0.02f)
            c = RIM; // 날 테두리
        return new Color(c.r, c.g, c.b, 1f);
    }

    // 날카로운 초승달: 두 원 차이로 가운데 두껍고 양끝 바늘처럼 뾰족, 바깥 테두리 흰 날 → 안쪽 금
    // (2026-12-20 사용자) 더 뾰족하게: 두 원 반지름을 거의 같게 → 더 얇고 끝이 길게 빠짐
    static Color CrescentPixel(float x, float y)
    {
        float d1 = R(x, y + 0.3f) - 0.95f;
        float d2 = 0.97f - R(x, y + 0.45f);
        float d = Mathf.Max(d1, d2);
        if (d > 0.03f)
            return Color.clear;
        if (d > 0f)
            return new Color(GOLD_LIGHT.r, GOLD_LIGHT.g, GOLD_LIGHT.b, (1f - d / 0.03f) * 0.5f);
        float edge = Mathf.Clamp01(-d1 / 0.06f); // 0 = 바깥 날 → 1 안쪽
        Color c = Color.Lerp(WHITE, GOLD, edge);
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

    static Sprite Load(string path)
    {
        var s = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (s == null)
            Debug.LogWarning($"[MetalEffectBuilder] 그림 없음: {path}");
        return s;
    }
    #endregion

    static void SetupEffectMaker()
    {
        System.Type type = System.Type.GetType("EffectMaker.EffectMakerSettings, Slime.EffectMaker");
        if (type == null)
        {
            Debug.LogWarning("[MetalEffectBuilder] EffectMaker 설정 타입을 못 찾음");
            return;
        }
        object s = type.GetMethod("Load").Invoke(null, null);
        void Set(string field, object value) => type.GetField(field).SetValue(s, value);
        object Enum(string field, string v) => System.Enum.Parse(type.GetField(field).FieldType, v);
        System.Type target = type.Assembly.GetType("EffectMaker.SpawnTarget");
        int caster = (int)System.Enum.Parse(target, "Caster");
        int enemy = (int)System.Enum.Parse(target, "NearestEnemy");
        int toEnemy = (int)System.Enum.Parse(target, "CasterToEnemy");
        var cells = new string[9];
        var targets = new int[9];
        for (int i = 0; i < 9; i++)
        {
            cells[i] = PathOf(NAMES[i]);
            targets[i] = i == 4 ? toEnemy : i >= 7 ? caster : enemy; // 5 관통 줄기 = 용사 → 적 방향, 8·9 칼날 폭풍 = 용사
        }
        Set("cellPaths", cells);
        Set("cellTargets", targets);
        Set("usage", "코어 금 (1~2 관통 · 3 파괴 · 4 핏빛 · 5 관통 줄기 · 6 천검 칼(파티클) · 7 천검 X자 · 8 칼날 폭풍 초승달 · 9 칼 회전)");
        Set("nameFilter", "");
        Set("casterType", Enum("casterType", "Slime"));
        Set("spawnTarget", Enum("spawnTarget", "NearestEnemy"));
        Set("followTarget", true);
        Set("interval", 1.2f);
        Set("loopTime", 2.5f);
        Set("maxLife", 3f);
        Set("effectScale", 1f);
        Set("offsetY", 0f);
        Set("enemySpeed", 30f);
        string folders = (string)type.GetField("folders").GetValue(s);
        if (!folders.Contains(DIR) && !folders.Contains("Assets/3.Prefabs/Effect"))
            Set("folders", folders + ";" + DIR);
        type.GetMethod("Save").Invoke(s, null);
    }
}
