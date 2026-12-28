using UnityEditor;
using UnityEngine;
using static EvoFxKit;

// (2026-12-28 사용자 "미니언이 스킬 발동 중에는 빅예티 같이 발동 중 표시하는 이펙트 없으면 잔잔한 오로라, 과하지 않게")
//   대상 = 발동 중 표시가 따로 없는 진화 종: 아크·이클립스·폴아웃·플링·슬래그 (ActiveSkillEvolution.UseSkillAura)
//   이미 있는 종 = 빅예티(눈 오라)·피스트(광분 기운)·잭팟·페블(빠른 빛 줄), 랜스·시즈는 발동이 짧아 없음
//   그림·파티클은 흰색 → 게임에서 FxTint로 종의 SkillColor를 입힘 (EffectMaker 미리보기 색 = 하늘색)
//   크기 1 = 미니언 몸(발밑 ~ 머리 약 0.9), 루트 = 발밑. 파티클 Local = 미니언을 따라다님
// - 메뉴 Tools/Minion/Create Minion Skill Aura Candidates (EffectMaker): 3.Prefabs/Effect/SkillAura 후보 3개
//     1 오로라 = 발밑 은은한 빛 + 몸 뒤로 옅은 기운이 천천히 피어오름 + 작은 빛 알갱이
//     2 발밑 고리 = 발밑 고리가 숨 쉬듯 맥박 + 빛 알갱이
//     3 반짝 둘레 = 몸 둘레를 천천히 도는 빛 알갱이 + 몸 뒤 옅은 빛
// - 메뉴 Tools/Minion/Use Minion Skill Aura/N → Resources/Effect/MinionSkillAuraEffect
public static class MinionSkillAuraBuilder
{
    const string DIR = "Assets/3.Prefabs/Effect/SkillAura";
    const string SMOKE_MAT = "Assets/CartoonVFX9X/ActionGameVFX/Materias/Smoke2_White_Sheet.mat";
    static readonly string[] NAMES = { "Aura_1_Veil", "Aura_2_FootRing", "Aura_3_Orbit" };
    static readonly Color PREVIEW = new Color(0.45f, 0.8f, 1f);

    static string PathOf(int i) => $"{DIR}/{NAMES[i]}.prefab";

    [MenuItem("Tools/Minion/Create Minion Skill Aura Candidates (EffectMaker)")]
    public static void CreateCandidates()
    {
        LoadCommon(DIR);
        System.Action<Transform>[] builds = { Veil, FootRing, Orbit };
        for (int i = 0; i < builds.Length; i++)
            SaveAura(PathOf(i), builds[i], new[] { "Motes" });
        AssetDatabase.SaveAssets();
        ShowCandidates();
        Debug.Log($"[MinionSkillAuraBuilder] 후보 → {DIR}. EffectMaker 칸 1 오로라 · 2 발밑 고리 · 3 반짝 둘레");
    }

    [MenuItem("Tools/Minion/Show Minion Skill Aura Candidates (EffectMaker)")]
    public static void ShowCandidates()
    {
        var paths = new string[NAMES.Length];
        var targets = new string[NAMES.Length];
        for (int i = 0; i < NAMES.Length; i++)
        {
            paths[i] = PathOf(i);
            targets[i] = "Caster";
        }
        SetCells(paths, targets, "진화 스킬 발동 중 오로라 (1 오로라 · 2 발밑 고리 · 3 반짝 둘레, 게임에선 종 색)", DIR, 3f);
    }

    // (2026-12-28) 처음 적용 = 1 오로라
    [MenuItem("Tools/Minion/Create & Apply Minion Skill Aura (1 Veil)")]
    public static void CreateAndApplyDefault()
    {
        CreateCandidates();
        Use(0);
    }

