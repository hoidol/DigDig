using System.IO;
using UnityEditor;
using UnityEngine;

// (2026-12-20 사용자) 코어 물(얼음) 효과를 바람·대지처럼 만화풍(흰 테두리 + 하늘색 채움)으로 → EffectMaker로 비교
// - 메뉴 Tools/Item/Create Ice Effect Candidates (EffectMaker): 3.Prefabs/Effect/Ice 후보 9개(다시 실행하면 새로)
//   1 Hit_Shards · 2 Hit_Frost = 냉기 적중(1단계, 지금은 효과 없음) / 3 Stack_Ring = 서리 중첩(2단계 B)
//   4 Freeze_Crystal · 5 Freeze_Block = 혹한 빙결 순간(2단계 A) / 6 Wave_Crystal · 7 Wave_Frost = 절대영도 파동(4단계 A, 용사 중심 반경 1 = 공격 범위)
//   8 Icicle_Drop · 9 Icicle_Big = 고드름 비(4단계 B)
// - 아직 게임 연결 없음 → 고르면 EffectType 추가 + Resources/Effect로 복사 + 코드 연결
// 새 그림(없을 때만 만듦): 2.Sprites/Effect/FxToonFrost(서리 구름) · FxIceCrystal(얼음 결정, 피벗 아래) · FxIcicle(고드름, 끝이 아래)
//   눈송이 = 기존 FxSnowflake, 얼음 조각 = 기존 FxIceShard (흰 그림에 색)
public static class IceEffectBuilder
{
    const string DIR = "Assets/3.Prefabs/Effect/Ice";
    const string MATERIAL_PATH = DIR + "/IceParticle.mat";
    const string SPRITE_DIR = "Assets/2.Sprites/Effect";
    const string FRONT = "OverDefault";
    const string BACK = "UnderDefault";
    const int SIZE = 256;

    static readonly Color ICE_LIGHT = new Color(0.66f, 0.9f, 1f);
    static readonly Color ICE_DEEP = new Color(0.34f, 0.64f, 0.95f);
    static readonly Color RIM = new Color(0.92f, 0.98f, 1f);
    static readonly Color ICE = new Color(0.6f, 0.9f, 1f);
    static readonly Color WHITE = Color.white;

    public static readonly string[] NAMES =
    {
        "Ice_1_Hit_Shards", "Ice_2_Hit_Frost", "Ice_3_Stack_Ring", "Ice_4_Freeze_Crystal", "Ice_5_Freeze_Block",
        "Ice_6_Wave_Crystal", "Ice_7_Wave_Frost", "Ice_8_Icicle_Drop", "Ice_9_Icicle_Big",
    };
    static string PathOf(string name) => $"{DIR}/{name}.prefab";

    static Sprite frost, crystal, icicle, snowflake, shard, block, softRing, glow;
    static Material mat;

    [MenuItem("Tools/Item/Create Ice Effect Candidates (EffectMaker)")]
    public static void CreateCandidates()
    {
        Directory.CreateDirectory(DIR);
        LoadSprites();
        mat = EnsureMaterial();
        System.Action<Transform>[] builds = { HitShards1, HitFrost2, StackRing3, FreezeCrystal4, FreezeBlock5, WaveCrystal6, WaveFrost7, IcicleDrop8, IcicleBig9 };
        for (int i = 0; i < NAMES.Length; i++)
        {
            Random.InitState(4321 + i); // 다시 만들어도 같은 배치
            Save(NAMES[i], builds[i]);
        }
        AssetDatabase.SaveAssets();
        SetupEffectMaker();
        Debug.Log($"[IceEffectBuilder] 후보 {NAMES.Length}개 → {DIR}. EffectMaker 씬을 플레이해서 비교");
    }

    [MenuItem("Tools/Item/Setup EffectMaker For Ice Effect")]
    static void SetupOnly() => SetupEffectMaker();

