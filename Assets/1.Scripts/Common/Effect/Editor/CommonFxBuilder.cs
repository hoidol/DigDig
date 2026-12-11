using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

// (2026-12-09 사용자) 미니언 공용 이펙트 후보: 스플래시 · 스턴 · 스파크 → EffectMaker로 비교
// - Set1 (보관): 메뉴 Tools/Effect/Common Fx/Create Set1 → 3.Prefabs/Effect/CommonFx/Set1 9개
//     칸 1~3 = 스플래시(한 번, 반경 1 기준) / 4~6 = 스턴(반복, 머리 위) / 7~9 = 스파크(한 번, 반경 0.5 기준)
// - Set2: 메뉴 Tools/Effect/Common Fx/Create Set2 → Set2: 칸 1~4 = 작은 폭발 / 5 = 예전 슬라임 탄 적중 폭발 / 6~9 = 간단한 스파크
//   (둘 다 EffectMaker 설정, 용도 "공용 스플래시·스턴·스파크", 모두 가까운 적에게)
// - 스턴 = Set1 Stun_4_Stars (사용자 확정) → Use Stun → Connect CommonStun To Enemy StatusEffect
// - 그림·파티클은 흰색으로 만들고 루트 FxTint.color를 곱함 → 미니언마다 색만 바꿔 씀, 크기는 transform 크기
// - 메뉴 Tools/Effect/Common Fx/Use …: 고른 후보를 Resources/Effect/CommonSplash · CommonStun · CommonSpark 로 복사
// 그림 = 2.Sprites/Effect/Fx*.png(여기서 그림) + Immune*.png(면역 쉴드 빌더 그림)
public static partial class CommonFxBuilder
{
    const string DIR = "Assets/3.Prefabs/Effect/CommonFx";
    const string SET1 = "Set1";
    const string SET2 = "Set2";
    const string SPLASH_RES = "Assets/Resources/Effect/CommonSplash.prefab";
    const string STUN_RES = "Assets/Resources/Effect/CommonStun.prefab";
    const string SPARK_RES = "Assets/Resources/Effect/CommonSpark.prefab";
    const string STATUS_PREFAB = "Assets/3.Prefabs/Stage/0/Enemy/StatusEffect.prefab";
    const float STUN_GAME_SCALE = 1.6f;
    const string SET3 = "Set3";
    const string RANGE_RES = "Assets/Resources/Effect/CommonRange.prefab";
    const string WAVE_RES = "Assets/Resources/Effect/CommonWave.prefab";
    const string BUFF_RES = "Assets/Resources/Effect/CommonBuff.prefab";
    static readonly Color RANGE_COLOR = new Color(0.55f, 0.85f, 1f, 1f);
    static readonly Color WAVE_COLOR = new Color(1f, 0.95f, 0.8f, 1f);
    static readonly Color BUFF_COLOR = new Color(1f, 0.8f, 0.3f, 1f);
    const float FEET_Y = -0.22f; // 버프 발밑 (EffectMaker 시전자 기준, Body 크기 곱하기 전)
    const float BUFF_BODY_SCALE = 1.6f; // 버프 Body 크기 (캐릭터 크기에 맞춰 프리팹 Body에서 조정)

    public static readonly string[] NAMES3 =
    {
        "Range_1_Soft", "Range_2_Dash", "Range_3_Glow",
        "Wave_4_Shock", "Wave_5_Pulse",
        "Buff_6_Rise", "Buff_7_Flame", "Buff_8_Rune", "Buff_9_Arrows",
    };
    const string MATERIAL_PATH = DIR + "/CommonFxParticle.mat";
    const string SPRITE_DIR = "Assets/2.Sprites/Effect";
    const string FRONT = "OverDefault";
    const string BACK = "UnderDefault";
    const int SIZE = 256;
    const float HEAD_Y = 0.42f; // 스턴 = 머리 위 (EffectMaker 적 크기 기준, 게임에선 프리팹 Head 위치를 맞출 것)

    // 미리보기 색 (게임에선 미니언마다 FxTint.SetColor)
    static readonly Color SPLASH_COLOR = new Color(1f, 0.55f, 0.2f, 1f);
    static readonly Color STUN_COLOR = new Color(1f, 0.88f, 0.25f, 1f);
    static readonly Color SPARK_COLOR = new Color(0.45f, 0.85f, 1f, 1f);
    static readonly Color W = Color.white;

    public static readonly string[] NAMES =
    {
        "Splash_1_Burst", "Splash_2_Slam", "Splash_3_Splat",
        "Stun_4_Stars", "Stun_5_Spiral", "Stun_6_Halo",
        "Spark_7_Bolts", "Spark_8_Flare", "Spark_9_Crackle",
    };

    public static readonly string[] NAMES2 =
    {
        "Explosion_1_Puff", "Explosion_2_Spiky", "Explosion_3_Ball", "Explosion_4_Smoke",
        "Explosion_5_OldSlimeHit", "Spark_6_Star", "Spark_7_Zap", "Spark_8_Streaks", "Spark_9_Ring",
    };

    static string PathOf(string set, string name) => $"{DIR}/{set}/{name}.prefab";

    static Sprite glow, ring, dash, arc, dot, spark, shard, bubble;
    static Sprite star5, spiral, bolt, crack, splat, puff, burst8, softRing, softDisc, chevron, flame;
    static Material mat;
    static readonly List<Transform> light = new List<Transform>();

    #region 메뉴
    // Set1 (2026-12-09 첫 후보 9개, 보관용: 요청하면 꺼내 씀)
    [MenuItem("Tools/Effect/Common Fx/Create Set1 (Splash·Stun·Spark, 보관)")]
    public static void CreateCandidates()
    {
        Prepare(SET1);
        System.Action<Transform>[] builds =
        {
            Splash1, Splash2, Splash3,
            Stun4, Stun5, Stun6,
            Spark7, Spark8, Spark9,
        };
        for (int i = 0; i < NAMES.Length; i++)
            Save(SET1, NAMES[i], builds[i], i < 3 ? SPLASH_COLOR : i < 6 ? STUN_COLOR : SPARK_COLOR);
        AssetDatabase.SaveAssets();
        string[] cells = new string[9];
        for (int i = 0; i < 9; i++)
            cells[i] = PathOf(SET1, NAMES[i]);
        SetupEffectMaker(cells);
        Debug.Log($"[CommonFxBuilder] Set1 9개 → {DIR}/{SET1}");
    }

    // Set2 (2026-12-09 사용자): 칸 1~4 = 작은 폭발 스플래시 / 5 = 예전 슬라임 탄 적중 폭발(Resources/Effect/SmallExplosion 복사 + FxTint) / 6~9 = 간단한 스파크
    // (스턴은 Set1 4번으로 확정이라 비교 칸에서 뺌)
    [MenuItem("Tools/Effect/Common Fx/Create Set2 (Small Explosion·Simple Spark)")]
    public static void CreateSet2()
    {
        Prepare(SET2);
        System.Action<Transform>[] builds = { Boom1, Boom2, Boom3, Boom4, null, Zap6, Zap7, Zap8, Zap9 };
        string[] cells = new string[9];
        for (int i = 0; i < 9; i++)
        {
            if (builds[i] == null)
            {
                CopyOldSlimeHit(PathOf(SET2, NAMES2[i]));
                cells[i] = PathOf(SET2, NAMES2[i]);
                continue;
            }
            Save(SET2, NAMES2[i], builds[i], i < 4 ? SPLASH_COLOR : SPARK_COLOR);
            cells[i] = PathOf(SET2, NAMES2[i]);
        }
        AssetDatabase.SaveAssets();
        SetupEffectMaker(cells);
        Debug.Log($"[CommonFxBuilder] Set2 → {DIR}/{SET2}. EffectMaker 씬을 플레이해서 비교 → Tools/Effect/Common Fx/Use …");
    }