    [MenuItem("Tools/Minion/Use Minion Skill Aura/1 Veil")] static void U1() => Use(0);
    [MenuItem("Tools/Minion/Use Minion Skill Aura/2 FootRing")] static void U2() => Use(1);
    [MenuItem("Tools/Minion/Use Minion Skill Aura/3 Orbit")] static void U3() => Use(2);
    [MenuItem("Tools/Minion/Use Minion Skill Aura/None")] static void N() => Remove(EffectType.MinionSkillAura);

    public static void Use(int i) => EvoFxKit.Use(PathOf(i), EffectType.MinionSkillAura);

    // 루트 = FxEffect(천천히 나타나고 사라짐, 게임에선 PlayFollow(미니언, 0) → 발동 끝에 Stop) + FxTint(흰색에 종 색)
    static void SaveAura(string path, System.Action<Transform> build, string[] lightPartNames)
    {
        var root = new GameObject(System.IO.Path.GetFileNameWithoutExtension(path));
        try
        {
            var body = new GameObject("Body").transform;
            body.SetParent(root.transform, false);
            build(body);
            var tint = root.AddComponent<FxTint>();
            tint.color = PREVIEW;
            var lights = new System.Collections.Generic.List<Transform>();
            foreach (var n in lightPartNames)
            {
                var t = body.Find(n);
                if (t != null)
                    lights.Add(t);
            }
            tint.lightParts = lights.ToArray();
            tint.lightAmount = 0.5f; // 빛 알갱이는 흰빛을 조금 남김
            var fx = root.AddComponent<FxEffect>();
            fx.effectType = EffectType.MinionSkillAura;
            fx.fadeIn = 0.25f;
            fx.hold = 2.5f; // EffectMaker 미리보기용 (게임은 PlayFollow 0 = Stop까지)
            fx.fadeOut = 0.4f;
            fx.body = null;
            PrefabUtility.SaveAsPrefabAsset(root, path);
        }
        finally { Object.DestroyImmediate(root); }
    }

    #region 부품
    // 숨 쉬듯 맥박하는 그림 (계속 떠 있음, 투명도는 FxEffect 나타남·사라짐을 곱함)
    static SpriteRenderer Glow(Transform r, string name, Sprite s, float w, float h, float alpha, Vector3 pos, string layer, int order, float pulse)
    {
        var go = new GameObject(name);
        go.transform.SetParent(r, false);
        go.transform.localPosition = pos;
        float u = UnitOf(s);
        go.transform.localScale = new Vector3(w * u, h * u, 1f);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = s;
        sr.color = new Color(1f, 1f, 1f, alpha);
        sr.sortingLayerName = layer;
        sr.sortingOrder = order;
        var p = go.AddComponent<FxPart>();
        p.scalePulse = pulse;
        p.alphaPulse = 0.35f;
        p.pulseSpeed = 2.6f;
        return sr;
    }