    // (2026-12-20 사용자 선택) 냉기 = 원래 효과 · 혹한 = 3 · 서리 = 2 · 절대영도 = 7(+눈송이 퍼짐) · 고드름 비 = 4(결정이 떨어져 꽂힘)
    [MenuItem("Tools/Item/Use Ice Effects (3 Freeze · 2 Frost · 7 Wave · 4 Icicle)")]
    public static void UseChosen()
    {
        UsePath(PathOf(NAMES[2]), "Assets/Resources/Effect/IceFreezeEffect.prefab", EffectType.IceFreeze);
        UsePath(PathOf(NAMES[1]), "Assets/Resources/Effect/IceFrostEffect.prefab", EffectType.IceFrost);
        UsePath(PathOf(NAMES[6]), "Assets/Resources/Effect/IceWaveEffect.prefab", EffectType.IceWave);
        UsePath(PathOf(NAMES[3]), "Assets/Resources/Effect/IceIcicleEffect.prefab", EffectType.IceIcicle);
        SetupEffectMaker();
    }

    // EffectMaker 칸 = 게임에 들어간 것 (1 혹한 · 2 서리 · 3 절대영도(용사) · 4 고드름 비) + 5~9 = 나머지 후보
    static readonly string[] IN_GAME =
    {
        "Assets/Resources/Effect/IceFreezeEffect.prefab", "Assets/Resources/Effect/IceFrostEffect.prefab",
        "Assets/Resources/Effect/IceZeroFieldEffect.prefab", "Assets/Resources/Effect/IceIcicleEffect.prefab", // 3 = 냉기장 (파동 대신)
    };

    // (2026-12-20 사용자) 절대영도 = 퍼져 나가는 파동이 아니라 용사가 될거야! 발동부터 끝까지 용사 둘레에 계속 깔린 냉기장
    // 반경 1 = 크기 1 (게임에서 공격 범위만큼 키움), 용사를 따라다님 (파티클 Local)
    const string ZERO_FIELD_PATH = "Assets/Resources/Effect/IceZeroFieldEffect.prefab";

    [MenuItem("Tools/Item/Build Ice Absolute Zero Field Effect")]
    public static void BuildZeroField()
    {
        Directory.CreateDirectory(DIR);
        LoadSprites();
        mat = EnsureMaterial();
        Random.InitState(9090);
        var root = new GameObject("IceZeroFieldEffect");
        try
        {
            var body = new GameObject("Body").transform;
            body.SetParent(root.transform, false);
            root.AddComponent<FxTint>().color = WHITE;
            ZeroField(body);
            var fx = root.AddComponent<FxEffect>();
            fx.effectType = EffectType.IceZeroField;
            fx.fadeIn = 0.25f;
            fx.hold = 0f; // Stop 할 때까지
            fx.fadeOut = 0.35f;
            fx.body = body;
            fx.appearFrom = 0.3f; // 발동 순간 용사 둘레로 깔림
            PrefabUtility.SaveAsPrefabAsset(root, ZERO_FIELD_PATH);
        }
        finally { Object.DestroyImmediate(root); }
        AssetDatabase.SaveAssets();
        SetupEffectMaker();
        Debug.Log($"[IceEffectBuilder] 절대영도 냉기장 → {ZERO_FIELD_PATH}");
    }

