using System.IO;
using UnityEditor;
using UnityEngine;

// (2026-12-10 사용자) 드래곤 슬라이어 1단계 "비검" · 화염술사 1단계 "불길" 이펙트 프리팹 + EffectMaker 확인
// - 메뉴 Tools/Hero/Create Dragon Slayer · Fire Mage Skill Effects (EffectMaker): 3.Prefabs/Hero/Skill/{DragonSlayer,FireMage}/1_…_Fx 로 만들고(다시 실행하면 새로)
//   스킬 프리팹(Hero/Skill/DragonSlayer/1_FlyingSword.flyingSwordPrefab · FireMage/1_FireTrail.trailEffectPrefab)에 연결 + EffectMaker 칸 설정
//     칸 1 = 비검 (용사 위치에서 나선형으로 돌며 안쪽 → 바깥으로 퍼짐, 그림 = 2.Sprites/Hero/Weapon/DragonSlayer_Sword, 칼마다 불꽃 꼬리 파티클 + 시작 불티 터짐)
//     칸 2 = 불길 미리보기 (불길 머리가 원을 그리며 움직임 = 게임에서는 적 경로를 거꾸로 올라감, 지나간 자리에 불꽃이 남았다 사라짐)
//     칸 3 = 불길 (게임에 붙는 원본, 제자리)
// 모양을 고치려면 프리팹을 직접 고쳐도 되고(다시 실행하면 덮어씀), 수치(나선 속도·반경·칼 수)는 비검 프리팹 루트 FlyingSwordSpiral 인스펙터
public static class HeroSkillFxBuilder
{
    const string DIR = HeroSkillPrefabBuilder.ROOT; // (2026-12-10) 용사별 스킬 폴더
    const string SWORD_PREFAB = DIR + "/DragonSlayer/1_FlyingSword_Fx.prefab";
    const string TRAIL_PREFAB = DIR + "/FireMage/1_FireTrail_Fx.prefab";
    const string TRAIL_PREVIEW = DIR + "/FireMage/1_FireTrail_Fx_Preview.prefab";
    const string SWORD_SPRITE = "Assets/2.Sprites/Hero/Weapon/DragonSlayer_Sword.png";
    const string DRAGON_HERO = DIR + "/DragonSlayer/1_FlyingSword.prefab"; // 비검 스킬 프리팹
    const string MAGE_HERO = DIR + "/FireMage/1_FireTrail.prefab"; // 불길 스킬 프리팹
    const string FRONT = "OverDefault";
    const string BACK = "UnderDefault";

    // 프리팹은 그대로 두고 EffectMaker 칸만 다시 (칸 1 비검 · 2 불길 미리보기 · 3 불길)
    [MenuItem("Tools/Hero/Setup EffectMaker For Dragon Slayer · Fire Mage")]
    public static void SetupEffectMakerMenu() => SetupEffectMaker();

    [MenuItem("Tools/Hero/Create Dragon Slayer · Fire Mage Skill Effects (EffectMaker)")]
    public static void Create()
    {
        Directory.CreateDirectory(DIR + "/DragonSlayer");
        Directory.CreateDirectory(DIR + "/FireMage");
        FireZoneEffectBuilder.LoadAssets();
        BuildSword();
        BuildTrail(TRAIL_PREFAB, false);
        BuildTrail(TRAIL_PREVIEW, true);
        AssetDatabase.SaveAssets();
        Connect();
        SetupEffectMaker();
        Debug.Log($"[HeroSkillFxBuilder] 비검·불길 이펙트 → {DIR}, 용사 프리팹 연결, EffectMaker 칸 1 비검 · 2 불길(움직임) · 3 불길. EffectMaker 씬을 플레이해서 확인");
    }

    #region 비검
    static void BuildSword()
    {
        var root = new GameObject("DragonSlayer_FlyingSword");
        try
        {
            var spiral = root.AddComponent<FlyingSwordSpiral>();
            spiral.swordCount = 3;
            spiral.duration = 3f;
            spiral.startRadius = 0.25f;
            spiral.endRadius = 2.4f;
            spiral.spreadSpeed = 0.6f;
            spiral.angularSpeed = -672f; // (2026-12-10 사용자) 2배 빠르게 960 → (2026-12-12 사용자) 70% = 672, 방향 반대(시계) = 음수

            // 칼 템플릿 (꺼 둠 → 실행 중 swordCount개 복사)
            var sword = new GameObject("SwordTemplate");
            sword.transform.SetParent(root.transform, false);
            sword.transform.localScale = new Vector3(1.5f, 1.5f, 1f); // (2026-12-17 사용자) 칼 더 크게
            var sr = sword.AddComponent<SpriteRenderer>();
            sr.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(SWORD_SPRITE);
            if (sr.sprite == null)
                Debug.LogWarning($"[HeroSkillFxBuilder] 그림 없음: {SWORD_SPRITE}");
            sr.sortingLayerName = FRONT;
            sr.sortingOrder = 30;
            SwordGlow(sword.transform);
            SwordTrail(sword.transform);
            SwordSparks(sword.transform);
            sword.SetActive(false);
            spiral.swordTemplate = sr;

            spiral.startBurst = StartBurst(root.transform);
            StartFlash(root.transform);
            PrefabUtility.SaveAsPrefabAsset(root, SWORD_PREFAB);
        }
        finally { Object.DestroyImmediate(root); }
    }

