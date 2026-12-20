using System.IO;
using UnityEditor;
using UnityEngine;

// (2026-12-19 사용자) 네크로멘서 기본 공격(카오스 폭발탄) 폭발 이펙트 = 얇은 선 원(PlayRing) 대신 고를 후보 → EffectMaker로 비교
// - 메뉴 Tools/Hero/Create Necromancer Splash Candidates (EffectMaker) → 3.Prefabs/Effect/NecroSplash 7개 (다시 실행하면 새로)
//   1 Current(지금 = SmallExplosion만) · 2 Chaos(공용 폭발형 보라) · 3 Void(보라 빛 + 어두운 연기 + 알갱이) · 4 Vortex(소용돌이가 빨려들었다 펑)
//   5 Goo(보라 점액 튐) · 6 Smoke(연기 고리 + 보라 조각) · 7 Wave(공용 파동형 보라)
//   반경 1 기준 → 게임은 폭발 반경(splashRadius)만큼 키움, EffectMaker 크기 = 1.5(기본 반경)
// - 고르기 = Tools/Hero/Use Necromancer Splash/N → HeroNecromancer 프리팹 splashHitPrefab (비우면 SmallExplosion)
public static partial class CommonFxBuilder
{
    const string NECRO_DIR = "Assets/3.Prefabs/Effect/NecroSplash";
    const string NECRO_HERO_PREFAB = "Assets/3.Prefabs/SlimeAbility/Hero/HeroNecromancer.prefab";
    const float NECRO_PREVIEW_RADIUS = 1.5f; // NecromancerHero.splashRadius 기본값

    static readonly Color NECRO_PURPLE = new Color(0.75f, 0.45f, 1f, 1f); // NecromancerHero.splashColor
    static readonly Color NECRO_DARK = new Color(0.32f, 0.1f, 0.5f, 1f);

    public static readonly string[] NECRO_NAMES =
    {
        "Necro_1_Current", "Necro_2_Chaos", "Necro_3_Void", "Necro_4_Vortex", "Necro_5_Goo", "Necro_6_Smoke", "Necro_7_Wave",
    };

    static string NecroPath(int i) => $"{NECRO_DIR}/{NECRO_NAMES[i]}.prefab";

    [MenuItem("Tools/Hero/Create Necromancer Splash Candidates (EffectMaker)")]
    public static void CreateNecroSplashCandidates()
    {
        Prepare(SET3);
        Directory.CreateDirectory(NECRO_DIR);
        AssetDatabase.Refresh();

        ScaledCopy("Assets/Resources/Effect/SmallExplosion.prefab", NecroPath(0), 1f / NECRO_PREVIEW_RADIUS); // 게임 반경 1.5에서 지금과 같은 크기
        TintedCopy(SPLASH_RES, NecroPath(1), 0.4f, NECRO_PURPLE); // 묵천 낙뢰와 같은 반경당 크기
        NecroSave(2, NecroVoid);
        NecroSave(3, NecroVortex);
        NecroSave(4, NecroGoo);
        NecroSave(5, NecroSmoke);
        TintedCopy(WAVE_RES, NecroPath(6), 1f, NECRO_PURPLE);
        AssetDatabase.SaveAssets();
        SetupNecroEffectMaker();
        Debug.Log($"[NecroSplash] 네크로멘서 폭발 후보 {NECRO_NAMES.Length}개 ({NECRO_DIR}) → Tools/Effect Maker [▶ 플레이] → Tools/Hero/Use Necromancer Splash/N");
    }

    [MenuItem("Tools/Hero/Use Necromancer Splash/1 Current")] static void UNS1() => UseNecroSplash(0);
    [MenuItem("Tools/Hero/Use Necromancer Splash/2 Chaos")] static void UNS2() => UseNecroSplash(1);
    [MenuItem("Tools/Hero/Use Necromancer Splash/3 Void")] static void UNS3() => UseNecroSplash(2);
    [MenuItem("Tools/Hero/Use Necromancer Splash/4 Vortex")] static void UNS4() => UseNecroSplash(3);
    [MenuItem("Tools/Hero/Use Necromancer Splash/5 Goo")] static void UNS5() => UseNecroSplash(4);
    [MenuItem("Tools/Hero/Use Necromancer Splash/6 Smoke")] static void UNS6() => UseNecroSplash(5);
    [MenuItem("Tools/Hero/Use Necromancer Splash/7 Wave")] static void UNS7() => UseNecroSplash(6);

