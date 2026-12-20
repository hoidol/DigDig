using UnityEditor;
using UnityEngine;

// (2026-12-20 사용자) 심판의 대검 연출 프리팹 만들기 → 3.Prefabs/Hero/Skill/Knight/GreatswordDrop.prefab, 1_Greatsword.prefab(KnightGreatswordSkill.dropPrefab)에 연결
// 이미 있으면 다시 만들지 않고 연결만 (사용자가 고친 값 보존)
public static class GreatswordDropBuilder
{
    const string PREFAB_PATH = "Assets/3.Prefabs/Hero/Skill/Knight/GreatswordDrop.prefab";
    const string SKILL_PATH = "Assets/3.Prefabs/Hero/Skill/Knight/1_Greatsword.prefab";
    const string CRACK_PATH = "Assets/2.Sprites/Effect/FxCrack.png";
    const string SHADOW_PATH = "Assets/2.Sprites/Effect/FxSoftDisc.png";

    [MenuItem("Tools/Hero/Make Greatsword Drop Prefab")]
    public static void Build()
    {
        var skillRoot = AssetDatabase.LoadAssetAtPath<GameObject>(SKILL_PATH);
        var cfg = skillRoot != null ? skillRoot.GetComponent<KnightGreatswordSkill>() : null;
        if (cfg == null)
        {
            Debug.LogWarning($"[GreatswordDropBuilder] {SKILL_PATH} 에 KnightGreatswordSkill 없음");
            return;
        }

        var drop = AssetDatabase.LoadAssetAtPath<HeroGreatSwordDrop>(PREFAB_PATH);
        if (drop == null)
        {
            var go = new GameObject("GreatswordDrop");
            var d = go.AddComponent<HeroGreatSwordDrop>();
            d.designRadius = cfg.greatswordRadius;
            d.BuildDefaultParts(cfg.greatswordSprite, AssetDatabase.LoadAssetAtPath<Sprite>(CRACK_PATH), AssetDatabase.LoadAssetAtPath<Sprite>(SHADOW_PATH));
            var fx = new GameObject("ImpactFx");
            fx.transform.SetParent(go.transform, false);
            fx.SetActive(false);
            d.impactFxRoot = fx;
            drop = PrefabUtility.SaveAsPrefabAsset(go, PREFAB_PATH).GetComponent<HeroGreatSwordDrop>();
            Object.DestroyImmediate(go);
            Debug.Log($"[GreatswordDropBuilder] 만듦: {PREFAB_PATH}");
        }

        cfg.dropPrefab = drop;
        EditorUtility.SetDirty(cfg);
        PrefabUtility.SavePrefabAsset(skillRoot);
        AssetDatabase.SaveAssets();
        Debug.Log($"[GreatswordDropBuilder] {SKILL_PATH} dropPrefab 연결");
    }

    // (2026-12-20 사용자) 꽂힐 때 먼지: ImpactFx 아래 파티클 3개 (DustRing = 땅을 따라 퍼지는 흙먼지, DustUp = 위로 피어오르는 먼지, Debris = 튀는 흙 조각)
    //   이미 있는 이름은 건드리지 않음 (사용자가 고친 값 보존). SwordPivot이 비어 있으면 Sword 하위 "SwordPivot" 연결
    const string DUST_MAT = "Assets/3.Prefabs/Hero/Skill/Knight/GreatswordDustParticle.mat";
    static readonly Color DUST = new Color(0.78f, 0.66f, 0.5f, 1f);
    static readonly Color DUST_DARK = new Color(0.55f, 0.45f, 0.33f, 1f);