    // 칼 뒤 은은한 붉은 빛 (칼을 따라 다님)
    static void SwordGlow(Transform parent)
    {
        var go = new GameObject("Glow");
        go.transform.SetParent(parent, false);
        go.transform.localScale = new Vector3(1.1f, 0.6f, 1f);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = FireZoneEffectBuilder.GlowSprite;
        sr.color = new Color(1f, 0.35f, 0.25f, 0.55f);
        sr.sortingLayerName = FRONT;
        sr.sortingOrder = 29;
        var p = go.AddComponent<FxPart>();
        p.alphaPulse = 0.3f;
        p.pulseSpeed = 12f;
    }

    // 칼이 지나간 자리에 남는 불꽃 꼬리 (월드 공간, 거리마다 방출)
    static void SwordTrail(Transform parent)
    {
        var ps = FireZoneEffectBuilder.NewSystem(parent, "Trail", FireZoneEffectBuilder.SmokeMat, 25);
        var main = ps.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.4f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.22f, 0.34f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.maxParticles = 200;
        var em = ps.emission;
        em.rateOverTime = 0f;
        em.rateOverDistance = 22f;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.08f;
        var col = ps.colorOverLifetime;
        col.enabled = true;
        col.color = FireZoneEffectBuilder.Grad(
            new[] { (new Color(1f, 0.9f, 0.55f), 0f), (new Color(1f, 0.45f, 0.15f), 0.35f), (new Color(0.85f, 0.15f, 0.1f), 1f) },
            new[] { (0.9f, 0f), (0.7f, 0.4f), (0f, 1f) });
        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.2f)));
        var sheet = ps.textureSheetAnimation;
        sheet.enabled = true;
        sheet.numTilesX = 3;
        sheet.numTilesY = 2;
    }

    // 칼에서 튀는 불티
    static void SwordSparks(Transform parent)
    {
        var ps = FireZoneEffectBuilder.NewSystem(parent, "Sparks", FireZoneEffectBuilder.GlowMat, 31);
        var main = ps.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.5f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.12f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1.2f);
        main.maxParticles = 150;
        var em = ps.emission;
        em.rateOverTime = 0f;
        em.rateOverDistance = 8f;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.15f;
        var col = ps.colorOverLifetime;
        col.enabled = true;
        col.color = FireZoneEffectBuilder.Grad(
            new[] { (new Color(1f, 0.95f, 0.6f), 0f), (new Color(1f, 0.4f, 0.1f), 1f) },
            new[] { (1f, 0f), (1f, 0.5f), (0f, 1f) });
    }

    // 시작할 때 가운데에서 바깥으로 터지는 불티 (나선이 퍼지는 방향과 맞춤)
    static ParticleSystem StartBurst(Transform parent)
    {
        var ps = FireZoneEffectBuilder.NewSystem(parent, "StartBurst", FireZoneEffectBuilder.GlowMat, 32);
        var main = ps.main;
        main.loop = false;
        main.duration = 0.5f;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.6f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.16f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(2.5f, 4.5f);
        var em = ps.emission;
        em.rateOverTime = 0f;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, 24) });
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.1f;
        var col = ps.colorOverLifetime;
        col.enabled = true;
        col.color = FireZoneEffectBuilder.Grad(
            new[] { (new Color(1f, 0.95f, 0.65f), 0f), (new Color(1f, 0.35f, 0.15f), 1f) },
            new[] { (1f, 0f), (0.8f, 0.5f), (0f, 1f) });
        var limit = ps.limitVelocityOverLifetime;
        limit.enabled = true;
        limit.limit = 0.5f;
        limit.dampen = 0.15f;
        return ps;
    }

    // 시작 순간 가운데 붉은 빛 번쩍 (한 번)
    static void StartFlash(Transform parent)
    {
        var ps = FireZoneEffectBuilder.NewSystem(parent, "StartFlash", FireZoneEffectBuilder.GlowMat, 28);
        var main = ps.main;
        main.loop = false;
        main.duration = 0.3f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = 0.3f;
        main.startSize = 1.6f;
        var em = ps.emission;
        em.rateOverTime = 0f;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, 1) });
        var shape = ps.shape;
        shape.enabled = false;
        var col = ps.colorOverLifetime;
        col.enabled = true;
        col.color = FireZoneEffectBuilder.Grad(
            new[] { (new Color(1f, 0.6f, 0.4f), 0f), (new Color(1f, 0.3f, 0.2f), 1f) },
            new[] { (0.8f, 0f), (0f, 1f) });
        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.4f), new Keyframe(1f, 1.3f)));
    }
    #endregion

    #region 불길
    // 불길 머리: 가운데 빛 덩어리(따라다님) + 불꽃·불티·연기 (월드 공간 → 지나간 자리에 남았다 사라짐)
    static void BuildTrail(string path, bool preview)
    {
        var root = new GameObject(Path.GetFileNameWithoutExtension(path));
        try
        {
            // (2026-12-10 사용자) 바닥 원형 빛(Ground) 삭제
            FireZoneEffectBuilder.Core(root.transform, "Core", 0.25f);
            FireZoneEffectBuilder.Flames(root.transform, "Flames", rate: 30f, radius: 0.45f, thickness: 1f, size: 0.6f, rise: 1.2f);
            FireZoneEffectBuilder.Smoke(root.transform, "Smoke", rate: 6f, radius: 0.35f);
            FireZoneEffectBuilder.Embers(root.transform, "Embers", rate: 12f, radius: 0.45f);
            foreach (string n in new[] { "Flames", "Smoke", "Embers" })
            {
                var ps = root.transform.Find(n).GetComponent<ParticleSystem>();
                var main = ps.main;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.maxParticles = 250;
                var em = ps.emission;
                em.rateOverDistance = n == "Flames" ? 9f : n == "Embers" ? 3f : 1.5f; // 움직일수록 더 많이 = 길게 남음
            }
            // 바닥 불자국: 지나간 자리에 납작하게 남아 천천히 사라짐
            var scorch = FireZoneEffectBuilder.NewSystem(root.transform, "Scorch", FireZoneEffectBuilder.GlowMat, 2);
            var smain = scorch.main;
            smain.simulationSpace = ParticleSystemSimulationSpace.World;
            smain.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.1f);
            smain.startSize = new ParticleSystem.MinMaxCurve(0.7f, 0.9f);
            smain.maxParticles = 120;
            var sem = scorch.emission;
            sem.rateOverTime = 3f;
            sem.rateOverDistance = 5f;
            var sshape = scorch.shape;
            sshape.shapeType = ParticleSystemShapeType.Circle;
            sshape.radius = 0.15f;
            var scol = scorch.colorOverLifetime;
            scol.enabled = true;
            scol.color = FireZoneEffectBuilder.Grad(
                new[] { (new Color(1f, 0.45f, 0.12f), 0f), (new Color(0.7f, 0.15f, 0.05f), 1f) },
                new[] { (0.55f, 0f), (0.35f, 0.5f), (0f, 1f) });
            scorch.GetComponent<ParticleSystemRenderer>().sortingLayerName = BACK;

            if (preview)
                root.AddComponent<FxPreviewCircle>();
            PrefabUtility.SaveAsPrefabAsset(root, path);
        }
        finally { Object.DestroyImmediate(root); }
    }
    #endregion

    static void Connect()
    {
        var sword = AssetDatabase.LoadAssetAtPath<GameObject>(SWORD_PREFAB);
        var trail = AssetDatabase.LoadAssetAtPath<GameObject>(TRAIL_PREFAB);
        Edit(DRAGON_HERO, root => root.GetComponent<DragonSlayerFlyingSwordSkill>().flyingSwordPrefab = sword.GetComponent<FlyingSwordSpiral>());
        Edit(MAGE_HERO, root => root.GetComponent<FireMageTrailSkill>().trailEffectPrefab = trail);
    }

    static void Edit(string path, System.Action<GameObject> edit)
    {
        GameObject root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            edit(root);
            PrefabUtility.SaveAsPrefabAsset(root, path);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    static void SetupEffectMaker()
    {
        System.Type type = System.Type.GetType("EffectMaker.EffectMakerSettings, Slime.EffectMaker");
        if (type == null)
        {
            Debug.LogWarning("[HeroSkillFxBuilder] EffectMaker 설정 타입을 못 찾음 → EffectMaker 창에서 직접 칸을 고를 것");
            return;
        }
        object s = type.GetMethod("Load").Invoke(null, null);
        void Set(string field, object value) => type.GetField(field).SetValue(s, value);
        System.Type targetType = type.Assembly.GetType("EffectMaker.SpawnTarget");
        int caster = (int)System.Enum.Parse(targetType, "Caster");
        string[] paths = { SWORD_PREFAB, TRAIL_PREVIEW, TRAIL_PREFAB };
        var cells = new string[9];
        var targets = new int[9];
        for (int i = 0; i < 9; i++)
        {
            cells[i] = i < paths.Length ? paths[i] : "";
            targets[i] = i < paths.Length ? caster : -1;
        }
        Set("cellPaths", cells);
        Set("cellTargets", targets);
        Set("usage", "드래곤 슬라이어 비검 · 화염술사 불길");
        Set("nameFilter", "");
        Set("casterType", System.Enum.Parse(type.GetField("casterType").FieldType, "Slime"));
        Set("spawnTarget", System.Enum.Parse(targetType, "Caster"));
        Set("followTarget", false); // 불길 미리보기가 스스로 움직임
        Set("interval", 4f);
        Set("loopTime", 3f);
        Set("maxLife", 4.5f);
        Set("effectScale", 1f);
        Set("offsetY", 0f);
        type.GetMethod("Save").Invoke(s, null);
    }
}