    public static void UseNecroSplash(int i)
    {
        var fx = AssetDatabase.LoadAssetAtPath<GameObject>(NecroPath(i));
        if (fx == null)
        {
            Debug.LogWarning($"[NecroSplash] 후보 없음: {NecroPath(i)} → Create Necromancer Splash Candidates 먼저");
            return;
        }
        GameObject root = PrefabUtility.LoadPrefabContents(NECRO_HERO_PREFAB);
        try
        {
            var necro = root.GetComponent<NecromancerHero>();
            if (necro == null)
            {
                Debug.LogWarning($"[NecroSplash] {NECRO_HERO_PREFAB} 에 NecromancerHero 없음");
                return;
            }
            necro.splashHitPrefab = fx;
            PrefabUtility.SaveAsPrefabAsset(root, NECRO_HERO_PREFAB);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        Debug.Log($"[NecroSplash] 네크로멘서 기본 공격 폭발 = {fx.name}");
    }

    static void NecroSave(int i, System.Action<Transform> build)
    {
        var root = new GameObject(NECRO_NAMES[i]);
        try
        {
            light.Clear();
            build(root.transform);
            var tint = root.AddComponent<FxTint>();
            tint.color = NECRO_PURPLE;
            tint.lightParts = light.ToArray();
            AssetDatabase.DeleteAsset(NecroPath(i));
            PrefabUtility.SaveAsPrefabAsset(root, NecroPath(i));
        }
        finally { Object.DestroyImmediate(root); }
    }

    // 3 Void: 가운데 흰빛 번쩍 + 꽉 찬 보라 빛이 퍼짐 + 어두운 연기 + 알갱이
    static void NecroVoid(Transform r)
    {
        light.Add(Burst(r, "Core", glow, W, 1f, FRONT, 6, time: 0.14f, from: 0.3f, to: 0.8f, fade: 0f).transform);
        Burst(r, "Disc", softDisc, W, 0.75f, BACK, 0, time: 0.28f, from: 0.4f, to: 1.9f, fade: 0.2f);
        Puffs(r, "Smoke", puff, 8, 2.2f, 0.55f, 0.45f);
        SetSmokeColor(r.Find("Smoke"), NECRO_DARK);
        Sparks(r, "Sparks", spark, 8, 5f, 0.16f, 0.3f);
    }

    // 4 Vortex: 소용돌이가 돌며 안으로 빨려듦 → 0.15초 뒤 펑(별 모양 + 빛) + 점 흩어짐
    static void NecroVortex(Transform r)
    {
        Burst(r, "Spiral", spiral, W, 0.9f, FRONT, 4, time: 0.18f, from: 1.6f, to: 0.3f, fade: 0.5f).GetComponent<FxPart>().spinSpeed = -720f;
        var pop = Burst(r, "Pop", burst8, W, 1f, FRONT, 5, time: 0.22f, from: 0.3f, to: 1.5f, fade: 0.3f);
        pop.GetComponent<FxPart>().delay = 0.15f;
        var flash = Burst(r, "Flash", glow, W, 0.9f, BACK, 0, time: 0.2f, from: 0.6f, to: 1.8f, fade: 0.1f);
        flash.GetComponent<FxPart>().delay = 0.15f;
        light.Add(flash.transform);
        var dots = OneShot(r, "Dots", dot, 10, 5f, 0.12f, 0.3f);
        var main = dots.main;
        main.startDelay = 0.15f;
    }

    // 5 Goo: 보라 점액이 철퍽 + 방울이 튐 + 바닥 빛
    static void NecroGoo(Transform r)
    {
        var s = Burst(r, "Splat", splat, W, 1f, FRONT, 4, time: 0.3f, from: 0.4f, to: 1.6f, fade: 0.45f);
        s.transform.localRotation = Quaternion.Euler(0, 0, 25f);
        Burst(r, "Glow", softDisc, W, 0.5f, BACK, 0, time: 0.25f, from: 0.6f, to: 1.6f, fade: 0.2f);
        Droplets(r, "Drops", dot, 9, 4f, 0.18f, 0.4f);
    }

    // 6 Smoke: 보라 연기 고리가 바깥으로 번짐 + 가운데 빛 + 조각이 튐
    static void NecroSmoke(Transform r)
    {
        light.Add(Burst(r, "Core", glow, W, 0.9f, FRONT, 6, time: 0.16f, from: 0.4f, to: 1f, fade: 0f).transform);
        SmokeRing(r, "Ring", puff, 14, 3.2f, 0.55f, 0.45f);
        SetSmokeColor(r.Find("Ring"), Color.Lerp(NECRO_DARK, Color.white, 0.35f));
        Sparks(r, "Shards", shard, 7, 5.5f, 0.2f, 0.28f, stretch: true);
    }

    // 연기 기본 회색 → 보라 계열 (FxTint가 곱하므로 밝은 값으로)
    static void SetSmokeColor(Transform t, Color c)
    {
        if (t == null || !t.TryGetComponent(out ParticleSystem ps))
            return;
        var main = ps.main;
        main.startColor = new Color(Mathf.Clamp01(c.r * 2f), Mathf.Clamp01(c.g * 2f), Mathf.Clamp01(c.b * 1.6f), 0.7f);
    }

    static void SetupNecroEffectMaker()
    {
        System.Type type = System.Type.GetType("EffectMaker.EffectMakerSettings, Slime.EffectMaker");
        if (type == null)
        {
            Debug.LogWarning("[NecroSplash] EffectMaker 설정 타입을 못 찾음 → EffectMaker 창에서 칸을 직접 고를 것");
            return;
        }
        object s = type.GetMethod("Load").Invoke(null, null);
        void Set(string field, object value) => type.GetField(field).SetValue(s, value);
        object Enum(string field, string v) => System.Enum.Parse(type.GetField(field).FieldType, v);
        var cells = new string[9];
        var targets = new int[9];
        for (int i = 0; i < 9; i++)
        {
            cells[i] = i < NECRO_NAMES.Length ? NecroPath(i) : "";
            targets[i] = -1;
        }
        Set("cellPaths", cells);
        Set("cellTargets", targets);
        Set("usage", "네크로멘서 기본 공격 폭발");
        Set("nameFilter", "");
        Set("casterType", Enum("casterType", "Slime"));
        Set("spawnTarget", Enum("spawnTarget", "NearestEnemy"));
        Set("followTarget", false);
        Set("interval", 1.2f);
        Set("loopTime", 1f);
        Set("maxLife", 1.5f);
        Set("effectScale", NECRO_PREVIEW_RADIUS); // 게임 = 반경만큼 키움
        Set("offsetY", 0f);
        Set("enemySpeed", 30f);
        string folders = (string)type.GetField("folders").GetValue(s);
        if (!folders.Contains(NECRO_DIR) && !folders.Contains("Assets/3.Prefabs/Effect"))
            Set("folders", folders + ";" + NECRO_DIR);
        type.GetMethod("Save").Invoke(s, null);
    }
}