    [MenuItem("Tools/Hero/Add Greatsword Dust")]
    public static void AddDust()
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(PREFAB_PATH) == null)
            Build();
        var puff = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/2.Sprites/Effect/FxPuff.png");
        var disc = AssetDatabase.LoadAssetAtPath<Sprite>(SHADOW_PATH);
        var mat = AssetDatabase.LoadAssetAtPath<Material>(DUST_MAT);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Sprites/Default"));
            AssetDatabase.CreateAsset(mat, DUST_MAT);
        }

        GameObject root = PrefabUtility.LoadPrefabContents(PREFAB_PATH);
        try
        {
            var d = root.GetComponent<HeroGreatSwordDrop>();
            if (d.swordPivot == null && d.sword != null)
            {
                Transform pv = d.sword.Find("SwordPivot");
                if (pv != null) d.swordPivot = pv;
            }
            if (d.impactFxRoot == null)
            {
                var fx = new GameObject("ImpactFx");
                fx.transform.SetParent(root.transform, false);
                fx.SetActive(false);
                d.impactFxRoot = fx;
            }
            Transform fxRoot = d.impactFxRoot.transform;
            if (fxRoot.Find("DustRing") == null)
            {
                // 땅을 따라 둥글게 확 퍼졌다 멈추는 흙먼지 (위아래 납작 = 바닥 느낌)
                var ps = Particle(fxRoot, "DustRing", puff, mat, 18, 0.45f, 0.65f, 5f, 8f, 0.7f, 1.2f, DUST, 0.85f, 52);
                ps.transform.localScale = new Vector3(1f, 0.55f, 1f);
                var shape = ps.shape;
                shape.shapeType = ParticleSystemShapeType.Circle;
                shape.radius = 0.35f;
                shape.radiusThickness = 0f;
                Dampen(ps, 6f);
                Grow(ps, 0.6f, 1.5f);
            }
            if (fxRoot.Find("DustUp") == null)
            {
                // 가운데서 위로 피어오르는 먼지 (칼이 박힌 자리)
                var ps = Particle(fxRoot, "DustUp", puff, mat, 8, 0.55f, 0.8f, 1.2f, 2.5f, 0.6f, 1f, DUST, 0.7f, 52);
                var shape = ps.shape;
                shape.shapeType = ParticleSystemShapeType.Cone;
                shape.angle = 35f;
                shape.radius = 0.25f;
                shape.rotation = new Vector3(-90f, 0f, 0f); // 위로
                Dampen(ps, 3f);
                Grow(ps, 0.5f, 1.6f);
            }
            if (fxRoot.Find("Debris") == null)
            {
                // 튀어 올랐다 떨어지는 흙 조각
                var ps = Particle(fxRoot, "Debris", disc, mat, 12, 0.35f, 0.55f, 4f, 7f, 0.08f, 0.16f, DUST_DARK, 1f, 53);
                var main = ps.main;
                main.gravityModifier = 3f;
                var shape = ps.shape;
                shape.shapeType = ParticleSystemShapeType.Cone;
                shape.angle = 60f;
                shape.radius = 0.2f;
                shape.rotation = new Vector3(-90f, 0f, 0f);
            }
            PrefabUtility.SaveAsPrefabAsset(root, PREFAB_PATH);
            Debug.Log($"[GreatswordDropBuilder] 먼지 추가 · swordPivot = {(d.swordPivot != null ? d.swordPivot.name : "없음")}");
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    static ParticleSystem Particle(Transform parent, string name, Sprite sprite, Material mat, int count, float lifeMin, float lifeMax,
        float speedMin, float speedMax, float sizeMin, float sizeMax, Color color, float alpha, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.playOnAwake = true;
        main.loop = false;
        main.duration = 0.2f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        main.startLifetime = new ParticleSystem.MinMaxCurve(lifeMin, lifeMax);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speedMin, speedMax);
        main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = Color.white;
        main.maxParticles = 40;
        var em = ps.emission;
        em.rateOverTime = 0f;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(color, 0f), new GradientColorKey(color, 1f) },
            new[] { new GradientAlphaKey(alpha, 0f), new GradientAlphaKey(alpha * 0.8f, 0.4f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        var sheet = ps.textureSheetAnimation;
        sheet.enabled = true;
        sheet.mode = ParticleSystemAnimationMode.Sprites;
        sheet.SetSprite(0, sprite);
        var rend = go.GetComponent<ParticleSystemRenderer>();
        rend.sharedMaterial = mat;
        rend.sortingLayerName = HeroSkillVisual.SORTING_LAYER;
        rend.sortingOrder = order;
        return ps;
    }

    // 처음엔 빠르게 퍼지고 금방 멈춤
    static void Dampen(ParticleSystem ps, float dragValue)
    {
        var lim = ps.limitVelocityOverLifetime;
        lim.enabled = true;
        lim.drag = dragValue;
        lim.multiplyDragByParticleSize = false;
        lim.multiplyDragByParticleVelocity = true;
    }

    static void Grow(ParticleSystem ps, float from, float to)
    {
        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, from), new Keyframe(1, to)));
    }
}
