using System.IO;
using UnityEditor;
using UnityEngine;

// (2026-12-22 사용자) 레인저 화살 이펙트 후보 → EffectMaker로 비교
//   매의 눈: "공격이 들어가는지 확실히 보이게" = 빛나는 화살 + 꼬리 + 맞는 순간 크게 터지는 Impact
//   화살비: "날카로운 초록빛으로 떨어지게" = 초록빛 화살·빛 바늘 + 짧은 꼬리 + 땅에 닿을 때 작은 반짝
// - 메뉴 Tools/Hero/Create Ranger Arrow Fx Candidates (EffectMaker): 3.Prefabs/Effect/RangerArrow 에 후보 8개 (다시 실행하면 새로 만듦)
//     1~4 = 매의 눈 화살 (Eye_*) / 5~8 = 화살비 화살 (Rain_*)
//     구조 = EffectMaker Projectile과 같음: +x = 앞, 원점 = 화살촉, 꺼 둔 자식 "Impact" = 닿을 때 켜짐 (게임 = FxProjectile)
//   + EffectMaker 설정(용도 "레인저 화살", 시전자 = 슬라임, 모든 칸 Projectile)
// - 메뉴 Tools/Hero/Use Ranger Eye Arrow Fx/N · Use Ranger Rain Arrow Fx/N: 고른 후보를
//   3.Prefabs/Hero/Skill/Ranger/2_HawkEye(eyeArrowFxPrefab) · 1_ArrowRain(fallArrowFxPrefab)에 연결
public static class RangerArrowFxBuilder
{
    const string DIR = "Assets/3.Prefabs/Effect/RangerArrow";
    const string MATERIAL_PATH = DIR + "/RangerArrowParticle.mat";
    const string SPRITE_DIR = "Assets/2.Sprites/Effect";
    const string ARROW_SPRITE = "Assets/2.Sprites/Hero/Weapon/Ranger_Arrow.png";
    const string EYE_PREFAB = "Assets/3.Prefabs/Hero/Skill/Ranger/2_HawkEye.prefab";
    const string RAIN_PREFAB = "Assets/3.Prefabs/Hero/Skill/Ranger/1_ArrowRain.prefab";
    const string FRONT = "OverDefault";

    static readonly Color GREEN = new Color(0.35f, 1f, 0.45f, 1f);   // RangerHawkEyeSkill.eyeColor
    static readonly Color LIGHT = new Color(0.85f, 1f, 0.85f, 1f);
    static readonly Color SHARP = new Color(0.55f, 1f, 0.35f, 1f);   // 날카로운 연두빛
    static readonly Color DEEP = new Color(0.1f, 0.85f, 0.35f, 1f);

    public static readonly string[] EYE_NAMES = { "Eye_1_Comet", "Eye_2_Pierce", "Eye_3_Mark", "Eye_4_Burst" };
    public static readonly string[] RAIN_NAMES = { "Rain_5_Tint", "Rain_6_Needle", "Rain_7_Glow", "Rain_8_Laser" };

    static string PathOf(string name) => $"{DIR}/{name}.prefab";

    static Sprite arrow, glow, ray, blade, gleam, star, burst8, ring, dashRing, spark, shard;
    static Material mat;

    #region 메뉴
    [MenuItem("Tools/Hero/Create Ranger Arrow Fx Candidates (EffectMaker)")]
    public static void CreateCandidates()
    {
        Directory.CreateDirectory(DIR);
        LoadSprites();
        mat = EnsureMaterial();
        System.Action<Transform>[] eyes = { Eye1, Eye2, Eye3, Eye4 };
        System.Action<Transform>[] rains = { Rain5, Rain6, Rain7, Rain8 };
        for (int i = 0; i < 4; i++)
        {
            Save(EYE_NAMES[i], eyes[i]);
            Save(RAIN_NAMES[i], rains[i]);
        }
        AssetDatabase.SaveAssets();
        SetupEffectMaker();
        Debug.Log($"[RangerArrowFxBuilder] 후보 8개 → {DIR}. EffectMaker 씬을 플레이해서 비교 → Tools/Hero/Use Ranger Eye Arrow Fx/N · Use Ranger Rain Arrow Fx/N");
    }