    // 계속 조금씩 나오는 파티클 (Local = 미니언을 따라다님)
    static ParticleSystem Loop(ParticleSystem ps, float rate, float lifeMin, float lifeMax, float sizeMin, float sizeMax, float peakAlpha)
    {
        var main = ps.main;
        main.loop = true;
        main.duration = 1f;
        main.prewarm = false;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.startLifetime = new ParticleSystem.MinMaxCurve(lifeMin, lifeMax);
        main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
        main.startSpeed = 0f;
        main.startColor = Color.white;
        var em = ps.emission;
        em.rateOverTime = rate;
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(peakAlpha, 0.3f), new GradientAlphaKey(peakAlpha * 0.7f, 0.7f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        return ps;
    }

    static void Rise(ParticleSystem ps, float min, float max)
    {
        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.Local;
        vel.x = new ParticleSystem.MinMaxCurve(-0.05f, 0.05f);
        vel.y = new ParticleSystem.MinMaxCurve(min, max);
        vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
    }

    // 발밑 납작한 원에서 나옴
    static void FootShape(ParticleSystem ps, float radius, float y)
    {
        ps.transform.localPosition = new Vector3(0f, y, 0f);
        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = radius;
        shape.radiusThickness = 1f;
        shape.scale = new Vector3(1f, 0.35f, 1f);
    }

    // 작은 빛 알갱이가 몸 둘레에서 천천히 떠오름
    static void Motes(Transform r, float rate)
    {
        var ps = NewParticles(r, "Motes", glow, Color.white, 6);
        Loop(ps, rate, 0.9f, 1.3f, 0.07f, 0.12f, 0.9f);
        FootShape(ps, 0.38f, 0.1f);
        Rise(ps, 0.35f, 0.65f);
    }

    // 몸 뒤로 옅은 기운(카툰 연기, 더하기)이 천천히 피어오름 — 발밑 레이어라 몸에 가리지 않고 둘레로만 비침
    static void Wisps(Transform r, float rate, float alpha)
    {
        var ps = NewParticles(r, "Wisps", glow, Color.white, 2);
        ps.GetComponent<ParticleSystemRenderer>().sortingLayerName = BACK;
        var mat = AssetDatabase.LoadAssetAtPath<Material>(SMOKE_MAT);
        if (mat != null)
        {
            ps.GetComponent<ParticleSystemRenderer>().sharedMaterial = mat;
            var sheet = ps.textureSheetAnimation;
            sheet.mode = ParticleSystemAnimationMode.Grid;
            sheet.numTilesX = 3;
            sheet.numTilesY = 2;
            sheet.frameOverTime = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0f, 1f, 0.65f));
        }
        Loop(ps, rate, 0.9f, 1.2f, 0.45f, 0.6f, alpha);
        var main = ps.main;
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        FootShape(ps, 0.28f, 0.05f);
        Rise(ps, 0.5f, 0.8f);
        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.7f, 1f, 1.1f));
    }
    #endregion

    #region 후보
    // 1 오로라: 발밑 은은한 빛 + 몸 뒤 옅은 기운 + 빛 알갱이
    static void Veil(Transform r)
    {
        Glow(r, "FootGlow", disc, 1.2f, 0.45f, 0.45f, Vector3.zero, BACK, 1, 0.05f);
        Wisps(r, 7f, 0.35f);
        Motes(r, 5f);
    }

    // 2 발밑 고리: 고리가 숨 쉬듯 맥박 + 발밑 옅은 빛 + 빛 알갱이
    static void FootRing(Transform r)
    {
        Glow(r, "FootGlow", disc, 1f, 0.38f, 0.3f, Vector3.zero, BACK, 1, 0.04f);
        Glow(r, "FootRing", softRing, 1.25f, 0.47f, 0.7f, Vector3.zero, BACK, 2, 0.08f);
        Motes(r, 6f);
    }

    // 3 반짝 둘레: 몸 둘레를 천천히 도는 빛 알갱이 + 몸 뒤 옅은 빛
    static void Orbit(Transform r)
    {
        Glow(r, "BodyGlow", glow, 1.1f, 1.3f, 0.3f, new Vector3(0f, 0.4f, 0f), BACK, 1, 0.05f);
        var ps = NewParticles(r, "Motes", glow, Color.white, 6);
        Loop(ps, 8f, 1.4f, 1.8f, 0.08f, 0.13f, 0.9f);
        ps.transform.localPosition = new Vector3(0f, 0.15f, 0f);
        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.45f;
        shape.radiusThickness = 0f;
        shape.rotation = new Vector3(90f, 0f, 0f); // XZ 원 → Y축으로 돌면 화면에서 좌우로 오가며 떠오름
        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.Local;
        vel.x = new ParticleSystem.MinMaxCurve(0f, 0f);
        vel.y = new ParticleSystem.MinMaxCurve(0.2f, 0.4f);
        vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
        vel.orbitalX = new ParticleSystem.MinMaxCurve(0f);
        vel.orbitalY = new ParticleSystem.MinMaxCurve(2.2f);
        vel.orbitalZ = new ParticleSystem.MinMaxCurve(0f);
    }
    #endregion
}
