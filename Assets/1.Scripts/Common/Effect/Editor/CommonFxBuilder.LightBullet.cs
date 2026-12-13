using UnityEditor;
using UnityEngine;

// (2026-12-11 사용자) 레이(Iron)·글린트(레이 진화) 빛 형태 탄 후보 → EffectMaker로 비교
// 메뉴 Tools/Effect/Minion Review/6 레이 (Iron) - 빛 탄 후보 → 3.Prefabs/Effect/MinionReview/Iron/Bullet_*
//   칸 1~3 = 레이(작고 가는 빛): 1 Needle 빛 바늘 · 2 Orb 빛 구슬 + 빛 가루 · 3 Comet 도는 4갈래 반짝 + 긴 꼬리
//   칸 4~6 = 글린트(더 크고 금빛, 화려하게): 4 Prism 빛 창 + 무지개 옆줄 · 5 Starlight 겹친 별빛 회전 + 별 가루 · 6 Twin 머리 둘레를 도는 빛 2개가 나선 꼬리
// 탄 프리팹 = +x가 앞, 루트 = 머리. 꼬리 = TrailRenderer·월드 파티클(날아가면 남음). 꺼진 자식 "Impact" = 닿을 때 켜는 작은 번쩍임
// EffectMaker 칸 자리 = Projectile(칸 이펙트가 시전자 → 가까운 적으로 날아감). 색은 그림에 직접(트레일은 FxTint가 안 먹음)
// 없는 것만 만듦(고친 프리팹 보존), 새로 = "(덮어쓰기)" 메뉴
public static partial class CommonFxBuilder
{
    static readonly Color RAY_LIGHT = new Color(1f, 0.94f, 0.62f, 1f);   // 레이 따뜻한 흰빛
    static readonly Color RAY_EDGE = new Color(1f, 0.82f, 0.38f, 1f);
    static readonly Color GLINT_GOLD = new Color(1f, 0.8f, 0.28f, 1f);  // 글린트 금빛
    static readonly Color GLINT_LIGHT = new Color(1f, 0.97f, 0.82f, 1f);
    static readonly Color PRISM_CYAN = new Color(0.55f, 0.95f, 1f, 1f);
    static readonly Color PRISM_PINK = new Color(1f, 0.6f, 0.9f, 1f);

    static readonly string[] LIGHT_BULLET_NAMES =
    {
        "Bullet_1_Ray_Needle", "Bullet_2_Ray_Orb", "Bullet_3_Ray_Comet",
        "Bullet_4_Glint_Prism", "Bullet_5_Glint_Starlight", "Bullet_6_Glint_Twin",
    };

    static Sprite gleamFx, coreGlowFx;

    [MenuItem("Tools/Effect/Minion Review/6 레이 (Iron) - 빛 탄 후보")]
    public static void ReviewIronLightBullets() => BuildLightBullets(false);

    [MenuItem("Tools/Effect/Minion Review/6 레이 (Iron) - 빛 탄 후보 (덮어쓰기)")]
    public static void RebuildIronLightBullets() => BuildLightBullets(true);

