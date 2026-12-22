using System.IO;
using UnityEditor;
using UnityEngine;

// (2026-12-22 사용자) 드래곤 슬레이어 효과 후보 → EffectMaker로 비교
//   1차(그림 겹치기)는 "너무 밋밋, 그냥 그림 같음" + "불느낌만보다 붉은 빛(날카로운 칼) 느낌" + "비검은 날아가는 칼에 효과가 중요" → 다시 만듦
//   ① 드래곤 슬래시 (지금 = 임시 Explosion) ② 화상 적 스턴 순간 (지금 = 일반 Hit) ③ 날아가는 비검마다 붙는 효과 (지금 = 없음)
//   붉은 칼빛 = 새 셰이더 Slime/SpriteSlashSweep(원형 칼빛 한 바퀴) · Slime/SpriteSlashLine(곧은 칼자국) + FxSweep(시간 진행)
// - 메뉴 Tools/Hero/Create Dragon Slayer Fx Candidates (EffectMaker): 3.Prefabs/Effect/DragonSlayer 에 후보 (다시 실행하면 새로 만듦)
//     1~4 = 드래곤 슬래시 (한 번, 용사 자리, 반경 2.25 기준 = 공격 범위 1.5 × 1.5, +x = 휘두르는 방향)
//     5~6 = 화상 적 스턴 (한 번, 맞은 적)
//     7~9 = 날아가는 비검 (칼 자식, 칼끝 = +x, 월드 크기) → EffectMaker 칸은 Preview_Fly_N (비검이 돌다 날아가는 미리보기)
// - 메뉴 Tools/Hero/Use Dragon Slash Fx/N · Use Dragon Burn Stun Fx/N · Use Dragon Flying Sword Fx/N
// - (2026-12-22 사용자 "바뀐 이펙트들 보고 싶다") 메뉴 Tools/Hero/Show Applied Hero Fx (EffectMaker)/1 · 2: 지금까지 적용한 이펙트를 EffectMaker 칸에
public static class DragonSlayerFxBuilder
{
    const string DIR = "Assets/3.Prefabs/Effect/DragonSlayer";
    const string MATERIAL_PATH = DIR + "/DragonSlayerParticle.mat";
    const string SPRITE_DIR = "Assets/2.Sprites/Effect";
    const string QUAD_PATH = "Assets/3.Prefabs/Effect/Swordmaster/AuraQuad.png"; // 흰 사각형 Full Rect 1유닛 (제일검 빌더가 만듦)
    const string SWORD_SPRITE = "Assets/2.Sprites/Hero/Weapon/DragonSlayer_Sword.png";
    const string SLASH_PREFAB = "Assets/3.Prefabs/Hero/Skill/DragonSlayer/2_DragonSlash.prefab";
    const string SWORD_PREFAB = "Assets/3.Prefabs/Hero/Skill/DragonSlayer/1_FlyingSword.prefab";
    const string SPIRAL_PREFAB = "Assets/3.Prefabs/Hero/Skill/DragonSlayer/1_FlyingSword_Fx.prefab";
    const string PACK = "Assets/CartoonVFX9X/ActionGameVFX/Particles/";
    const string EXPLOSION = "Assets/Resources/Effect/Explosion.prefab"; // 드래곤 슬래시 원래 효과 (EffectType.Explosion, 반경 × 0.5 앞)
    const string SLASH1_WITH_EXPLOSION = DIR + "/Preview_Slash_1_WithExplosion.prefab";
    const string FRONT = "OverDefault";
    const float DESIGN_RADIUS = 2.25f;

    static readonly Color RED = new Color(1f, 0.12f, 0.15f, 1f);
    static readonly Color HOT = new Color(1f, 0.45f, 0.4f, 1f);
    static readonly Color EDGE = new Color(1f, 0.95f, 0.92f, 1f);
    static readonly Color DEEP = new Color(0.45f, 0.02f, 0.06f, 1f);
    static readonly Color PACK_TINT = new Color(1f, 0.22f, 0.25f, 1f);

    public static readonly string[] SLASH_NAMES = { "Slash_1_CrimsonMoon", "Slash_2_TwinFang", "Slash_3_Vortex", "Slash_4_Rend" };
    public static readonly string[] STUN_NAMES = { "BurnStun_5_RedX", "BurnStun_6_Brand" };
    public static readonly string[] FLY_NAMES = { "Fly_7_RedEdge", "Fly_8_Afterimage", "Fly_9_Comet" };
    static readonly string[] OLD_NAMES = { "Slash_1_FireRing", "Slash_2_DragonClaw", "Slash_3_Inferno", "Slash_4_Crescent", "Slash_3_RedCrescents", "BurnStun_5_Flare", "BurnStun_6_Brand", "Launch_7_Flare", "Launch_8_Roar" };

    static string PathOf(string name) => $"{DIR}/{name}.prefab";
    static string PreviewOf(string name) => $"{DIR}/Preview_{name}.prefab";