    [MenuItem("Tools/Hero/Use Ranger Eye Arrow Fx/1 Comet")] static void UE1() => Use(true, 0);
    [MenuItem("Tools/Hero/Use Ranger Eye Arrow Fx/2 Pierce")] static void UE2() => Use(true, 1);
    [MenuItem("Tools/Hero/Use Ranger Eye Arrow Fx/3 Mark")] static void UE3() => Use(true, 2);
    [MenuItem("Tools/Hero/Use Ranger Eye Arrow Fx/4 Burst")] static void UE4() => Use(true, 3);
    [MenuItem("Tools/Hero/Use Ranger Eye Arrow Fx/None (화살 그림만)")] static void UE0() => Use(true, -1);
    [MenuItem("Tools/Hero/Use Ranger Rain Arrow Fx/5 Tint")] static void UR5() => Use(false, 0);
    [MenuItem("Tools/Hero/Use Ranger Rain Arrow Fx/6 Needle")] static void UR6() => Use(false, 1);
    [MenuItem("Tools/Hero/Use Ranger Rain Arrow Fx/7 Glow")] static void UR7() => Use(false, 2);
    [MenuItem("Tools/Hero/Use Ranger Rain Arrow Fx/8 Laser")] static void UR8() => Use(false, 3);
    [MenuItem("Tools/Hero/Use Ranger Rain Arrow Fx/None (화살 그림만)")] static void UR0() => Use(false, -1);
    [MenuItem("Tools/Hero/Use Ranger Rain Arrow Fx/7+8 Mix")] static void UR78() => UseRainMix(2, 3); // (2026-12-22 사용자 확정)