    static void BuildLightBullets(bool force)
    {
        Prepare(SET3);
        gleamFx = AssetDatabase.LoadAssetAtPath<Sprite>($"{SPRITE_DIR}/FxGleam.png") ?? spark;
        coreGlowFx = AssetDatabase.LoadAssetAtPath<Sprite>($"{SPRITE_DIR}/FxCoreGlow.png") ?? glow;
        string dir = $"{REVIEW_DIR}/Iron";
        System.IO.Directory.CreateDirectory(dir);
        AssetDatabase.Refresh();

        System.Action<Transform>[] builds = { RayNeedle, RayOrb, RayComet, GlintPrism, GlintStarlight, GlintTwin };
        var cells = new string[9];
        for (int i = 0; i < 9; i++)
            cells[i] = "";
        for (int i = 0; i < LIGHT_BULLET_NAMES.Length; i++)
        {
            string path = $"{dir}/{LIGHT_BULLET_NAMES[i]}.prefab";
            cells[i] = path;
            if (!force && AssetDatabase.LoadAssetAtPath<GameObject>(path) != null)
                continue;
            var root = new GameObject(LIGHT_BULLET_NAMES[i]);
            try
            {
                builds[i](root.transform);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { Object.DestroyImmediate(root); }
        }
        AssetDatabase.SaveAssets();

        SetupEffectMaker(cells, review: "Iron");
        SetCellTargets(new[] { 0, 1, 2, 3, 4, 5 }, "Projectile");
        SetInterval(0.9f, 3f);
        SetUsage("레이·글린트 빛 탄");
        Debug.Log($"[CommonFxBuilder] 레이·글린트 빛 탄 → EffectMaker 칸 1~3 레이(Needle·Orb·Comet) · 4~6 글린트(Prism·Starlight·Twin), 씬 4.Scenes/EffectMaker 플레이 ({dir})");
    }

    // ---------------------------------------------------------------- 확정 적용 (2026-12-11 사용자)
    // 레이 탄 = 1 Needle 30% · 글린트 탄 = 4 Prism 50%, 둘 다 얇게(그림 세로 BULLET_THIN배) → 게임 탄 BulletObject/Minion/Iron · Glint(그림 = 자식 Visual)
    // 강적 치명타 폭발 = 5 Starlight의 Impact → Resources/Effect/IronCritBurst (크기 = IronEvolution 진화 전 2배 · 글린트 3배 → 더 넓게)
    const float RAY_BULLET_SCALE = 0.42f; // (2026-12-12 사용자) 0.3 → 0.42 (40% 크게)
    const float GLINT_BULLET_SCALE = 0.5f;
    const float BULLET_THIN = 0.6f;
    const float CRIT_BURST_ALPHA = 1f;  // 강적 폭발 투명도 배율 (그림·파티클 알파). (2026-12-12 사용자) 0.45 → 0.8 → 1 (불투명하게, 안 보여서)
    const float PREVIEW_BULLET_SPEED = 9f;  // 후보를 만든 EffectMaker 속도
    const float GAME_BULLET_SPEED = 20f;    // Iron 탄 moveSpeed → 꼬리 길이(속도 × 시간)를 크기 비율대로 맞춤
    const string GAME_BULLET_DIR = "Assets/AddressableResources/BulletObject/Minion";

    [MenuItem("Tools/Effect/Minion Review/6 레이 (Iron) - Apply 레이 = 1 Needle 30% · 글린트 = 4 Prism 50% · 강적 폭발 = 5 Impact")]
    public static void ApplyIronLightBullets()
    {
        BuildLightBullets(false);
        string dir = $"{REVIEW_DIR}/Iron";
        string ray = MakeFinalBullet($"{dir}/{LIGHT_BULLET_NAMES[0]}.prefab", $"{dir}/Final_Ray_Bullet.prefab", RAY_BULLET_SCALE);
        string glint = MakeFinalBullet($"{dir}/{LIGHT_BULLET_NAMES[3]}.prefab", $"{dir}/Final_Glint_Bullet.prefab", GLINT_BULLET_SCALE);
        string iron = $"{GAME_BULLET_DIR}/Iron.prefab";
        ApplyGameBullet(iron, ray, "Iron", null);
        ApplyGameBullet($"{GAME_BULLET_DIR}/Glint.prefab", glint, "Glint", iron);

        string burst = ExtractImpact($"{dir}/{LIGHT_BULLET_NAMES[4]}.prefab", $"{dir}/Crit_Burst.prefab");
        CopyAsFxEffect(burst, "Assets/Resources/Effect/IronCritBurst.prefab", EffectType.IronCritBurst, fadeIn: 0f, fadeOut: 0.1f, hold: 0.3f);
        string burstBase = ScaledCopy(burst, $"{dir}/CritBurst_Base.prefab", IronEvolution.CRIT_FX_SCALE);
        string burstEvo = ScaledCopy(burst, $"{dir}/CritBurst_Evolved.prefab", IronEvolution.CRIT_FX_SCALE_EVOLVED);
        AssetDatabase.SaveAssets();

        var cells = new string[9];
        for (int i = 0; i < 9; i++)
            cells[i] = "";
        cells[0] = ray;
        cells[1] = glint;
        cells[2] = burstBase;
        cells[3] = burstEvo;
        SetupEffectMaker(cells, review: "Iron");
        SetCellTargets(new[] { 0, 1 }, "Projectile");
        SetInterval(0.9f, 3f);
        SetUsage("레이·글린트 빛 탄 (확정)");
        Debug.Log($"[CommonFxBuilder] 레이 탄 = Needle {RAY_BULLET_SCALE:0.##}배 · 글린트 탄 = Prism {GLINT_BULLET_SCALE:0.##}배 (얇게 {BULLET_THIN}) → {GAME_BULLET_DIR}/Iron·Glint, 강적 폭발 = IronCritBurst. EffectMaker 칸 1 레이 · 2 글린트 · 3 강적 폭발(레이) · 4 (글린트)");
    }

    // (2026-12-12 사용자) 레이·글린트 지금 게임 이펙트를 EffectMaker에 띄우기 (프리팹은 안 바꿈, 칸만 설정)
    //   칸 1 = 레이 탄 쏴서 적중 스파크(게임 탄 BulletObject/Minion/Iron + HitSpark) · 2 레이 탄 · 3 글린트 탄 · 4 강적 치명타 폭발(레이 2배) · 5 (글린트 3배)
    [MenuItem("Tools/Effect/Minion Review/6 레이 (Iron) - 지금 게임 이펙트 보기")]
    public static void ShowIronInEffectMaker()
    {
        string dir = $"{REVIEW_DIR}/Iron";
        string spark = MakeIronGameSpark($"{dir}/Hit_Game_Spark.prefab");
        string[] want =
        {
            spark,
            $"{dir}/Final_Ray_Bullet.prefab",
            $"{dir}/Final_Glint_Bullet.prefab",
            $"{dir}/CritBurst_Base.prefab",
            $"{dir}/CritBurst_Evolved.prefab",
        };
        var cells = new string[9];
        for (int i = 0; i < 9; i++)
            cells[i] = i < want.Length && AssetDatabase.LoadAssetAtPath<GameObject>(want[i]) != null ? want[i] : "";
        for (int i = 0; i < want.Length; i++)
            if (cells[i] == "")
                Debug.LogWarning($"[CommonFxBuilder] 없음: {want[i]} (메뉴 6 레이 (Iron) - Apply …로 다시 만들 것)");
        SetupEffectMaker(cells, review: "Iron", bulletCells: new[] { 0 });
        SetCellTargets(new[] { 1, 2 }, "Projectile");
        SetInterval(0.9f, 3f);
        SetUsage("레이·글린트 지금 게임 이펙트");
        Debug.Log("[CommonFxBuilder] EffectMaker = 레이(Iron): 칸 1 적중 스파크(탄 쏴서) · 2 레이 탄 · 3 글린트 탄 · 4 강적 폭발 레이 · 5 글린트 → 씬 4.Scenes/EffectMaker 플레이");
    }

    // (2026-12-12 사용자) 게임 레이 적중 스파크와 같은 크기(HitSpark × EnemyHitFx.PLAIN_SPARK_SCALE) 미리보기 프리팹
    static string MakeIronGameSpark(string path)
    {
        var go = new GameObject(System.IO.Path.GetFileNameWithoutExtension(path));
        try
        {
            var sp = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/Effect/HitSpark.prefab"), go.transform);
            sp.transform.localPosition = Vector3.zero;
            sp.transform.localScale *= EnemyHitFx.PLAIN_SPARK_SCALE;
            foreach (var ps in sp.GetComponentsInChildren<ParticleSystem>(true))
            {
                var main = ps.main;
                main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            }
            PrefabUtility.SaveAsPrefabAsset(go, path);
        }
        finally { Object.DestroyImmediate(go); }
        return path;
    }

    // (2026-12-12 사용자) 레이 탄만 RAY_BULLET_SCALE로 다시 만들어 게임 탄(BulletObject/Minion/Iron)에 적용 (글린트·강적 폭발은 그대로) + EffectMaker 보기
    [MenuItem("Tools/Effect/Minion Review/6 레이 (Iron) - Apply 레이 탄 크기만 (지금 RAY_BULLET_SCALE)")]
    public static void ApplyRayBulletOnly()
    {
        string dir = $"{REVIEW_DIR}/Iron";
        string src = $"{dir}/{LIGHT_BULLET_NAMES[0]}.prefab";
        if (AssetDatabase.LoadAssetAtPath<GameObject>(src) == null)
        {
            Debug.LogWarning($"[CommonFxBuilder] 후보 없음: {src} (메뉴 6 레이 (Iron) - 빛 탄 후보 먼저)");
            return;
        }
        string ray = MakeFinalBullet(src, $"{dir}/Final_Ray_Bullet.prefab", RAY_BULLET_SCALE);
        ApplyGameBullet($"{GAME_BULLET_DIR}/Iron.prefab", ray, "Iron", null);
        AssetDatabase.SaveAssets();
        ShowIronInEffectMaker();
        Debug.Log($"[CommonFxBuilder] 레이 탄 = Needle {RAY_BULLET_SCALE:0.##}배 → {GAME_BULLET_DIR}/Iron");
    }

    // 후보에서 Impact를 빼고 크기·두께를 줄인 탄 그림 프리팹 (EffectMaker 미리보기 겸 게임 탄 Visual 원본)
    static string MakeFinalBullet(string src, string dst, float scale)
    {
        AssetDatabase.DeleteAsset(dst);
        AssetDatabase.CopyAsset(src, dst);
        var root = PrefabUtility.LoadPrefabContents(dst);
        try
        {
            var imp = root.transform.Find("Impact");
            if (imp != null)
                Object.DestroyImmediate(imp.gameObject);
            foreach (var sr in root.GetComponentsInChildren<SpriteRenderer>(true))
            {
                var t = sr.transform;
                t.localScale = new Vector3(t.localScale.x, t.localScale.y * BULLET_THIN, t.localScale.z);
                t.localPosition = new Vector3(t.localPosition.x, t.localPosition.y * BULLET_THIN, t.localPosition.z);
            }
            root.transform.localScale = Vector3.one * scale;
            foreach (var tr in root.GetComponentsInChildren<TrailRenderer>(true))
            {
                tr.widthMultiplier *= scale * BULLET_THIN;
                tr.time = Mathf.Max(0.02f, tr.time * scale * PREVIEW_BULLET_SPEED / GAME_BULLET_SPEED);
            }
            foreach (var ps in root.GetComponentsInChildren<ParticleSystem>(true))
            {
                var main = ps.main;
                main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            }
            PrefabUtility.SaveAsPrefabAsset(root, dst);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        return dst;
    }

    // 게임 탄 프리팹: 자식 그림을 전부 지우고 Visual(탄 그림 복사) + BulletLightVisual. copyFrom = 없을 때 복사해 올 탄(스크립트·속도 같게)
    static void ApplyGameBullet(string dst, string visualSrc, string key, string copyFrom)
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(dst) == null)
        {
            if (copyFrom == null || !AssetDatabase.CopyAsset(copyFrom, dst))
            {
                Debug.LogWarning($"[CommonFxBuilder] 탄 프리팹 없음: {dst}");
                return;
            }
        }
        var root = PrefabUtility.LoadPrefabContents(dst);
        try
        {
            for (int i = root.transform.childCount - 1; i >= 0; i--)
                Object.DestroyImmediate(root.transform.GetChild(i).gameObject);
            var v = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(visualSrc), root.transform);
            v.name = "Visual";
            v.transform.localPosition = Vector3.zero;
            v.transform.localRotation = Quaternion.identity;
            var bullet = root.GetComponent<AllyBulletObject>();
            if (bullet != null)
                bullet.key = key;
            if (root.GetComponent<BulletLightVisual>() == null)
                root.AddComponent<BulletLightVisual>();
            PrefabUtility.SaveAsPrefabAsset(root, dst);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    // 후보의 꺼진 Impact만 꺼내 켜진 한 번 이펙트로
    static string ExtractImpact(string src, string dst)
    {
        var root = PrefabUtility.LoadPrefabContents(src);
        try
        {
            var imp = root.transform.Find("Impact");
            if (imp == null)
            {
                Debug.LogWarning($"[CommonFxBuilder] Impact 없음: {src}");
                return null;
            }
            // 미리보기 씬 안에서 떼어 저장 (열린 게임 씬을 건드리지 않게)
            var go = imp.gameObject;
            imp.SetParent(null, false);
            go.name = System.IO.Path.GetFileNameWithoutExtension(dst);
            go.SetActive(true);
            // (2026-12-11 사용자) 강적 폭발이 과함 → 더 투명하게
            foreach (var sr in go.GetComponentsInChildren<SpriteRenderer>(true))
            {
                var c = sr.color;
                c.a *= CRIT_BURST_ALPHA;
                sr.color = c;
            }
            foreach (var ps in go.GetComponentsInChildren<ParticleSystem>(true))
            {
                var main = ps.main;
                var c = main.startColor.color;
                c.a *= CRIT_BURST_ALPHA;
                main.startColor = c;
            }
            imp.localPosition = Vector3.zero;
            imp.localRotation = Quaternion.identity;
            PrefabUtility.SaveAsPrefabAsset(go, dst);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        return dst;
    }

    static void SetUsage(string usage)
    {
        System.Type type = System.Type.GetType("EffectMaker.EffectMakerSettings, Slime.EffectMaker");
        if (type == null)
            return;
        object s = type.GetMethod("Load").Invoke(null, null);
        type.GetField("usage").SetValue(s, usage);
        type.GetMethod("Save").Invoke(s, null);
    }

    #region 레이 (기본)
    // 1 Needle: 가늘고 긴 흰 빛 바늘 + 노란 번짐 + 짧은 꼬리
    static void RayNeedle(Transform r)
    {
        var halo = Plain(r, "Halo", softDisc, RAY_EDGE, 0.55f, FRONT, 7, 1f);
        halo.transform.localScale = new Vector3(0.62f, 0.2f, 1f);
        halo.transform.localPosition = new Vector3(-0.08f, 0f, 0f);
        var core = Plain(r, "Core", softDisc, Color.white, 1f, FRONT, 9, 1f);
        core.transform.localScale = new Vector3(0.5f, 0.07f, 1f);
        core.transform.localPosition = new Vector3(-0.06f, 0f, 0f);
        Part(r, "Tip", glow, RAY_LIGHT, 0.9f, FRONT, 8, scale: 0.2f, scalePulse: 0.15f, speed: 30f);
        Trail(r, "Trail", 0.07f, 0.07f, RAY_LIGHT, RAY_EDGE, 6);
        Impact(r, 0.55f, RAY_LIGHT, line: true);
    }

    // 2 Orb: 맥박 치는 빛 구슬 + 흰 심 + 뒤로 흩날리는 빛 가루
    static void RayOrb(Transform r)
    {
        Part(r, "Glow", glow, RAY_LIGHT, 0.75f, FRONT, 7, scale: 0.42f, scalePulse: 0.12f, speed: 25f);
        Plain(r, "Core", softDisc, Color.white, 1f, FRONT, 9, 0.16f);
        Trail(r, "Trail", 0.12f, 0.12f, new Color(RAY_LIGHT.r, RAY_LIGHT.g, RAY_LIGHT.b, 0.5f), RAY_EDGE, 5);
        Dust(r, "Dust", dot, 14f, 0.08f, 0.35f, 0.25f, RAY_LIGHT);
        Impact(r, 0.5f, RAY_LIGHT, line: false);
    }

    // 3 Comet: 도는 4갈래 반짝이 머리 + 긴 빛 꼬리 + 떨어지는 빛 줄
    static void RayComet(Transform r)
    {
        Plain(r, "Glow", glow, RAY_EDGE, 0.6f, FRONT, 7, 0.36f);
        Part(r, "Gleam", gleamFx, RAY_LIGHT, 1f, FRONT, 9, scale: 0.34f, spin: 540f);
        Plain(r, "Core", softDisc, Color.white, 1f, FRONT, 10, 0.1f);
        Trail(r, "Trail", 0.2f, 0.14f, RAY_LIGHT, RAY_EDGE, 6);
        var streaks = Dust(r, "Streaks", dot, 10f, 0.05f, 0.25f, 0.6f, Color.white);
        var rend = streaks.GetComponent<ParticleSystemRenderer>();
        rend.renderMode = ParticleSystemRenderMode.Stretch;
        rend.velocityScale = 0.08f;
        rend.lengthScale = 2f;
        Impact(r, 0.6f, RAY_LIGHT, line: false);
    }
    #endregion

    #region 글린트 (진화)
    // 4 Prism: 굵은 빛 창 + 금빛 번짐 + 위아래 하늘·분홍 옆줄(프리즘) + 무지개 빛 가루
    static void GlintPrism(Transform r)
    {
        var halo = Plain(r, "Halo", softDisc, GLINT_GOLD, 0.6f, FRONT, 6, 1f);
        halo.transform.localScale = new Vector3(0.95f, 0.32f, 1f);
        halo.transform.localPosition = new Vector3(-0.15f, 0f, 0f);
        var up = Plain(r, "PrismUp", softDisc, PRISM_CYAN, 0.8f, FRONT, 7, 1f);
        up.transform.localScale = new Vector3(0.6f, 0.05f, 1f);
        up.transform.localPosition = new Vector3(-0.2f, 0.07f, 0f);
        var down = Plain(r, "PrismDown", softDisc, PRISM_PINK, 0.8f, FRONT, 7, 1f);
        down.transform.localScale = new Vector3(0.6f, 0.05f, 1f);
        down.transform.localPosition = new Vector3(-0.2f, -0.07f, 0f);
        var core = Plain(r, "Core", softDisc, Color.white, 1f, FRONT, 9, 1f);
        core.transform.localScale = new Vector3(0.75f, 0.11f, 1f);
        core.transform.localPosition = new Vector3(-0.1f, 0f, 0f);
        Part(r, "Tip", gleamFx, GLINT_LIGHT, 1f, FRONT, 10, scale: 0.36f, scalePulse: 0.2f, speed: 28f);
        Trail(r, "Trail", 0.14f, 0.16f, GLINT_LIGHT, GLINT_GOLD, 5);
        Dust(r, "DustCyan", dot, 8f, 0.07f, 0.35f, 0.35f, PRISM_CYAN);
        Dust(r, "DustPink", dot, 8f, 0.07f, 0.35f, 0.35f, PRISM_PINK);
        Impact(r, 0.85f, GLINT_GOLD, line: true);
    }

    // 5 Starlight: 큰 금빛 4갈래 별 + 45° 엇갈린 흰 별(반대로 돎) + 맥박 고리 + 뒤로 흩어지는 별 조각
    static void GlintStarlight(Transform r)
    {
        Plain(r, "Glow", glow, GLINT_GOLD, 0.7f, FRONT, 6, 0.6f);
        Part(r, "Ring", softRing, GLINT_LIGHT, 0.7f, FRONT, 7, scale: 0.42f, scalePulse: 0.18f, alphaPulse: 0.4f, speed: 20f);
        Part(r, "StarBig", gleamFx, GLINT_GOLD, 1f, FRONT, 8, scale: 0.6f, spin: 360f);
        var small = Part(r, "StarSmall", gleamFx, Color.white, 1f, FRONT, 9, scale: 0.36f, spin: -540f);
        small.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
        Plain(r, "Core", softDisc, Color.white, 1f, FRONT, 10, 0.14f);
        Trail(r, "Trail", 0.18f, 0.2f, GLINT_LIGHT, GLINT_GOLD, 5);
        var stars = Dust(r, "Stars", spark, 12f, 0.14f, 0.45f, 0.4f, GLINT_LIGHT);
        var main = stars.main;
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        var rol = stars.rotationOverLifetime;
        rol.enabled = true;
        rol.z = new ParticleSystem.MinMaxCurve(-6f, 6f);
        Impact(r, 0.95f, GLINT_GOLD, line: false);
    }

    // 6 Twin: 빛 구슬 머리 둘레를 빛 2개가 빠르게 돌며 나선 꼬리를 남김 + 가운데 금빛 꼬리
    static void GlintTwin(Transform r)
    {
        Part(r, "Glow", glow, GLINT_GOLD, 0.75f, FRONT, 6, scale: 0.5f, scalePulse: 0.1f, speed: 22f);
        Part(r, "Gleam", gleamFx, GLINT_LIGHT, 0.9f, FRONT, 8, scale: 0.32f, spin: 300f);
        Plain(r, "Core", softDisc, Color.white, 1f, FRONT, 9, 0.18f);
        Trail(r, "Trail", 0.16f, 0.13f, GLINT_LIGHT, GLINT_GOLD, 5);

        // 진행 방향(x) 축으로 도는 것처럼: 회전 부모(y·z 평면 대신 화면에선 위아래로 흔들리는 두 빛)
        var orbit = new GameObject("Orbit").transform;
        orbit.SetParent(r, false);
        var spin = orbit.gameObject.AddComponent<FxPart>();
        spin.spinSpeed = 900f;
        for (int k = 0; k < 2; k++)
        {
            var o = new GameObject(k == 0 ? "OrbA" : "OrbB").transform;
            o.SetParent(orbit, false);
            o.localPosition = new Vector3(0f, k == 0 ? 0.16f : -0.16f, 0f);
            Plain(o, "Glow", glow, k == 0 ? PRISM_CYAN : GLINT_LIGHT, 0.9f, FRONT, 8, 0.16f);
            Plain(o, "Dot", softDisc, Color.white, 1f, FRONT, 9, 0.07f);
            Trail(o, "Trail", 0.22f, 0.05f, k == 0 ? PRISM_CYAN : GLINT_LIGHT, GLINT_GOLD, 6);
        }
        Impact(r, 0.9f, GLINT_GOLD, line: false);
    }
    #endregion

    #region 도우미
    // 날아가며 뒤에 남는 꼬리 (월드 공간 TrailRenderer, 머리 굵고 끝으로 가늘게·투명하게)
    static TrailRenderer Trail(Transform parent, string name, float time, float width, Color head, Color tail, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var tr = go.AddComponent<TrailRenderer>();
        tr.time = time;
        tr.minVertexDistance = 0.02f;
        tr.widthMultiplier = width;
        tr.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f));
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(head, 0f), new GradientColorKey(tail, 1f) },
            new[] { new GradientAlphaKey(head.a, 0f), new GradientAlphaKey(head.a * 0.6f, 0.4f), new GradientAlphaKey(0f, 1f) });
        tr.colorGradient = g;
        tr.numCapVertices = 3;
        tr.sharedMaterial = mat;
        tr.sortingLayerName = FRONT;
        tr.sortingOrder = order;
        tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        tr.receiveShadows = false;
        return tr;
    }

    // 지나간 자리에 남는 빛 가루 (월드 공간, 거리당 방출)
    static ParticleSystem Dust(Transform parent, string name, Sprite sprite, float perUnit, float size, float life, float spread, Color color)
    {
        var ps = NewParticles(parent, name, sprite, true);
        var main = ps.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.6f, life);
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.5f, size);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0f, spread);
        main.startColor = color;
        main.maxParticles = 200;
        var em = ps.emission;
        em.rateOverTime = 0f;
        em.rateOverDistance = perUnit;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.04f;
        var col = ps.colorOverLifetime;
        col.color = Fade(1f, 0.15f);
        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 1f), new Keyframe(1, 0f)));
        ps.GetComponent<ParticleSystemRenderer>().sortingOrder = 5;
        return ps;
    }

    // 닿을 때 켜는 작은 번쩍임 (꺼진 자식 "Impact" → EffectMaker Projectile이 닿으면 켬)
    static void Impact(Transform r, float size, Color color, bool line)
    {
        var imp = new GameObject("Impact").transform;
        imp.SetParent(r, false);
        Burst(imp, "Flash", glow, color, 0.9f, FRONT, 11, time: 0.16f, from: 0.3f * size, to: 0.8f * size, fade: 0.2f);
        Burst(imp, "Core", softDisc, Color.white, 1f, FRONT, 12, time: 0.12f, from: 0.2f * size, to: 0.45f * size, fade: 0.25f);
        if (line)
        {
            var a = Burst(imp, "Line", softDisc, Color.white, 1f, FRONT, 12, time: 0.15f, from: 0.3f, to: 1f, fade: 0.3f);
            a.transform.localScale = new Vector3(size * 1.3f, size * 0.07f, 1f);
        }
        else
        {
            Burst(imp, "Gleam", gleamFx, color, 1f, FRONT, 12, time: 0.2f, from: 0.3f * size, to: 0.9f * size, fade: 0.3f);
        }
        var sp = OneShot(imp, "Sparks", dot, 6, 2.2f * size, 0.06f, 0.2f);
        var main = sp.main;
        main.startColor = color;
        var rend = sp.GetComponent<ParticleSystemRenderer>();
        rend.renderMode = ParticleSystemRenderMode.Stretch;
        rend.velocityScale = 0.05f;
        rend.lengthScale = 1.5f;
        imp.gameObject.SetActive(false);
    }
    #endregion
}