    static Sprite quad, glow, spark, swordSprite;
    static Material particleMat, sweepMat, sweepThinMat, sweepHalfMat, sweepSmallMat, lineMat, lineGlowMat;

    #region 메뉴
    [MenuItem("Tools/Hero/Create Dragon Slayer Fx Candidates (EffectMaker)")]
    public static void CreateCandidates()
    {
        Directory.CreateDirectory(DIR);
        foreach (string old in OLD_NAMES) // 1차 후보 정리 (BurnStun_6_Brand는 같은 이름으로 다시 만듦)
            AssetDatabase.DeleteAsset(PathOf(old));
        LoadAssets();
        System.Action<Transform>[] slashes = { Slash1, Slash2, Slash3, Slash4 };
        System.Action<Transform>[] stuns = { Stun5, Stun6 };
        System.Action<Transform>[] flies = { Fly7, Fly8, Fly9 };
        for (int i = 0; i < SLASH_NAMES.Length; i++)
            Save(SLASH_NAMES[i], slashes[i]);
        for (int i = 0; i < STUN_NAMES.Length; i++)
            Save(STUN_NAMES[i], stuns[i]);
        for (int i = 0; i < FLY_NAMES.Length; i++)
        {
            Save(FLY_NAMES[i], flies[i]);
            SaveFlyPreview(FLY_NAMES[i]);
        }
        SaveSlash1WithExplosion();
        AssetDatabase.SaveAssets();
        SetupCandidateCells();
        Debug.Log($"[DragonSlayerFxBuilder] 후보 → {DIR}. EffectMaker 칸 1~4 드래곤 슬래시 · 5~6 화상 스턴 · 7~9 날아가는 비검");
    }

    [MenuItem("Tools/Hero/Show Dragon Slayer Fx Candidates (EffectMaker)")]
    public static void SetupCandidateCells()
    {
        var paths = new string[9];
        var targets = new string[9];
        for (int i = 0; i < 4; i++)
        {
            paths[i] = PathOf(SLASH_NAMES[i]);
            targets[i] = "Caster";
        }
        for (int i = 0; i < 2; i++)
        {
            paths[4 + i] = PathOf(STUN_NAMES[i]);
            targets[4 + i] = "NearestEnemy";
        }
        for (int i = 0; i < 3; i++)
        {
            paths[6 + i] = PreviewOf(FLY_NAMES[i]);
            targets[6 + i] = "Caster";
        }
        SetCells(paths, targets, "드래곤 슬레이어 붉은 칼빛 (1~4 슬래시 · 5~6 화상 스턴 · 7~9 날아가는 비검)", DIR, 2.2f);
    }

    // (2026-12-22 사용자 확정) 슬래시 1 CrimsonMoon(원래 폭발과 같이) · 화상 스턴 6 Brand · 날아가는 비검 8 Afterimage
    [MenuItem("Tools/Hero/Create & Apply Dragon Slayer Fx (CrimsonMoon · Brand · Afterimage)")]
    public static void CreateAndApplyChosen()
    {
        CreateCandidates();
        UseSlash(0);
        UseStun(1);
        UseFly(1);
        ShowApplied2();
    }

    [MenuItem("Tools/Hero/Use Dragon Slash Fx/1 CrimsonMoon")] static void US1() => UseSlash(0);
    [MenuItem("Tools/Hero/Use Dragon Slash Fx/2 TwinFang")] static void US2() => UseSlash(1);
    [MenuItem("Tools/Hero/Use Dragon Slash Fx/3 Vortex")] static void US3() => UseSlash(2);
    [MenuItem("Tools/Hero/Use Dragon Slash Fx/4 Rend")] static void US4() => UseSlash(3);
    [MenuItem("Tools/Hero/Use Dragon Slash Fx/None (임시 Explosion)")] static void US0() => UseSlash(-1);
    [MenuItem("Tools/Hero/Use Dragon Burn Stun Fx/5 RedX")] static void UB5() => UseStun(0);
    [MenuItem("Tools/Hero/Use Dragon Burn Stun Fx/6 Brand")] static void UB6() => UseStun(1);
    [MenuItem("Tools/Hero/Use Dragon Burn Stun Fx/None")] static void UB0() => UseStun(-1);
    [MenuItem("Tools/Hero/Use Dragon Flying Sword Fx/7 RedEdge")] static void UF7() => UseFly(0);
    [MenuItem("Tools/Hero/Use Dragon Flying Sword Fx/8 Afterimage")] static void UF8() => UseFly(1);
    [MenuItem("Tools/Hero/Use Dragon Flying Sword Fx/9 Comet")] static void UF9() => UseFly(2);
    [MenuItem("Tools/Hero/Use Dragon Flying Sword Fx/None")] static void UF0() => UseFly(-1);