    static void ZeroField(Transform b)
    {
        // 바닥: 얼어붙은 땅(은은하게 숨쉼) + 범위 끝 흰 고리 + 안쪽 고리
        var floor = Sprite(b, "Floor", glow, ICE, 0.3f, BACK, 18, 2.2f).gameObject.AddComponent<FxPart>();
        floor.alphaPulse = 0.3f;
        floor.pulseSpeed = 2f;
        var edge = Sprite(b, "Edge", softRing, WHITE, 0.8f, BACK, 20, 2f).gameObject.AddComponent<FxPart>();
        edge.scalePulse = 0.015f;
        edge.alphaPulse = 0.2f;
        edge.pulseSpeed = 3f;
        var inner = Sprite(b, "Inner", softRing, ICE, 0.45f, BACK, 19, 1.3f).gameObject.AddComponent<FxPart>();
        inner.scalePulse = 0.03f;
        inner.pulseSpeed = 2f;
        inner.pulsePhase = 1.5f;
        // 범위 끝을 따라 얼음 결정 12개가 솟아서 계속 서 있음
        for (int i = 0; i < 12; i++)
        {
            float a = (i * 30f + 15f) * Mathf.Deg2Rad;
            var p = new Vector2(Mathf.Cos(a) * 0.93f, Mathf.Sin(a) * 0.93f);
            var sr = Burst(b, $"Crystal{i}", crystal, WHITE, 0.95f, FRONT, 10, 1f, time: 0.35f, from: 0.2f, to: 1f, fade: 1f, delay: 0.05f + 0.02f * i);
            float h = Random.Range(0.22f, 0.32f);
            sr.transform.localScale = new Vector3(h * 0.55f, h, 1f);
            sr.transform.localPosition = p;
            sr.transform.localRotation = Quaternion.Euler(0, 0, -Mathf.Cos(a) * 20f);
            sr.sortingOrder = 10 + Mathf.RoundToInt(-p.y * 30f);
        }
        // 눈송이 아이콘 6개가 범위 안을 천천히 돎
        var orbit = new GameObject("FlakeOrbit").transform;
        orbit.SetParent(b, false);
        orbit.gameObject.AddComponent<FxPart>().spinSpeed = 25f;
        for (int i = 0; i < 6; i++)
        {
            float a = i * 60f * Mathf.Deg2Rad;
            float r = i % 2 == 0 ? 0.6f : 0.4f;
            var f = Sprite(orbit, $"Flake{i}", snowflake, RIM, 0.85f, FRONT, 15, i % 2 == 0 ? 0.16f : 0.12f);
            f.transform.localPosition = new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0f);
            var fp = f.gameObject.AddComponent<FxPart>();
            fp.spinSpeed = -70f;
            fp.alphaPulse = 0.5f;
            fp.pulseSpeed = 3f;
            fp.pulsePhase = i;
        }
        // 서리 김이 범위 안에서 계속 피어오름
        var frostPs = NewParticles(b, "FrostLoop", frost, 13);
        var main = frostPs.main;
        main.loop = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1f, 1.4f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.2f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.3f, 0.5f);
        main.startRotation = new ParticleSystem.MinMaxCurve(-0.4f, 0.4f);
        var em = frostPs.emission;
        em.rateOverTime = 9f;
        var shape = frostPs.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.85f;
        var sol = frostPs.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 0.4f), new Keyframe(0.4f, 1f), new Keyframe(1, 1.15f)));
        var col = frostPs.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(WHITE, 0f), new GradientColorKey(WHITE, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.6f, 0.3f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        // 눈이 범위 안에 계속 날림
        var snowPs = NewParticles(b, "SnowLoop", snowflake, 14);
        main = snowPs.main;
        main.loop = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.2f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.2f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.1f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = RIM;
        main.gravityModifier = 0.03f;
        em = snowPs.emission;
        em.rateOverTime = 14f;
        shape = snowPs.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.95f;
        var rot = snowPs.rotationOverLifetime;
        rot.enabled = true;
        rot.z = new ParticleSystem.MinMaxCurve(-2f, 2f);
        Fade(snowPs, 0.6f);
    }

    static void UsePath(string src, string dst, EffectType type)
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(src) == null)
        {
            Debug.LogWarning($"[IceEffectBuilder] 후보 없음: {src} → Create Ice Effect Candidates 먼저");
            return;
        }
        AssetDatabase.DeleteAsset(dst);
        AssetDatabase.CopyAsset(src, dst);
        var root = PrefabUtility.LoadPrefabContents(dst);
        root.GetComponent<FxEffect>().effectType = type;
        PrefabUtility.SaveAsPrefabAsset(root, dst);
        PrefabUtility.UnloadPrefabContents(root);
        AssetDatabase.SaveAssets();
        Debug.Log($"[IceEffectBuilder] {Path.GetFileNameWithoutExtension(src)} → {dst} ({type})");
    }

    #region 후보
    // 1 냉기 적중 (얼음 조각): 하늘색 번쩍 + 얼음 조각이 튐 + 눈송이 하나 반짝
    static void HitShards1(Transform b)
    {
        Burst(b, "Flash", glow, RIM, 0.8f, FRONT, 14, 1f, time: 0.18f, from: 0.3f, to: 0.9f, fade: 0.2f);
        Shards(b, count: 7, speed: 3f, size: 0.14f);
        var f = Burst(b, "Flake", snowflake, RIM, 1f, FRONT, 15, 0.4f, time: 0.4f, from: 0.3f, to: 1f, fade: 0.4f);
        f.gameObject.GetComponent<FxPart>().spinSpeed = 180f;
    }

    // 2 냉기 적중 (서리 김): 서리 구름 작게 퍼짐 + 눈 알갱이
    static void HitFrost2(Transform b)
    {
        Frost(b, "Frost", count: 4, speed: 1.3f, size: 0.32f, life: 0.5f, radius: 0.1f);
        Snow(b, count: 8, radius: 0.25f, loop: false);
    }

    // 3 서리 중첩: 눈송이가 커지며 돎 + 얼음빛 고리 + 서리 김
    static void StackRing3(Transform b)
    {
        Burst(b, "Ring", softRing, ICE, 0.9f, BACK, 20, 1.1f, time: 0.35f, from: 0.3f, to: 1f, fade: 0.3f);
        var f = Burst(b, "Flake", snowflake, RIM, 1f, FRONT, 15, 0.7f, time: 0.5f, from: 0.2f, to: 1f, fade: 0.45f);
        f.gameObject.GetComponent<FxPart>().spinSpeed = 220f;
        Frost(b, "Frost", count: 3, speed: 1f, size: 0.28f, life: 0.45f, radius: 0.15f);
    }

    // 4 고드름 비 (2026-12-20 사용자: 4번 얼음 결정이 떨어지게): 결정 7개가 위에서 차례로 떨어져 끝이 땅에 꽂힘 + 꽂힐 때 번쩍·고리·얼음 조각
    static void FreezeCrystal4(Transform b)
    {
        const float FALL = 0.12f, HEIGHT = 1.4f;
        Vector2[] pos = { new Vector2(0f, 0.02f), new Vector2(-0.2f, -0.02f), new Vector2(0.21f, 0f), new Vector2(-0.1f, -0.12f), new Vector2(0.12f, -0.13f), new Vector2(-0.3f, -0.08f), new Vector2(0.3f, -0.09f) };
        float[] h = { 0.6f, 0.42f, 0.46f, 0.34f, 0.36f, 0.26f, 0.28f };
        float[] tilt = { 0f, 18f, -18f, 8f, -8f, 32f, -32f };
        float[] at = { 0f, 0.05f, 0.09f, 0.13f, 0.16f, 0.2f, 0.23f }; // 떨어지기 시작하는 시각
        for (int i = 0; i < pos.Length; i++)
        {
            // 결정 (끝이 아래, 피벗(넓은 쪽)이 위): 위 HEIGHT에서 FALL초에 떨어져 꽂힌 뒤 잠깐 남았다 사라짐 (FxPart moveFrom)
            const float LIFE = FALL + 0.75f;
            var stuck = Burst(b, $"Crystal{i}", crystal, WHITE, 1f, FRONT, 10, 1f, time: LIFE, from: 1f, to: 1f, fade: (FALL + 0.5f) / LIFE, delay: at[i]);
            var part = stuck.GetComponent<FxPart>();
            part.moveFrom = new Vector3(0f, HEIGHT, 0f);
            part.moveTime = FALL;
            stuck.transform.localScale = new Vector3(h[i] * 0.55f, h[i], 1f);
            stuck.transform.localPosition = pos[i] + (Vector2)(Quaternion.Euler(0, 0, tilt[i]) * Vector2.up) * h[i];
            stuck.transform.localRotation = Quaternion.Euler(0, 0, 180f + tilt[i]);
            stuck.sortingOrder = 10 + Mathf.RoundToInt(-pos[i].y * 30f);
        }
        Burst(b, "Flash", glow, WHITE, 0.85f, FRONT, 16, 1f, time: 0.22f, from: 0.4f, to: 1.4f, fade: 0.2f, delay: FALL);
        Burst(b, "Ring", softRing, ICE, 0.8f, BACK, 20, 1.2f, time: 0.3f, from: 0.3f, to: 1f, fade: 0.3f, delay: FALL);
        SetDelay(Shards(b, count: 8, speed: 2.6f, size: 0.12f), FALL);
    }

    // 5 빙결 (얼음덩이): 얼음 블록이 퐁 하고 감싸듯 커짐 + 서리 김 + 눈
    static void FreezeBlock5(Transform b)
    {
        Burst(b, "Flash", glow, WHITE, 0.85f, FRONT, 16, 1f, time: 0.2f, from: 0.4f, to: 1.4f, fade: 0.2f);
        var blk = Burst(b, "Block", block, ICE, 0.75f, FRONT, 12, 0.8f, time: 0.9f, from: 0.6f, to: 1f, fade: 0.8f);
        blk.transform.localPosition = new Vector3(0f, 0.25f, 0f);
        Frost(b, "Frost", count: 5, speed: 1.4f, size: 0.32f, life: 0.5f, radius: 0.2f, y: -0.1f);
        Snow(b, count: 6, radius: 0.35f, loop: false);
    }

    // 6 절대영도 파동 (결정 고리): 퍼지는 얼음 고리 + 고리를 따라 결정 12개가 바깥으로 솟음 (용사 중심, 반경 1)
    static void WaveCrystal6(Transform b)
    {
        Burst(b, "Ring", softRing, ICE, 0.95f, BACK, 20, 2f, time: 0.45f, from: 0.15f, to: 1f, fade: 0.4f);
        Burst(b, "Ring2", softRing, WHITE, 0.7f, BACK, 21, 1.6f, time: 0.4f, from: 0.1f, to: 1f, fade: 0.3f);
        for (int i = 0; i < 12; i++)
        {
            float a = i * 30f * Mathf.Deg2Rad;
            var p = new Vector2(Mathf.Cos(a) * 0.92f, Mathf.Sin(a) * 0.92f);
            Crystal(b, $"Crystal{i}", p, Random.Range(0.28f, 0.38f), -Mathf.Cos(a) * 20f, delay: 0.25f, hold: 0.6f); // 고리가 끝에 닿을 때 솟음
        }
        Burst(b, "Flash", glow, WHITE, 0.8f, FRONT, 16, 1f, time: 0.2f, from: 0.4f, to: 1.4f, fade: 0.2f);
    }

    // 7 절대영도 파동 (서리 폭풍): 서리 구름이 범위 끝까지 사방으로 퍼짐 + 하얀 고리 + 눈
    static void WaveFrost7(Transform b)
    {
        Burst(b, "Ring", softRing, WHITE, 0.85f, BACK, 20, 2f, time: 0.45f, from: 0.15f, to: 1f, fade: 0.35f);
        Frost(b, "Frost", count: 14, speed: 5f, size: 0.5f, life: 0.6f, radius: 0.2f);
        Snow(b, count: 20, radius: 0.9f, loop: false);
        Burst(b, "Flash", glow, RIM, 0.8f, FRONT, 16, 1f, time: 0.2f, from: 0.4f, to: 1.5f, fade: 0.2f);
        Flakes(b, count: 14, speed: 4.5f, size: 0.16f); // (2026-12-20 사용자) 3번 눈송이가 작게 사방으로 퍼짐
    }

    // 눈송이 아이콘이 사방으로 퍼지며 돌다 사라짐 (속도 줄어듦)
    static void Flakes(Transform b, int count, float speed, float size)
    {
        var ps = NewParticles(b, "Flakes", snowflake, 15);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.65f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.6f, speed);
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.7f, size);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = WHITE;
        var em = ps.emission;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.15f;
        var lim = ps.limitVelocityOverLifetime;
        lim.enabled = true;
        lim.dampen = 0.15f;
        lim.limit = speed * 0.2f;
        var rot = ps.rotationOverLifetime;
        rot.enabled = true;
        rot.z = new ParticleSystem.MinMaxCurve(-4f, 4f);
        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 0.4f), new Keyframe(0.25f, 1f), new Keyframe(1, 0.6f)));
        Fade(ps, 0.55f);
    }

    // 8 고드름: 위에서 고드름이 빠르게 떨어져 꽂히고(0.12초) 깨짐 → 얼음 조각 + 서리 김
    static void IcicleDrop8(Transform b) => IcicleFall(b, size: 0.55f, shards: 7, frost: 3, crystals: false);

    // 9 큰 고드름: 더 크게 + 깨진 자리에 작은 결정 3개가 잠깐 남음
    static void IcicleBig9(Transform b) => IcicleFall(b, size: 0.8f, shards: 9, frost: 5, crystals: true);

    static void IcicleFall(Transform b, float size, int shards, int frost, bool crystals)
    {
        const float FALL = 0.12f;
        // 떨어지는 고드름 = 파티클 하나 (위 1.6에서 아래로)
        var ps = NewParticles(b, "Icicle", icicle, 15);
        ps.transform.localPosition = new Vector3(0f, 1.6f, 0f);
        var main = ps.main;
        main.startLifetime = FALL;
        main.startSpeed = 0f;
        main.startSize = size;
        main.maxParticles = 1;
        var em = ps.emission;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, 1) });
        var shape = ps.shape;
        shape.enabled = false;
        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.x = new ParticleSystem.MinMaxCurve(0f, 0f);
        vel.y = new ParticleSystem.MinMaxCurve(-1.6f / FALL, -1.6f / FALL);
        vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
        // 꽂히는 순간
        Burst(b, "Flash", glow, WHITE, 0.85f, FRONT, 16, 1f, time: 0.2f, from: 0.3f, to: 1.1f, fade: 0.2f, delay: FALL);
        Burst(b, "Ring", softRing, ICE, 0.85f, BACK, 20, 0.9f, time: 0.3f, from: 0.3f, to: 1f, fade: 0.3f, delay: FALL);
        var sh = Shards(b, count: shards, speed: 3f, size: 0.13f);
        SetDelay(sh, FALL);
        var fr = Frost(b, "Frost", count: frost, speed: 1.2f, size: 0.3f, life: 0.45f, radius: 0.1f);
        SetDelay(fr, FALL);
        if (crystals)
            for (int i = 0; i < 3; i++)
                Crystal(b, $"Crystal{i}", new Vector2((i - 1) * 0.14f, -0.02f * Mathf.Abs(i - 1)), 0.3f - 0.06f * Mathf.Abs(i - 1), (i - 1) * -20f, delay: FALL, hold: 0.6f);
    }
    #endregion

    #region 부품
    static void Save(string name, System.Action<Transform> build)
    {
        var root = new GameObject(name);
        try
        {
            var body = new GameObject("Body").transform;
            body.SetParent(root.transform, false);
            var tint = root.AddComponent<FxTint>();
            tint.color = WHITE; // 색은 그림·부품에 들어 있음
            build(body);
            var fx = root.AddComponent<FxEffect>();
            fx.effectType = EffectType.SnowBurst; // 후보용 (게임에 연결할 때 새 EffectType으로 바꿈)
            fx.fadeIn = 0f;
            fx.hold = 0.8f;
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

    // 얼음 결정: 피벗이 아래라 땅에서 확 솟음 (0.3 → 1), hold 비율부터 사라짐
    static void Crystal(Transform b, string name, Vector2 pos, float h, float tilt, float delay, float hold)
    {
        var sr = Burst(b, name, crystal, WHITE, 1f, FRONT, 10, 1f, time: 0.7f, from: 0.3f, to: 1f, fade: hold, delay: delay);
        sr.transform.localScale = new Vector3(h * 0.55f, h, 1f);
        sr.transform.localPosition = pos;
        sr.transform.localRotation = Quaternion.Euler(0, 0, tilt);
        sr.sortingOrder = 10 + Mathf.RoundToInt(-pos.y * 30f);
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

    static void SetDelay(ParticleSystem ps, float delay)
    {
        var main = ps.main;
        main.startDelay = delay;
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

    // 서리 구름 (사방으로 퍼지며 느려지고 커짐)
    static ParticleSystem Frost(Transform b, string name, int count, float speed, float size, float life, float radius, float y = 0f)
    {
        var ps = NewParticles(b, name, frost, 13);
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

    // 얼음 조각 (튀었다가 떨어지며 돎)
    static ParticleSystem Shards(Transform b, int count, float speed, float size)
    {
        var ps = NewParticles(b, "Shards", shard, 14);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.65f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.5f, speed);
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = ICE_LIGHT;
        main.gravityModifier = 1f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var em = ps.emission;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.12f;
        shape.arc = 140f;
        shape.rotation = new Vector3(0f, 0f, 20f);
        var rot = ps.rotationOverLifetime;
        rot.enabled = true;
        rot.z = new ParticleSystem.MinMaxCurve(-8f, 8f);
        Fade(ps, 0.7f);
        return ps;
    }

    // 눈 알갱이 (반짝이며 천천히 떨어짐)
    static void Snow(Transform b, int count, float radius, bool loop)
    {
        var ps = NewParticles(b, "Snow", snowflake, 13);
        var main = ps.main;
        main.loop = loop;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 0.9f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.6f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.12f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = RIM;
        main.gravityModifier = 0.05f;
        var em = ps.emission;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = radius;
        var rot = ps.rotationOverLifetime;
        rot.enabled = true;
        rot.z = new ParticleSystem.MinMaxCurve(-2f, 2f);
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
        frost = EnsureSprite("FxToonFrost", FrostPixel, new Vector2(0.5f, 0.5f));
        crystal = EnsureSprite("FxIceCrystal", CrystalPixel, new Vector2(0.5f, 0.02f)); // 피벗 = 아래
        icicle = EnsureSprite("FxIcicle", IciclePixel, new Vector2(0.5f, 0.5f));
        snowflake = Load("FxSnowflake");
        shard = Load("FxIceShard");
        block = Load("FxIceBlock");
        softRing = Load("FxSoftRing");
        glow = Load("FxCoreGlow");
    }

    static float R(float x, float y) => Mathf.Sqrt(x * x + y * y);

    static readonly Vector3[] LOBES =
    {
        new Vector3(0f, -0.12f, 0.5f), new Vector3(-0.44f, -0.28f, 0.35f), new Vector3(0.43f, -0.3f, 0.34f),
        new Vector3(-0.2f, 0.27f, 0.4f), new Vector3(0.27f, 0.24f, 0.38f), new Vector3(0.02f, 0.5f, 0.28f),
    };

    // 서리 구름: 하늘색 채움(가운데 진하게) + 흰 테두리 + 바깥 번짐
    static Color FrostPixel(float x, float y)
    {
        float d = float.MaxValue;
        foreach (var l in LOBES)
            d = Mathf.Min(d, R(x - l.x, y - l.y) - l.z);
        if (d > 0.06f)
            return Color.clear;
        if (d > 0f)
            return new Color(RIM.r, RIM.g, RIM.b, (1f - d / 0.06f) * 0.55f);
        if (d > -0.09f)
        {
            float k = 1f + d / 0.09f;
            Color c = Color.Lerp(ICE_LIGHT, WHITE, k);
            return new Color(c.r, c.g, c.b, Mathf.Lerp(0.85f, 1f, k));
        }
        float inner = Mathf.Clamp01(-d / 0.45f);
        Color f = Color.Lerp(ICE_LIGHT, ICE_DEEP, inner * 0.7f);
        f = Color.Lerp(f, WHITE, Mathf.Clamp01(y) * 0.25f);
        return new Color(f.r, f.g, f.b, Mathf.Lerp(0.8f, 0.5f, inner));
    }

    // 얼음 결정: 위가 뾰족한 육각 기둥 (왼쪽 면 밝게 · 오른쪽 면 진하게 + 가운데 빛줄)
    static readonly Vector2[] CRYSTAL =
    {
        new Vector2(-0.4f, -0.98f), new Vector2(0.4f, -0.98f), new Vector2(0.48f, 0.35f), new Vector2(0f, 0.98f), new Vector2(-0.48f, 0.35f),
    };

    // 고드름: 위가 넓고 아래 끝이 뾰족
    static readonly Vector2[] ICICLE =
    {
        new Vector2(-0.38f, 0.95f), new Vector2(0.38f, 0.95f), new Vector2(0.3f, 0.2f), new Vector2(0.03f, -0.98f), new Vector2(-0.26f, 0.15f),
    };

    static Color CrystalPixel(float x, float y) => Gem(CRYSTAL, x, y, 0.02f);
    static Color IciclePixel(float x, float y) => Gem(ICICLE, x, y, 0.02f);

    static Color Gem(Vector2[] poly, float x, float y, float splitX)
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
            return dist < 0.06f ? new Color(RIM.r, RIM.g, RIM.b, (1f - dist / 0.06f) * 0.55f) : Color.clear;
        if (dist < 0.07f)
            return new Color(1f, 1f, 1f, 1f); // 흰 테두리
        Color face = x < splitX ? ICE_LIGHT : ICE_DEEP;
        if (Mathf.Abs(x - splitX + 0.18f) < 0.05f && y > -0.6f)
            face = Color.Lerp(face, WHITE, 0.7f); // 빛줄
        return new Color(face.r, face.g, face.b, 0.92f);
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
            Debug.LogWarning($"[IceEffectBuilder] 그림 없음: {SPRITE_DIR}/{name}.png");
        return s;
    }
    #endregion

    static void SetupEffectMaker()
    {
        System.Type type = System.Type.GetType("EffectMaker.EffectMakerSettings, Slime.EffectMaker");
        if (type == null)
        {
            Debug.LogWarning("[IceEffectBuilder] EffectMaker 설정 타입을 못 찾음");
            return;
        }
        object s = type.GetMethod("Load").Invoke(null, null);
        void Set(string field, object value) => type.GetField(field).SetValue(s, value);
        object Enum(string field, string v) => System.Enum.Parse(type.GetField(field).FieldType, v);
        System.Type target = type.Assembly.GetType("EffectMaker.SpawnTarget");
        int caster = (int)System.Enum.Parse(target, "Caster");
        int enemy = (int)System.Enum.Parse(target, "NearestEnemy");
        var cells = new string[9];
        var targets = new int[9];
        bool inGame = AssetDatabase.LoadAssetAtPath<GameObject>(IN_GAME[0]) != null;
        int[] rest = { 0, 4, 5, 7, 8 }; // 안 쓰는 후보 (1·5·6·8·9)
        for (int i = 0; i < 9; i++)
        {
            if (inGame)
            {
                cells[i] = i < IN_GAME.Length ? IN_GAME[i] : PathOf(NAMES[rest[i - IN_GAME.Length]]);
                targets[i] = i == 2 || (i >= IN_GAME.Length && rest[i - IN_GAME.Length] == 5) ? caster : enemy;
            }
            else
            {
                cells[i] = PathOf(NAMES[i]);
                targets[i] = i == 5 || i == 6 ? caster : enemy; // 절대영도 파동 = 용사 중심
            }
        }
        Set("cellPaths", cells);
        Set("cellTargets", targets);
        Set("usage", inGame ? "코어 물(얼음) 게임 적용 (1 혹한 · 2 서리 · 3 절대영도 · 4 고드름 비) + 5~9 안 쓰는 후보"
                            : "코어 물(얼음) (1~2 냉기 적중 · 3 서리 · 4~5 빙결 · 6~7 절대영도 · 8~9 고드름)");
        Set("nameFilter", "");
        Set("casterType", Enum("casterType", "Slime"));
        Set("spawnTarget", Enum("spawnTarget", "NearestEnemy"));
        Set("followTarget", true);
        Set("interval", 1.3f);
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