    // 화살비 이펙트 여러 개를 섞어서 (화살마다 랜덤)
    public static void UseRainMix(params int[] idx)
    {
        var list = new System.Collections.Generic.List<GameObject>();
        foreach (int i in idx)
        {
            var fx = AssetDatabase.LoadAssetAtPath<GameObject>(PathOf(RAIN_NAMES[i]));
            if (fx == null)
            {
                Debug.LogWarning($"[RangerArrowFxBuilder] 후보 없음: {PathOf(RAIN_NAMES[i])} → Create Ranger Arrow Fx Candidates 먼저");
                return;
            }
            list.Add(fx);
        }
        GameObject root = PrefabUtility.LoadPrefabContents(RAIN_PREFAB);
        try
        {
            var skill = root.GetComponent<RangerArrowRainSkill>();
            skill.fallArrowFxPrefabs = list.ToArray();
            skill.fallArrowFxPrefab = list[0];
            PrefabUtility.SaveAsPrefabAsset(root, RAIN_PREFAB);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        Debug.Log($"[RangerArrowFxBuilder] 레인저 화살비 화살 이펙트 = {string.Join(" + ", list.ConvertAll(g => g.name))} (랜덤)");
    }

    public static void Use(bool eye, int i)
    {
        GameObject fx = null;
        if (i >= 0)
        {
            string path = PathOf(eye ? EYE_NAMES[i] : RAIN_NAMES[i]);
            fx = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (fx == null)
            {
                Debug.LogWarning($"[RangerArrowFxBuilder] 후보 없음: {path} → Create Ranger Arrow Fx Candidates 먼저");
                return;
            }
        }
        string target = eye ? EYE_PREFAB : RAIN_PREFAB;
        GameObject root = PrefabUtility.LoadPrefabContents(target);
        try
        {
            if (eye) root.GetComponent<RangerHawkEyeSkill>().eyeArrowFxPrefab = fx;
            else
            {
                var skill = root.GetComponent<RangerArrowRainSkill>();
                skill.fallArrowFxPrefab = fx;
                skill.fallArrowFxPrefabs = new GameObject[0]; // 하나만 고르면 섞기 해제
            }
            PrefabUtility.SaveAsPrefabAsset(root, target);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        Debug.Log($"[RangerArrowFxBuilder] 레인저 {(eye ? "매의 눈" : "화살비")} 화살 이펙트 = {(fx != null ? fx.name : "없음")}");
    }
    #endregion

    #region 매의 눈 1~4 (빛나는 화살 + 꼬리 + 크게 터지는 Impact)
    // 1 Comet: 화살 + 뒤 초록 빛 + 굵은 초록 꼬리 → 번쩍 + 고리 퍼짐 + 초록 별 + 사방 알갱이
    static void Eye1(Transform r)
    {
        ArrowSprite(r, Color.white, 1f);
        Streak(r, "Glow", glow, GREEN, 0.6f, length: 0.9f, thick: 0.45f, order: 4);
        Trail(r, GREEN, width: 0.2f, time: 0.14f);
        var imp = Impact(r);
        Burst(imp, "Flash", glow, LIGHT, 1f, 6, time: 0.14f, from: 0.8f, to: 1.8f, fade: 0.1f);
        Burst(imp, "Ring", ring, GREEN, 1f, 5, time: 0.26f, from: 0.2f, to: 1.7f, fade: 0.3f);
        Burst(imp, "Star", star, GREEN, 1f, 7, time: 0.22f, from: 0.3f, to: 0.9f, fade: 0.35f);
        Sparks(imp, "Sparks", spark, count: 12, speed: 8f, size: 0.18f, life: 0.25f, arc: 360f);
    }

    // 2 Pierce: 화살 + 날카로운 빛줄기 꼬리 → 맞으면 빛줄기가 적을 꿰뚫고 앞으로 뻗음 + 칼날 섬광 + 앞쪽 부채꼴 파편
    static void Eye2(Transform r)
    {
        ArrowSprite(r, Color.white, 1f);
        Streak(r, "Streak", ray, SHARP, 0.9f, length: 1.3f, thick: 0.18f, order: 4);
        Trail(r, LIGHT, width: 0.1f, time: 0.1f);
        var imp = Impact(r);
        Burst(imp, "Flash", glow, GREEN, 0.9f, 4, time: 0.15f, from: 0.6f, to: 1.4f, fade: 0.1f);
        var pierce = Burst(imp, "Pierce", blade, SHARP, 1f, 7, time: 0.2f, from: 0.3f, to: 1f, fade: 0.4f);
        pierce.transform.localScale = Vector3.Scale(pierce.transform.localScale, new Vector3(1.4f, 0.7f, 1f));
        pierce.transform.localPosition = new Vector3(0.5f, 0f, 0f);
        Burst(imp, "Cross", gleam, LIGHT, 1f, 8, time: 0.18f, from: 0.4f, to: 1.1f, fade: 0.3f);
        Sparks(imp, "Shards", shard, count: 9, speed: 9f, size: 0.2f, life: 0.25f, arc: 70f, align: true);
    }

    // 3 Mark: 화살 + 초록 알갱이 꼬리 → 조준 고리가 적에게 조여들며 번쩍 + 4갈래 반짝 + 고리
    static void Eye3(Transform r)
    {
        ArrowSprite(r, Color.white, 1f);
        Streak(r, "Glow", glow, GREEN, 0.5f, length: 0.7f, thick: 0.35f, order: 4);
        DotTrail(r, "Dots", spark, GREEN);
        var imp = Impact(r);
        var lockOn = Burst(imp, "LockOn", dashRing, GREEN, 1f, 6, time: 0.18f, from: 1.8f, to: 0.6f, fade: 0.6f);
        lockOn.GetComponent<FxPart>().spinSpeed = 400f;
        var g = Burst(imp, "Gleam", gleam, LIGHT, 1f, 8, time: 0.2f, from: 0.3f, to: 1.4f, fade: 0.35f);
        g.GetComponent<FxPart>().delay = 0.1f;
        var rg = Burst(imp, "Ring", ring, GREEN, 0.9f, 5, time: 0.24f, from: 0.4f, to: 1.5f, fade: 0.3f);
        rg.GetComponent<FxPart>().delay = 0.1f;
        Sparks(imp, "Sparks", spark, count: 8, speed: 6f, size: 0.15f, life: 0.22f, arc: 360f, delay: 0.1f);
    }

    // 4 Burst: 초록으로 물든 화살 + 굵은 꼬리 → 8갈래 폭발 + 하얀 충격 별 + 고리 두 개 + 많은 알갱이 (가장 큼)
    static void Eye4(Transform r)
    {
        ArrowSprite(r, new Color(0.7f, 1f, 0.7f, 1f), 1f);
        Streak(r, "Glow", glow, GREEN, 0.7f, length: 1f, thick: 0.5f, order: 4);
        Trail(r, GREEN, width: 0.24f, time: 0.16f);
        var imp = Impact(r);
        Burst(imp, "Flash", glow, LIGHT, 1f, 4, time: 0.15f, from: 1f, to: 2.2f, fade: 0.1f);
        Burst(imp, "Burst8", burst8, GREEN, 1f, 6, time: 0.22f, from: 0.3f, to: 1.6f, fade: 0.35f);
        Burst(imp, "Impact", star, LIGHT, 1f, 7, time: 0.18f, from: 0.3f, to: 1.1f, fade: 0.3f);
        Burst(imp, "Ring1", ring, LIGHT, 1f, 5, time: 0.22f, from: 0.2f, to: 1.4f, fade: 0.3f);
        var r2 = Burst(imp, "Ring2", ring, GREEN, 0.9f, 5, time: 0.26f, from: 0.3f, to: 2f, fade: 0.3f);
        r2.GetComponent<FxPart>().delay = 0.06f;
        Sparks(imp, "Sparks", spark, count: 16, speed: 9f, size: 0.2f, life: 0.3f, arc: 360f);
    }
    #endregion

    #region 화살비 5~8 (날카로운 초록빛, 많이 떨어지니 가볍게)
    // 5 Tint: 화살 그림을 연두빛으로 물들임 + 가는 초록 꼬리 → 땅에 작은 반짝
    static void Rain5(Transform r)
    {
        ArrowSprite(r, SHARP, 1f);
        Trail(r, SHARP, width: 0.07f, time: 0.08f);
        var imp = Impact(r);
        Burst(imp, "Gleam", gleam, LIGHT, 1f, 6, time: 0.14f, from: 0.2f, to: 0.6f, fade: 0.3f);
        Sparks(imp, "Sparks", spark, count: 4, speed: 4f, size: 0.1f, life: 0.15f, arc: 360f);
    }

    // 6 Needle: 화살 그림 없이 날카로운 초록 빛 바늘 + 하얀 심 → 땅에 작은 고리
    static void Rain6(Transform r)
    {
        var b = Sprite(r, "Needle", blade, SHARP, 1f, 6);
        b.transform.localScale = new Vector3(1f, 0.6f, 1f) * (1f / Mathf.Max(0.01f, blade != null ? blade.bounds.size.x : 1f)); // 길이 1 유닛
        b.transform.localPosition = new Vector3(-0.5f, 0f, 0f); // 촉 = 원점
        Streak(r, "Core", ray, LIGHT, 0.9f, length: 0.7f, thick: 0.06f, order: 7);
        Trail(r, GREEN, width: 0.05f, time: 0.06f);
        var imp = Impact(r);
        Burst(imp, "Ring", ring, SHARP, 0.9f, 5, time: 0.16f, from: 0.1f, to: 0.45f, fade: 0.3f);
        Burst(imp, "Glow", glow, GREEN, 0.7f, 4, time: 0.14f, from: 0.3f, to: 0.7f, fade: 0.2f);
    }

    // 7 Glow: 원래 화살 + 뒤로 길게 끌리는 초록 빛줄기 → 초록 점 튐
    static void Rain7(Transform r)
    {
        ArrowSprite(r, Color.white, 1f);
        Streak(r, "Streak", ray, GREEN, 0.85f, length: 1.3f, thick: 0.16f, order: 4);
        Streak(r, "Glow", glow, GREEN, 0.4f, length: 0.6f, thick: 0.3f, order: 3);
        var imp = Impact(r);
        Burst(imp, "Glow", glow, GREEN, 0.8f, 4, time: 0.14f, from: 0.3f, to: 0.8f, fade: 0.2f);
        Sparks(imp, "Dots", spark, count: 5, speed: 3.5f, size: 0.1f, life: 0.18f, arc: 360f);
    }

    // 8 Laser: 그림 없이 가늘고 긴 초록 레이저 화살 (하얀 심 + 초록 겉) + 꼬리 → 작은 초록 충격 별
    static void Rain8(Transform r)
    {
        Streak(r, "Outer", ray, SHARP, 0.95f, length: 1.4f, thick: 0.2f, order: 5);
        Streak(r, "Core", ray, LIGHT, 1f, length: 1.1f, thick: 0.07f, order: 6);
        var tip = Sprite(r, "Tip", glow, LIGHT, 1f, 7);
        tip.transform.localScale *= 0.25f;
        Trail(r, GREEN, width: 0.08f, time: 0.07f);
        var imp = Impact(r);
        Burst(imp, "Star", star, SHARP, 1f, 6, time: 0.15f, from: 0.15f, to: 0.5f, fade: 0.3f);
        Sparks(imp, "Sparks", spark, count: 4, speed: 4f, size: 0.09f, life: 0.14f, arc: 360f);
    }
    #endregion

    #region 부품
    static void Save(string name, System.Action<Transform> build)
    {
        var root = new GameObject(name);
        try
        {
            build(root.transform);
            Transform imp = root.transform.Find(FxProjectile.IMPACT_CHILD);
            if (imp != null)
                imp.gameObject.SetActive(false); // 닿을 때 켜짐 (EffectMaker·FxProjectile)
            PrefabUtility.SaveAsPrefabAsset(root, PathOf(name));
        }
        finally { Object.DestroyImmediate(root); }
    }

    static Transform Impact(Transform r)
    {
        var t = new GameObject(FxProjectile.IMPACT_CHILD).transform;
        t.SetParent(r, false);
        return t;
    }

    static SpriteRenderer Sprite(Transform parent, string name, Sprite sprite, Color color, float alpha, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.color = new Color(color.r, color.g, color.b, alpha);
        sr.sortingLayerName = FRONT;
        sr.sortingOrder = order;
        if (sprite != null) // 그림마다 픽셀 단위가 달라 긴 쪽 = 1 유닛으로 맞춤 (크기 값 = 유닛)
            go.transform.localScale = Vector3.one / Mathf.Max(0.01f, Mathf.Max(sprite.bounds.size.x, sprite.bounds.size.y));
        return sr;
    }

    // 화살 그림 (피봇 = 화살촉 → 원점)
    static SpriteRenderer ArrowSprite(Transform r, Color tint, float scale)
    {
        var sr = Sprite(r, "Arrow", arrow, tint, 1f, 8);
        sr.transform.localScale = Vector3.one * scale;
        return sr;
    }

    // 화살 뒤(-x)로 길게 늘린 빛 (그림은 세로가 긴 그림·둥근 빛 모두 → 90° 돌려 x로 늘림)
    static SpriteRenderer Streak(Transform r, string name, Sprite sprite, Color color, float alpha, float length, float thick, int order)
    {
        var sr = Sprite(r, name, sprite, color, alpha, order);
        float size = sprite != null ? sprite.bounds.size.y : 1f;
        float w = sprite != null ? sprite.bounds.size.x : 1f;
        sr.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        sr.transform.localScale = new Vector3(thick / Mathf.Max(0.01f, w), length / Mathf.Max(0.01f, size), 1f);
        sr.transform.localPosition = new Vector3(-length * 0.45f, 0f, 0f);
        return sr;
    }

    static SpriteRenderer Burst(Transform parent, string name, Sprite sprite, Color color, float alpha, int order,
        float time, float from, float to, float fade)
    {
        var sr = Sprite(parent, name, sprite, color, alpha, order);
        var p = sr.gameObject.AddComponent<FxPart>();
        p.burstTime = time;
        p.startScale = from;
        p.endScale = to;
        p.fadeFrom = fade;
        return sr;
    }

    static void Trail(Transform r, Color color, float width, float time)
    {
        var go = new GameObject("Trail");
        go.transform.SetParent(r, false);
        var tr = go.AddComponent<TrailRenderer>();
        tr.sharedMaterial = mat;
        tr.time = time;
        tr.minVertexDistance = 0.03f;
        tr.widthMultiplier = width;
        tr.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f));
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(LIGHT, 0f), new GradientColorKey(color, 0.3f), new GradientColorKey(color, 1f) },
            new[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0f, 1f) });
        tr.colorGradient = g;
        tr.sortingLayerName = FRONT;
        tr.sortingOrder = 3;
        tr.numCapVertices = 2;
    }

    static ParticleSystem NewParticles(Transform parent, string name, Sprite sprite, Color color)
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
        main.maxParticles = 60;
        var sheet = ps.textureSheetAnimation;
        sheet.enabled = true;
        sheet.mode = ParticleSystemAnimationMode.Sprites;
        sheet.SetSprite(0, sprite);
        var rend = go.GetComponent<ParticleSystemRenderer>();
        rend.sharedMaterial = mat;
        rend.sortingLayerName = FRONT;
        rend.sortingOrder = 9;
        return ps;
    }

    // 한 번에 튀는 알갱이 (arc = 퍼지는 각도, +x 기준)
    static void Sparks(Transform parent, string name, Sprite sprite, int count, float speed, float size, float life, float arc,
        bool align = false, float delay = 0f)
    {
        var ps = NewParticles(parent, name, sprite, LIGHT);
        var main = ps.main;
        main.startDelay = delay;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.7f, life);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.6f, speed);
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size);
        var em = ps.emission;
        em.rateOverTime = 0f;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.05f;
        shape.arc = arc;
        shape.rotation = new Vector3(0f, 0f, -arc * 0.5f); // +x 가운데로
        var lim = ps.limitVelocityOverLifetime;
        lim.enabled = true;
        lim.dampen = 0.25f;
        lim.limit = speed * 0.3f;
        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 1f), new Keyframe(1, 0f)));
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(LIGHT, 0f), new GradientColorKey(GREEN, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        if (align)
        {
            var rend = ps.GetComponent<ParticleSystemRenderer>();
            rend.renderMode = ParticleSystemRenderMode.Stretch;
            rend.velocityScale = 0.04f;
            rend.lengthScale = 1.5f;
        }
    }

    // 날아가는 동안 뒤에 남는 초록 알갱이 (월드 공간)
    static void DotTrail(Transform parent, string name, Sprite sprite, Color color)
    {
        var ps = NewParticles(parent, name, sprite, color);
        var main = ps.main;
        main.loop = true;
        main.duration = 1f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.15f, 0.3f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.16f);
        var em = ps.emission;
        em.rateOverTime = 0f;
        em.rateOverDistance = 14f;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.06f;
        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 1f), new Keyframe(1, 0f)));
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(LIGHT, 0f), new GradientColorKey(color, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
    }

    static void LoadSprites()
    {
        arrow = AssetDatabase.LoadAssetAtPath<Sprite>(ARROW_SPRITE);
        if (arrow == null)
            Debug.LogWarning($"[RangerArrowFxBuilder] 화살 그림 없음: {ARROW_SPRITE}");
        glow = Load("FxSpark1_White");   // 둥근 빛
        ray = Load("FxRay");             // 세로로 긴 빛줄기
        blade = Load("FxSharpBlade");    // 가로 바늘 (촉 = 오른쪽)
        gleam = Load("FxGleam");         // 4갈래 반짝
        star = Load("FxImpact1_White");  // 충격 별
        burst8 = Load("FxBurst8");
        ring = Load("ImmuneRing");
        dashRing = Load("ImmuneDashRing");
        spark = Load("ImmuneSpark");
        shard = Load("ImmuneShard");
    }

    static Sprite Load(string name)
    {
        var s = AssetDatabase.LoadAssetAtPath<Sprite>($"{SPRITE_DIR}/{name}.png");
        if (s == null)
            Debug.LogWarning($"[RangerArrowFxBuilder] 그림 없음: {SPRITE_DIR}/{name}.png");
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

    static void SetupEffectMaker()
    {
        System.Type type = System.Type.GetType("EffectMaker.EffectMakerSettings, Slime.EffectMaker");
        if (type == null)
        {
            Debug.LogWarning("[RangerArrowFxBuilder] EffectMaker 설정 타입을 못 찾음 → EffectMaker 창에서 직접 칸을 고를 것");
            return;
        }
        object s = type.GetMethod("Load").Invoke(null, null);
        void Set(string field, object value) => type.GetField(field).SetValue(s, value);
        object Enum(string field, string v) => System.Enum.Parse(type.GetField(field).FieldType, v);
        var cells = new string[9];
        var targets = new int[9];
        int projectile = (int)System.Enum.Parse(type.Assembly.GetType("EffectMaker.SpawnTarget"), "Projectile");
        for (int i = 0; i < 9; i++)
        {
            cells[i] = i < 4 ? PathOf(EYE_NAMES[i]) : i < 8 ? PathOf(RAIN_NAMES[i - 4]) : "";
            targets[i] = projectile;
        }
        Set("cellPaths", cells);
        Set("cellTargets", targets);
        Set("usage", "레인저 화살 (1~4 매의 눈 · 5~8 화살비)");
        Set("nameFilter", "");
        Set("casterType", Enum("casterType", "Slime"));
        Set("spawnTarget", Enum("spawnTarget", "Projectile"));
        Set("followTarget", false);
        Set("interval", 0.6f);
        Set("maxLife", 2f);
        Set("effectScale", 1f);
        Set("offsetY", 0f);
        Set("enemySpeed", 40f);
        string folders = (string)type.GetField("folders").GetValue(s);
        if (!folders.Contains(DIR) && !folders.Contains("Assets/3.Prefabs/Effect"))
            Set("folders", folders + ";" + DIR);
        type.GetMethod("Save").Invoke(s, null);
    }
    #endregion
}