    public static void UseSlash(int i) => Apply(SLASH_PREFAB, i < 0 ? null : SLASH_NAMES[i], (r, fx) => r.GetComponent<DragonSlayerSlashSkill>().slashFxPrefab = fx);
    public static void UseStun(int i) => Apply(SLASH_PREFAB, i < 0 ? null : STUN_NAMES[i], (r, fx) => r.GetComponent<DragonSlayerSlashSkill>().burnStunFxPrefab = fx);
    public static void UseFly(int i) => Apply(SWORD_PREFAB, i < 0 ? null : FLY_NAMES[i], (r, fx) => r.GetComponent<DragonSlayerFlyingSwordSkill>().launchFxPrefab = fx);

    static void Apply(string target, string name, System.Action<GameObject, GameObject> set)
    {
        GameObject fx = null;
        if (name != null)
        {
            fx = AssetDatabase.LoadAssetAtPath<GameObject>(PathOf(name));
            if (fx == null)
            {
                Debug.LogWarning($"[DragonSlayerFxBuilder] 후보 없음: {PathOf(name)} → Create Dragon Slayer Fx Candidates 먼저");
                return;
            }
        }
        GameObject root = PrefabUtility.LoadPrefabContents(target);
        try
        {
            set(root, fx);
            PrefabUtility.SaveAsPrefabAsset(root, target);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        Debug.Log($"[DragonSlayerFxBuilder] {Path.GetFileNameWithoutExtension(target)} = {(fx != null ? fx.name : "없음")}");
    }

    // ---- 지금까지 적용한 이펙트 보기 (2026-12-22)
    [MenuItem("Tools/Hero/Show Applied Hero Fx (EffectMaker)/1 Ranger · Knight · Necromancer · Gunslinger")]
    public static void ShowApplied1()
    {
        SetCells(new[]
        {
            "Assets/3.Prefabs/Effect/RangerArrow/Eye_2_Pierce.prefab",
            "Assets/3.Prefabs/Effect/RangerArrow/Rain_7_Glow.prefab",
            "Assets/3.Prefabs/Effect/RangerArrow/Rain_8_Laser.prefab",
            "Assets/3.Prefabs/Effect/KnightSkill/Preview_Greatsword_10_WithSword.prefab",
            "Assets/3.Prefabs/Effect/KnightSkill/Preview_Blade_12_Trail.prefab",
            "Assets/3.Prefabs/Effect/NecroGhost/Preview_Spirit_C_Wild.prefab",
            "Assets/3.Prefabs/Effect/GunslingerRay/Ray_5_Beam.prefab",
        }, new[] { "Projectile", "Projectile", "Projectile", "NearestEnemy", "Caster", "Projectile", "CasterToEnemy" },
        "적용된 이펙트 1: 매의 눈 · 화살비 7 · 8 · 심판의 대검(칼 포함) · 칼날 회오리(칼 포함) · 망령 · 총잡이 레이", null, 1.4f);
        Debug.Log("[DragonSlayerFxBuilder] EffectMaker 칸 = 1 매의 눈 · 2·3 화살비 · 4 심판의 대검 · 5 칼날 회오리 · 6 망령 · 7 총잡이 레이");
    }

    [MenuItem("Tools/Hero/Show Applied Hero Fx (EffectMaker)/2 Swordmaster · Dragon Slayer")]
    public static void ShowApplied2()
    {
        SetCells(new[]
        {
            "Assets/3.Prefabs/Effect/Swordmaster/Stance_4_Aurora.prefab",
            "Assets/3.Prefabs/Effect/Swordmaster/Crit_9_GoldBlueX.prefab",
            "Assets/3.Prefabs/Effect/Swordmaster/DashEnd_7_Iaido.prefab",
            SLASH1_WITH_EXPLOSION,
            PathOf(STUN_NAMES[1]),
            PreviewOf(FLY_NAMES[1]),
        }, new[] { "Caster", "NearestEnemy", "Caster", "Caster", "NearestEnemy", "Caster" },
        "적용된 이펙트 2: 제일검(자세 오로라 · 확정 치명타 X자 · 질주 끝 일섬) · 드래곤 슬레이어(슬래시 붉은 달 + 폭발 · 화상 스턴 낙인 · 비검 잔상)", null, 2.2f);
        Debug.Log("[DragonSlayerFxBuilder] EffectMaker 칸 = 제일검 1 자세 오로라 · 2 확정 치명타 · 3 질주 끝 / 드래곤 슬레이어 4 슬래시(+폭발) · 5 화상 스턴 · 6 날아가는 비검");
    }

    // EffectMaker 미리보기: 슬래시 1 + 원래 폭발(반경 × 0.5 앞) = 게임과 같은 조합
    static void SaveSlash1WithExplosion()
    {
        var slash = AssetDatabase.LoadAssetAtPath<GameObject>(PathOf(SLASH_NAMES[0]));
        var boom = AssetDatabase.LoadAssetAtPath<GameObject>(EXPLOSION);
        if (slash == null || boom == null)
        {
            Debug.LogWarning($"[DragonSlayerFxBuilder] 미리보기 못 만듦: {PathOf(SLASH_NAMES[0])} / {EXPLOSION}");
            return;
        }
        var root = new GameObject("Preview_Slash_1_WithExplosion");
        try
        {
            PrefabUtility.InstantiatePrefab(slash, root.transform);
            var b = (GameObject)PrefabUtility.InstantiatePrefab(boom, root.transform);
            b.transform.localPosition = new Vector3(DESIGN_RADIUS * 0.5f, 0f, 0f);
            PrefabUtility.SaveAsPrefabAsset(root, SLASH1_WITH_EXPLOSION);
        }
        finally { Object.DestroyImmediate(root); }
    }

    static void SetCells(string[] paths, string[] targetNames, string usage, string folder, float interval)
    {
        System.Type type = System.Type.GetType("EffectMaker.EffectMakerSettings, Slime.EffectMaker");
        if (type == null)
        {
            Debug.LogWarning("[DragonSlayerFxBuilder] EffectMaker 설정 타입을 못 찾음");
            return;
        }
        object s = type.GetMethod("Load").Invoke(null, null);
        void Set(string field, object value) => type.GetField(field).SetValue(s, value);
        object Enum(string field, string v) => System.Enum.Parse(type.GetField(field).FieldType, v);
        System.Type targetType = type.Assembly.GetType("EffectMaker.SpawnTarget");
        var cells = new string[9];
        var targets = new int[9];
        for (int i = 0; i < 9; i++)
        {
            cells[i] = i < paths.Length && paths[i] != null ? paths[i] : "";
            targets[i] = (int)System.Enum.Parse(targetType, i < targetNames.Length && targetNames[i] != null ? targetNames[i] : "Caster");
            if (cells[i] != "" && AssetDatabase.LoadAssetAtPath<GameObject>(cells[i]) == null)
                Debug.LogWarning($"[DragonSlayerFxBuilder] 칸 {i + 1} 프리팹 없음: {cells[i]}");
        }
        Set("cellPaths", cells);
        Set("cellTargets", targets);
        Set("usage", usage);
        Set("nameFilter", "");
        Set("casterType", Enum("casterType", "Slime"));
        Set("spawnTarget", Enum("spawnTarget", "Caster"));
        Set("followTarget", true);
        Set("interval", interval);
        Set("loopTime", 2f);
        Set("maxLife", 2.5f);
        Set("effectScale", 1f);
        Set("offsetY", 0f);
        Set("enemySpeed", 40f);
        if (folder != null)
        {
            string folders = (string)type.GetField("folders").GetValue(s);
            if (!folders.Contains(folder) && !folders.Contains("Assets/3.Prefabs/Effect"))
                Set("folders", folders + ";" + folder);
        }
        type.GetMethod("Save").Invoke(s, null);
    }
    #endregion

    #region 드래곤 슬래시 1~4 (반경 2.25, +x = 휘두르는 방향, 한 번)
    // 1 CrimsonMoon: 붉은 칼빛이 한 바퀴 휘감음 (흰 날이 앞장, 지나간 자리에 붉은 결) + 안쪽 얇은 두 번째 칼빛 + 바깥으로 튀는 붉은 칼 불티 + 가운데 붉은 번쩍
    static void Slash1(Transform r)
    {
        Sweep(r, "Moon", sweepMat, DESIGN_RADIUS, 0f, 0f, 0.2f, 1.35f, 0.02f, 0.16f, 3);
        Sweep(r, "MoonInner", sweepThinMat, DESIGN_RADIUS * 0.68f, 20f, 0.04f, 0.2f, 1.35f, 0.02f, 0.14f, 4);
        Flash(r, "Flash", HOT, 1.6f, 0.16f, 5);
        RingSparks(r, "Sparks", DESIGN_RADIUS * 0.9f, 26, 0.06f);
    }

    // 2 TwinFang: 앞뒤에서 반 바퀴씩 두 칼빛이 동시에 휘감음 (쌍날, 바깥 굵게 + 안쪽 얇게 한 겹 더) + 불티
    //   (1차는 팩 Slash_FX_44를 붉게 물들여 겹쳤으나 크고 흐린 덩어리로 보여 뺌)
    static void Slash2(Transform r)
    {
        Sweep(r, "FangA", sweepHalfMat, DESIGN_RADIUS, 90f, 0f, 0.15f, 1.5f, 0.02f, 0.15f, 3);
        Sweep(r, "FangB", sweepHalfMat, DESIGN_RADIUS, 270f, 0f, 0.15f, 1.5f, 0.02f, 0.15f, 3);
        Sweep(r, "FangA2", sweepHalfMat, DESIGN_RADIUS * 0.62f, 110f, 0.05f, 0.15f, 1.5f, 0.02f, 0.13f, 4);
        Sweep(r, "FangB2", sweepHalfMat, DESIGN_RADIUS * 0.62f, 290f, 0.05f, 0.15f, 1.5f, 0.02f, 0.13f, 4);
        Flash(r, "Flash", HOT, 1.4f, 0.14f, 5);
        RingSparks(r, "Sparks", DESIGN_RADIUS * 0.85f, 22, 0.05f);
    }

    // 3 Vortex: 세 겹 칼빛이 안쪽부터 차례로 휘몰아쳐 범위 끝까지 (소용돌이) + 마지막에 날 고리 + 불티
    //   (1차는 팩 Slash_FX_39 네 개를 붉게 물들였으나 크고 흐린 덩어리로 보여 뺌)
    static void Slash3(Transform r)
    {
        Sweep(r, "Inner", sweepMat, DESIGN_RADIUS * 0.45f, 0f, 0f, 0.14f, 1.35f, 0.0f, 0.12f, 5);
        Sweep(r, "Middle", sweepMat, DESIGN_RADIUS * 0.72f, 120f, 0.05f, 0.15f, 1.35f, 0.0f, 0.12f, 4);
        Sweep(r, "Outer", sweepMat, DESIGN_RADIUS, 240f, 0.1f, 0.16f, 1.35f, 0.02f, 0.14f, 3);
        Sweep(r, "EdgeRing", sweepThinMat, DESIGN_RADIUS * 1.02f, 240f, 0.12f, 0.16f, 1.35f, 0.02f, 0.14f, 6);
        RingSparks(r, "Sparks", DESIGN_RADIUS * 0.9f, 24, 0.16f);
    }

    // 4 Rend: 빠른 칼빛 한 바퀴 + 이어서 범위 안 여기저기 붉은 칼자국이 연달아 그어짐 (난도질) + 불티
    static void Slash4(Transform r)
    {
        Sweep(r, "Sweep", sweepMat, DESIGN_RADIUS, 0f, 0f, 0.12f, 1.35f, 0f, 0.12f, 3);
        var rng = new System.Random(7);
        for (int i = 0; i < 6; i++)
        {
            float ang = (float)rng.NextDouble() * 360f;
            float dist = 0.4f + (float)rng.NextDouble() * 1.1f;
            Vector3 pos = Quaternion.Euler(0, 0, ang) * new Vector3(dist, 0f, 0f);
            float rot = ang + 90f + ((float)rng.NextDouble() - 0.5f) * 70f;
            Line(r, $"Cut{i}", lineMat, 2.4f, 0.55f, pos, rot, 0.08f + i * 0.035f, 0.06f, 0.05f, 0.14f, 6 + i);
        }
        RingSparks(r, "Sparks", DESIGN_RADIUS * 0.6f, 24, 0.1f);
    }
    #endregion

    #region 화상 스턴 5~6 (맞은 적, 한 번)
    // 5 RedX: 붉은 칼자국 두 줄이 X자로 그어짐 + 붉은 번쩍 + 칼 불티
    static void Stun5(Transform r)
    {
        Line(r, "CutA", lineMat, 1.5f, 0.45f, Vector3.zero, -45f, 0f, 0.06f, 0.06f, 0.15f, 6);
        Line(r, "CutB", lineMat, 1.5f, 0.45f, Vector3.zero, 45f, 0.07f, 0.06f, 0.06f, 0.15f, 7);
        Flash(r, "Flash", HOT, 0.9f, 0.14f, 5);
        PointSparks(r, "Sparks", 12, 0.05f);
    }

    // 6 Brand: 작은 붉은 칼빛이 적을 한 바퀴 휘감고 + 가로 칼자국 + 칼 불티 (낙인)
    static void Stun6(Transform r)
    {
        Sweep(r, "Ring", sweepSmallMat, 0.7f, 0f, 0f, 0.13f, 1.35f, 0.02f, 0.14f, 5);
        Line(r, "Cut", lineMat, 1.6f, 0.45f, Vector3.zero, 15f, 0.08f, 0.06f, 0.06f, 0.15f, 7);
        Flash(r, "Flash", HOT, 0.8f, 0.12f, 4);
        PointSparks(r, "Sparks", 10, 0.1f);
    }
    #endregion

    #region 날아가는 비검 7~9 (칼 자식, 칼끝 = +x, 월드 크기, 칼이 멈추면 FlyingSwordSpiral이 떼어 내고 꼬리만 사라지게 함)
    // 7 RedEdge: 칼날을 감싼 붉은 칼빛 + 날카로운 붉은 꼬리(흰 심 + 붉은 겉) + 떨어지는 칼 불티
    static void Fly7(Transform r)
    {
        BladeGlow(r, 1.35f, 0.55f);
        Trail(r, "TrailRed", 0.42f, 0.16f, RED, 0.85f, 2);
        Trail(r, "TrailCore", 0.1f, 0.1f, EDGE, 1f, 3);
        DistanceSparks(r, "Sparks", 5f, 0.25f);
    }

    // 8 Afterimage: 칼빛 + 붉은 칼 잔상이 줄줄이 남음 + 얇은 꼬리
    static void Fly8(Transform r)
    {
        BladeGlow(r, 1.3f, 0.5f);
        Afterimages(r);
        Trail(r, "TrailCore", 0.12f, 0.12f, HOT, 0.9f, 3);
        DistanceSparks(r, "Sparks", 3f, 0.2f);
    }

    // 9 Comet: 날아가는 순간 붉은 번쩍 + 굵고 긴 붉은 꼬리 + 흰 심 + 많은 칼 불티 (가장 화려)
    static void Fly9(Transform r)
    {
        BladeGlow(r, 1.45f, 0.7f);
        Flash(r, "LaunchFlash", HOT, 1.4f, 0.14f, 5);
        Trail(r, "TrailRed", 0.7f, 0.3f, RED, 0.9f, 2);
        Trail(r, "TrailHot", 0.32f, 0.2f, HOT, 1f, 3);
        Trail(r, "TrailCore", 0.1f, 0.14f, EDGE, 1f, 4);
        DistanceSparks(r, "Sparks", 9f, 0.3f);
    }

    // EffectMaker 미리보기: 비검 프리팹 복사 → 1.2초 돌다 이 효과를 달고 4만큼 날아감
    static void SaveFlyPreview(string name)
    {
        var spiralAsset = AssetDatabase.LoadAssetAtPath<GameObject>(SPIRAL_PREFAB);
        var fx = AssetDatabase.LoadAssetAtPath<GameObject>(PathOf(name));
        if (spiralAsset == null || fx == null)
        {
            Debug.LogWarning($"[DragonSlayerFxBuilder] 미리보기 못 만듦: {SPIRAL_PREFAB} / {name}");
            return;
        }
        var go = (GameObject)PrefabUtility.InstantiatePrefab(spiralAsset);
        try
        {
            PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.OutermostRoot, InteractionMode.AutomatedAction);
            go.name = "Preview_" + name;
            var spiral = go.GetComponent<FlyingSwordSpiral>();
            spiral.autoPlay = true;
            spiral.waitLaunch = false;
            spiral.duration = 1.2f;
            spiral.endRadius = 1.6f;
            spiral.spreadSpeed = 3f;
            spiral.previewLaunchDistance = 4f;
            spiral.launchSwordFx = fx;
            PrefabUtility.SaveAsPrefabAsset(go, PreviewOf(name));
        }
        finally { Object.DestroyImmediate(go); }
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

    static float UnitOf(Sprite s) => s != null ? 1f / Mathf.Max(0.01f, Mathf.Max(s.bounds.size.x, s.bounds.size.y)) : 1f;

    // 원형 칼빛 (outerRadius = 띠 바깥 가장자리 반경)
    static SpriteRenderer Sweep(Transform parent, string name, Material m, float outerRadius, float startAngle, float delay, float sweepTime,
        float endProgress, float fadeDelay, float fadeTime, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        float bandOuter = m.GetFloat("_Radius");
        float size = outerRadius / Mathf.Max(0.1f, bandOuter) * 2f;
        go.transform.localScale = new Vector3(size, size, 1f) * UnitOf(quad);
        go.transform.localRotation = Quaternion.Euler(0, 0, startAngle);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = quad;
        sr.sharedMaterial = m;
        sr.sortingLayerName = FRONT;
        sr.sortingOrder = order;
        var fs = go.AddComponent<FxSweep>();
        fs.delay = delay;
        fs.sweepTime = sweepTime;
        fs.endProgress = endProgress;
        fs.fadeDelay = fadeDelay;
        fs.fadeTime = fadeTime;
        return sr;
    }

    // 곧은 칼자국 (+x 방향으로 그어짐)
    static SpriteRenderer Line(Transform parent, string name, Material m, float length, float thickness, Vector3 pos, float rot,
        float delay, float sweepTime, float fadeDelay, float fadeTime, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = Quaternion.Euler(0, 0, rot);
        go.transform.localScale = new Vector3(length, thickness, 1f) * UnitOf(quad);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = quad;
        sr.sharedMaterial = m;
        sr.sortingLayerName = FRONT;
        sr.sortingOrder = order;
        var fs = go.AddComponent<FxSweep>();
        fs.delay = delay;
        fs.sweepTime = sweepTime;
        fs.fadeDelay = fadeDelay;
        fs.fadeTime = fadeTime;
        return sr;
    }

    // 칼날을 감싼 붉은 칼빛 (칼 길이 따라, 움직이지 않음 = 머티리얼 진행 1 고정)
    static void BladeGlow(Transform parent, float length, float thickness)
    {
        var go = new GameObject("BladeGlow");
        go.transform.SetParent(parent, false);
        go.transform.localScale = new Vector3(length, thickness, 1f) * UnitOf(quad);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = quad;
        sr.sharedMaterial = lineGlowMat;
        sr.sortingLayerName = FRONT;
        sr.sortingOrder = -1; // 칼 그림 뒤
        var p = go.AddComponent<FxPart>();
        p.alphaPulse = 0.25f;
        p.pulseSpeed = 30f;
    }

    static void Flash(Transform parent, string name, Color color, float size, float time, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localScale = Vector3.one * UnitOf(glow) * size;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = glow;
        sr.color = color;
        sr.sortingLayerName = FRONT;
        sr.sortingOrder = order;
        var p = go.AddComponent<FxPart>();
        p.burstTime = time;
        p.startScale = 0.5f;
        p.endScale = 1.3f;
        p.fadeFrom = 0.1f;
    }

    // 팩 칼빛 (CartoonVFX9X) 붉게 물들여 넣기: 크기 = 부모 배율 따라가게(Hierarchy), 시작 지연 추가
    static void Pack(Transform parent, string packName, string name, float scale, Vector3 pos, float rot, float delay, int order)
    {
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(PACK + packName + ".prefab");
        if (asset == null)
        {
            Debug.LogWarning($"[DragonSlayerFxBuilder] 팩 이펙트 없음: {packName}");
            return;
        }
        var go = (GameObject)PrefabUtility.InstantiatePrefab(asset, parent);
        go.name = name;
        go.transform.localPosition = pos;
        go.transform.localRotation = Quaternion.Euler(0, 0, rot);
        go.transform.localScale = Vector3.one * scale;
        foreach (var ps in go.GetComponentsInChildren<ParticleSystem>(true))
        {
            var main = ps.main;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.startDelay = new ParticleSystem.MinMaxCurve(main.startDelay.constant + delay);
            main.playOnAwake = true;
            var c = main.startColor;
            if (c.mode == ParticleSystemGradientMode.Color)
                main.startColor = c.color * PACK_TINT;
            else if (c.mode == ParticleSystemGradientMode.TwoColors)
                main.startColor = new ParticleSystem.MinMaxGradient(c.colorMin * PACK_TINT, c.colorMax * PACK_TINT);
            var rend = ps.GetComponent<ParticleSystemRenderer>();
            rend.sortingLayerName = FRONT;
            rend.sortingOrder = order;
        }
    }

    static ParticleSystem NewParticles(Transform parent, string name, Sprite sprite, Color color, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.playOnAwake = true;
        main.loop = false;
        main.duration = 0.1f;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        main.startSpeed = 0f;
        main.startColor = color;
        main.maxParticles = 100;
        var sheet = ps.textureSheetAnimation;
        sheet.enabled = true;
        sheet.mode = ParticleSystemAnimationMode.Sprites;
        sheet.SetSprite(0, sprite);
        var rend = go.GetComponent<ParticleSystemRenderer>();
        rend.sharedMaterial = particleMat;
        rend.sortingLayerName = FRONT;
        rend.sortingOrder = order;
        return ps;
    }

    static void Fade(ParticleSystem ps, Color from, Color to)
    {
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(from, 0f), new GradientColorKey(to, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.9f, 0.5f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
    }

    // 길게 늘어난 칼 불티
    static void Stretch(ParticleSystem ps, float length)
    {
        var rend = ps.GetComponent<ParticleSystemRenderer>();
        rend.renderMode = ParticleSystemRenderMode.Stretch;
        rend.velocityScale = 0.06f;
        rend.lengthScale = length;
    }

    // 원 둘레에서 바깥으로 튀는 칼 불티 (흰 → 붉은)
    static void RingSparks(Transform parent, string name, float radius, int count, float delay)
    {
        var ps = NewParticles(parent, name, spark, EDGE, 8);
        var main = ps.main;
        main.startDelay = delay;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.18f, 0.35f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(5f, 10f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.14f);
        var em = ps.emission;
        em.rateOverTime = 0f;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = radius;
        shape.radiusThickness = 0.15f;
        var lim = ps.limitVelocityOverLifetime;
        lim.enabled = true;
        lim.dampen = 0.25f;
        lim.limit = 2f;
        Stretch(ps, 2.5f);
        Fade(ps, EDGE, RED);
    }

    static void PointSparks(Transform parent, string name, int count, float delay)
    {
        var ps = NewParticles(parent, name, spark, EDGE, 8);
        var main = ps.main;
        main.startDelay = delay;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.15f, 0.3f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(4f, 8f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.11f);
        var em = ps.emission;
        em.rateOverTime = 0f;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.05f;
        var lim = ps.limitVelocityOverLifetime;
        lim.enabled = true;
        lim.dampen = 0.25f;
        lim.limit = 1.5f;
        Stretch(ps, 2.2f);
        Fade(ps, EDGE, RED);
    }

    // 날아가는 동안 지나간 자리에 떨어지는 칼 불티 (월드 공간, 거리당)
    static void DistanceSparks(Transform parent, string name, float perUnit, float life)
    {
        var ps = NewParticles(parent, name, spark, HOT, 1);
        var main = ps.main;
        main.loop = true;
        main.duration = 1f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.5f, life);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 2f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.1f);
        var em = ps.emission;
        em.rateOverTime = 0f;
        em.rateOverDistance = perUnit;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(1.1f, 0.12f, 0.1f); // 칼 길이 따라
        Fade(ps, EDGE, RED);
    }