    // 예전(2026-12-06 전) 슬라임 탄 적중 때 터지던 작은 폭발 = SmallExplosion 그대로 + FxTint(흰색 = 원래 색)
    static void CopyOldSlimeHit(string dst)
    {
        const string SRC = "Assets/Resources/Effect/SmallExplosion.prefab";
        AssetDatabase.DeleteAsset(dst);
        if (!AssetDatabase.CopyAsset(SRC, dst))
        {
            Debug.LogWarning($"[CommonFxBuilder] 복사 실패: {SRC}");
            return;
        }
        var root = PrefabUtility.LoadPrefabContents(dst);
        try
        {
            if (!root.TryGetComponent(out FxTint _))
                root.AddComponent<FxTint>();
            PrefabUtility.SaveAsPrefabAsset(root, dst);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    // Set3 (2026-12-09 사용자): 칸 1~3 = 범위 원(딱딱하지 않게) / 4~5 = 파동형 스플래시(쇼크웨이브 강도 FxShockWave.strength) / 6~9 = 버프 강화
    // 없는 것만 만듦 (프리팹을 직접 고쳤으면 그대로 둠) → 새로 만들려면 Rebuild
    [MenuItem("Tools/Effect/Common Fx/Create Set3 (Range·Wave·Buff, 없는 것만)")]
    public static void CreateSet3() => BuildSet3(false);

    [MenuItem("Tools/Effect/Common Fx/Rebuild Set3 (덮어쓰기)")]
    public static void RebuildSet3()
    {
        if (!EditorUtility.DisplayDialog("Set3 덮어쓰기", "Set3 프리팹 9개를 새로 만듭니다. 직접 고친 값은 사라집니다.", "덮어쓰기", "취소"))
            return;
        BuildSet3(true);
    }

    static void BuildSet3(bool force)
    {
        Prepare(SET3);
        System.Action<Transform>[] builds = { Range1, Range2, Range3, Wave4, Wave5, Buff6, Buff7, Buff8, Buff9 };
        string[] cells = new string[9];
        int made = 0;
        for (int i = 0; i < 9; i++)
        {
            string path = PathOf(SET3, NAMES3[i]);
            cells[i] = path;
            if (!force && AssetDatabase.LoadAssetAtPath<GameObject>(path) != null)
                continue;
            Color c = i < 3 ? RANGE_COLOR : i < 5 ? WAVE_COLOR : BUFF_COLOR;
            // 범위 원 = 1.2초 유지 / 파동 = 짧게 / 버프 = 1.6초 (게임에선 PlayFollow 시간)
            float hold = i < 3 ? 1.2f : i < 5 ? 0.35f : 1.6f;
            float fadeIn = i < 3 ? 0.15f : i < 5 ? 0f : 0.2f;
            float fadeOut = i < 3 ? 0.35f : i < 5 ? 0.1f : 0.4f;
            SaveFx(SET3, NAMES3[i], builds[i], c, hold, fadeIn, fadeOut, appear: i < 3 || i >= 5, bodyScale: i >= 5 ? BUFF_BODY_SCALE : 1f);
            made++;
        }
        AssetDatabase.SaveAssets();
        SetupEffectMaker(cells, set3: true);
        Debug.Log($"[CommonFxBuilder] Set3 {made}개 만듦 → {DIR}/{SET3}. EffectMaker 씬을 플레이해서 비교 → Tools/Effect/Common Fx/Use …");
    }

    [MenuItem("Tools/Effect/Common Fx/Use Range/Set3 1 Soft")] static void UR1() => Use(SET3, NAMES3[0], RANGE_RES);
    [MenuItem("Tools/Effect/Common Fx/Use Range/Set3 2 Dash")] static void UR2() => Use(SET3, NAMES3[1], RANGE_RES);
    [MenuItem("Tools/Effect/Common Fx/Use Range/Set3 3 Glow")] static void UR3() => Use(SET3, NAMES3[2], RANGE_RES);
    [MenuItem("Tools/Effect/Common Fx/Use Wave/Set3 4 Shock")] static void UW1() => Use(SET3, NAMES3[3], WAVE_RES);
    [MenuItem("Tools/Effect/Common Fx/Use Wave/Set3 5 Pulse")] static void UW2() => Use(SET3, NAMES3[4], WAVE_RES);
    [MenuItem("Tools/Effect/Common Fx/Use Buff/Set3 6 Rise")] static void UB1() => Use(SET3, NAMES3[5], BUFF_RES);
    [MenuItem("Tools/Effect/Common Fx/Use Buff/Set3 7 Flame")] static void UB2() => Use(SET3, NAMES3[6], BUFF_RES);
    [MenuItem("Tools/Effect/Common Fx/Use Buff/Set3 8 Rune")] static void UB3() => Use(SET3, NAMES3[7], BUFF_RES);
    [MenuItem("Tools/Effect/Common Fx/Use Buff/Set3 9 Arrows")] static void UB4() => Use(SET3, NAMES3[8], BUFF_RES);

    static void SaveFx(string set, string name, System.Action<Transform> build, Color color, float hold, float fadeIn, float fadeOut, bool appear, float bodyScale = 1f)
    {
        var root = new GameObject(name);
        try
        {
            light.Clear();
            var body = new GameObject("Body").transform;
            body.SetParent(root.transform, false);
            build(body);
            body.localScale = Vector3.one * bodyScale;
            var tint = root.AddComponent<FxTint>();
            tint.color = color;
            tint.lightParts = light.ToArray();
            var fx = root.AddComponent<FxEffect>();
            fx.hold = hold;
            fx.fadeIn = fadeIn;
            fx.fadeOut = fadeOut;
            fx.body = appear ? body : null;
            PrefabUtility.SaveAsPrefabAsset(root, PathOf(set, name));
        }
        finally { Object.DestroyImmediate(root); }
    }

    // (2026-12-09 사용자) 버프 표시 = Set3 Buff_6_Rise, 색 = 공격력 붉은색 · 공속 파란색 · 치명타 주황색
    // Resources/Effect/AttackPowerUpEffect · AttackSpeedUpEffect · CritChanceUpEffect 를 교체 (예전 것은 CommonFx/Old에 보관, 이미 있으면 덮어쓰지 않음)
    // → 버프를 받는 미니언·슬라임(BuffEffectDisplay)이 이걸 따라다님. 색·크기는 그 프리팹에서 수정
    [MenuItem("Tools/Effect/Common Fx/Apply Buff_6_Rise To Buff Effects (공격력·공속·치명타)")]
    public static void ApplyBuffEffects()
    {
        string src = PathOf(SET3, NAMES3[5]);
        if (AssetDatabase.LoadAssetAtPath<GameObject>(src) == null)
        {
            Debug.LogWarning($"[CommonFxBuilder] 후보 없음: {src} → Create Set3 먼저");
            return;
        }
        var list = new (string name, EffectType type, Color color)[]
        {
            ("AttackPowerUpEffect", EffectType.AttackPowerUp, new Color(1f, 0.3f, 0.25f, 1f)),
            ("AttackSpeedUpEffect", EffectType.AttackSpeedUp, new Color(0.35f, 0.65f, 1f, 1f)),
            ("CritChanceUpEffect", EffectType.CritChanceUp, new Color(1f, 0.6f, 0.15f, 1f)),
        };
        string oldDir = $"{DIR}/Old";
        Directory.CreateDirectory(oldDir);
        AssetDatabase.Refresh();
        foreach (var (name, type, color) in list)
        {
            string dst = $"Assets/Resources/Effect/{name}.prefab";
            string backup = $"{oldDir}/{name}.prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(dst) != null)
            {
                if (AssetDatabase.LoadAssetAtPath<GameObject>(backup) == null)
                    AssetDatabase.MoveAsset(dst, backup);
                else
                    AssetDatabase.DeleteAsset(dst);
            }
            AssetDatabase.CopyAsset(src, dst);
            var root = PrefabUtility.LoadPrefabContents(dst);
            try
            {
                var fx = root.GetComponent<FxEffect>();
                fx.effectType = type;
                root.GetComponent<FxTint>().color = color;
                PrefabUtility.SaveAsPrefabAsset(root, dst);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
        AssetDatabase.SaveAssets();
        Debug.Log("[CommonFxBuilder] 버프 표시 3종 = Buff_6_Rise (공격력 붉은색 · 공속 파란색 · 치명타 주황색), 예전 것 → " + oldDir);
    }

    // (2026-12-09 사용자) 쇼크웨이브만으로 만든 파동 2개 → EffectMaker 칸 1·2 (비교용 칸 3·4 = 예전 Wave_4·5)
    [MenuItem("Tools/Effect/Common Fx/Create Shock Wave Candidates (2)")]
    public static void CreateShockWaves()
    {
        Prepare(SET3);
        SaveFx(SET3, WAVE_NAMES[0], WaveRipple, WAVE_COLOR, 0.6f, 0f, 0.1f, appear: false);
        SaveFx(SET3, WAVE_NAMES[1], WaveHeavy, WAVE_COLOR, 0.6f, 0f, 0.1f, appear: false);
        AssetDatabase.SaveAssets();
        var cells = new string[9];
        cells[0] = PathOf(SET3, WAVE_NAMES[0]);
        cells[1] = PathOf(SET3, WAVE_NAMES[1]);
        cells[2] = PathOf(SET3, NAMES3[3]);
        cells[3] = PathOf(SET3, NAMES3[4]);
        for (int i = 4; i < 9; i++)
            cells[i] = "";
        SetupEffectMaker(cells);
        Debug.Log($"[CommonFxBuilder] 쇼크웨이브 파동 2개 → {DIR}/{SET3} (EffectMaker 칸 1·2, 3·4 = 예전 Wave_4·5)");
    }

    public static readonly string[] WAVE_NAMES = { "Wave_6_Ripple", "Wave_7_Heavy" };

    // 6 Ripple: 물결처럼 쇼크웨이브 3겹이 차례로 (안쪽 작고 세게 → 바깥 크고 약하게, 얇은 고리) + 아주 작은 가운데 빛
    static void WaveRipple(Transform r)
    {
        float[] radius = { 0.7f, 1f, 1.3f };
        float[] strength = { 0.045f, 0.032f, 0.02f };
        for (int i = 0; i < 3; i++)
        {
            var sw = r.gameObject.AddComponent<FxShockWave>();
            sw.radius = radius[i];
            sw.strength = strength[i];
            sw.delay = i * 0.13f;
            sw.duration = 0.5f;
            sw.width = 0.1f;
            sw.brightness = 0.25f;
        }
        light.Add(Burst(r, "Dot", softDisc, W, 0.5f, FRONT, 5, time: 0.18f, from: 0.2f, to: 0.6f, fade: 0f).transform);
    }

    // 7 Heavy: 두껍고 느린 쇼크웨이브 한 번 (묵직하게 땅이 울림) + 밝은 고리 + 바닥 번쩍
    static void WaveHeavy(Transform r)
    {
        var sw = r.gameObject.AddComponent<FxShockWave>();
        sw.radius = 1.2f;
        sw.strength = 0.07f;
        sw.duration = 0.75f;
        sw.width = 0.38f;
        sw.brightness = 0.45f;
        light.Add(Burst(r, "Flash", softDisc, W, 0.55f, FRONT, 4, time: 0.25f, from: 0.6f, to: 2.2f, fade: 0f).transform);
    }

    // (2026-12-09 사용자) CommonSplash(폭발형) 색 입히기: 원본 재질이 노란색(Impact1_Yellow·Spark1_Yellow)이라 색을 곱하면 탁해짐
    // → 흰색 그림(2.Sprites/Effect/FxImpact1_White·FxSpark1_White = 원본 밝기만 남김) + 흰 재질(CommonFx/Mat)로 바꾸고
    //   파티클 시작 색·수명 색도 밝기만 남김 → 기본색 = FxTint.color(노란 주황), 부를 때 색 지정(묵천 파랑 등)
    [MenuItem("Tools/Effect/Common Fx/Make CommonSplash Tintable (White)")]
    public static void MakeSplashTintable()
    {
        const string SRC_DIR = "Assets/CartoonVFX9X/2D Explosion VFX";
        Directory.CreateDirectory($"{DIR}/Mat");
        var swap = new Dictionary<Material, Material>();
        foreach (var name in new[] { "Impact1", "Spark1" })
        {
            var oldMat = AssetDatabase.LoadAssetAtPath<Material>($"{SRC_DIR}/Materials/{name}_Yellow.mat");
            var oldTex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{SRC_DIR}/Textures/{name}_Yellow.png");
            if (oldMat == null || oldTex == null)
            {
                Debug.LogWarning($"[CommonFxBuilder] {name}_Yellow 재질·그림 없음");
                continue;
            }
            var newTex = WhiteTexture($"{SRC_DIR}/Textures/{name}_Yellow.png", $"{SPRITE_DIR}/Fx{name}_White.png");
            string matPath = $"{DIR}/Mat/{name}_White.mat";
            AssetDatabase.DeleteAsset(matPath);
            var newMat = new Material(oldMat);
            foreach (var prop in newMat.GetTexturePropertyNames())
                if (newMat.GetTexture(prop) == oldTex)
                    newMat.SetTexture(prop, newTex);
            AssetDatabase.CreateAsset(newMat, matPath);
            swap[oldMat] = newMat;
        }

        var root = PrefabUtility.LoadPrefabContents(SPLASH_RES);
        try
        {
            foreach (var rend in root.GetComponentsInChildren<Renderer>(true))
            {
                var mats = rend.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                    if (mats[i] != null && swap.TryGetValue(mats[i], out var m))
                        mats[i] = m;
                rend.sharedMaterials = mats;
            }
            foreach (var ps in root.GetComponentsInChildren<ParticleSystem>(true))
            {
                var main = ps.main;
                main.startColor = Gray(main.startColor);
                var col = ps.colorOverLifetime;
                if (col.enabled)
                    col.color = Gray(col.color);
            }
            var tint = root.GetComponent<FxTint>() ?? root.AddComponent<FxTint>();
            tint.color = SPLASH_DEFAULT_COLOR;
            PrefabUtility.SaveAsPrefabAsset(root, SPLASH_RES);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        AssetDatabase.SaveAssets();
        Debug.Log("[CommonFxBuilder] CommonSplash = 흰색 재질 + 기본색 노란 주황 (FxTint), 부를 때 색 지정 가능");
    }

    static readonly Color SPLASH_DEFAULT_COLOR = new Color(1f, 0.82f, 0.38f, 1f);

    // 원본 그림의 밝기(가장 큰 채널)만 남긴 흰 그림 (가져오기 설정은 원본과 같게)
    static Texture2D WhiteTexture(string src, string dst)
    {
        var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        tex.LoadImage(File.ReadAllBytes(src));
        var px = tex.GetPixels();
        for (int i = 0; i < px.Length; i++)
        {
            float v = Mathf.Max(px[i].r, Mathf.Max(px[i].g, px[i].b));
            px[i] = new Color(v, v, v, px[i].a);
        }
        tex.SetPixels(px);
        tex.Apply();
        File.WriteAllBytes(dst, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(dst);
        var srcImp = (TextureImporter)AssetImporter.GetAtPath(src);
        var dstImp = (TextureImporter)AssetImporter.GetAtPath(dst);
        var set = new TextureImporterSettings();
        srcImp.ReadTextureSettings(set);
        dstImp.SetTextureSettings(set);
        dstImp.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(dst);
    }

    static Color GrayColor(Color c)
    {
        float v = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
        return new Color(v, v, v, c.a);
    }

    static Gradient GrayGradient(Gradient g)
    {
        if (g == null)
            return null;
        var keys = g.colorKeys;
        for (int i = 0; i < keys.Length; i++)
            keys[i].color = GrayColor(keys[i].color);
        var n = new Gradient { mode = g.mode };
        n.SetKeys(keys, g.alphaKeys);
        return n;
    }

    static ParticleSystem.MinMaxGradient Gray(ParticleSystem.MinMaxGradient g)
    {
        switch (g.mode)
        {
            case ParticleSystemGradientMode.TwoColors:
                return new ParticleSystem.MinMaxGradient(GrayColor(g.colorMin), GrayColor(g.colorMax));
            case ParticleSystemGradientMode.Gradient:
            case ParticleSystemGradientMode.RandomColor:
                return new ParticleSystem.MinMaxGradient(GrayGradient(g.gradient)) { mode = g.mode };
            case ParticleSystemGradientMode.TwoGradients:
                return new ParticleSystem.MinMaxGradient(GrayGradient(g.gradientMin), GrayGradient(g.gradientMax));
            default:
                return new ParticleSystem.MinMaxGradient(GrayColor(g.color));
        }
    }

    #region 미니언별 이펙트 확인 (2026-12-09 사용자: EffectMaker로 미니언 하나씩)
    const string REVIEW_DIR = "Assets/3.Prefabs/Effect/MinionReview";
    static readonly Color BURN_COLOR = new Color(1f, 0.55f, 0.15f, 1f);

    // 1 부리(Flame): 칸 1 = 기본 스킬 FlameEffect(지금) · 2 = 적 화상 표시(지금, StatusEffect.prefab의 Flame 복사) · 3 = 마그미 폭발형 스플래시(지금, CommonSplash)
    //               4~6 = 화상 표시 새 후보 (Flame/Burn_4~6, 없는 것만 만듦 = 직접 고친 값 보존)
    [MenuItem("Tools/Effect/Minion Review/1 부리 (Flame)")]
    public static void ReviewFlame()
    {
        Prepare(SET3);
        string dir = $"{REVIEW_DIR}/Flame";
        Directory.CreateDirectory(dir);
        AssetDatabase.Refresh();

        string current = $"{dir}/Burn_2_Current.prefab";
        CopyStatusView("Flame", current);

        string[] names = { "Burn_4_Tongues", "Burn_5_Embers", "Burn_6_Crown" };
        System.Action<Transform>[] builds = { Burn4, Burn5, Burn6 };
        for (int i = 0; i < 3; i++)
        {
            string path = $"{dir}/{names[i]}.prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) != null)
                continue;
            var root = new GameObject(names[i]);
            try
            {
                light.Clear();
                builds[i](root.transform);
                var tint = root.AddComponent<FxTint>();
                tint.color = BURN_COLOR;
                tint.lightParts = light.ToArray();
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { Object.DestroyImmediate(root); }
        }
        AssetDatabase.SaveAssets();

        var cells = new string[9];
        cells[0] = "Assets/Resources/Effect/FlameEffect.prefab";
        cells[1] = current;
        cells[2] = SPLASH_RES;
        for (int i = 0; i < 3; i++)
            cells[3 + i] = $"{dir}/{names[i]}.prefab";
        for (int i = 6; i < 9; i++)
            cells[i] = "";
        SetupEffectMaker(cells, review: "Flame", casterCells: new[] { 0 });
        Debug.Log($"[CommonFxBuilder] 부리 확인 → EffectMaker 칸 1 기본 스킬 · 2 화상(지금) · 3 마그미 스플래시 · 4~6 화상 새 후보 ({dir})");
    }

    // 적 공용 StatusEffect.prefab의 상태 표시(effectKey) 하나를 따로 프리팹으로 복사 (EffectMaker에서 보기용, 늘 새로)
    static void CopyStatusView(string childName, string dst)
    {
        var root = PrefabUtility.LoadPrefabContents(STATUS_PREFAB);
        try
        {
            var child = root.transform.Find(childName);
            if (child == null)
            {
                Debug.LogWarning($"[CommonFxBuilder] StatusEffect.prefab에 {childName} 없음");
                return;
            }
            var copy = Object.Instantiate(child.gameObject);
            copy.name = Path.GetFileNameWithoutExtension(dst);
            copy.transform.localPosition = Vector3.zero;
            foreach (var v in copy.GetComponentsInChildren<StatusEffectView>(true))
                Object.DestroyImmediate(v);
            copy.SetActive(true);
            PrefabUtility.SaveAsPrefabAsset(copy, dst);
            Object.DestroyImmediate(copy);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    // 4 Tongues: 몸 아래쪽에서 작은 불꽃 혀가 위로 늘어지며 타오름 + 위로 튀는 불티
    static void Burn4(Transform r)
    {
        var ps = NewParticles(r, "Tongues", puff, true);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.3f, 0.45f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.12f);
        var em = ps.emission;
        em.rateOverTime = 30f;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.2f;
        shape.position = new Vector3(0f, -0.12f, 0f);
        shape.scale = new Vector3(1f, 0.4f, 1f);
        RiseVel(ps, 0.9f, 1.5f);
        ShrinkOverLife(ps);
        var rend = ps.GetComponent<ParticleSystemRenderer>();
        rend.renderMode = ParticleSystemRenderMode.Stretch;
        rend.velocityScale = 0.15f;
        rend.lengthScale = 1.3f;
        var embers = NewParticles(r, "Embers", dot, true);
        var em2 = embers.emission;
        em2.rateOverTime = 6f;
        var m2 = embers.main;
        m2.startLifetime = 0.6f;
        m2.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.05f);
        var sh2 = embers.shape;
        sh2.shapeType = ParticleSystemShapeType.Circle;
        sh2.radius = 0.22f;
        RiseVel(embers, 0.6f, 1.2f);
    }

    // 5 Embers: 불꽃 없이 몸이 달아오름 = 몸 뒤 주황 빛 맥박 + 위로 떠오르는 불티 + 옅은 검은 연기
    static void Burn5(Transform r)
    {
        light.Add(Part(r, "Heat", softDisc, W, 0.55f, FRONT, 0, scale: 0.65f, scalePulse: 0.06f, alphaPulse: 0.45f, speed: 9f).transform);
        var embers = NewParticles(r, "Embers", dot, true);
        var em = embers.emission;
        em.rateOverTime = 14f;
        var m = embers.main;
        m.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 0.8f);
        m.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.06f);
        var sh = embers.shape;
        sh.shapeType = ParticleSystemShapeType.Circle;
        sh.radius = 0.25f;
        RiseVel(embers, 0.5f, 1.1f);
        var smoke = NewParticles(r, "Smoke", puff, true);
        var sm = smoke.main;
        sm.startLifetime = 0.8f;
        sm.startSize = new ParticleSystem.MinMaxCurve(0.1f, 0.16f);
        sm.startColor = new Color(0.15f, 0.15f, 0.15f, 0.35f); // 연기는 색을 거의 안 탐 (어둡게)
        var se = smoke.emission;
        se.rateOverTime = 4f;
        var ss = smoke.shape;
        ss.shapeType = ParticleSystemShapeType.Circle;
        ss.radius = 0.12f;
        ss.position = new Vector3(0f, 0.2f, 0f);
        RiseVel(smoke, 0.35f, 0.6f);
        var sol = smoke.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 0.6f), new Keyframe(1, 1.6f)));
    }

    // 6 Crown: 몸 아래 불꽃 그림 3개가 엇갈려 일렁임 (만화 같은 불) + 가운데 밝은 속
    static void Burn6(Transform r)
    {
        float[] xs = { -0.16f, 0.16f, 0f };
        float[] sizes = { 0.3f, 0.3f, 0.42f };
        for (int i = 0; i < 3; i++)
        {
            var f = Part(r, $"Flame{i}", flame, W, 0.95f, FRONT, i == 2 ? 5 : 4, scale: sizes[i], scalePulse: 0.12f, speed: 14f + i * 3f, phase: i * 2.1f);
            f.transform.localPosition = new Vector3(xs[i], -0.08f + (i == 2 ? 0.04f : 0f), 0f);
        }
        var core = Part(r, "Core", flame, W, 0.9f, FRONT, 6, scale: 0.2f, scalePulse: 0.15f, speed: 18f);
        core.transform.localPosition = new Vector3(0f, -0.1f, 0f);
        light.Add(core.transform);
        var embers = NewParticles(r, "Embers", dot, true);
        var em = embers.emission;
        em.rateOverTime = 5f;
        var m = embers.main;
        m.startLifetime = 0.5f;
        m.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.05f);
        RiseVel(embers, 0.7f, 1.2f);
    }

    static void RiseVel(ParticleSystem ps, float min, float max)
    {
        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.Local;
        vel.x = new ParticleSystem.MinMaxCurve(0f, 0f);
        vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
        vel.y = new ParticleSystem.MinMaxCurve(min, max);
    }

    static void ShrinkOverLife(ParticleSystem ps)
    {
        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 1f), new Keyframe(1, 0.1f)));
    }
    #endregion

    // (2026-12-09 사용자 확정) 부리: 적 화상 표시 = Burn_6_Crown → StatusEffect.prefab의 Flame 아래 (예전 표시는 끔, 크기 1.6)
    [MenuItem("Tools/Effect/Minion Review/1 부리 (Flame) - Apply 화상 = Burn_6")]
    public static void ApplyFlameBurn()
    {
        ConnectStatusFx("Flame", $"{REVIEW_DIR}/Flame/Burn_6_Crown.prefab", "BurnFx", STUN_GAME_SCALE);
    }

    // 적 공용 StatusEffect.prefab의 상태 표시(childName) 아래에 이펙트 프리팹을 넣고 예전 그림·파티클은 끔 (다시 실행하면 새로)
    static void ConnectStatusFx(string childName, string fxPath, string instName, float scale, bool keepOld = false)
    {
        var fx = AssetDatabase.LoadAssetAtPath<GameObject>(fxPath);
        if (fx == null)
        {
            Debug.LogWarning($"[CommonFxBuilder] {fxPath} 없음");
            return;
        }
        var root = PrefabUtility.LoadPrefabContents(STATUS_PREFAB);
        try
        {
            var view = root.transform.Find(childName);
            if (view == null)
            {
                Debug.LogWarning($"[CommonFxBuilder] StatusEffect.prefab에 {childName} 없음");
                return;
            }
            if (keepOld) // 예전 표시는 그대로 두고 덧붙임 (같은 이름만 새로)
            {
                var prev = view.Find(instName);
                if (prev != null)
                    Object.DestroyImmediate(prev.gameObject);
                var add = (GameObject)PrefabUtility.InstantiatePrefab(fx, view);
                add.name = instName;
                add.transform.localPosition = Vector3.zero;
                add.transform.localScale = Vector3.one * scale;
                PrefabUtility.SaveAsPrefabAsset(root, STATUS_PREFAB);
                Debug.Log($"[CommonFxBuilder] {STATUS_PREFAB} {childName} += {fx.name} (예전 표시 유지, 크기 {scale})");
                return;
            }
            if (view.TryGetComponent(out SpriteRenderer oldSr))
                oldSr.enabled = false;
            if (view.TryGetComponent(out ParticleSystem oldPs))
            {
                var em = oldPs.emission;
                em.enabled = false;
            }
            for (int i = view.childCount - 1; i >= 0; i--)
            {
                var c = view.GetChild(i);
                if (c.name == instName)
                    Object.DestroyImmediate(c.gameObject);
                else
                    c.gameObject.SetActive(false);
            }
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(fx, view);
            inst.name = instName;
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localScale = Vector3.one * scale;
            PrefabUtility.SaveAsPrefabAsset(root, STATUS_PREFAB);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        Debug.Log($"[CommonFxBuilder] {STATUS_PREFAB} {childName} = {fx.name} (크기 {scale}, 위치·크기는 프리팹에서 조정)");
    }

    // 2 뭉치(Random): 칸 1 = 적중 스파크(지금 HitSpark) · 2 = 기본 스킬 공속 버프(지금 PowerUpEffect) · 3 = 공속 버프 표시(Buff_6 파랑, 비교)
    //               4~6 = 털뭉치 진화 스킬(4초 공속 2배 + 부채꼴) 발동 중 표시 새 후보 (지금은 시전 순간 원 + Hit 임시)
    [MenuItem("Tools/Effect/Minion Review/2 뭉치 (Random)")]
    public static void ReviewRandom()
    {
        Prepare(SET3);
        string dir = $"{REVIEW_DIR}/Random";
        Directory.CreateDirectory(dir);
        AssetDatabase.Refresh();
        string[] names = { "Frenzy_4_SpeedLines", "Frenzy_5_SpinArcs", "Frenzy_6_Fluff" };
        System.Action<Transform>[] builds = { Frenzy4, Frenzy5, Frenzy6 };
        for (int i = 0; i < 3; i++)
        {
            string path = $"{dir}/{names[i]}.prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) != null)
                continue;
            var root = new GameObject(names[i]);
            try
            {
                light.Clear();
                builds[i](root.transform);
                var tint = root.AddComponent<FxTint>();
                tint.color = FRENZY_COLOR;
                tint.lightParts = light.ToArray();
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { Object.DestroyImmediate(root); }
        }
        AssetDatabase.SaveAssets();

        var cells = new string[9];
        cells[0] = "Assets/Resources/Effect/HitSpark.prefab";
        cells[1] = "Assets/Resources/Effect/RandomFrenzyEffect.prefab"; // (2026-12-09) 기본 스킬 = 털뭉치와 같은 Frenzy_4
        cells[2] = "Assets/Resources/Effect/AttackSpeedUpEffect.prefab";
        for (int i = 0; i < 3; i++)
            cells[3 + i] = $"{dir}/{names[i]}.prefab";
        for (int i = 6; i < 9; i++)
            cells[i] = "";
        SetupEffectMaker(cells, review: "Random", casterCells: new[] { 1, 2, 3, 4, 5 }, bulletCells: new[] { 0 });
        Debug.Log($"[CommonFxBuilder] 뭉치 확인 → EffectMaker 칸 1 적중 스파크 · 2 기본 스킬 버프(지금) · 3 공속 버프(Buff_6 파랑) · 4~6 털뭉치 진화 스킬 새 후보 ({dir})");
    }

    static readonly Color FRENZY_COLOR = new Color(1f, 0.85f, 0.35f, 1f);

    // 4 SpeedLines: 몸 둘레로 빠른 빛 줄이 휙휙 지나감 (속도감) + 발밑 맥박 빛
    static void Frenzy4(Transform r)
    {
        light.Add(Part(r, "Glow", softDisc, W, 0.4f, FRONT, 0, scale: 0.9f, alphaPulse: 0.4f, speed: 12f).transform);
        var ps = NewParticles(r, "Lines", dot, true);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.12f, 0.2f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 0.8f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.07f);
        var em = ps.emission;
        em.rateOverTime = 28f;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.42f;
        shape.radiusThickness = 0f;
        shape.arcMode = ParticleSystemShapeMultiModeValue.Random;
        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.Local;
        vel.x = vel.y = vel.z = 0f;
        vel.orbitalZ = 12f;
        var rend = ps.GetComponent<ParticleSystemRenderer>();
        rend.renderMode = ParticleSystemRenderMode.Stretch;
        rend.velocityScale = 0.08f;
        rend.lengthScale = 2.5f;
    }

    // 5 SpinArcs: 원호 두 개가 몸 둘레를 아주 빠르게 돌고 + 테두리 반짝이
    static void Frenzy5(Transform r)
    {
        Part(r, "ArcA", arc, W, 1f, FRONT, 5, scale: 0.95f, spin: 720f);
        light.Add(Part(r, "ArcB", arc, W, 0.8f, FRONT, 5, scale: 0.8f, spin: -540f).transform);
        Sparkles(r, "Sparkle", spark, rate: 14f, radius: 0.48f, size: 0.12f, life: 0.3f);
    }

    // 6 Fluff: 털뭉치답게 털 뭉치(둥근 덩어리)가 몸에서 퐁퐁 튀어나와 퍼지며 사라짐 + 반짝이
    static void Frenzy6(Transform r)
    {
        var ps = NewParticles(r, "Fluff", puff, true);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.3f, 0.45f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 2f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.1f, 0.18f);
        var em = ps.emission;
        em.rateOverTime = 0f;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, 6, 6, 0, 0.25f) });
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.15f;
        var lim = ps.limitVelocityOverLifetime;
        lim.enabled = true;
        lim.dampen = 0.2f;
        lim.limit = 0.5f;
        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 0.6f), new Keyframe(0.3f, 1.1f), new Keyframe(1, 0.4f)));
        Sparkles(r, "Sparkle", spark, rate: 8f, radius: 0.4f, size: 0.1f, life: 0.3f);
    }

    // (2026-12-09 사용자 확정) 털뭉치 진화 스킬 발동 중 = Frenzy_4_SpeedLines → Resources/Effect/RandomFrenzyEffect (FxEffect, 늘 새로 복사)
    [MenuItem("Tools/Effect/Minion Review/2 뭉치 (Random) - Apply 털뭉치 = Frenzy_4")]
    public static void ApplyRandomFrenzy()
    {
        CopyAsFxEffect($"{REVIEW_DIR}/Random/Frenzy_4_SpeedLines.prefab", "Assets/Resources/Effect/RandomFrenzyEffect.prefab", EffectType.RandomFrenzy, fadeIn: 0.15f, fadeOut: 0.25f);
    }

    #region 5 도나 (Orbit)
    // 5 도나(Orbit): 칸 1 = 지금 적중(파편 StoneBreak 0.45) · 2 = 둔화 표시(지금 = 코드 SlowFeetView 노란 소용돌이를 본뜬 것)
    //   3 = 돌다다 스킬 스플래시 지금(SmallExplosion 0.6 + 보라 범위 원) · 4 = 폭발형 공용(CommonSplash 보라) · 5 = 파동형 공용(CommonWave 보라)
    //   6~8 = 둔화 표시 새 후보 (모든 둔화 공용: 룬·발비·돌다다·레인저 등)
    [MenuItem("Tools/Effect/Minion Review/5 도나 (Orbit)")]
    public static void ReviewOrbit()
    {
        Prepare(SET3);
        string dir = $"{REVIEW_DIR}/Orbit";
        Directory.CreateDirectory(dir);
        AssetDatabase.Refresh();

        string hit = ScaledCopy("Assets/Resources/Effect/StoneBreak.prefab", $"{dir}/Hit_1_Debris.prefab", 0.45f);
        string splashNow = ScaledCopy("Assets/Resources/Effect/SmallExplosion.prefab", $"{dir}/Splash_3_Current.prefab", 0.6f);
        string splashBoom = TintedCopy(SPLASH_RES, $"{dir}/Splash_4_Explosion.prefab", 0.6f, ORBIT_COLOR);
        string splashWave = TintedCopy(WAVE_RES, $"{dir}/Splash_5_Wave.prefab", 0.6f, ORBIT_COLOR);

        string[] names = { "Slow_2_Current", "Slow_6_DownArrows", "Slow_7_HeavyRing", "Slow_8_Drag" };
        System.Action<Transform>[] builds = { Slow2, Slow6, Slow7, Slow8 };
        for (int i = 0; i < names.Length; i++)
        {
            string path = $"{dir}/{names[i]}.prefab";
            if (i > 0 && AssetDatabase.LoadAssetAtPath<GameObject>(path) != null)
                continue; // 새 후보는 없는 것만 (고친 프리팹 보존), 지금 모양은 늘 새로
            var root = new GameObject(names[i]);
            try
            {
                light.Clear();
                builds[i](root.transform);
                if (i > 0)
                {
                    var tint = root.AddComponent<FxTint>();
                    tint.color = SLOW_COLOR;
                    tint.lightParts = light.ToArray();
                }
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { Object.DestroyImmediate(root); }
        }
        AssetDatabase.SaveAssets();

        var cells = new string[9];
        cells[0] = hit;
        cells[1] = $"{dir}/{names[0]}.prefab";
        cells[2] = splashNow;
        cells[3] = splashBoom;
        cells[4] = splashWave;
        cells[5] = $"{dir}/{names[1]}.prefab";
        cells[6] = $"{dir}/{names[2]}.prefab";
        cells[7] = $"{dir}/{names[3]}.prefab";
        cells[8] = "";
        SetupEffectMaker(cells, review: "Orbit");
        Debug.Log($"[CommonFxBuilder] 도나 확인 → 1 적중 파편 · 2 둔화(지금) · 3 돌다다 스플래시(지금) · 4 폭발형 · 5 파동형 · 6~8 둔화 새 후보 ({dir})");
    }

    // (2026-12-09 사용자 확정) 모든 둔화 표시 = Slow_6 아래 꺾쇠 + 발밑은 Slow_8의 작은 소용돌이(천천히) → Resources/Effect/SlowDisplay
    //   SlowFeetView(effectKey "Slow")가 이 프리팹을 발밑에 붙여 씀. 원점 = 발밑, 크기 = 게임 적 기준(일반 적 몸 높이 약 1)
    const string SLOW_DISPLAY_RES = "Assets/Resources/Effect/SlowDisplay.prefab";

    [MenuItem("Tools/Effect/Minion Review/5 도나 (Orbit) - Apply 둔화 표시 = Slow_6 + 8 소용돌이")]
    public static void ApplySlowDisplay()
    {
        Prepare(SET3);
        var root = new GameObject("SlowDisplay");
        try
        {
            light.Clear();
            var floor = new GameObject("Floor").transform;
            floor.SetParent(root.transform, false);
            floor.localScale = new Vector3(1f, 0.38f, 1f);
            Part(floor, "Spiral", spiral, W, 0.75f, BACK, 0, scale: 0.8f, spin: -60f); // 천천히 도는 작은 소용돌이 (지름 0.8)
            var ps = NewParticles(root.transform, "Arrows", chevron, true);
            var m = ps.main;
            m.startLifetime = 0.8f;
            m.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.2f);
            m.startRotation = Mathf.PI; // 꺾쇠를 아래로
            var em = ps.emission;
            em.rateOverTime = 4f;
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Circle;
            sh.radius = 0.45f;
            sh.radiusThickness = 0f;
            sh.position = new Vector3(0f, 0.7f, 0f);
            sh.scale = new Vector3(1f, 0.3f, 1f);
            RiseVel(ps, -0.7f, -0.45f);
            var tint = root.AddComponent<FxTint>();
            tint.color = SLOW_COLOR;
            tint.lightParts = light.ToArray();
            PrefabUtility.SaveAsPrefabAsset(root, SLOW_DISPLAY_RES);
        }
        finally { Object.DestroyImmediate(root); }
        AssetDatabase.SaveAssets();
        Debug.Log($"[CommonFxBuilder] 둔화 표시 → {SLOW_DISPLAY_RES} (모양·크기·색은 프리팹에서)");
    }

    static readonly Color ORBIT_COLOR = new Color(0.8f, 0.6f, 1f, 1f);
    static readonly Color SLOW_COLOR = new Color(1f, 0.85f, 0.25f, 1f); // SlowFeetView.COLOR

    // 프리팹 복사 + 루트 크기 + FxTint 색 (늘 새로)
    static string TintedCopy(string src, string dst, float scale, Color color)
    {
        ScaledCopy(src, dst, scale);
        var root = PrefabUtility.LoadPrefabContents(dst);
        try
        {
            var tint = root.GetComponent<FxTint>();
            if (tint != null)
                tint.color = color;
            PrefabUtility.SaveAsPrefabAsset(root, dst);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        return dst;
    }

    static Transform EnemyFeet(Transform r)
    {
        var feet = new GameObject("Feet").transform;
        feet.SetParent(r, false);
        feet.localPosition = new Vector3(0f, ENEMY_FEET_Y, 0f);
        return feet;
    }

    // 2 지금: 발밑에 노란 소용돌이(Icons/Stat/Stun)를 눕혀 빙글빙글 (SlowFeetView 값: 지름 0.8, 초당 240°, 세로 0.38)
    static void Slow2(Transform r)
    {
        var feet = EnemyFeet(r);
        feet.localScale = new Vector3(1f, 0.38f, 1f);
        var sp = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Resources/Icons/Stat/Stun.png");
        var sr = Part(feet, "Spiral", sp, new Color(1f, 0.85f, 0.25f), 0.9f, BACK, 1, spin: -240f);
        float size = sp != null ? Mathf.Max(sp.bounds.size.x, sp.bounds.size.y) : 1f;
        sr.transform.localScale = Vector3.one * (0.8f / Mathf.Max(0.01f, size));
    }

    // 6 DownArrows: 머리 위·몸 둘레에서 아래 화살표(꺾쇠)가 천천히 떨어지며 사라짐 = "느려짐" + 발밑 옅은 고리
    static void Slow6(Transform r)
    {
        var feet = EnemyFeet(r);
        feet.localScale = new Vector3(1f, 0.35f, 1f);
        Part(feet, "Ring", softRing, W, 0.7f, BACK, 1, scale: 0.75f, alphaPulse: 0.2f, speed: 3f);
        var ps = NewParticles(r, "Arrows", chevron, true);
        var m = ps.main;
        m.startLifetime = 0.8f;
        m.startSize = new ParticleSystem.MinMaxCurve(0.09f, 0.13f);
        m.startRotation = Mathf.PI; // 꺾쇠를 아래로
        var em = ps.emission;
        em.rateOverTime = 4f;
        var sh = ps.shape;
        sh.shapeType = ParticleSystemShapeType.Circle;
        sh.radius = 0.28f;
        sh.radiusThickness = 0f;
        sh.position = new Vector3(0f, 0.25f, 0f);
        sh.scale = new Vector3(1f, 0.3f, 1f);
        RiseVel(ps, -0.45f, -0.3f);
    }

    // 7 HeavyRing: 발밑 고리가 안쪽으로 조여들며 반복(무거워짐) + 흙먼지가 옆으로 살짝
    static void Slow7(Transform r)
    {
        var feet = EnemyFeet(r);
        feet.localScale = new Vector3(1f, 0.35f, 1f);
        Part(feet, "Base", softRing, W, 0.8f, BACK, 1, scale: 0.7f);
        var ps = NewParticles(feet, "Squeeze", softRing, true);
        var m = ps.main;
        m.startLifetime = 0.7f;
        m.startSize = 1.1f;
        var em = ps.emission;
        em.rateOverTime = 1.6f;
        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 1f), new Keyframe(1, 0.6f)));
        ps.GetComponent<ParticleSystemRenderer>().sortingLayerName = BACK;
        ps.GetComponent<ParticleSystemRenderer>().renderMode = ParticleSystemRenderMode.HorizontalBillboard;
        var dust = NewParticles(r, "Dust", puff, true);
        var dm = dust.main;
        dm.startLifetime = 0.5f;
        dm.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.1f);
        dm.startColor = new Color(1f, 1f, 1f, 0.4f);
        var de = dust.emission;
        de.rateOverTime = 5f;
        var ds = dust.shape;
        ds.shapeType = ParticleSystemShapeType.Circle;
        ds.radius = 0.3f;
        ds.radiusThickness = 0f;
        ds.position = new Vector3(0f, ENEMY_FEET_Y, 0f);
        ds.scale = new Vector3(1f, 0.3f, 1f);
    }

    // 8 Drag: 몸 뒤로 끈적한 잔상 줄이 늘어짐(끌려가는 느낌) + 발밑 작은 소용돌이
    static void Slow8(Transform r)
    {
        var ps = NewParticles(r, "Drag", dot, true);
        var m = ps.main;
        m.startLifetime = 0.45f;
        m.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.08f);
        var em = ps.emission;
        em.rateOverTime = 14f;
        var sh = ps.shape;
        sh.shapeType = ParticleSystemShapeType.Circle;
        sh.radius = 0.25f;
        sh.scale = new Vector3(0.5f, 1f, 1f);
        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.World;
        vel.x = new ParticleSystem.MinMaxCurve(-0.25f, -0.1f);
        vel.y = new ParticleSystem.MinMaxCurve(-0.2f, -0.1f);
        vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
        var rend = ps.GetComponent<ParticleSystemRenderer>();
        rend.renderMode = ParticleSystemRenderMode.Stretch;
        rend.velocityScale = 0.6f;
        rend.lengthScale = 2f;
        var feet = EnemyFeet(r);
        feet.localScale = new Vector3(1f, 0.38f, 1f);
        Part(feet, "Spiral", spiral, W, 0.7f, BACK, 1, scale: 0.5f, spin: -180f);
    }
    #endregion

    #region 6 처럴 (Iron)
    // 6 처럴(Iron, 빛의 저격수): 칸 1 = 지금 적중(HitSpark 0.9 공격 타입 색 55% + HitGlow 흰빛 노랑, 탄) · 2 = HitSpark만 · 3 = HitGlow만
    //   4 = 강적 치명타 폭발(파동형 공용, 반경 1.5, 흰빛 노랑 — 확정) · 5~7 = 적중 새 후보(빛 저격 느낌, 탄)
    [MenuItem("Tools/Effect/Minion Review/6 처럴 (Iron)")]
    public static void ReviewIron()
    {
        Prepare(SET3);
        string dir = $"{REVIEW_DIR}/Iron";
        Directory.CreateDirectory(dir);
        AssetDatabase.Refresh();

        var md = AssetDatabase.LoadAssetAtPath<ScriptableObject>("Assets/AddressableResources/MinionData/Data/Iron.asset") as MinionData;
        Color typeColor = Color.white;
        if (md != null)
            ColorUtility.TryParseHtmlString(MinionOfferCardInfo.GetAttackTypeColor(md.attackType), out typeColor);

        // 1 지금: 게임 EnemyHitFx SparkLight와 같게 (스파크 0.9 + 공격 타입 색 55%, 빛 = GLOW_COLOR 100%)
        string current = $"{dir}/Hit_1_Current.prefab";
        var cur = new GameObject("Hit_1_Current");
        try
        {
            var sp = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/Effect/HitSpark.prefab"), cur.transform);
            sp.transform.localPosition = Vector3.zero;
            sp.transform.localScale *= EnemyHitFx.SPARK_SCALE;
            TintParticles(sp, typeColor, EnemyHitFx.TINT_AMOUNT);
            var gl = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/Effect/HitGlow.prefab"), cur.transform);
            gl.transform.localPosition = Vector3.zero;
            gl.transform.localScale *= EnemyHitFx.GLOW_SCALE;
            TintParticles(gl, EnemyHitFx.GLOW_COLOR, 1f);
            PrefabUtility.SaveAsPrefabAsset(cur, current);
        }
        finally { Object.DestroyImmediate(cur); }


        string[] names = { "Hit_5_Beam", "Hit_6_Flare", "Hit_7_Halo" };
        System.Action<Transform>[] builds = { IronHit5, IronHit6, IronHit7 };
        for (int i = 0; i < names.Length; i++)
        {
            string path = $"{dir}/{names[i]}.prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) != null)
                continue;
            var root = new GameObject(names[i]);
            try
            {
                light.Clear();
                builds[i](root.transform);
                var tint = root.AddComponent<FxTint>();
                tint.color = new Color(1f, 0.95f, 0.7f, 1f);
                tint.lightParts = light.ToArray();
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { Object.DestroyImmediate(root); }
        }
        AssetDatabase.SaveAssets();

        // (2026-12-09 사용자 확정) 강적 치명타 폭발 = Hit_6_Flare → Resources/Effect/IronCritFlare (기본 1.5배 · 진화 2.5배)
        string crit = $"{dir}/{names[1]}.prefab";
        string critBase = ScaledCopy(crit, $"{dir}/Crit_Base.prefab", IronEvolution.CRIT_FX_SCALE);
        string critEvo = ScaledCopy(crit, $"{dir}/Crit_Evolved.prefab", IronEvolution.CRIT_FX_SCALE_EVOLVED);
        AssetDatabase.SaveAssets();
        var cells = new string[9];
        cells[0] = current;
        cells[1] = "Assets/Resources/Effect/HitSpark.prefab";
        cells[2] = "Assets/Resources/Effect/HitGlow.prefab";
        cells[3] = critBase;
        cells[4] = critEvo;
        for (int i = 5; i < 9; i++)
            cells[i] = "";
        SetupEffectMaker(cells, review: "Iron", bulletCells: new[] { 0, 1, 2, 3, 4 });
        Debug.Log($"[CommonFxBuilder] 처럴 확인 → 1 적중 지금 · 2 스파크 · 3 빛 · 4 강적 치명타 폭발(진화 전 2배) · 5 (진화 3배) ({dir})");
        CopyAsFxEffect(crit, "Assets/Resources/Effect/IronCritFlare.prefab", EffectType.IronCritFlare, fadeIn: 0f, fadeOut: 0.1f, hold: 0.3f);
    }

    static void TintParticles(GameObject go, Color tint, float amount)
    {
        foreach (var ps in go.GetComponentsInChildren<ParticleSystem>(true))
        {
            var main = ps.main;
            var g = main.startColor;
            if (g.mode == ParticleSystemGradientMode.Color)
                main.startColor = LerpKeepAlpha(g.color, tint, amount);
            else if (g.mode == ParticleSystemGradientMode.TwoColors)
                main.startColor = new ParticleSystem.MinMaxGradient(LerpKeepAlpha(g.colorMin, tint, amount), LerpKeepAlpha(g.colorMax, tint, amount));
        }
    }

    // 5 Beam: 맞은 자리에 가늘고 긴 빛 줄 두 개가 X로 번쩍 + 가운데 빛 (저격 꿰뚫림)
    static void IronHit5(Transform r)
    {
        var a = Burst(r, "LineA", softDisc, W, 1f, FRONT, 6, time: 0.18f, from: 0.2f, to: 1f, fade: 0.3f);
        a.transform.localScale = new Vector3(1f, 0.06f, 1f);
        a.transform.localRotation = Quaternion.Euler(0, 0, 20f);
        var b = Burst(r, "LineB", softDisc, W, 0.8f, FRONT, 6, time: 0.15f, from: 0.2f, to: 0.7f, fade: 0.3f);
        b.transform.localScale = new Vector3(0.7f, 0.05f, 1f);
        b.transform.localRotation = Quaternion.Euler(0, 0, -50f);
        light.Add(Burst(r, "Core", glow, W, 1f, FRONT, 7, time: 0.18f, from: 0.2f, to: 0.5f, fade: 0.2f).transform);
        Sparks(r, "Sparks", dot, 6, 2.5f, 0.05f, 0.18f, stretch: true);
    }

    // 6 Flare: 4갈래 별빛이 번쩍 커졌다 사라짐 + 작은 반짝이
    static void IronHit6(Transform r)
    {
        light.Add(Burst(r, "Star", spark, W, 1f, FRONT, 7, time: 0.2f, from: 0.2f, to: 0.75f, fade: 0.25f).transform);
        Burst(r, "Glow", glow, W, 0.6f, FRONT, 6, time: 0.22f, from: 0.3f, to: 0.6f, fade: 0.2f);
        Sparks(r, "Sparks", spark, 5, 1.8f, 0.08f, 0.22f);
    }

    // 7 Halo: 빛 고리가 빠르게 퍼지며 사라짐 + 가운데 빛
    static void IronHit7(Transform r)
    {
        Burst(r, "Ring", softRing, W, 1f, FRONT, 6, time: 0.22f, from: 0.15f, to: 0.6f, fade: 0.1f);
        light.Add(Burst(r, "Core", glow, W, 1f, FRONT, 7, time: 0.16f, from: 0.3f, to: 0.45f, fade: 0.2f).transform);
        Sparks(r, "Sparks", dot, 6, 2f, 0.05f, 0.2f, stretch: true);
    }
    #endregion

    #region 7 기니 (Bounce)
    // 7 기니(Bounce): 칸 1 = 지금 적중(공용 HitEffect + 물리 색 55%, 탄) · 2 = 치명타 작은 폭발(SmallExplosion, 탄) · 3 = 티기니 스킬 스플래시(파동형 초록 0.6 — 확정, 탄)
    //   4~6 = 적중 새 후보(통통 튀는 느낌, 탄) · 7 = 티기니 스킬 발동 지금(초록 원 2개 + Hit, 시전자) · 8~9 = 티기니 스킬 발동 중 표시 후보(시전자)
    [MenuItem("Tools/Effect/Minion Review/7 기니 (Bounce)")]
    public static void ReviewBounce()
    {
        Prepare(SET3);
        string dir = $"{REVIEW_DIR}/Bounce";
        Directory.CreateDirectory(dir);
        AssetDatabase.Refresh();

        ColorUtility.TryParseHtmlString(MinionOfferCardInfo.GetAttackTypeColor(AttackType.Physic), out Color physic);
        string current = $"{dir}/Hit_1_Current.prefab";
        AssetDatabase.DeleteAsset(current);
        AssetDatabase.CopyAsset("Assets/Resources/Effect/HitEffect.prefab", current);
        var cur = PrefabUtility.LoadPrefabContents(current);
        try
        {
            cur.transform.localPosition = Vector3.zero;
            TintParticles(cur, physic, EnemyHitFx.TINT_AMOUNT);
            PrefabUtility.SaveAsPrefabAsset(cur, current);
        }
        finally { PrefabUtility.UnloadPrefabContents(cur); }
        string wave = TintedCopy(WAVE_RES, $"{dir}/Skill_3_Wave.prefab", 0.6f, BOUNCE_COLOR);

        string[] names = { "Hit_4_Pop", "Hit_5_Boing", "Hit_6_Shell", "Cast_7_Current", "Run_8_SpeedLines", "Run_9_Rise" };
        System.Action<Transform>[] builds = { BounceHit4, BounceHit5, BounceHit6, BounceCast7, null, null };
        for (int i = 0; i < 4; i++)
        {
            string path = $"{dir}/{names[i]}.prefab";
            if (i < 3 && AssetDatabase.LoadAssetAtPath<GameObject>(path) != null)
                continue; // 새 후보는 없는 것만, 지금 모양(7)은 늘 새로
            var root = new GameObject(names[i]);
            try
            {
                light.Clear();
                builds[i](root.transform);
                var tint = root.AddComponent<FxTint>();
                tint.color = i < 3 ? new Color(1f, 0.75f, 0.35f, 1f) : BOUNCE_COLOR;
                tint.lightParts = light.ToArray();
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { Object.DestroyImmediate(root); }
        }
        string run8 = TintedCopy("Assets/Resources/Effect/RandomFrenzyEffect.prefab", $"{dir}/{names[4]}.prefab", 1f, BOUNCE_COLOR);
        string run9 = TintedCopy("Assets/Resources/Effect/AttackSpeedUpEffect.prefab", $"{dir}/{names[5]}.prefab", 1f, BOUNCE_COLOR);
        AssetDatabase.SaveAssets();

        var cells = new string[9];
        cells[0] = current;
        cells[1] = "Assets/Resources/Effect/SmallExplosion.prefab";
        cells[2] = wave;
        for (int i = 0; i < 4; i++)
            cells[3 + i] = $"{dir}/{names[i]}.prefab";
        cells[7] = run8;
        cells[8] = run9;
        SetupEffectMaker(cells, review: "Bounce", casterCells: new[] { 6, 7, 8 }, bulletCells: new[] { 0, 1, 2, 3, 4, 5 });
        Debug.Log($"[CommonFxBuilder] 기니 확인 → 1 적중 지금 · 2 치명타 폭발 · 3 티기니 스플래시 · 4~6 적중 새 후보 · 7 스킬 발동 지금 · 8~9 발동 중 후보 ({dir})");
    }

    // (2026-12-09 사용자 확정) 기니 적중 = 아주 작은 흰 고리 하나(파동 느낌) → Resources/Effect/BounceHit
    //   티기니 스킬 발동 중 = Run_8_SpeedLines(초록) → Resources/Effect/BounceFrenzyEffect, 발동 원 연출 없음
    [MenuItem("Tools/Effect/Minion Review/7 기니 (Bounce) - Apply 적중 흰 고리 · 발동 중 = 8")]
    public static void ApplyBounce()
    {
        Prepare(SET3);
        string dir = $"{REVIEW_DIR}/Bounce";
        string ring = $"{dir}/Hit_Ring.prefab";
        if (AssetDatabase.LoadAssetAtPath<GameObject>(ring) == null) // 고친 프리팹 보존 (없을 때만 만듦)
        {
            var root = new GameObject("Hit_Ring");
            try
            {
                Burst(root.transform, "Ring", softRing, W, 1f, FRONT, 6, time: 0.22f, from: 0.08f, to: 0.4f, fade: 0.15f);
                var tint = root.AddComponent<FxTint>();
                tint.color = W;
                PrefabUtility.SaveAsPrefabAsset(root, ring);
            }
            finally { Object.DestroyImmediate(root); }
        }
        CopyAsFxEffect(ring, "Assets/Resources/Effect/BounceHit.prefab", EffectType.BounceHit, fadeIn: 0f, fadeOut: 0.05f, hold: 0.22f);
        CopyAsFxEffect($"{dir}/Run_8_SpeedLines.prefab", "Assets/Resources/Effect/BounceFrenzyEffect.prefab", EffectType.BounceFrenzy, fadeIn: 0.15f, fadeOut: 0.25f);
        // 확인용: 첫 타격 = 흰 고리 + 초록 고리(1.5배) — 게임은 BounceMinion.FirstHitRing이 초록 고리를 더 띄움
        string first = $"{dir}/Hit_First_WhiteGreen.prefab";
        var fr = new GameObject("Hit_First_WhiteGreen");
        try
        {
            var hitPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/Effect/BounceHit.prefab");
            PrefabUtility.InstantiatePrefab(hitPrefab, fr.transform);
            var g = (GameObject)PrefabUtility.InstantiatePrefab(hitPrefab, fr.transform);
            g.name = "GreenRing";
            g.transform.localScale = Vector3.one * BounceMinion.FIRST_HIT_RING_SCALE;
            g.GetComponent<FxTint>().color = BounceMinion.FIRST_HIT_RING_COLOR;
            PrefabUtility.SaveAsPrefabAsset(fr, first);
        }
        finally { Object.DestroyImmediate(fr); }
        AssetDatabase.SaveAssets();
        var cells = new string[9];
        cells[0] = first;
        cells[1] = "Assets/Resources/Effect/BounceHit.prefab";
        cells[2] = $"{dir}/Skill_3_Wave.prefab";
        cells[3] = "Assets/Resources/Effect/BounceFrenzyEffect.prefab";
        for (int i = 4; i < 9; i++)
            cells[i] = "";
        SetupEffectMaker(cells, review: "Bounce", casterCells: new[] { 3 }, bulletCells: new[] { 0, 1, 2 });
    }

    static readonly Color BOUNCE_COLOR = new Color(0.5f, 1f, 0.55f, 1f); // BounceEvolution.SkillColor

    // 4 Pop: 만화 같은 뾰족 별이 '퐁' 커졌다 사라짐 + 둥근 연기 퍼프 3개
    static void BounceHit4(Transform r)
    {
        light.Add(Burst(r, "Star", burst8, W, 1f, FRONT, 6, time: 0.18f, from: 0.2f, to: 0.55f, fade: 0.35f).transform);
        Puffs(r, "Puffs", puff, 4, 1.2f, 0.12f, 0.3f);
    }

    // 5 Boing: 납작한 고리가 통 튀듯 커졌다 사라짐 + 작은 반짝이
    static void BounceHit5(Transform r)
    {
        var ring = Burst(r, "Ring", softRing, W, 1f, FRONT, 6, time: 0.2f, from: 0.1f, to: 0.55f, fade: 0.2f);
        ring.transform.localScale = new Vector3(1f, 0.6f, 1f);
        light.Add(Burst(r, "Core", glow, W, 0.8f, FRONT, 7, time: 0.14f, from: 0.3f, to: 0.4f, fade: 0.2f).transform);
        Sparks(r, "Sparks", spark, 4, 1.5f, 0.08f, 0.22f);
    }

    // 6 Shell: 껍질 조각(둥근 점)이 위로 튀었다 떨어짐 + 가운데 빛
    static void BounceHit6(Transform r)
    {
        light.Add(Burst(r, "Core", glow, W, 0.9f, FRONT, 7, time: 0.15f, from: 0.3f, to: 0.5f, fade: 0.2f).transform);
        Droplets(r, "Shell", dot, 6, 1.8f, 0.07f, 0.4f);
    }

    // 7 지금: ActiveSkillEvolution.PlayCastEffect = 초록 원 2개(반경 0.7·1.3) + Hit (코드로 그리는 것을 본뜸)
    static void BounceCast7(Transform r)
    {
        Burst(r, "Ring1", softRing, W, 1f, FRONT, 5, time: 0.3f, from: 1.2f, to: 1.4f, fade: 0.2f);
        Burst(r, "Ring2", softRing, W, 0.8f, FRONT, 5, time: 0.5f, from: 2.4f, to: 2.6f, fade: 0.2f);
        var hit = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/Effect/HitEffect.prefab"), r);
        hit.transform.localPosition = Vector3.zero;
    }
    #endregion

    #region 8 깨모 (Pierce)
    // 8 깨모(Pierce): 칸 1 = 지금 적중(파편 StoneBreak 0.45, 탄) · 2 = 출혈 표시 지금(StatusEffect.prefab Bleed, 적)
    //   3 = 깨두 화면 끝 반사 지금(공용 Hit) · 5~6 = 반사 새 후보(흰 고리 BounceHit · HitSpark)
    //   4 = 깨두 스킬 발동 지금(하늘색 원 2개 + Hit, 시전자) · 7~8 = 발동 새 후보(파동형 하늘색 0.5 · 4갈래 별빛 하늘색, 시전자)
    [MenuItem("Tools/Effect/Minion Review/8 깨모 (Pierce)")]
    public static void ReviewPierce()
    {
        Prepare(SET3);
        string dir = $"{REVIEW_DIR}/Pierce";
        Directory.CreateDirectory(dir);
        AssetDatabase.Refresh();

        string hit = ScaledCopy("Assets/Resources/Effect/StoneBreak.prefab", $"{dir}/Hit_1_Debris.prefab", 0.45f);
        string bleed = $"{dir}/Bleed_2_Current.prefab";
        CopyStatusView("Bleed", bleed);
        string cast = $"{dir}/Cast_4_Current.prefab";
        var root = new GameObject("Cast_4_Current");
        try
        {
            light.Clear();
            BounceCast7(root.transform); // 같은 공용 발동 연출 (원 2개 + Hit)
            root.AddComponent<FxTint>().color = PIERCE_COLOR;
            PrefabUtility.SaveAsPrefabAsset(root, cast);
        }
        finally { Object.DestroyImmediate(root); }
        string wave = TintedCopy(WAVE_RES, $"{dir}/Cast_7_Wave.prefab", 0.5f, PIERCE_COLOR);
        string flare = TintedCopy($"{REVIEW_DIR}/Iron/Hit_6_Flare.prefab", $"{dir}/Cast_8_Flare.prefab", 1.5f, PIERCE_COLOR);
        AssetDatabase.SaveAssets();

        var cells = new string[9];
        cells[0] = hit;
        cells[1] = bleed;
        cells[2] = "Assets/Resources/Effect/HitEffect.prefab";
        cells[3] = cast;
        cells[4] = "Assets/Resources/Effect/BounceHit.prefab";
        cells[5] = "Assets/Resources/Effect/HitSpark.prefab";
        cells[6] = wave;
        cells[7] = flare;
        cells[8] = "";
        SetupEffectMaker(cells, review: "Pierce", casterCells: new[] { 3, 6, 7 }, bulletCells: new[] { 0 });
        Debug.Log($"[CommonFxBuilder] 깨모 확인 → 1 적중 · 2 출혈 · 3 화면 반사 지금 · 4 스킬 발동 지금 · 5~6 반사 후보 · 7~8 발동 후보 ({dir})");
    }

    static readonly Color PIERCE_COLOR = new Color(0.75f, 0.95f, 1f, 1f); // PierceEvolution.SkillColor
    #endregion

    #region 9 묵천 (Thunder)
    // 9 묵천(Thunder): 칸 1 = 기본 공격 낙뢰 지금(파란 번개 ThunderBlue 1.05 + 폭발형 공용 파랑 0.4) · 2 = 낙뢰에 맞은 적마다 파란 번개(1.05)
    //   3 = 맞은 적 공용 적중(HitEffect 마법 색 55%) · 4 = 기본 스킬 번개(ThunderBlue 0.7) · 5 = 묵묵천천 구름 번개(ThunderBlue + 폭발형 파랑 0.7) · 6 = 스턴 표시(CommonStun)
    [MenuItem("Tools/Effect/Minion Review/9 묵천 (Thunder)")]
    public static void ReviewThunder()
    {
        Prepare(SET3);
        string dir = $"{REVIEW_DIR}/Thunder";
        Directory.CreateDirectory(dir);
        AssetDatabase.Refresh();
        const string BLUE = "Assets/Resources/Effect/ThunderBlue.prefab";

        string strike = Combo($"{dir}/Attack_1_Current.prefab", (BLUE, 1.05f, null), (SPLASH_RES, ThunderBulletObject.SPLASH_FX_SCALE, ThunderBulletObject.SPLASH_FX_COLOR));
        string each = Combo($"{dir}/Attack_2_EachHit.prefab", (BLUE, 1.05f, null));
        ColorUtility.TryParseHtmlString(MinionOfferCardInfo.GetAttackTypeColor(AttackType.Magic), out Color magic);
        string hit = $"{dir}/Hit_3_Common.prefab";
        AssetDatabase.DeleteAsset(hit);
        AssetDatabase.CopyAsset("Assets/Resources/Effect/HitEffect.prefab", hit);
        var h = PrefabUtility.LoadPrefabContents(hit);
        try
        {
            h.transform.localPosition = Vector3.zero;
            TintParticles(h, magic, EnemyHitFx.TINT_AMOUNT);
            PrefabUtility.SaveAsPrefabAsset(h, hit);
        }
        finally { PrefabUtility.UnloadPrefabContents(h); }
        string skill = Combo($"{dir}/Skill_4_Current.prefab", (BLUE, 0.7f, null));
        string cloud = Combo($"{dir}/Evolved_5_Cloud.prefab", (BLUE, 1f, null), (SPLASH_RES, 0.7f, ThunderBulletObject.SPLASH_FX_COLOR));
        AssetDatabase.SaveAssets();

        var cells = new string[9];
        cells[0] = strike;
        cells[1] = each;
        cells[2] = hit;
        cells[3] = skill;
        cells[4] = cloud;
        cells[5] = STUN_RES;
        cells[6] = cells[7] = cells[8] = "";
        SetupEffectMaker(cells, review: "Thunder");
        Debug.Log($"[CommonFxBuilder] 묵천 확인 → 1 낙뢰 지금 · 2 맞은 적마다 번개 · 3 공용 적중 · 4 기본 스킬 번개 · 5 묵묵천천 구름 번개 · 6 스턴 ({dir})");
    }

    // 여러 이펙트를 한 프리팹으로 묶음 (각각 크기 · FxTint 색, 늘 새로) — 게임에서 같은 자리에 같이 나오는 것 확인용
    static string Combo(string dst, params (string path, float scale, Color? color)[] parts)
    {
        var root = new GameObject(Path.GetFileNameWithoutExtension(dst));
        try
        {
            foreach (var p in parts)
            {
                var src = AssetDatabase.LoadAssetAtPath<GameObject>(p.path);
                if (src == null)
                    continue;
                var go = (GameObject)PrefabUtility.InstantiatePrefab(src, root.transform);
                go.transform.localPosition = Vector3.zero;
                go.transform.localScale = src.transform.localScale * p.scale;
                foreach (var ps in go.GetComponentsInChildren<ParticleSystem>(true))
                {
                    var main = ps.main;
                    main.scalingMode = ParticleSystemScalingMode.Hierarchy;
                }
                if (p.color.HasValue && go.TryGetComponent(out FxTint tint))
                    tint.color = p.color.Value;
            }
            PrefabUtility.SaveAsPrefabAsset(root, dst);
        }
        finally { Object.DestroyImmediate(root); }
        return dst;
    }
    #endregion

    #region 10 발비 (Mine)
    // 10 발비(Mine): 칸 1 = 지뢰 폭발 지금(SmallExplosion) · 2~4 = 지뢰 폭발 후보(폭발형 공용 기본 색 0.8 · 파동형 진동 초록 0.8 · 연기 고리 폭발 Set2 4 0.8)
    //   5 = 발비마 굴러가는 폭탄 폭발(폭발형 공용 기본 색 1 — 확정) · 6 = 발비마 폭탄 나타남 지금(주황 원 0.7)
    [MenuItem("Tools/Effect/Minion Review/10 발비 (Mine)")]
    public static void ReviewMine()
    {
        Prepare(SET3);
        string dir = $"{REVIEW_DIR}/Mine";
        Directory.CreateDirectory(dir);
        AssetDatabase.Refresh();
        ColorUtility.TryParseHtmlString(MinionOfferCardInfo.GetAttackTypeColor(AttackType.Vibration), out Color vib);

        string boom = Combo($"{dir}/Mine_2_Splash.prefab", (SPLASH_RES, 0.8f, null));
        string wave = Combo($"{dir}/Mine_3_Wave.prefab", (WAVE_RES, 0.8f, vib));
        string smoke = Combo($"{dir}/Mine_4_Smoke.prefab", (PathOf(SET2, "Explosion_4_Smoke"), 0.8f, null));
        string roll = Combo($"{dir}/Evolved_5_RollBoom.prefab", (SPLASH_RES, 1f, null));
        string appear = $"{dir}/Evolved_6_Appear.prefab";
        var root = new GameObject("Evolved_6_Appear");
        try
        {
            Burst(root.transform, "Ring", softRing, W, 1f, FRONT, 5, time: 0.4f, from: 1.2f, to: 1.4f, fade: 0.2f); // PlayRing(0.7, 0.4초)
            root.AddComponent<FxTint>().color = new Color(1f, 0.55f, 0.2f, 1f);
            PrefabUtility.SaveAsPrefabAsset(root, appear);
        }
        finally { Object.DestroyImmediate(root); }
        AssetDatabase.SaveAssets();

        var cells = new string[9];
        cells[0] = "Assets/Resources/Effect/SmallExplosion.prefab";
        cells[1] = boom;
        cells[2] = wave;
        cells[3] = smoke;
        cells[4] = roll;
        cells[5] = appear;
        cells[6] = cells[7] = cells[8] = "";
        SetupEffectMaker(cells, review: "Mine");
        Debug.Log($"[CommonFxBuilder] 발비 확인 → 1 지뢰 폭발 지금 · 2~4 후보 · 5 발비마 폭탄 폭발 · 6 폭탄 나타남 ({dir})");
    }
    #endregion

    #region 11 할키 (Berserker)
    // 11 할키(Berserker): 칸 1 = 기본 공격 할퀴기 지금(ClawEffect) · 2 = 출혈 표시 지금
    //   지금 광분 스킬(작은 할퀴기 연타)·할키니 발동(마구 할퀴기)은 코드로 그리는 선(HeroSkillVisual.PlayClaw)이라 칸에 못 넣음
    //   (2026-12-09 확정) 3 = 광분 스킬(할퀴기 8개 × 2번) · 4 = 할키니 발동(크게·많이 2초 동안) — FxClawSequence가 게임과 같은 타이밍으로 띄움 (시전자)
    [MenuItem("Tools/Effect/Minion Review/11 할키 (Berserker)")]
    public static void ReviewBerserker()
    {
        Prepare(SET3);
        string dir = $"{REVIEW_DIR}/Berserker";
        Directory.CreateDirectory(dir);
        AssetDatabase.Refresh();
        const string CLAW = "Assets/Resources/Effect/ClawEffect.prefab";

        string bleed = $"{dir}/Bleed_2_Current.prefab";
        CopyStatusView("Bleed", bleed);
        // (2026-12-09) 게임과 같은 타이밍: 광분 = 8개 × 2번(0.2초) · 할키니 = 발동 시간 내내 0.12초마다 4개 (FxClawSequence, 값 = 게임 상수)
        string skillA = ClawSeq($"{dir}/Skill_3_Rage.prefab", CLAW, BerserkerMinion.CLAW_BURST_COUNT, BerserkerMinion.CLAW_BURST_RADIUS, BerserkerMinion.CLAW_BURST_SCALE, BerserkerMinion.SKILL_FX_GAP, 2, 0f);
        string skillB = ClawSeq($"{dir}/Skill_4_EvolvedFrenzy.prefab", CLAW, BerserkerEvolution.FRENZY_COUNT, BERSERKER_RANGE * 0.9f, BerserkerEvolution.FRENZY_SCALE, BerserkerEvolution.FRENZY_INTERVAL, 0, 2f);
        AssetDatabase.SaveAssets();
        var cells = new string[9];
        cells[0] = CLAW;
        cells[1] = bleed;
        cells[2] = skillA;
        cells[3] = skillB;
        cells[4] = cells[5] = cells[6] = cells[7] = cells[8] = "";
        SetupEffectMaker(cells, review: "Berserker", casterCells: new[] { 2, 3 });
        SetInterval(2.6f, 2.5f); // 할키니 2초 연출이 다 보이게
        Debug.Log($"[CommonFxBuilder] 할키 확인 → 1 기본 할퀴기 · 2 출혈 · 3 광분 스킬 · 4 할키니 발동 ({dir})");
    }

    const float BERSERKER_RANGE = 1.8f; // MinionData.csv Berserker AttackRange (할키니 연출 반경 = 공격 범위 × 0.9)

    static string ClawSeq(string dst, string clawPath, int count, float radius, float scale, float interval, int repeat, float duration)
    {
        var root = new GameObject(Path.GetFileNameWithoutExtension(dst));
        try
        {
            var seq = root.AddComponent<FxClawSequence>();
            seq.clawPrefab = AssetDatabase.LoadAssetAtPath<ClawEffect>(clawPath);
            seq.count = count;
            seq.radius = radius;
            seq.scale = scale;
            seq.interval = interval;
            seq.repeat = repeat;
            seq.duration = duration;
            PrefabUtility.SaveAsPrefabAsset(root, dst);
        }
        finally { Object.DestroyImmediate(root); }
        return dst;
    }

    // EffectMaker 반복 간격·최대 유지 시간 (SetupEffectMaker 뒤에)
    static void SetInterval(float interval, float maxLife)
    {
        System.Type type = System.Type.GetType("EffectMaker.EffectMakerSettings, Slime.EffectMaker");
        if (type == null)
            return;
        object s = type.GetMethod("Load").Invoke(null, null);
        type.GetField("interval").SetValue(s, interval);
        type.GetField("maxLife").SetValue(s, maxLife);
        type.GetMethod("Save").Invoke(s, null);
    }

    // 할퀴기 count개를 반경 radius 안 아무 곳·아무 방향으로 겹친 프리팹 (늘 새로, seed 고정)
    static string Claws(string dst, string clawPath, int count, float radius, float scale, int seed)
    {
        var src = AssetDatabase.LoadAssetAtPath<GameObject>(clawPath);
        var root = new GameObject(Path.GetFileNameWithoutExtension(dst));
        var rnd = new System.Random(seed);
        try
        {
            for (int i = 0; i < count && src != null; i++)
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(src, root.transform);
                float a = (float)rnd.NextDouble() * Mathf.PI * 2f;
                float d = Mathf.Sqrt((float)rnd.NextDouble()) * radius;
                go.transform.localPosition = new Vector3(Mathf.Cos(a) * d, Mathf.Sin(a) * d, 0f);
                go.transform.localRotation = Quaternion.Euler(0f, 0f, (float)rnd.NextDouble() * 360f);
                go.transform.localScale = src.transform.localScale * scale;
            }
            PrefabUtility.SaveAsPrefabAsset(root, dst);
        }
        finally { Object.DestroyImmediate(root); }
        return dst;
    }
    #endregion

    #region 12 쏘나 (Mortar)
    // 12 쏘나(Mortar): 칸 1 = 착탄 폭발 지금(MortarExplosion) · 2 = 맞은 적 공용 적중(HitEffect 물리 색 55%)
    //   3~5 = 착탄 폭발 후보(폭발형 공용 기본 색 0.8 · 작은 폭발 SmallExplosion · 연기 고리 Set2 4 0.8)
    //   6 = 쏘다 폭탄 떨어질 자리 경고 지금(범위 원 CommonRange 주황, 반경 = Lv.5 폭발 범위 2.9)
    [MenuItem("Tools/Effect/Minion Review/12 쏘나 (Mortar)")]
    public static void ReviewMortar()
    {
        Prepare(SET3);
        string dir = $"{REVIEW_DIR}/Mortar";
        Directory.CreateDirectory(dir);
        AssetDatabase.Refresh();
        ColorUtility.TryParseHtmlString(MinionOfferCardInfo.GetAttackTypeColor(AttackType.Physic), out Color physic);

        string hit = $"{dir}/Hit_2_Common.prefab";
        AssetDatabase.DeleteAsset(hit);
        AssetDatabase.CopyAsset("Assets/Resources/Effect/HitEffect.prefab", hit);
        var h = PrefabUtility.LoadPrefabContents(hit);
        try
        {
            h.transform.localPosition = Vector3.zero;
            TintParticles(h, physic, EnemyHitFx.TINT_AMOUNT);
            PrefabUtility.SaveAsPrefabAsset(h, hit);
        }
        finally { PrefabUtility.UnloadPrefabContents(h); }
        string boom = Combo($"{dir}/Boom_3_Splash.prefab", (SPLASH_RES, 0.8f, null));
        string small = Combo($"{dir}/Boom_4_Small.prefab", ("Assets/Resources/Effect/SmallExplosion.prefab", 1f, null));
        string smoke = Combo($"{dir}/Boom_5_Smoke.prefab", (PathOf(SET2, "Explosion_4_Smoke"), 0.8f, null));
        // (2026-12-09 사용자) 경고 = 용사 위치 지정 스킬 조준 원과 같은 모양 (HeroSkillVisual.PlayAimRing: 선 0.06 · 투명도 0.8, 쏘다 주황), 반경 = Lv.5 폭발 범위 2.9
        string warn = $"{dir}/Evolved_6_Warning.prefab";
        var wr = new GameObject("Evolved_6_Warning");
        try
        {
            var lr = wr.AddComponent<LineRenderer>();
            lr.sharedMaterial = mat;
            lr.useWorldSpace = false;
            lr.loop = true;
            lr.widthMultiplier = HeroSkillVisual.AIM_RING_WIDTH;
            var c = new Color(1f, 0.6f, 0.25f, HeroSkillVisual.AIM_RING_ALPHA);
            lr.startColor = lr.endColor = c;
            lr.sortingLayerName = FRONT;
            const int SEG = 40;
            lr.positionCount = SEG;
            for (int i = 0; i < SEG; i++)
            {
                float a2 = i * Mathf.PI * 2f / SEG;
                lr.SetPosition(i, new Vector3(Mathf.Cos(a2), Mathf.Sin(a2), 0f) * 2.9f);
            }
            PrefabUtility.SaveAsPrefabAsset(wr, warn);
        }
        finally { Object.DestroyImmediate(wr); }
        AssetDatabase.SaveAssets();

        var cells = new string[9];
        cells[0] = "Assets/Resources/Effect/MortarExplosion.prefab";
        cells[1] = hit;
        cells[2] = boom;
        cells[3] = small;
        cells[4] = smoke;
        cells[5] = warn;
        cells[6] = cells[7] = cells[8] = "";
        SetupEffectMaker(cells, review: "Mortar");
        Debug.Log($"[CommonFxBuilder] 쏘나 확인 → 1 착탄 폭발 지금 · 2 공용 적중 · 3~5 착탄 후보 · 6 쏘다 폭탄 경고 원 ({dir})");
    }
    #endregion

    #region 13 토리 (Tory)
    // 13 토리(Tory): 칸 1 = 지금 적중(공용 HitEffect 마법 색 55%, 탄) · 2 = 적중 후보(HitEffect 초록) · 3 = 적중 후보(씨앗 톡: 초록 알갱이 + 작은 퍼프, 탄)
    //   4 = 속박 표시 지금(RootVineEffect, 적) · 5 = 트리 스킬 발동 지금(초록 원 2개 + Hit, 시전자) · 6 = 발동 후보(파동형 초록 0.6, 시전자)
    //   트리 덩굴 길 그림은 InGame 씬 ToryVine(템플릿)이라 칸에 없음
    [MenuItem("Tools/Effect/Minion Review/13 토리 (Tory)")]
    public static void ReviewTory()
    {
        Prepare(SET3);
        string dir = $"{REVIEW_DIR}/Tory";
        Directory.CreateDirectory(dir);
        AssetDatabase.Refresh();
        ColorUtility.TryParseHtmlString(MinionOfferCardInfo.GetAttackTypeColor(AttackType.Magic), out Color magic);

        string hit = HitCopy($"{dir}/Hit_1_Current.prefab", magic, EnemyHitFx.TINT_AMOUNT);
        string hitGreen = HitCopy($"{dir}/Hit_2_Green.prefab", TORY_COLOR, 0.8f);
        string seed = $"{dir}/Hit_3_Seed.prefab";
        if (AssetDatabase.LoadAssetAtPath<GameObject>(seed) == null)
        {
            var root = new GameObject("Hit_3_Seed");
            try
            {
                light.Clear();
                light.Add(Burst(root.transform, "Core", glow, W, 0.8f, FRONT, 7, time: 0.15f, from: 0.3f, to: 0.45f, fade: 0.2f).transform);
                Droplets(root.transform, "Seeds", dot, 6, 1.6f, 0.06f, 0.35f);
                Puffs(root.transform, "Puffs", puff, 3, 0.8f, 0.1f, 0.3f);
                var tint = root.AddComponent<FxTint>();
                tint.color = TORY_COLOR;
                tint.lightParts = light.ToArray();
                PrefabUtility.SaveAsPrefabAsset(root, seed);
            }
            finally { Object.DestroyImmediate(root); }
        }
        string cast = $"{dir}/Cast_5_Current.prefab";
        var c5 = new GameObject("Cast_5_Current");
        try
        {
            light.Clear();
            BounceCast7(c5.transform);
            c5.AddComponent<FxTint>().color = TORY_COLOR;
            PrefabUtility.SaveAsPrefabAsset(c5, cast);
        }
        finally { Object.DestroyImmediate(c5); }
        string wave = Combo($"{dir}/Cast_6_Wave.prefab", (WAVE_RES, ToryEvolution.CAST_FX_SCALE, TORY_COLOR));
        AssetDatabase.SaveAssets();

        var cells = new string[9];
        cells[0] = hit;
        cells[1] = hitGreen;
        cells[2] = seed;
        // (2026-12-09 사용자) 속박 = 빙결 결정 모양을 초록 넝쿨로 (게임 = FrostEncaseView vine, 코드로 그림 → 같은 값으로 본뜸)
        string vine = $"{dir}/Root_4_Vine.prefab";
        var vr = new GameObject("Root_4_Vine");
        try
        {
            Freeze3(vr.transform, FrostEncaseView.VINE_DEEP, FrostEncaseView.VINE_LIGHT, 8, 0.6f);
            PrefabUtility.SaveAsPrefabAsset(vr, vine);
        }
        finally { Object.DestroyImmediate(vr); }
        cells[3] = vine;
        cells[4] = cast;
        cells[5] = wave;
        cells[6] = cells[7] = cells[8] = "";
        SetupEffectMaker(cells, review: "Tory", casterCells: new[] { 4, 5 }, bulletCells: new[] { 0, 1, 2 });
        Debug.Log($"[CommonFxBuilder] 토리 확인 → 1 적중 지금 · 2~3 적중 후보 · 4 속박 · 5 트리 발동 지금 · 6 발동 후보 ({dir})");
    }

    static readonly Color TORY_COLOR = new Color(0.45f, 0.9f, 0.35f, 1f); // ToryEvolution.SkillColor

    // 공용 HitEffect 복사 + 색 섞기 (늘 새로)
    static string HitCopy(string dst, Color tint, float amount)
    {
        AssetDatabase.DeleteAsset(dst);
        AssetDatabase.CopyAsset("Assets/Resources/Effect/HitEffect.prefab", dst);
        var h = PrefabUtility.LoadPrefabContents(dst);
        try
        {
            h.transform.localPosition = Vector3.zero;
            TintParticles(h, tint, amount);
            PrefabUtility.SaveAsPrefabAsset(h, dst);
        }
        finally { PrefabUtility.UnloadPrefabContents(h); }
        return dst;
    }
    #endregion

    #region 진화형 (마그미 · 털뭉치 · 빅예찌)
    // 칸 1 마그미 패시브 스플래시(FlameEffect 0.5) · 2 마그미 스킬 마그마 길(게임과 같게 Hellfire 프리팹 + 불길 이펙트를 길 따라) · 3 마그미 화상 표시(Burn_6)
    //    4 털뭉치 발동 중(RandomFrenzy, 시전자) · 5 털뭉치 탄 적중(HitSpark, 탄) · 6 비움
    //    7 빅예찌 큰 눈덩이 부딪힘(SnowBurst 1.3) · 8 맞은 적 몸 작은 SnowBurst · 9 빙결 표시(지금 모양)
    [MenuItem("Tools/Effect/Minion Review/진화형 (마그미 · 털뭉치 · 빅예찌)")]
    public static void ReviewEvolved()
    {
        Prepare(SET3);
        string dir = $"{REVIEW_DIR}/Evolved";
        Directory.CreateDirectory(dir);
        AssetDatabase.Refresh();

        string magmaSplash = ScaledCopy("Assets/Resources/Effect/FlameEffect.prefab", $"{dir}/Magmy_1_Splash.prefab", 0.5f);
        string bigSnow = ScaledCopy("Assets/Resources/Effect/SnowBurst.prefab", $"{dir}/BigYetti_7_SnowHit.prefab", 1.3f);

        // 게임과 같게: 마그마 길 그림 = MinionEvolutionSetting.flame.roadFirePrefab(Hellfire, 가로 Hor만 켬) + 불길 이펙트(roadZoneEffectPrefab)를 Hor 상자 긴 쪽을 따라 roadZoneSpacing 간격·roadZoneScale 크기
        string road = $"{dir}/Magmy_2_Road.prefab";
        var setting = Resources.Load<MinionEvolutionSetting>("MinionEvolutionSetting");
        var fcfg = setting != null ? setting.flame : null;
        var rr = new GameObject("Magmy_2_Road");
        try
        {
            float len = 3f;
            Vector2 boxCenter = Vector2.zero;
            if (fcfg != null && fcfg.roadFirePrefab != null)
            {
                var hf = (GameObject)PrefabUtility.InstantiatePrefab(fcfg.roadFirePrefab, rr.transform);
                hf.transform.localPosition = Vector3.zero;
                var hor = hf.transform.Find("Hor");
                var ver = hf.transform.Find("Ver");
                if (hor != null) hor.gameObject.SetActive(true);
                if (ver != null) ver.gameObject.SetActive(false);
                var box = hor != null ? hor.GetComponent<BoxCollider2D>() : null;
                if (box != null)
                {
                    len = box.size.x * hor.lossyScale.x;
                    boxCenter = (Vector2)hor.TransformPoint(box.offset);
                }
            }
            var zone = fcfg != null ? fcfg.roadZoneEffectPrefab : null;
            if (zone != null)
            {
                float spacing = Mathf.Max(0.2f, fcfg.roadZoneSpacing);
                int count = Mathf.Max(1, Mathf.RoundToInt(len / spacing) + 1);
                for (int i = 0; i < count; i++)
                {
                    float t = count == 1 ? 0.5f : (float)i / (count - 1);
                    var z = (GameObject)PrefabUtility.InstantiatePrefab(zone, rr.transform);
                    z.transform.localPosition = new Vector3(boxCenter.x + Mathf.Lerp(-len * 0.5f, len * 0.5f, t), boxCenter.y, 0f);
                    z.transform.localScale = zone.transform.localScale * fcfg.roadZoneScale;
                }
            }
            PrefabUtility.SaveAsPrefabAsset(rr, road);
        }
        finally { Object.DestroyImmediate(rr); }
        AssetDatabase.SaveAssets();

        var cells = new string[9];
        cells[0] = magmaSplash;
        cells[1] = road;
        cells[2] = $"{REVIEW_DIR}/Flame/Burn_6_Crown.prefab";
        cells[3] = "Assets/Resources/Effect/RandomFrenzyEffect.prefab";
        cells[4] = "Assets/Resources/Effect/HitSpark.prefab";
        cells[5] = "";
        cells[6] = bigSnow;
        cells[7] = "Assets/Resources/Effect/SnowBurst.prefab";
        cells[8] = $"{REVIEW_DIR}/Ice/Freeze_3_Current.prefab";
        SetupEffectMaker(cells, review: "Random", casterCells: new[] { 3 }, bulletCells: new[] { 4 });
        SetCellTargets(new[] { 1 }, "NearestEnemy");
        Debug.Log($"[CommonFxBuilder] 진화형 확인 → 1~3 마그미 · 4~5 털뭉치 · 7~9 빅예찌 ({dir})");
    }

    // 프리팹을 복사하고 루트 크기만 바꿈 (늘 새로)
    static string ScaledCopy(string src, string dst, float scale)
    {
        AssetDatabase.DeleteAsset(dst);
        AssetDatabase.CopyAsset(src, dst);
        var root = PrefabUtility.LoadPrefabContents(dst);
        try
        {
            root.transform.localScale *= scale;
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
    #endregion

    #region 4 전디 (Lightning)
    // 4 전디(Lightning): 칸 1 = 지금 적중(공용 HitEffect, 연쇄 선) · 2 = 노란 Hit(확정, 연쇄 선) · 3 = 전도니(피뢰침 2개 번개 선 + 선에 닿은 적 노란 Hit)
    // 선은 EffectMaker가 게임 값(굵기·색·꺾임·속도)을 복사해 그림 (ChainBolt · RodBolts)
    [MenuItem("Tools/Effect/Minion Review/4 전디 (Lightning)")]
    public static void ReviewLightning()
    {
        Prepare(SET3);
        string dir = $"{REVIEW_DIR}/Lightning";
        Directory.CreateDirectory(dir);
        AssetDatabase.Refresh();

        // 노란 Hit (늘 새로): 게임 EnemyHitFx.PlayYellowHit과 같은 색 섞기 (원래 색 → 노랑 85%)
        string yellowHit = $"{dir}/Hit_2_Yellow.prefab";
        AssetDatabase.DeleteAsset(yellowHit);
        AssetDatabase.CopyAsset("Assets/Resources/Effect/HitEffect.prefab", yellowHit);
        var hs = PrefabUtility.LoadPrefabContents(yellowHit);
        try
        {
            foreach (var ps in hs.GetComponentsInChildren<ParticleSystem>(true))
            {
                bool spark = ps.name.Contains("Spark") || ps.name.Contains("Trail"); // 튀는 불꽃은 더 진한 노랑 100%
                Color tc = spark ? EnemyHitFx.LIGHTNING_SPARK_YELLOW : EnemyHitFx.LIGHTNING_YELLOW;
                float k = spark ? 1f : 0.85f;
                var main = ps.main;
                var g = main.startColor;
                if (g.mode == ParticleSystemGradientMode.Color)
                    main.startColor = LerpKeepAlpha(g.color, tc, k);
                else if (g.mode == ParticleSystemGradientMode.TwoColors)
                    main.startColor = new ParticleSystem.MinMaxGradient(LerpKeepAlpha(g.colorMin, tc, k), LerpKeepAlpha(g.colorMax, tc, k));
            }
            PrefabUtility.SaveAsPrefabAsset(hs, yellowHit);
        }
        finally { PrefabUtility.UnloadPrefabContents(hs); }
        AssetDatabase.SaveAssets();

        var cells = new string[9];
        cells[0] = "Assets/Resources/Effect/HitEffect.prefab";
        cells[1] = yellowHit;
        cells[2] = yellowHit;
        for (int i = 3; i < 9; i++)
            cells[i] = "";
        SetupEffectMaker(cells, review: "Lightning");
        SetCellTargets(new[] { 0, 1 }, "ChainBolt");
        SetCellTargets(new[] { 2 }, "RodBolts");
        Debug.Log($"[CommonFxBuilder] 전디 확인 → 칸 1 지금 적중(연쇄 선) · 2 노란 Hit(연쇄 선) · 3 전도니 피뢰침 선 ({dir})");
    }

    // EffectMaker 칸 자리 바꾸기 (SetupEffectMaker 뒤에)
    static void SetCellTargets(int[] cells, string target)
    {
        System.Type type = System.Type.GetType("EffectMaker.EffectMakerSettings, Slime.EffectMaker");
        if (type == null)
            return;
        object s = type.GetMethod("Load").Invoke(null, null);
        var arr = (int[])type.GetField("cellTargets").GetValue(s);
        int v = (int)System.Enum.Parse(type.Assembly.GetType("EffectMaker.SpawnTarget"), target);
        foreach (int c in cells)
            arr[c] = v;
        type.GetField("cellTargets").SetValue(s, arr);
        type.GetMethod("Save").Invoke(s, null);
    }

    static Color LerpKeepAlpha(Color c, Color t, float k)
    {
        var m = Color.Lerp(c, t, k);
        m.a = c.a;
        return m;
    }
    #endregion

    #region 3 예찌 (Ice)
    // 3 예찌(Ice): 칸 1 = 적중 SnowBurst(지금) · 2 = 냉기 표시(지금, 몸 파랗게) · 3 = 빙결 표시(지금 = 코드 FrostEncaseView를 그대로 본뜬 것)
    //             4~6 = 빙결(얼음 스턴) 표시 새 후보 · 7~9 = 냉기(감속) 표시 새 후보 (모두 적에게, 반복)
    [MenuItem("Tools/Effect/Minion Review/3 예찌 (Ice)")]
    public static void ReviewIce()
    {
        Prepare(SET3);
        snowflake = EnsureSprite("FxSnowflake", SnowflakePixel);
        iceShard = EnsureSprite("FxIceShard", IceShardPixel);
        iceBlock = EnsureSprite("FxIceBlock", IceBlockPixel);
        string dir = $"{REVIEW_DIR}/Ice";
        Directory.CreateDirectory(dir);
        AssetDatabase.Refresh();

        CopyStatusView("Chill", $"{dir}/Chill_2_Current.prefab");
        string[] names = { "Freeze_3_Current", "Freeze_4_IceBlock", "Freeze_5_Crystals", "Freeze_6_Frost", "Chill_7_Mist", "Chill_8_Flakes", "Chill_9_FrostRing" };
        System.Action<Transform>[] builds = { Freeze3, Freeze4, Freeze5, Freeze6, Chill7, Chill8, Chill9 };
        for (int i = 0; i < names.Length; i++)
        {
            string path = $"{dir}/{names[i]}.prefab";
            if (i > 0 && AssetDatabase.LoadAssetAtPath<GameObject>(path) != null)
                continue; // 새 후보는 없는 것만 (고친 프리팹 보존), 3번 "지금"은 늘 새로
            var root = new GameObject(names[i]);
            try
            {
                light.Clear();
                builds[i](root.transform);
                if (i > 0)
                {
                    var tint = root.AddComponent<FxTint>();
                    tint.color = ICE_COLOR;
                    tint.lightParts = light.ToArray();
                }
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { Object.DestroyImmediate(root); }
        }
        AssetDatabase.SaveAssets();

        var cells = new string[9];
        cells[0] = "Assets/Resources/Effect/SnowBurst.prefab";
        cells[1] = $"{dir}/Chill_2_Current.prefab";
        for (int i = 0; i < names.Length; i++)
            cells[2 + i] = $"{dir}/{names[i]}.prefab";
        SetupEffectMaker(cells, review: "Ice", bulletCells: new[] { 0 });
        Debug.Log($"[CommonFxBuilder] 예찌 확인 → 칸 1 적중 SnowBurst · 2 냉기(지금) · 3 빙결(지금) · 4~6 빙결 새 후보 · 7~9 냉기 새 후보 ({dir})");
    }

    // (2026-12-09 사용자 확정) 예찌: 냉기 = 지금(몸 파랗게) + Chill_7_Mist 덧붙임, 빙결은 지금(FrostEncaseView) 유지
    [MenuItem("Tools/Effect/Minion Review/3 예찌 (Ice) - Apply 냉기 = 지금 + Chill_7")]
    public static void ApplyIceChill()
    {
        ConnectStatusFx("Chill", $"{REVIEW_DIR}/Ice/Chill_7_Mist.prefab", "ChillMist", STUN_GAME_SCALE, keepOld: true);
    }

    static Sprite snowflake, iceShard, iceBlock;
    static readonly Color ICE_COLOR = new Color(0.6f, 0.85f, 1f, 1f);
    const float ENEMY_FEET_Y = -0.2f; // EffectMaker 적 발밑 (게임에선 프리팹 위치로 맞출 것)

    // 3 지금: FrostEncaseView처럼 발밑 둘레 9개 결정(LineRenderer, 아래 굵고 위 뾰족), 앞 = OverDefault · 뒤 = UnderDefault
    static void Freeze3(Transform r) => Freeze3(r, new Color(0.45f, 0.75f, 1f, 0.85f), new Color(0.88f, 0.97f, 1f, 0.95f), 2, 1f);

    static void Freeze3(Transform r, Color deep, Color lightC, int points, float widthMul)
    {
        var feet = new GameObject("Feet").transform;
        feet.SetParent(r, false);
        feet.localPosition = new Vector3(0f, ENEMY_FEET_Y, 0f);
        var rnd = new System.Random(7);
        for (int i = 0; i < 9; i++)
        {
            float a = (i + 0.5f) / 9f * Mathf.PI * 2f + ((float)rnd.NextDouble() - 0.5f) * 0.4f;
            var root = new Vector2(Mathf.Cos(a) * 0.34f, Mathf.Sin(a) * 0.34f * 0.4f);
            bool front = root.y < 0f;
            var go = new GameObject("Shard" + i);
            go.transform.SetParent(feet, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.sharedMaterial = mat;
            lr.useWorldSpace = false;
            lr.positionCount = points;
            lr.widthMultiplier = 0.16f * (0.75f + (float)rnd.NextDouble() * 0.4f) * widthMul;
            lr.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.6f, 0.55f), new Keyframe(1f, 0f));
            var g = new Gradient();
            float al = front ? 0.8f : 0.95f;
            g.SetKeys(new[] { new GradientColorKey(deep, 0f), new GradientColorKey(lightC, 0.75f), new GradientColorKey(Color.Lerp(lightC, Color.white, 0.5f), 1f) },
                new[] { new GradientAlphaKey(al, 0f), new GradientAlphaKey(al, 1f) });
            lr.colorGradient = g;
            lr.sortingLayerName = front ? FRONT : BACK;
            lr.sortingOrder = front ? 1 : 2;
            float center = 1f - Mathf.Abs(root.x) / 0.34f;
            float h = 0.8f * 0.55f * Mathf.Lerp(0.55f, 1f, center);
            for (int k = 0; k < points; k++)
            {
                float u = points > 1 ? k / (float)(points - 1) : 1f;
                float wave = points > 2 ? Mathf.Sin(u * 7f + i * 1.7f) * 0.05f * u : 0f; // 넝쿨이면 구불구불
                float lean = points > 2 ? -root.x * 0.75f : root.x * 0.6f; // 넝쿨 = 위로 갈수록 안쪽으로
                lr.SetPosition(k, new Vector3(root.x + lean * u + wave, root.y + h * u, 0f));
            }
        }
    }

    // 4 IceBlock: 반투명 얼음 덩어리가 몸 아래쪽을 통째로 가둠 (아래에서 솟아 올라옴) + 윗면 하이라이트 반짝 + 냉기 김
    static void Freeze4(Transform r)
    {
        var block = Burst(r, "Block", iceBlock, W, 0.55f, FRONT, 3, time: 0.18f, from: 0.3f, to: 1f, fade: 99f);
        block.transform.localPosition = new Vector3(0f, -0.02f, 0f);
        block.transform.localScale = new Vector3(0.85f, 0.75f, 1f);
        var shine = Part(r, "Shine", spark, W, 0.9f, FRONT, 4, scale: 0.18f, alphaPulse: 0.8f, speed: 5f);
        shine.transform.localPosition = new Vector3(-0.18f, 0.2f, 0f);
        light.Add(shine.transform);
        var back = Plain(r, "Back", iceBlock, W, 0.35f, BACK, 2, 1f);
        back.transform.localPosition = new Vector3(0f, 0f, 0f);
        back.transform.localScale = new Vector3(0.9f, 0.8f, 1f);
        Mist(r, rate: 4f);
    }

    // 5 Crystals: 그림 결정 7개가 발밑 둘레에서 바깥으로 기울어 솟음 (앞 = 위, 뒤 = 몸 뒤) + 결정 끝 반짝
    static void Freeze5(Transform r)
    {
        float[] ang = { -150f, -110f, -70f, -30f, 20f, 90f, 160f };
        for (int i = 0; i < ang.Length; i++)
        {
            float a = ang[i] * Mathf.Deg2Rad;
            var root = new Vector2(Mathf.Cos(a) * 0.3f, Mathf.Sin(a) * 0.3f * 0.4f + ENEMY_FEET_Y);
            bool front = root.y < ENEMY_FEET_Y;
            float h = Mathf.Lerp(0.32f, 0.5f, 1f - Mathf.Abs(Mathf.Cos(a)));
            var c = Burst(r, "Crystal" + i, iceShard, W, front ? 0.85f : 1f, front ? FRONT : BACK, front ? 3 : 2, time: 0.15f + i * 0.015f, from: 0f, to: 1f, fade: 99f);
            c.transform.localScale = new Vector3(h * 0.45f, h, 1f);
            c.transform.localPosition = new Vector3(root.x, root.y + h * 0.5f, 0f);
            c.transform.localRotation = Quaternion.Euler(0f, 0f, -Mathf.Cos(a) * 28f);
        }
        var tips = NewParticles(r, "Glint", spark, true);
        var m = tips.main;
        m.startLifetime = 0.35f;
        m.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.12f);
        var em = tips.emission;
        em.rateOverTime = 7f;
        var sh = tips.shape;
        sh.shapeType = ParticleSystemShapeType.Circle;
        sh.radius = 0.32f;
        sh.radiusThickness = 0.2f;
        sh.position = new Vector3(0f, 0.12f, 0f);
        sh.scale = new Vector3(1f, 0.5f, 1f);
    }

    // 6 Frost: 몸 앞에 서리 결정 껍질(얇은 육각 얼음판) + 발밑 서리 고리 + 머리 위 눈송이 3개가 천천히 돔
    static void Freeze6(Transform r)
    {
        var shell = Burst(r, "Shell", bubble, W, 0.45f, FRONT, 3, time: 0.15f, from: 1.3f, to: 0.8f, fade: 99f);
        shell.GetComponent<FxPart>().alphaPulse = 0.25f;
        var feet = Plain(r, "FrostRing", softRing, W, 0.9f, BACK, 1, 0.75f);
        feet.transform.localPosition = new Vector3(0f, ENEMY_FEET_Y, 0f);
        feet.transform.localScale = new Vector3(0.75f, 0.28f, 1f);
        var head = Head(r);
        for (int i = 0; i < 3; i++)
        {
            var go = new GameObject("Flake" + i);
            go.transform.SetParent(head, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = snowflake;
            sr.sortingLayerName = FRONT;
            sr.sortingOrder = 6;
            go.transform.localScale = Vector3.one * 0.13f;
            var o = go.AddComponent<FxOrbit>();
            o.radiusX = 0.2f;
            o.radiusY = 0.07f;
            o.speed = 140f;
            o.phase = i * 120f;
            o.selfSpin = 90f;
        }
        Sparkles(r, "Sparkle", spark, rate: 5f, radius: 0.35f, size: 0.1f, life: 0.4f);
    }

    // 7 Mist: 몸에서 찬 김이 옆으로 흘러내림 + 작은 눈 알갱이가 떨어짐 (몸 파란색은 지금처럼 그대로 두고 덧붙임)
    static void Chill7(Transform r)
    {
        Mist(r, rate: 9f);
        var snow = NewParticles(r, "Snow", dot, true);
        var m = snow.main;
        m.startLifetime = 0.7f;
        m.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.045f);
        var em = snow.emission;
        em.rateOverTime = 10f;
        var sh = snow.shape;
        sh.shapeType = ParticleSystemShapeType.Circle;
        sh.radius = 0.25f;
        sh.position = new Vector3(0f, 0.15f, 0f);
        RiseVel(snow, -0.5f, -0.25f);
    }

    // 8 Flakes: 눈송이 그림 4개가 몸 둘레를 천천히 돌며 깜빡 (앞 = 위, 뒤 = 몸 뒤 FxOrbit depth)
    static void Chill8(Transform r)
    {
        for (int i = 0; i < 4; i++)
        {
            var go = new GameObject("Flake" + i);
            go.transform.SetParent(r, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = snowflake;
            sr.sortingLayerName = FRONT;
            sr.sortingOrder = 6;
            go.transform.localScale = Vector3.one * 0.14f;
            var o = go.AddComponent<FxOrbit>();
            o.radiusX = 0.38f;
            o.radiusY = 0.12f;
            o.speed = 70f;
            o.phase = i * 90f;
            o.selfSpin = 60f;
        }
        Sparkles(r, "Sparkle", spark, rate: 4f, radius: 0.35f, size: 0.08f, life: 0.4f);
    }

    // 9 FrostRing: 발밑에 서리가 낀 고리(천천히 돔) + 고리에서 작은 얼음 조각이 솟았다 사라짐
    static void Chill9(Transform r)
    {
        var feet = new GameObject("Feet").transform;
        feet.SetParent(r, false);
        feet.localPosition = new Vector3(0f, ENEMY_FEET_Y, 0f);
        feet.localScale = new Vector3(1f, 0.35f, 1f);
        Part(feet, "Ring", softRing, W, 0.9f, BACK, 1, scale: 0.8f, alphaPulse: 0.25f, speed: 3f);
        Part(feet, "Dash", dash, W, 0.7f, BACK, 2, scale: 0.7f, spin: 40f);
        var bits = NewParticles(r, "IceBits", iceShard, true);
        var m = bits.main;
        m.startLifetime = 0.45f;
        m.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.1f);
        var em = bits.emission;
        em.rateOverTime = 8f;
        var sh = bits.shape;
        sh.shapeType = ParticleSystemShapeType.Circle;
        sh.radius = 0.36f;
        sh.radiusThickness = 0f;
        sh.position = new Vector3(0f, ENEMY_FEET_Y, 0f);
        sh.scale = new Vector3(1f, 0.35f, 1f);
        RiseVel(bits, 0.2f, 0.4f);
    }

    // 찬 김: 옅은 흰 연기가 몸 아래로 흘러내리며 퍼짐
    static void Mist(Transform r, float rate)
    {
        var ps = NewParticles(r, "Mist", puff, true);
        var m = ps.main;
        m.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 0.9f);
        m.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.2f);
        m.startColor = new Color(1f, 1f, 1f, 0.35f);
        var em = ps.emission;
        em.rateOverTime = rate;
        var sh = ps.shape;
        sh.shapeType = ParticleSystemShapeType.Circle;
        sh.radius = 0.25f;
        sh.scale = new Vector3(1f, 0.5f, 1f);
        RiseVel(ps, -0.35f, -0.15f);
        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 0.7f), new Keyframe(1, 1.5f)));
        ps.GetComponent<ParticleSystemRenderer>().sortingOrder = 5;
    }

    // 6갈래 눈송이 (갈래마다 작은 가지 2쌍)
    static Color SnowflakePixel(float x, float y)
    {
        var p = new Vector2(x, y);
        float best = float.MaxValue;
        for (int i = 0; i < 6; i++)
        {
            float a = i * Mathf.PI / 3f;
            var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            var n = new Vector2(-d.y, d.x);
            best = Mathf.Min(best, SegDist(p, Vector2.zero, d * 0.9f, out _));
            foreach (float t in new[] { 0.45f, 0.68f })
            {
                float len = t < 0.5f ? 0.26f : 0.18f;
                var b = d * t;
                best = Mathf.Min(best, SegDist(p, b, b + (d * 0.6f + n * 0.8f).normalized * len, out _));
                best = Mathf.Min(best, SegDist(p, b, b + (d * 0.6f - n * 0.8f).normalized * len, out _));
            }
        }
        float a2 = Mathf.Clamp01(1f - (best - 0.045f) / 0.03f);
        return new Color(1f, 1f, 1f, a2);
    }

    // 세로로 긴 얼음 결정 (마름모, 가운데 밝은 줄 + 가장자리 옅게)
    static Color IceShardPixel(float x, float y)
    {
        float w = 0.42f * (1f - Mathf.Abs(y) / 0.97f);
        if (w <= 0f) return Color.clear;
        float ax = Mathf.Abs(x);
        float a = Mathf.Clamp01((w - ax) / 0.04f);
        float facet = x < 0f ? 0.75f : 1f;               // 왼쪽 면 살짝 어둡게 (각진 결정)
        float core = Mathf.Exp(-(x * x) / 0.004f) * 0.25f; // 가운데 밝은 줄
        float v = Mathf.Clamp01(facet * (0.7f + 0.3f * (1f - ax / Mathf.Max(0.01f, w))) + core);
        return new Color(v, v, v, a * (0.75f + 0.25f * (1f - ax / Mathf.Max(0.01f, w))));
    }

    // 둥근 모서리 얼음 덩어리 (안쪽 옅고 테두리 진함 + 위쪽 하이라이트 줄)
    static Color IceBlockPixel(float x, float y)
    {
        float rx = Mathf.Max(Mathf.Abs(x) - 0.62f, 0f), ry = Mathf.Max(Mathf.Abs(y) - 0.62f, 0f);
        float d = Mathf.Sqrt(rx * rx + ry * ry) - 0.3f; // 0 = 테두리
        if (d > 0.02f) return Color.clear;
        float a = Mathf.Clamp01((0.02f - d) / 0.03f);
        float edge = Mathf.Exp(-(d * d) / 0.004f);
        float hi = (y > 0.55f && y < 0.68f && x > -0.6f && x < 0.2f) ? 0.6f : 0f;
        return new Color(1f, 1f, 1f, a * Mathf.Clamp01(0.35f + edge * 0.6f + hi));
    }
    #endregion

    // 후보 프리팹을 Resources/Effect로 복사 + FxEffect(종류·나타남·사라짐) 붙임 → EffectManager로 재생
    static void CopyAsFxEffect(string src, string dst, EffectType type, float fadeIn, float fadeOut, float hold = 0f)
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(src) == null)
        {
            Debug.LogWarning($"[CommonFxBuilder] 후보 없음: {src}");
            return;
        }
        AssetDatabase.DeleteAsset(dst);
        AssetDatabase.CopyAsset(src, dst);
        var root = PrefabUtility.LoadPrefabContents(dst);
        try
        {
            var fx = root.GetComponent<FxEffect>() ?? root.AddComponent<FxEffect>();
            fx.effectType = type;
            fx.hold = hold;
            fx.fadeIn = fadeIn;
            fx.fadeOut = fadeOut;
            PrefabUtility.SaveAsPrefabAsset(root, dst);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        AssetDatabase.SaveAssets();
        Debug.Log($"[CommonFxBuilder] {Path.GetFileNameWithoutExtension(src)} → {dst} ({type})");
    }

    static void Prepare(string set)
    {
        Directory.CreateDirectory($"{DIR}/{set}");
        LoadSprites();
        mat = EnsureMaterial();
    }

    [MenuItem("Tools/Effect/Common Fx/Use Splash/Set2 1 Puff")] static void US1() => Use(SET2, NAMES2[0], SPLASH_RES);
    [MenuItem("Tools/Effect/Common Fx/Use Splash/Set2 2 Spiky")] static void US2() => Use(SET2, NAMES2[1], SPLASH_RES);
    [MenuItem("Tools/Effect/Common Fx/Use Splash/Set2 3 Ball")] static void US3() => Use(SET2, NAMES2[2], SPLASH_RES);
    [MenuItem("Tools/Effect/Common Fx/Use Splash/Set2 4 Smoke")] static void US4() => Use(SET2, NAMES2[3], SPLASH_RES);
    [MenuItem("Tools/Effect/Common Fx/Use Splash/Set2 5 OldSlimeHit")] static void US8() => Use(SET2, NAMES2[4], SPLASH_RES);
    [MenuItem("Tools/Effect/Common Fx/Use Splash/Set1 1 Burst")] static void US5() => Use(SET1, NAMES[0], SPLASH_RES);
    [MenuItem("Tools/Effect/Common Fx/Use Splash/Set1 2 Slam")] static void US6() => Use(SET1, NAMES[1], SPLASH_RES);
    [MenuItem("Tools/Effect/Common Fx/Use Splash/Set1 3 Splat")] static void US7() => Use(SET1, NAMES[2], SPLASH_RES);
    [MenuItem("Tools/Effect/Common Fx/Use Stun/Set1 4 Stars")] static void UT1() => Use(SET1, NAMES[3], STUN_RES);
    [MenuItem("Tools/Effect/Common Fx/Use Stun/Set1 5 Spiral")] static void UT2() => Use(SET1, NAMES[4], STUN_RES);
    [MenuItem("Tools/Effect/Common Fx/Use Stun/Set1 6 Halo")] static void UT3() => Use(SET1, NAMES[5], STUN_RES);
    [MenuItem("Tools/Effect/Common Fx/Use Spark/Set2 6 Star")] static void UK1() => Use(SET2, NAMES2[5], SPARK_RES);
    [MenuItem("Tools/Effect/Common Fx/Use Spark/Set2 7 Zap")] static void UK2() => Use(SET2, NAMES2[6], SPARK_RES);
    [MenuItem("Tools/Effect/Common Fx/Use Spark/Set2 8 Streaks")] static void UK3() => Use(SET2, NAMES2[7], SPARK_RES);
    [MenuItem("Tools/Effect/Common Fx/Use Spark/Set2 9 Ring")] static void UK4() => Use(SET2, NAMES2[8], SPARK_RES);
    [MenuItem("Tools/Effect/Common Fx/Use Spark/Set1 7 Bolts")] static void UK5() => Use(SET1, NAMES[6], SPARK_RES);
    [MenuItem("Tools/Effect/Common Fx/Use Spark/Set1 8 Flare")] static void UK6() => Use(SET1, NAMES[7], SPARK_RES);
    [MenuItem("Tools/Effect/Common Fx/Use Spark/Set1 9 Crackle")] static void UK7() => Use(SET1, NAMES[8], SPARK_RES);

    // 고른 후보를 Resources/Effect로 복사 (스턴은 Head를 0으로 → 게임에선 놓인 자리가 머리 위)
    public static void Use(string set, string name, string dst)
    {
        string src = PathOf(set, name);
        if (AssetDatabase.LoadAssetAtPath<GameObject>(src) == null)
        {
            Debug.LogWarning($"[CommonFxBuilder] 후보 없음: {src} → Create {set} 먼저");
            return;
        }
        AssetDatabase.DeleteAsset(dst);
        AssetDatabase.CopyAsset(src, dst);
        string typeName = Path.GetFileNameWithoutExtension(dst);
        if (System.Enum.TryParse(typeName, out EffectType effectType))
        {
            // Resources/Effect에 같은 종류가 둘이면 EffectManager가 헷갈리므로 공용 종류로 바꿈 (예: SmallExplosion 복사본 → CommonSplash)
            var root = PrefabUtility.LoadPrefabContents(dst);
            try
            {
                var fx = root.GetComponent<Effect>() ?? root.GetComponentInChildren<Effect>(true);
                if (fx == null)
                    fx = root.AddComponent<FxEffect>();
                fx.effectType = effectType;
                PrefabUtility.SaveAsPrefabAsset(root, dst);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
        if (dst == STUN_RES)
        {
            var root = PrefabUtility.LoadPrefabContents(dst);
            try
            {
                var head = root.transform.Find("Head");
                if (head != null)
                    head.localPosition = Vector3.zero;
                PrefabUtility.SaveAsPrefabAsset(root, dst);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"[CommonFxBuilder] {name} → {dst}");
    }

    // (2026-12-09 사용자) 적 스턴 표시 = CommonStun: 적 공용 StatusEffect.prefab의 Stun(effectKey Stun) 아래에 넣고 예전 그림·파티클은 끔
    [MenuItem("Tools/Effect/Common Fx/Connect CommonStun To Enemy StatusEffect")]
    public static void ConnectStun()
    {
        var fx = AssetDatabase.LoadAssetAtPath<GameObject>(STUN_RES);
        if (fx == null)
        {
            Debug.LogWarning($"[CommonFxBuilder] {STUN_RES} 없음 → Use Stun 먼저");
            return;
        }
        var root = PrefabUtility.LoadPrefabContents(STATUS_PREFAB);
        try
        {
            var stun = root.transform.Find("Stun");
            if (stun == null)
            {
                Debug.LogWarning("[CommonFxBuilder] StatusEffect.prefab에 Stun이 없음");
                return;
            }
            if (stun.TryGetComponent(out SpriteRenderer oldSr))
                oldSr.enabled = false;
            for (int i = stun.childCount - 1; i >= 0; i--)
            {
                var c = stun.GetChild(i);
                if (c.name == "CommonStun")
                    Object.DestroyImmediate(c.gameObject);
                else
                    c.gameObject.SetActive(false);
            }
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(fx, stun);
            inst.name = "CommonStun";
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localScale = Vector3.one * STUN_GAME_SCALE;
            PrefabUtility.SaveAsPrefabAsset(root, STATUS_PREFAB);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        Debug.Log($"[CommonFxBuilder] {STATUS_PREFAB} Stun = CommonStun (크기 {STUN_GAME_SCALE}, 위치·크기는 프리팹에서 조정)");
    }
    #endregion

    #region 스플래시 1~3 (한 번, 반경 1)
    // 1 Burst: 가운데 번쩍 + 고리가 빠르게 퍼짐 + 점선 고리 돌며 퍼짐 + 불똥이 사방으로 길게 튐
    static void Splash1(Transform r)
    {
        light.Add(Burst(r, "Flash", glow, W, 0.95f, FRONT, 6, time: 0.14f, from: 0.4f, to: 1.5f, fade: 0f).transform);
        Burst(r, "Core", bubble, W, 0.8f, FRONT, 4, time: 0.22f, from: 0.3f, to: 1.4f, fade: 0.2f);
        Burst(r, "Ring", ring, W, 1f, FRONT, 5, time: 0.3f, from: 0.2f, to: 2f, fade: 0.35f);
        Burst(r, "Dash", dash, W, 0.85f, FRONT, 5, time: 0.36f, from: 0.3f, to: 1.75f, fade: 0.4f).GetComponent<FxPart>().spinSpeed = 220f;
        Sparks(r, "Embers", dot, count: 16, speed: 10f, size: 0.18f, life: 0.32f, stretch: true);
    }

    // 2 Slam: 땅이 쩍 갈라짐(남았다 흐려짐) + 충격파 두 겹 + 흙먼지 덩어리가 바깥으로 + 돌조각
    static void Splash2(Transform r)
    {
        Burst(r, "Crack", crack, W, 0.95f, BACK, 2, time: 0.55f, from: 1.6f, to: 1.9f, fade: 0.45f).transform.localRotation = Quaternion.Euler(0, 0, 17f);
        light.Add(Burst(r, "Flash", glow, W, 0.8f, FRONT, 6, time: 0.12f, from: 0.5f, to: 1.2f, fade: 0f).transform);
        Burst(r, "Wave1", ring, W, 1f, FRONT, 5, time: 0.28f, from: 0.3f, to: 2f, fade: 0.25f);
        var w2 = Burst(r, "Wave2", ring, W, 0.7f, FRONT, 5, time: 0.32f, from: 0.3f, to: 2.2f, fade: 0.25f);
        w2.GetComponent<FxPart>().delay = 0.09f;
        Puffs(r, "Dust", glow, count: 10, speed: 2.6f, size: 0.55f, life: 0.55f);
        Sparks(r, "Rocks", shard, count: 7, speed: 6f, size: 0.2f, life: 0.35f, spin: true);
    }

    // 3 Splat: 바닥 얼룩이 철퍽 퍼짐 + 방울이 포물선으로 튀었다 떨어짐 + 얇은 고리
    static void Splash3(Transform r)
    {
        Burst(r, "Splat", splat, W, 0.9f, BACK, 2, time: 0.5f, from: 0.5f, to: 1.9f, fade: 0.35f).transform.localRotation = Quaternion.Euler(0, 0, -25f);
        light.Add(Burst(r, "Pop", bubble, W, 0.7f, FRONT, 6, time: 0.16f, from: 0.3f, to: 1.1f, fade: 0.1f).transform);
        Burst(r, "Ring", ring, W, 0.6f, FRONT, 5, time: 0.35f, from: 0.6f, to: 1.9f, fade: 0.2f);
        Droplets(r, "Drops", dot, count: 14, speed: 5f, size: 0.2f, life: 0.5f);
    }
    #endregion

    #region 스턴 4~6 (반복, 머리 위)
    // 4 Stars: 별 3개가 머리 위 타원을 빙빙 (앞에 오면 크게) + 작은 반짝이
    static void Stun4(Transform r)
    {
        var head = Head(r);
        for (int i = 0; i < 3; i++)
        {
            var s = Plain(head, $"Star{i}", star5, W, 1f, FRONT, 6, 0.2f);
            var o = s.gameObject.AddComponent<FxOrbit>();
            o.radiusX = 0.32f;
            o.radiusY = 0.1f;
            o.speed = 240f;
            o.phase = i * 120f;
            o.selfSpin = 200f;
        }
        Sparkles(head, "Twinkle", spark, rate: 8f, radius: 0.32f, size: 0.1f, life: 0.35f, flat: true);
    }

    // 5 Spiral: 어지러운 소용돌이가 빙글빙글 + 맥박 + 뒤 빛 + 주변을 도는 점
    static void Stun5(Transform r)
    {
        var head = Head(r);
        light.Add(Part(head, "Glow", glow, W, 0.45f, FRONT, 4, scale: 0.75f, alphaPulse: 0.5f, speed: 6f).transform);
        Part(head, "Spiral", spiral, W, 1f, FRONT, 6, scale: 0.5f, spin: -420f, scalePulse: 0.1f, speed: 9f);
        Orbiters(head, "Dots", dot, count: 6, radius: 0.33f, size: 0.07f, orbit: 6f);
    }

    // 6 Halo: 기울어진 점선 후광이 돌고 + 전기 불꽃 두 개가 궤도를 돎 + 짧은 번개가 탁탁 튐
    static void Stun6(Transform r)
    {
        var head = Head(r);
        var tilt = new GameObject("Tilt").transform;
        tilt.SetParent(head, false);
        tilt.localScale = new Vector3(1f, 0.32f, 1f);
        Part(tilt, "Dash", dash, W, 1f, FRONT, 5, scale: 0.72f, spin: 200f);
        Part(tilt, "Ring", ring, W, 0.45f, FRONT, 4, scale: 0.6f, alphaPulse: 0.5f, speed: 10f);
        for (int i = 0; i < 2; i++)
        {
            var s = Plain(head, $"Spark{i}", spark, W, 1f, FRONT, 6, 0.24f);
            light.Add(s.transform);
            var o = s.gameObject.AddComponent<FxOrbit>();
            o.radiusX = 0.36f;
            o.radiusY = 0.115f;
            o.speed = -320f;
            o.phase = i * 180f;
            o.selfSpin = 600f;
        }
        Crackle(head, "Zap", bolt, rate: 7f, radius: 0.3f, size: 0.22f);
    }
    #endregion

    #region 스파크 7~9 (한 번, 반경 0.5)
    // 7 Bolts: 지그재그 번개가 사방으로 두 번 번쩍(엇갈린 각도) + 가운데 빛
    static void Spark7(Transform r)
    {
        light.Add(Burst(r, "Flash", glow, W, 1f, FRONT, 6, time: 0.12f, from: 0.3f, to: 0.9f, fade: 0f).transform);
        float[] a1 = { 10f, 75f, 140f, 200f, 260f, 320f };
        float[] a2 = { 40f, 105f, 170f, 230f, 290f, 350f };
        BoltRing(r, "BoltsA", a1, delay: 0f, len: 0.55f);
        BoltRing(r, "BoltsB", a2, delay: 0.07f, len: 0.45f);
        Sparks(r, "Bits", dot, count: 8, speed: 5f, size: 0.08f, life: 0.18f, stretch: false);
    }

    // 8 Flare: 가로·세로 긴 빛줄기가 번쩍이며 돌고 + 빛 꼬리 스파크가 빠르게 튐 + 작은 고리
    static void Spark8(Transform r)
    {
        var h = Burst(r, "FlareH", spark, W, 1f, FRONT, 6, time: 0.16f, from: 0.5f, to: 1f, fade: 0.2f);
        h.transform.localScale = new Vector3(1.6f, 0.35f, 1f);
        h.GetComponent<FxPart>().spinSpeed = 180f;
        light.Add(h.transform);
        var v = Burst(r, "FlareV", spark, W, 1f, FRONT, 6, time: 0.16f, from: 0.5f, to: 1f, fade: 0.2f);
        v.transform.localScale = new Vector3(0.35f, 1.6f, 1f);
        v.GetComponent<FxPart>().spinSpeed = 180f;
        light.Add(v.transform);
        Burst(r, "Ring", ring, W, 0.8f, FRONT, 5, time: 0.18f, from: 0.2f, to: 0.9f, fade: 0.3f);
        Sparks(r, "Streaks", dot, count: 12, speed: 14f, size: 0.1f, life: 0.15f, stretch: true);
    }

    // 9 Crackle: 원 둘레에 전기 호가 0.25초 동안 위치를 바꿔 가며 깜빡깜빡 + 가운데 작은 번개 + 떠다니는 불티
    static void Spark9(Transform r)
    {
        float[] rot = { 0f, 130f, 250f, 60f, 190f, 310f };
        for (int i = 0; i < rot.Length; i++)
        {
            var a = Burst(r, $"Arc{i}", arc, W, 1f, FRONT, 5, time: 0.06f, from: 0.85f, to: 1f, fade: 0f);
            a.transform.localRotation = Quaternion.Euler(0, 0, rot[i]);
            a.GetComponent<FxPart>().delay = i * 0.045f;
        }
        for (int i = 0; i < 3; i++)
        {
            var b = Burst(r, $"Core{i}", bolt, W, 1f, FRONT, 6, time: 0.07f, from: 0.45f, to: 0.5f, fade: 0f);
            b.transform.localRotation = Quaternion.Euler(0, 0, 35f + i * 95f);
            b.GetComponent<FxPart>().delay = i * 0.08f;
            light.Add(b.transform);
        }
        Burst(r, "Glow", glow, W, 0.6f, BACK, 0, time: 0.3f, from: 0.6f, to: 1f, fade: 0.3f);
        Sparks(r, "Embers", dot, count: 10, speed: 1.8f, size: 0.08f, life: 0.4f, stretch: false);
    }

    static void BoltRing(Transform r, string name, float[] angles, float delay, float len)
    {
        var g = new GameObject(name).transform;
        g.SetParent(r, false);
        for (int i = 0; i < angles.Length; i++)
        {
            var b = Burst(g, $"Bolt{i}", bolt, W, 1f, FRONT, 5, time: 0.12f, from: len * 0.7f, to: len, fade: 0.3f);
            var dir = Quaternion.Euler(0, 0, angles[i]) * Vector3.up;
            b.transform.localPosition = dir * len * 0.5f;
            b.transform.localRotation = Quaternion.Euler(0, 0, angles[i]);
            b.GetComponent<FxPart>().delay = delay;
        }
    }
    #endregion

    #region Set2 작은 폭발 1~4 (한 번, 반경 1)
    // 1 Puff: 만화 같은 펑 = 둥근 불덩이 5개가 겹쳐 부풀었다 꺼짐 + 흰 섬광 + 연기 조금
    static void Boom1(Transform r)
    {
        light.Add(Burst(r, "Flash", glow, W, 0.9f, FRONT, 7, time: 0.1f, from: 0.4f, to: 1.2f, fade: 0f).transform);
        light.Add(Burst(r, "Core", puff, W, 1f, FRONT, 6, time: 0.2f, from: 0.2f, to: 0.8f, fade: 0.3f).transform);
        for (int i = 0; i < 5; i++)
        {
            var p = Burst(r, $"Puff{i}", puff, W, 1f, FRONT, 5, time: 0.32f, from: 0.2f, to: 0.75f, fade: 0.4f);
            p.transform.localPosition = Quaternion.Euler(0, 0, 20f + i * 72f) * Vector3.up * 0.28f;
            p.GetComponent<FxPart>().delay = i * 0.025f;
        }
        Smoke(r, "Smoke", puff, count: 5, speed: 1.2f, size: 0.4f, life: 0.5f);
    }

    // 2 Spiky: 뾰족한 폭발 별이 번쩍 (안·밖 두 겹 엇갈림) + 얇은 고리 + 짧은 파편
    static void Boom2(Transform r)
    {
        Burst(r, "Spike", burst8, W, 1f, FRONT, 5, time: 0.22f, from: 0.3f, to: 1.7f, fade: 0.25f).GetComponent<FxPart>().spinSpeed = 60f;
        var inner = Burst(r, "SpikeIn", burst8, W, 1f, FRONT, 6, time: 0.16f, from: 0.2f, to: 1f, fade: 0.2f);
        inner.transform.localRotation = Quaternion.Euler(0, 0, 22.5f);
        light.Add(inner.transform);
        Burst(r, "Ring", ring, W, 0.7f, FRONT, 4, time: 0.25f, from: 0.4f, to: 1.9f, fade: 0.2f);
        Sparks(r, "Bits", shard, count: 6, speed: 7f, size: 0.16f, life: 0.25f, spin: true);
    }

    // 3 Ball: 둥근 불덩이가 확 커졌다 사라짐 + 흰 속 + 고리 + 불티 꼬리
    static void Boom3(Transform r)
    {
        Burst(r, "Ball", puff, W, 1f, FRONT, 5, time: 0.3f, from: 0.3f, to: 1.7f, fade: 0.35f);
        light.Add(Burst(r, "Core", puff, W, 1f, FRONT, 6, time: 0.18f, from: 0.2f, to: 1f, fade: 0.2f).transform);
        Burst(r, "Ring", ring, W, 0.9f, FRONT, 4, time: 0.28f, from: 0.5f, to: 2f, fade: 0.25f);
        Sparks(r, "Embers", dot, count: 8, speed: 8f, size: 0.13f, life: 0.28f, stretch: true);
    }

    // 4 Smoke: 짧은 불꽃 뒤 연기 고리가 동그랗게 번짐 + 돌조각
    static void Boom4(Transform r)
    {
        light.Add(Burst(r, "Flash", glow, W, 0.9f, FRONT, 7, time: 0.1f, from: 0.3f, to: 1f, fade: 0f).transform);
        Burst(r, "Fire", puff, W, 1f, FRONT, 6, time: 0.18f, from: 0.2f, to: 1f, fade: 0.25f);
        SmokeRing(r, "SmokeRing", puff, count: 12, speed: 2.2f, size: 0.45f, life: 0.5f);
        Sparks(r, "Rocks", shard, count: 5, speed: 6f, size: 0.15f, life: 0.3f, spin: true);
    }
    #endregion

    #region Set2 간단한 스파크 6~9 (한 번, 반경 0.5)
    // 6 Star: 4각 별 번쩍 + 45도 엇갈린 작은 별
    static void Zap6(Transform r)
    {
        light.Add(Burst(r, "Star", spark, W, 1f, FRONT, 6, time: 0.13f, from: 0.3f, to: 1f, fade: 0.3f).transform);
        var b = Burst(r, "Star2", spark, W, 1f, FRONT, 5, time: 0.15f, from: 0.2f, to: 0.7f, fade: 0.3f);
        b.transform.localRotation = Quaternion.Euler(0, 0, 45f);
    }

    // 7 Zap: 번개 하나 번쩍 + 작은 빛
    static void Zap7(Transform r)
    {
        var b = Burst(r, "Bolt", bolt, W, 1f, FRONT, 6, time: 0.12f, from: 0.75f, to: 0.85f, fade: 0.4f);
        b.transform.localRotation = Quaternion.Euler(0, 0, -30f);
        light.Add(b.transform);
        Burst(r, "Glow", glow, W, 0.8f, FRONT, 5, time: 0.12f, from: 0.3f, to: 0.7f, fade: 0f);
    }

    // 8 Streaks: 빛 꼬리 몇 줄이 빠르게 튐 + 작은 빛
    static void Zap8(Transform r)
    {
        light.Add(Burst(r, "Flash", glow, W, 0.9f, FRONT, 6, time: 0.1f, from: 0.3f, to: 0.7f, fade: 0f).transform);
        Sparks(r, "Streaks", dot, count: 6, speed: 11f, size: 0.09f, life: 0.13f, stretch: true);
    }

    // 9 Ring: 얇은 고리 하나 톡 + 가운데 점
    static void Zap9(Transform r)
    {
        Burst(r, "Ring", ring, W, 1f, FRONT, 5, time: 0.14f, from: 0.2f, to: 0.9f, fade: 0.2f);
        light.Add(Burst(r, "Dot", dot, W, 1f, FRONT, 6, time: 0.1f, from: 0.5f, to: 0.2f, fade: 0.5f).transform);
    }
    #endregion

    #region Set3 범위 원 1~3 (반경 1 = 크기 1, 반복)
    // 1 Soft: 가장자리로 갈수록 진해지는 부드러운 원 + 숨 쉬는 흐린 테두리 (선이 없음)
    static void Range1(Transform r)
    {
        Part(r, "Fill", softDisc, W, 0.35f, FRONT, 1, scale: 2f, alphaPulse: 0.25f, speed: 3f);
        Part(r, "Rim", softRing, W, 0.9f, FRONT, 2, scale: 2f, scalePulse: 0.012f, alphaPulse: 0.3f, speed: 3f);
    }

    // 2 Dash: 흐린 원 + 천천히 도는 점선 테두리 + 아주 흐린 안쪽 고리
    static void Range2(Transform r)
    {
        Part(r, "Fill", softDisc, W, 0.22f, FRONT, 1, scale: 2f);
        Part(r, "Dash", dash, W, 0.75f, FRONT, 3, scale: 2f, spin: 18f);
        Part(r, "RimGlow", softRing, W, 0.35f, FRONT, 2, scale: 2.02f, alphaPulse: 0.4f, speed: 4f);
    }

    // 3 Glow: 채움 없이 빛나는 테두리 + 테두리를 따라 반짝이 + 안에서 바깥으로 흐린 물결
    static void Range3(Transform r)
    {
        Part(r, "Rim", softRing, W, 1f, FRONT, 2, scale: 2f, alphaPulse: 0.35f, speed: 5f);
        Waves(r, "Ripple", softRing, rate: 1.2f, life: 1.1f, from: 0.6f, to: 2f, alpha: 0.35f);
        Sparkles(r, "Twinkle", spark, rate: 10f, radius: 0.95f, size: 0.12f, life: 0.5f);
    }
    #endregion

    #region Set3 파동형 스플래시 4~5 (한 번, 반경 1, 쇼크웨이브 = FxShockWave.strength)
    // 4 Shock: 화면 일그러짐 + 부드러운 고리 하나 (가벼움)
    static void Wave4(Transform r)
    {
        var sw = r.gameObject.AddComponent<FxShockWave>();
        sw.strength = 0.035f;
        Burst(r, "Ring", softRing, W, 0.8f, FRONT, 5, time: 0.4f, from: 0.2f, to: 2.1f, fade: 0.2f);
    }

    // 5 Pulse: 더 센 일그러짐 + 안쪽 빛이 번쩍 + 고리 두 겹이 차례로
    static void Wave5(Transform r)
    {
        var sw = r.gameObject.AddComponent<FxShockWave>();
        sw.strength = 0.055f;
        light.Add(Burst(r, "Flash", softDisc, W, 0.6f, FRONT, 4, time: 0.2f, from: 0.4f, to: 1.8f, fade: 0f).transform);
        Burst(r, "Ring1", softRing, W, 1f, FRONT, 5, time: 0.35f, from: 0.2f, to: 2f, fade: 0.25f);
        Burst(r, "Ring2", ring, W, 0.6f, FRONT, 5, time: 0.4f, from: 0.2f, to: 2.2f, fade: 0.2f).GetComponent<FxPart>().delay = 0.08f;
    }
    #endregion

    #region Set3 버프 강화 6~9 (반복, 시전자 따라다님)
    // 6 Rise: 발밑 빛 원 + 위로 솟는 빛줄기 + 반짝이
    static void Buff6(Transform r)
    {
        var feet = Feet(r);
        Part(feet, "Ground", softDisc, W, 0.55f, FRONT, 1, scale: 1f, alphaPulse: 0.35f, speed: 5f).transform.localScale = new Vector3(1.1f, 0.4f, 1f);
        var rise = NewParticles(feet, "Streaks", dot, true);
        var main = rise.main;
        main.startLifetime = 0.6f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.1f);
        var em = rise.emission;
        em.rateOverTime = 22f;
        var shape = rise.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.42f;
        shape.scale = new Vector3(1f, 0.35f, 1f);
        var vel = rise.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.Local;
        vel.x = new ParticleSystem.MinMaxCurve(0f, 0f); // y가 범위값이면 x·z도 같은 방식이어야 함
        vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
        vel.y = new ParticleSystem.MinMaxCurve(1.4f, 2.2f);
        var rend = rise.GetComponent<ParticleSystemRenderer>();
        rend.renderMode = ParticleSystemRenderMode.Stretch;
        rend.velocityScale = 0.12f;
        rend.lengthScale = 2f;
        Sparkles(r, "Twinkle", spark, rate: 6f, radius: 0.45f, size: 0.12f, life: 0.4f);
    }

    // 7 Flame: 몸 둘레에서 불꽃 덩어리가 위로 타오름 + 몸 뒤 빛
    static void Buff7(Transform r)
    {
        light.Add(Part(r, "Back", glow, W, 0.5f, FRONT, 0, scale: 1.1f, alphaPulse: 0.3f, speed: 7f).transform);
        var ps = NewParticles(r, "Flames", puff, true);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.5f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.09f, 0.15f);
        var em = ps.emission;
        em.rateOverTime = 40f;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.3f;
        shape.radiusThickness = 0.15f;
        shape.scale = new Vector3(1f, 0.6f, 1f);
        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.Local;
        vel.x = new ParticleSystem.MinMaxCurve(0f, 0f);
        vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
        vel.y = new ParticleSystem.MinMaxCurve(1.2f, 1.9f);
        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 1f), new Keyframe(1, 0.15f)));
        // 위로 늘어져 불꽃 혀처럼 보이게
        var rend = ps.GetComponent<ParticleSystemRenderer>();
        rend.sortingLayerName = FRONT;
        rend.renderMode = ParticleSystemRenderMode.Stretch;
        rend.velocityScale = 0.18f;
        rend.lengthScale = 1.2f;
    }

    // 8 Rune: 발밑 기울어진 점선 원이 돌고 + 결정 3개가 몸 둘레를 돎 + 발밑 빛
    static void Buff8(Transform r)
    {
        var feet = Feet(r);
        var tilt = new GameObject("Tilt").transform;
        tilt.SetParent(feet, false);
        tilt.localScale = new Vector3(1f, 0.35f, 1f);
        Part(tilt, "Dash", dash, W, 0.9f, FRONT, 2, scale: 1.1f, spin: 90f);
        Part(tilt, "Glow", softDisc, W, 0.45f, FRONT, 1, scale: 1.1f, alphaPulse: 0.3f, speed: 4f);
        for (int i = 0; i < 3; i++)
        {
            var s = Plain(r, $"Shard{i}", shard, W, 1f, FRONT, 6, 0.2f);
            var o = s.gameObject.AddComponent<FxOrbit>();
            o.radiusX = 0.5f;
            o.radiusY = 0.16f;
            o.speed = 160f;
            o.phase = i * 120f;
            o.depth = 0.4f;
        }
    }

    // 9 Arrows: 위로 올라가는 화살표 + 발밑에서 퍼지는 고리 파동
    static void Buff9(Transform r)
    {
        var feet = Feet(r);
        var ps = NewParticles(r, "Arrows", chevron, true);
        var main = ps.main;
        main.startLifetime = 0.7f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.2f, 0.28f);
        var em = ps.emission;
        em.rateOverTime = 9f;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.4f;
        shape.scale = new Vector3(1f, 0.3f, 1f);
        shape.position = new Vector3(0f, FEET_Y, 0f);
        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.Local;
        vel.x = new ParticleSystem.MinMaxCurve(0f, 0f); // y가 범위값이면 x·z도 같은 방식이어야 함
        vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
        vel.y = new ParticleSystem.MinMaxCurve(1.1f, 1.5f);
        var tilt = new GameObject("Tilt").transform;
        tilt.SetParent(feet, false);
        tilt.localScale = new Vector3(1f, 0.35f, 1f);
        Waves(tilt, "Pulse", softRing, rate: 1.6f, life: 0.8f, from: 0.4f, to: 1.4f, alpha: 0.8f);
    }

    static Transform Feet(Transform r)
    {
        var feet = new GameObject("Feet").transform;
        feet.SetParent(r, false);
        feet.localPosition = new Vector3(0f, FEET_Y, 0f);
        return feet;
    }
    #endregion

    #region 부품
    static void Save(string set, string name, System.Action<Transform> build, Color color)
    {
        var root = new GameObject(name);
        try
        {
            light.Clear();
            build(root.transform);
            var tint = root.AddComponent<FxTint>();
            tint.color = color;
            tint.lightParts = light.ToArray();
            PrefabUtility.SaveAsPrefabAsset(root, PathOf(set, name));
        }
        finally { Object.DestroyImmediate(root); }
    }

    static Transform Head(Transform r)
    {
        var head = new GameObject("Head").transform;
        head.SetParent(r, false);
        head.localPosition = new Vector3(0f, HEAD_Y, 0f);
        return head;
    }

    static SpriteRenderer Plain(Transform parent, string name, Sprite sprite, Color color, float alpha, string layer, int order, float scale)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localScale = Vector3.one * scale;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.color = new Color(color.r, color.g, color.b, alpha);
        sr.sortingLayerName = layer;
        sr.sortingOrder = order;
        return sr;
    }

    static SpriteRenderer Part(Transform parent, string name, Sprite sprite, Color color, float alpha, string layer, int order,
        float scale = 1f, float spin = 0f, float scalePulse = 0f, float alphaPulse = 0f, float speed = 4f, float phase = 0f)
    {
        var sr = Plain(parent, name, sprite, color, alpha, layer, order, scale);
        var p = sr.gameObject.AddComponent<FxPart>();
        p.spinSpeed = spin;
        p.scalePulse = scalePulse;
        p.alphaPulse = alphaPulse;
        p.pulseSpeed = speed;
        p.pulsePhase = phase;
        return sr;
    }

    static SpriteRenderer Burst(Transform parent, string name, Sprite sprite, Color color, float alpha, string layer, int order,
        float time, float from, float to, float fade)
    {
        var sr = Part(parent, name, sprite, color, alpha, layer, order);
        var p = sr.GetComponent<FxPart>();
        p.burstTime = time;
        p.startScale = from;
        p.endScale = to;
        p.fadeFrom = fade;
        return sr;
    }

    static ParticleSystem NewParticles(Transform parent, string name, Sprite sprite, bool loop)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.playOnAwake = true;
        main.loop = loop;
        main.duration = loop ? 1f : 0.1f;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        main.startSpeed = 0f;
        main.startColor = Color.white;
        main.maxParticles = 60;
        var col = ps.colorOverLifetime;
        col.enabled = true;
        col.color = Fade(loop ? 0f : 1f, 0.2f);
        var sheet = ps.textureSheetAnimation;
        sheet.enabled = true;
        sheet.mode = ParticleSystemAnimationMode.Sprites;
        sheet.SetSprite(0, sprite);
        var rend = go.GetComponent<ParticleSystemRenderer>();
        rend.sharedMaterial = mat;
        rend.sortingLayerName = FRONT;
        rend.sortingOrder = 8;
        return ps;
    }

    static Gradient Fade(float startAlpha, float fullAt)
    {
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(startAlpha, 0f), new GradientAlphaKey(1f, fullAt), new GradientAlphaKey(0f, 1f) });
        return g;
    }

    static ParticleSystem OneShot(Transform parent, string name, Sprite sprite, int count, float speed, float size, float life)
    {
        var ps = NewParticles(parent, name, sprite, false);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.6f, life);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.5f, speed);
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size);
        var em = ps.emission;
        em.rateOverTime = 0f;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.08f;
        return ps;
    }

    // 사방으로 튀는 알갱이 (stretch = 빛 꼬리)
    static void Sparks(Transform parent, string name, Sprite sprite, int count, float speed, float size, float life, bool stretch = false, bool spin = false)
    {
        var ps = OneShot(parent, name, sprite, count, speed, size, life);
        var lim = ps.limitVelocityOverLifetime;
        lim.enabled = true;
        lim.dampen = 0.25f;
        lim.limit = speed * 0.3f;
        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 1f), new Keyframe(1, 0f)));
        if (spin)
        {
            var main = ps.main;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            var rol = ps.rotationOverLifetime;
            rol.enabled = true;
            rol.z = new ParticleSystem.MinMaxCurve(-8f, 8f);
        }
        if (stretch)
        {
            var rend = ps.GetComponent<ParticleSystemRenderer>();
            rend.renderMode = ParticleSystemRenderMode.Stretch;
            rend.velocityScale = 0.05f;
            rend.lengthScale = 1.5f;
        }
    }

    // 바깥으로 천천히 퍼지며 커지는 흙먼지
    static void Puffs(Transform parent, string name, Sprite sprite, int count, float speed, float size, float life)
    {
        var ps = OneShot(parent, name, sprite, count, speed, size, life);
        var main = ps.main;
        main.startColor = new Color(1f, 1f, 1f, 0.55f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        var lim = ps.limitVelocityOverLifetime;
        lim.enabled = true;
        lim.dampen = 0.15f;
        lim.limit = speed * 0.25f;
        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 0.6f), new Keyframe(1, 1.5f)));
        var shape = ps.shape;
        shape.radius = 0.35f;
        ps.GetComponent<ParticleSystemRenderer>().sortingOrder = 3;
    }

    // 위로 튀었다 포물선으로 떨어지는 방울
    static void Droplets(Transform parent, string name, Sprite sprite, int count, float speed, float size, float life)
    {
        var ps = OneShot(parent, name, sprite, count, speed, size, life);
        var main = ps.main;
        main.gravityModifier = 2.2f;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 55f;
        shape.radius = 0.1f;
        shape.rotation = new Vector3(-90f, 0f, 0f); // 콘이 위(+y)를 향함
        var col = ps.colorOverLifetime;
        col.color = Fade(1f, 0.7f);
    }

    // 정해진 반경에서 생겼다 사라지는 반짝이 (flat = 머리 위 타원)
    static void Sparkles(Transform parent, string name, Sprite sprite, float rate, float radius, float size, float life, bool flat = false)
    {
        var ps = NewParticles(parent, name, sprite, true);
        var main = ps.main;
        main.startLifetime = life;
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.5f, size);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        var em = ps.emission;
        em.rateOverTime = rate;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = radius;
        shape.radiusThickness = 0.3f;
        if (flat)
            shape.scale = new Vector3(1f, 0.35f, 1f);
    }

    // 궤도를 도는 점
    static void Orbiters(Transform parent, string name, Sprite sprite, int count, float radius, float size, float orbit)
    {
        var ps = NewParticles(parent, name, sprite, true);
        var main = ps.main;
        main.startLifetime = 1f;
        main.startSize = size;
        var em = ps.emission;
        em.rateOverTime = count;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = radius;
        shape.radiusThickness = 0f;
        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.Local;
        vel.x = vel.y = vel.z = 0f;
        vel.orbitalZ = orbit;
    }

    // 짧게 번쩍이는 번개 조각 (반복)
    static void Crackle(Transform parent, string name, Sprite sprite, float rate, float radius, float size)
    {
        var ps = NewParticles(parent, name, sprite, true);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.06f, 0.12f);
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        var col = ps.colorOverLifetime;
        col.color = Fade(1f, 0.5f);
        var em = ps.emission;
        em.rateOverTime = rate;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = radius;
        shape.radiusThickness = 0.2f;
        shape.scale = new Vector3(1f, 0.35f, 1f);
    }

    // 위로 천천히 떠오르는 연기 (흰색보다 어둡게 = 색을 곱하면 탁한 색)
    static void Smoke(Transform parent, string name, Sprite sprite, int count, float speed, float size, float life)
    {
        var ps = OneShot(parent, name, sprite, count, speed, size, life);
        var main = ps.main;
        main.startColor = new Color(0.45f, 0.45f, 0.45f, 0.7f);
        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.Local;
        vel.x = new ParticleSystem.MinMaxCurve(0f, 0f); // y가 범위값이면 x·z도 같은 방식이어야 함
        vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
        vel.y = new ParticleSystem.MinMaxCurve(0.6f, 1.2f);
        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 0.6f), new Keyframe(1, 1.3f)));
        var shape = ps.shape;
        shape.radius = 0.25f;
        ps.GetComponent<ParticleSystemRenderer>().sortingOrder = 4;
    }

    // 동그랗게 바깥으로 번지는 연기 고리
    static void SmokeRing(Transform parent, string name, Sprite sprite, int count, float speed, float size, float life)
    {
        var ps = OneShot(parent, name, sprite, count, speed, size, life);
        var main = ps.main;
        main.startColor = new Color(0.5f, 0.5f, 0.5f, 0.75f);
        main.startSpeed = speed;
        var lim = ps.limitVelocityOverLifetime;
        lim.enabled = true;
        lim.dampen = 0.2f;
        lim.limit = speed * 0.2f;
        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 0.5f), new Keyframe(1, 1.3f)));
        var shape = ps.shape;
        shape.radius = 0.2f;
        shape.radiusThickness = 0f;
        ps.GetComponent<ParticleSystemRenderer>().sortingOrder = 4;
    }

    // 바깥으로 퍼지는 고리 (반복)
    static void Waves(Transform parent, string name, Sprite sprite, float rate, float life, float from, float to, float alpha)
    {
        var ps = NewParticles(parent, name, sprite, true);
        var main = ps.main;
        main.startLifetime = life;
        main.startSize = 1f;
        main.startColor = new Color(1f, 1f, 1f, alpha);
        var em = ps.emission;
        em.rateOverTime = rate;
        var shape = ps.shape;
        shape.enabled = false;
        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, from), new Keyframe(1, to)));
        var col = ps.colorOverLifetime;
        col.color = Fade(0f, 0.2f);
        var wr = ps.GetComponent<ParticleSystemRenderer>();
        wr.sortingLayerName = FRONT; // 타일 위
        wr.sortingOrder = 1;
    }

    static void LoadSprites()
    {
        glow = Load("ImmuneGlow");
        ring = Load("ImmuneRing");
        dash = Load("ImmuneDashRing");
        arc = Load("ImmuneArc");
        dot = Load("ImmuneDot");
        spark = Load("ImmuneSpark");
        shard = Load("ImmuneShard");
        bubble = Load("ImmuneBubble");
        puff = EnsureSprite("FxPuff", PuffPixel);
        softRing = EnsureSprite("FxSoftRing", SoftRingPixel);
        softDisc = EnsureSprite("FxSoftDisc", SoftDiscPixel);
        chevron = EnsureSprite("FxChevron", ChevronPixel);
        flame = EnsureSprite("FxFlame", FlamePixel);
        burst8 = EnsureSprite("FxBurst8", Burst8Pixel);
        star5 = EnsureSprite("FxStar5", Star5Pixel);
        spiral = EnsureSprite("FxSpiral", SpiralPixel);
        bolt = EnsureSprite("FxBolt", BoltPixel);
        crack = EnsureSprite("FxCrack", CrackPixel);
        splat = EnsureSprite("FxSplat", SplatPixel);
    }

    static Sprite Load(string name)
    {
        var s = AssetDatabase.LoadAssetAtPath<Sprite>($"{SPRITE_DIR}/{name}.png");
        if (s == null)
            Debug.LogWarning($"[CommonFxBuilder] 그림 없음: {SPRITE_DIR}/{name}.png (Tools/Enemy/Create Immune Shield Candidates로 생성)");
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

    static void SetupEffectMaker(string[] cellPaths, bool set3 = false, string review = null, int[] casterCells = null, int[] bulletCells = null)
    {
        System.Type type = System.Type.GetType("EffectMaker.EffectMakerSettings, Slime.EffectMaker");
        if (type == null)
        {
            Debug.LogWarning("[CommonFxBuilder] EffectMaker 설정 타입을 못 찾음 → EffectMaker 창에서 직접 칸을 고를 것");
            return;
        }
        object s = type.GetMethod("Load").Invoke(null, null);
        void Set(string field, object value) => type.GetField(field).SetValue(s, value);
        object Enum(string field, string v) => System.Enum.Parse(type.GetField(field).FieldType, v);
        int enemy = (int)System.Enum.Parse(type.Assembly.GetType("EffectMaker.SpawnTarget"), "NearestEnemy");
        int caster = (int)System.Enum.Parse(type.Assembly.GetType("EffectMaker.SpawnTarget"), "Caster");
        var targets = new int[9];
        for (int i = 0; i < 9; i++)
            targets[i] = set3 && (i < 3 || i >= 5) ? caster : enemy; // Set3: 범위 원·버프 = 시전자, 파동 = 적
        if (casterCells != null)
            foreach (int c in casterCells)
                targets[c] = caster;
        if (bulletCells != null) // 미니언 탄을 쏴서 닿은 자리에 이펙트 (적중 이펙트 확인용)
        {
            int bullet = (int)System.Enum.Parse(type.Assembly.GetType("EffectMaker.SpawnTarget"), "BulletHit");
            foreach (int c in bulletCells)
                targets[c] = bullet;
        }
        Set("cellPaths", cellPaths);
        Set("cellTargets", targets);
        Set("usage", review != null ? $"미니언 확인 - {review}" : set3 ? "공용 범위 원·파동·버프" : "공용 스플래시·스턴·스파크");
        if (review != null)
            Set("minionKey", review);
        Set("nameFilter", "");
        Set("casterType", Enum("casterType", "Minion"));
        Set("spawnTarget", Enum("spawnTarget", "NearestEnemy"));
        Set("followTarget", true);
        Set("interval", 1.6f);
        Set("loopTime", set3 ? 2f : 1.3f);   // 반복 이펙트를 켜 둘 시간
        if (set3)
            Set("interval", 2.4f);
        Set("maxLife", 2.5f);
        Set("effectScale", 1f);
        Set("offsetY", 0f);
        Set("enemySpeed", 30f);
        string folders = (string)type.GetField("folders").GetValue(s);
        if (!folders.Contains(DIR) && !folders.Contains("Assets/3.Prefabs/Effect"))
            Set("folders", folders + ";" + DIR);
        type.GetMethod("Save").Invoke(s, null);
    }
    #endregion

    #region 그림 (흰색, 지름 1 유닛)
    static Sprite EnsureSprite(string name, System.Func<float, float, Color> pixel)
    {
        string path = $"{SPRITE_DIR}/{name}.png";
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
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    static float R(float x, float y) => Mathf.Sqrt(x * x + y * y);

    static float SegDist(Vector2 p, Vector2 a, Vector2 b, out float t)
    {
        Vector2 ab = b - a;
        t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
        return (p - (a + ab * t)).magnitude;
    }

    // 다각형 안이면 테두리까지 거리(+), 밖이면 -
    static float PolyInside(Vector2 p, Vector2[] v)
    {
        bool inside = false;
        float min = float.MaxValue;
        for (int i = 0, j = v.Length - 1; i < v.Length; j = i++)
        {
            if ((v[i].y > p.y) != (v[j].y > p.y) && p.x < (v[j].x - v[i].x) * (p.y - v[i].y) / (v[j].y - v[i].y) + v[i].x)
                inside = !inside;
            min = Mathf.Min(min, SegDist(p, v[i], v[j], out _));
        }
        return inside ? min : -min;
    }

    static Vector2[] starVerts;

    // 통통한 5각 별 (가장자리 부드럽게)
    static Color Star5Pixel(float x, float y)
    {
        if (starVerts == null)
        {
            starVerts = new Vector2[10];
            for (int i = 0; i < 10; i++)
            {
                float a = (90f + i * 36f) * Mathf.Deg2Rad;
                float rr = i % 2 == 0 ? 0.95f : 0.48f;
                starVerts[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * rr;
            }
        }
        float d = PolyInside(new Vector2(x, y), starVerts);
        float a2 = Mathf.Clamp01(d / 0.03f + 0.5f);
        return new Color(1f, 1f, 1f, a2);
    }

    // 2바퀴 반 소용돌이 (가운데·바깥 흐림)
    static Color SpiralPixel(float x, float y)
    {
        float r = R(x, y);
        if (r > 0.97f) return Color.clear;
        float theta = Mathf.Atan2(y, x) / (Mathf.PI * 2f);
        float s = r / (0.9f / 2.5f) - theta;
        float f = Mathf.Repeat(s, 1f);
        float width = Mathf.Lerp(0.12f, 0.26f, r);
        float band = Mathf.Clamp01(1f - Mathf.Abs(f - 0.5f) / width);
        band = Mathf.SmoothStep(0f, 1f, band * 1.6f);
        float fade = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.97f, 0.8f, r)) * Mathf.SmoothStep(0.3f, 1f, Mathf.InverseLerp(0f, 0.12f, r));
        return new Color(1f, 1f, 1f, band * fade);
    }

    static readonly Vector2[] BOLT =
    {
        new Vector2(0.02f, -0.96f), new Vector2(0.2f, -0.5f), new Vector2(-0.14f, -0.18f),
        new Vector2(0.16f, 0.18f), new Vector2(-0.1f, 0.55f), new Vector2(0.04f, 0.96f),
    };

    // 세로 지그재그 번개 (가운데 굵고 끝 가늘게 + 빛 번짐)
    static Color BoltPixel(float x, float y)
    {
        var p = new Vector2(x, y);
        float best = float.MaxValue;
        for (int i = 0; i < BOLT.Length - 1; i++)
            best = Mathf.Min(best, SegDist(p, BOLT[i], BOLT[i + 1], out _));
        float taper = 1f - Mathf.Abs(y) * 0.65f;
        float core = Mathf.Clamp01(1f - best / (0.055f * taper));
        float halo = Mathf.Clamp01(1f - best / (0.2f * taper)) * 0.4f;
        return new Color(1f, 1f, 1f, Mathf.Max(Mathf.SmoothStep(0f, 1f, core * 1.5f), halo * halo * 2f));
    }

    // 바닥이 갈라진 금 7갈래 (들쭉날쭉, 끝이 가늘게)
    static Color CrackPixel(float x, float y)
    {
        var p = new Vector2(x, y);
        float[] angles = { 0f, 52f, 101f, 148f, 200f, 251f, 305f };
        float best = 0f;
        for (int k = 0; k < angles.Length; k++)
        {
            float a = angles[k] * Mathf.Deg2Rad;
            Vector2 dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            Vector2 nrm = new Vector2(-dir.y, dir.x);
            float len = 0.7f + 0.25f * Mathf.Abs(Mathf.Sin(k * 2.3f));
            Vector2 prev = Vector2.zero;
            for (int s = 1; s <= 4; s++)
            {
                float t = s / 4f;
                float jag = s == 4 ? 0f : ((s + k) % 2 == 0 ? 1f : -1f) * 0.07f;
                Vector2 cur = dir * len * t + nrm * jag;
                float d = SegDist(p, prev, cur, out float u);
                float along = Mathf.Lerp((s - 1) / 4f, t, u);
                float w = 0.05f * (1f - along * 0.8f);
                best = Mathf.Max(best, Mathf.Clamp01(1f - d / w));
                prev = cur;
            }
        }
        float center = Mathf.Clamp01(1f - R(x, y) / 0.14f);
        return new Color(1f, 1f, 1f, Mathf.Max(Mathf.SmoothStep(0f, 1f, best * 1.4f), center));
    }

    // 속이 찬 둥근 덩어리 (가장자리 부드럽게, 가운데 살짝 밝게)
    static Color PuffPixel(float x, float y)
    {
        float r = R(x, y);
        float a = Mathf.Clamp01((0.95f - r) / 0.08f);
        return new Color(1f, 1f, 1f, a * (0.82f + 0.18f * (1f - r)));
    }

    // 뾰족한 폭발 별 (긴 갈래 8 + 짧은 갈래 8 번갈아, 길이 들쭉날쭉)
    static Color Burst8Pixel(float x, float y)
    {
        float r = R(x, y);
        float u = Mathf.Repeat(Mathf.Atan2(y, x) / (Mathf.PI * 2f), 1f) * 16f;
        int idx = Mathf.FloorToInt(u);
        float k = u - idx;
        float tip = idx % 2 == 0 ? 0.8f + 0.16f * Mathf.Abs(Mathf.Sin(idx * 2.1f)) : 0.55f + 0.1f * Mathf.Abs(Mathf.Sin(idx * 1.7f));
        float spike = Mathf.Pow(1f - Mathf.Abs(k - 0.5f) * 2f, 1.8f);
        float edge = Mathf.Lerp(0.36f, tip, spike);
        float a = Mathf.Clamp01((edge - r) / 0.02f);
        return new Color(1f, 1f, 1f, a);
    }

    // 부드러운 테두리 (가우스 띠, 선이 딱딱하지 않게)
    static Color SoftRingPixel(float x, float y)
    {
        float r = R(x, y);
        float d = (r - 0.9f) / 0.06f;
        float band = Mathf.Exp(-d * d);
        float outer = Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(0.94f, 1f, r));
        return new Color(1f, 1f, 1f, band * outer);
    }

    // 가장자리로 갈수록 진해지는 원 (가운데 옅음, 끝은 부드럽게 사라짐)
    static Color SoftDiscPixel(float x, float y)
    {
        float r = R(x, y);
        if (r >= 1f) return Color.clear;
        float a = 0.25f + 0.75f * Mathf.Pow(r, 3f);
        a *= Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(0.82f, 1f, r));
        return new Color(1f, 1f, 1f, a);
    }

    // 위를 향한 꺾쇠 화살표 (굵게)
    static Color ChevronPixel(float x, float y)
    {
        var p = new Vector2(x, y);
        float d = Mathf.Min(SegDist(p, new Vector2(-0.6f, -0.25f), new Vector2(0f, 0.35f), out _), SegDist(p, new Vector2(0.6f, -0.25f), new Vector2(0f, 0.35f), out _));
        float core = Mathf.Clamp01((0.17f - d) / 0.03f);
        return new Color(1f, 1f, 1f, core);
    }

    // 만화 불꽃 (아래 둥글고 위로 뾰족, 가운데 밝게)
    static Color FlamePixel(float x, float y)
    {
        float a;
        float cy = -0.4f, rr = 0.48f;
        float dBall = R(x, y - cy);
        if (y <= cy)
            a = Mathf.Clamp01((rr - dBall) / 0.03f);
        else
        {
            float t = Mathf.InverseLerp(cy, 0.95f, y);
            float half = rr * Mathf.Pow(1f - t, 1.4f) * (1f + 0.25f * Mathf.Sin(t * 3.14f));
            float bend = 0.12f * Mathf.Sin(t * 2.2f) * t;
            a = Mathf.Clamp01((half - Mathf.Abs(x - bend)) / 0.03f);
        }
        float core = Mathf.Clamp01(1f - R(x * 1.6f, (y + 0.35f) * 1.1f) / 0.5f);
        return new Color(1f, 1f, 1f, a * (0.75f + 0.25f * core));
    }

    // 철퍽 얼룩 (울퉁불퉁 + 주변 방울)
    static Color SplatPixel(float x, float y)
    {
        float r = R(x, y);
        float th = Mathf.Atan2(y, x);
        float edge = 0.55f + 0.12f * Mathf.Sin(5f * th) + 0.06f * Mathf.Sin(9f * th + 1.3f);
        float body = Mathf.Clamp01((edge - r) / 0.03f);
        float rim = 0.6f + 0.4f * Mathf.SmoothStep(0f, 1f, r / edge);
        float a = body * rim;
        Vector3[] drops = { new Vector3(0.8f, 0.22f, 0.08f), new Vector3(-0.62f, 0.6f, 0.06f), new Vector3(-0.2f, -0.84f, 0.07f), new Vector3(0.56f, -0.62f, 0.05f), new Vector3(-0.86f, -0.2f, 0.045f) };
        foreach (var d in drops)
        {
            float dd = R(x - d.x, y - d.y);
            a = Mathf.Max(a, Mathf.Clamp01((d.z - dd) / 0.02f));
        }
        return new Color(1f, 1f, 1f, a);
    }
    #endregion
}