    // 칼 잔상: 칼 그림을 붉게 지나간 자리에 남김 (월드 공간, 칼 방향 그대로)
    static void Afterimages(Transform parent)
    {
        var ps = NewParticles(parent, "Afterimage", swordSprite, new Color(1f, 0.25f, 0.25f, 0.75f), -2);
        var main = ps.main;
        main.loop = true;
        main.duration = 1f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = 0.16f;
        main.startSize = 1.5f; // 칼 그림 배율 (1_FlyingSword_Fx 칼 = 1.5)
        var em = ps.emission;
        em.rateOverTime = 0f;
        em.rateOverDistance = 7f;
        var shape = ps.shape;
        shape.enabled = false;
        var rend = ps.GetComponent<ParticleSystemRenderer>();
        rend.alignment = ParticleSystemRenderSpace.Local; // 칼 방향
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(HOT, 0f), new GradientColorKey(RED, 1f) },
            new[] { new GradientAlphaKey(0.7f, 0f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
    }

    // 날카로운 꼬리 (TrailRenderer, 끝으로 갈수록 가늘고 붉게 사라짐)
    static void Trail(Transform parent, string name, float width, float time, Color color, float alpha, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(-0.5f, 0f, 0f); // 칼자루 쪽에서 시작 (칼을 덮지 않게)
        var tr = go.AddComponent<TrailRenderer>();
        tr.sharedMaterial = particleMat;
        tr.time = time;
        tr.minVertexDistance = 0.05f;
        tr.widthMultiplier = width;
        tr.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.3f, 0.55f), new Keyframe(1f, 0f));
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.Lerp(color, EDGE, 0.4f), 0f), new GradientColorKey(color, 0.3f), new GradientColorKey(DEEP, 1f) },
            new[] { new GradientAlphaKey(alpha, 0f), new GradientAlphaKey(alpha * 0.8f, 0.4f), new GradientAlphaKey(0f, 1f) });
        tr.colorGradient = g;
        tr.numCapVertices = 2;
        tr.sortingLayerName = FRONT;
        tr.sortingOrder = order - 4; // 칼 그림 뒤
        tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        tr.receiveShadows = false;
    }

    static void LoadAssets()
    {
        quad = AssetDatabase.LoadAssetAtPath<Sprite>(QUAD_PATH);
        if (quad == null)
            Debug.LogWarning($"[DragonSlayerFxBuilder] 사각형 그림 없음: {QUAD_PATH} (제일검 빌더 Create Swordmaster Fx 먼저)");
        glow = Load("FxSpark1_White");
        spark = Load("ImmuneSpark");
        swordSprite = AssetDatabase.LoadAssetAtPath<Sprite>(SWORD_SPRITE);
        particleMat = EnsureMaterial(MATERIAL_PATH, "Sprites/Default", null);
        // 칼빛 머티리얼: 이미 있으면 손으로 고친 값 유지
        sweepMat = EnsureMaterial(DIR + "/SlashSweep.mat", "Slime/SpriteSlashSweep", m => { m.SetFloat("_Width", 0.38f); m.SetFloat("_Trail", 0.75f); });
        sweepThinMat = EnsureMaterial(DIR + "/SlashSweepThin.mat", "Slime/SpriteSlashSweep", m => { m.SetFloat("_Width", 0.1f); m.SetFloat("_Trail", 0.55f); m.SetFloat("_Intensity", 1.4f); });
        sweepHalfMat = EnsureMaterial(DIR + "/SlashSweepHalf.mat", "Slime/SpriteSlashSweep", m => { m.SetFloat("_Sweep", 0.5f); m.SetFloat("_Width", 0.32f); m.SetFloat("_Trail", 0.4f); });
        sweepSmallMat = EnsureMaterial(DIR + "/SlashSweepSmall.mat", "Slime/SpriteSlashSweep", m => { m.SetFloat("_Width", 0.3f); m.SetFloat("_Trail", 0.7f); m.SetFloat("_Streaks", 30f); });
        lineMat = EnsureMaterial(DIR + "/SlashLine.mat", "Slime/SpriteSlashLine", null);
        lineGlowMat = EnsureMaterial(DIR + "/BladeGlow.mat", "Slime/SpriteSlashLine", m => { m.SetFloat("_Core", 0.02f); m.SetFloat("_Glow", 0.45f); m.SetFloat("_Intensity", 0.9f); });
    }

    static Sprite Load(string name)
    {
        var s = AssetDatabase.LoadAssetAtPath<Sprite>($"{SPRITE_DIR}/{name}.png");
        if (s == null)
            Debug.LogWarning($"[DragonSlayerFxBuilder] 그림 없음: {SPRITE_DIR}/{name}.png");
        return s;
    }

    static Material EnsureMaterial(string path, string shaderName, System.Action<Material> init)
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m != null)
            return m;
        Shader sh = Shader.Find(shaderName);
        if (sh == null)
        {
            Debug.LogWarning($"[DragonSlayerFxBuilder] 셰이더 없음: {shaderName}");
            sh = Shader.Find("Sprites/Default");
        }
        m = new Material(sh);
        init?.Invoke(m);
        AssetDatabase.CreateAsset(m, path);
        return m;
    }
    #endregion
}
