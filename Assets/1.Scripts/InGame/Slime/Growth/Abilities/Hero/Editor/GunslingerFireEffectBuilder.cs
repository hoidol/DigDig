using System.IO;
using UnityEditor;
using UnityEngine;

// (2026-12-21 사용자) 총잡이 보안관 발사 이펙트 후보 → EffectMaker로 비교
// - 메뉴 Tools/Hero/Create Gunslinger Fire Effect Candidates (EffectMaker): 3.Prefabs/Effect/GunslingerFire 에 후보 8개 (다시 실행하면 새로 만듦)
//     1~4 = 난사: 한 번 쏠 때마다(타격마다) 용사 자리에서 사방으로 터지는 총격 섬광
//     5~8 = 짜릿한 속사: 사격마다(2발 중 첫 발) 총구 섬광. 오른쪽(+x)을 향하게 만들어 두고 게임 코드가 적 쪽으로 돌림
//   + EffectMaker 설정(용도 "총잡이 발사", 시전자 = 슬라임, 모든 칸 Caster)
// - 메뉴 Tools/Hero/Use Gunslinger Barrage Fx/N · Use Gunslinger Rapid Fx/N: 고른 후보를
//   3.Prefabs/Hero/Skill/Gunslinger/2_Barrage(barrageFireFxPrefab) · 1_RapidFire(rapidFireFxPrefab)에 연결
// 그림 = 2.Sprites/Effect/Fx*·Immune* 흰 그림을 총탄 색(금빛)으로 칠해서 씀. 움직임 = 공용 FxPart + 파티클
public static class GunslingerFireEffectBuilder
{
    const string DIR = "Assets/3.Prefabs/Effect/GunslingerFire";
    const string MATERIAL_PATH = DIR + "/GunslingerFireParticle.mat";
    const string SPRITE_DIR = "Assets/2.Sprites/Effect";
    const string BARRAGE_PREFAB = "Assets/3.Prefabs/Hero/Skill/Gunslinger/2_Barrage.prefab";
    const string RAPID_PREFAB = "Assets/3.Prefabs/Hero/Skill/Gunslinger/1_RapidFire.prefab";
    const string FRONT = "OverDefault";
    const string BACK = "UnderDefault";

    static readonly Color GOLD = new Color(1f, 0.82f, 0.3f, 1f);    // GunslingerHero.shotColor 근처
    static readonly Color LIGHT = new Color(1f, 0.97f, 0.8f, 1f);
    static readonly Color ORANGE = new Color(1f, 0.55f, 0.15f, 1f);
    static readonly Color SMOKE = new Color(0.95f, 0.85f, 0.65f, 1f); // 연기도 따뜻한 색 (회색 금지)

    public static readonly string[] BARRAGE_NAMES = { "Barrage_1_Star", "Barrage_2_Rays", "Barrage_3_Ring", "Barrage_4_Smoke" };
    public static readonly string[] RAPID_NAMES = { "Rapid_5_Flash", "Rapid_6_Star", "Rapid_7_Cone", "Rapid_8_Smoke" };

    static string PathOf(string name) => $"{DIR}/{name}.prefab";

    static Sprite glow, softRing, burst8, ray, spark, star, puff, gleam, dot, disc;
    static Material mat;

    #region 메뉴
    [MenuItem("Tools/Hero/Create Gunslinger Fire Effect Candidates (EffectMaker)")]
    public static void CreateCandidates()
    {
        Directory.CreateDirectory(DIR);
        LoadSprites();
        mat = EnsureMaterial();
        System.Action<Transform>[] barrages = { Barrage1, Barrage2, Barrage3, Barrage4 };
        System.Action<Transform>[] rapids = { Rapid5, Rapid6, Rapid7, Rapid8 };
        for (int i = 0; i < 4; i++)
        {
            Save(BARRAGE_NAMES[i], barrages[i]);
            Save(RAPID_NAMES[i], rapids[i]);
        }
        AssetDatabase.SaveAssets();
        SetupEffectMaker();
        Debug.Log($"[GunslingerFireEffectBuilder] 후보 8개 → {DIR}. EffectMaker 씬을 플레이해서 비교 → Tools/Hero/Use Gunslinger Barrage Fx/N · Use Gunslinger Rapid Fx/N");
    }

    [MenuItem("Tools/Hero/Use Gunslinger Barrage Fx/1 Star")] static void UB1() => Use(true, 0);
    [MenuItem("Tools/Hero/Use Gunslinger Barrage Fx/2 Rays")] static void UB2() => Use(true, 1);
    [MenuItem("Tools/Hero/Use Gunslinger Barrage Fx/3 Ring")] static void UB3() => Use(true, 2);
    [MenuItem("Tools/Hero/Use Gunslinger Barrage Fx/4 Smoke")] static void UB4() => Use(true, 3);
    [MenuItem("Tools/Hero/Use Gunslinger Rapid Fx/5 Flash")] static void UR5() => Use(false, 0);
    [MenuItem("Tools/Hero/Use Gunslinger Rapid Fx/6 Star")] static void UR6() => Use(false, 1);
    [MenuItem("Tools/Hero/Use Gunslinger Rapid Fx/7 Cone")] static void UR7() => Use(false, 2);
    [MenuItem("Tools/Hero/Use Gunslinger Rapid Fx/8 Smoke")] static void UR8() => Use(false, 3);

    public static void Use(bool barrage, int i)
    {
        string path = PathOf(barrage ? BARRAGE_NAMES[i] : RAPID_NAMES[i]);
        var fx = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (fx == null)
        {
            Debug.LogWarning($"[GunslingerFireEffectBuilder] 후보 없음: {path} → Create Gunslinger Fire Effect Candidates 먼저");
            return;
        }
        string target = barrage ? BARRAGE_PREFAB : RAPID_PREFAB;
        GameObject root = PrefabUtility.LoadPrefabContents(target);
        try
        {
            if (barrage) root.GetComponent<GunslingerBarrageSkill>().barrageFireFxPrefab = fx;
            else root.GetComponent<GunslingerRapidSkill>().rapidFireFxPrefab = fx;
            PrefabUtility.SaveAsPrefabAsset(root, target);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        Debug.Log($"[GunslingerFireEffectBuilder] 총잡이 {(barrage ? "난사" : "속사")} 발사 이펙트 = {fx.name}");
    }
    #endregion

    #region 난사 1~4 (용사 자리, 사방으로 한 번)
    // 1 Star: 8갈래 별 섬광 + 고리 퍼짐 + 사방 불티
    static void Barrage1(Transform r)
    {
        Burst(r, "Glow", glow, ORANGE, 0.7f, BACK, 0, time: 0.18f, from: 0.8f, to: 2.0f, fade: 0.1f);
        Burst(r, "Star", burst8, LIGHT, 1f, FRONT, 6, time: 0.16f, from: 0.4f, to: 1.6f, fade: 0.35f);
        Burst(r, "Ring", softRing, GOLD, 0.9f, FRONT, 5, time: 0.28f, from: 0.3f, to: 2.4f, fade: 0.3f);
        Sparks(r, "Sparks", spark, count: 14, speed: 9f, size: 0.2f, life: 0.25f, arc: 360f, align: true);
    }

    // 2 Rays (2026-12-21 사용자 확정 + 난잡하게): 불규칙한 각도·길이·타이밍의 빛줄기 12개 + 사방으로 날아가는 총알 궤적(3번 나눠 발사) + 불티
    //   각도는 고정 시드라 프리팹은 늘 같지만, 게임에선 GunslingerHero가 타격마다 전체를 무작위로 돌림
    static void Barrage2(Transform r)
    {
        var rnd = new System.Random(21);
        float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
        Burst(r, "Flash", disc, LIGHT, 0.9f, FRONT, 6, time: 0.12f, from: 0.5f, to: 1.1f, fade: 0.2f);
        for (int i = 0; i < 12; i++)
        {
            var piv = new GameObject($"Ray{i}").transform;
            piv.SetParent(r, false);
            piv.localRotation = Quaternion.Euler(0, 0, i * 30f + R(-18f, 18f));
            float len = R(0.6f, 1.6f);
            var sr = Burst(piv, "Shape", ray, rnd.Next(3) == 0 ? LIGHT : GOLD, R(0.7f, 1f), FRONT, 5, time: R(0.12f, 0.22f), from: 0.2f, to: len, fade: 0.3f);
            sr.transform.localPosition = new Vector3(R(0.3f, 0.9f), 0f, 0f);
            sr.GetComponent<FxPart>().delay = R(0f, 0.1f);
        }
        Tracers(r, "Tracers", dot, perBurst: 6, bursts: 3, gap: 0.05f);
        Sparks(r, "Dots", dot, count: 10, speed: 7f, size: 0.12f, life: 0.22f, arc: 360f);
    }

    // 사방 무작위로 빠르게 날아가는 총알 궤적 (속도 방향으로 길게 늘린 점, gap초 간격으로 bursts번)
    static void Tracers(Transform parent, string name, Sprite sprite, int perBurst, int bursts, float gap)
    {
        var ps = NewParticles(parent, name, sprite, LIGHT);
        var main = ps.main;
        main.duration = gap * bursts + 0.05f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.12f, 0.22f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(9f, 17f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.12f);
        var list = new ParticleSystem.Burst[bursts];
        for (int i = 0; i < bursts; i++)
            list[i] = new ParticleSystem.Burst(i * gap, (short)perBurst);
        ps.emission.SetBursts(list);
        Arc(ps, 360f, 0.1f);
        Fade(ps, LIGHT, GOLD);
        var rend = ps.GetComponent<ParticleSystemRenderer>();
        rend.renderMode = ParticleSystemRenderMode.Stretch;
        rend.velocityScale = 0.035f;
        rend.lengthScale = 2f;
    }

    // (2026-12-21) 후보 하나만 다시 만들기 (나머지 후보 프리팹은 그대로)
    public static void RebuildOne(bool barrage, int i)
    {
        LoadSprites();
        mat = EnsureMaterial();
        System.Action<Transform>[] list = barrage
            ? new System.Action<Transform>[] { Barrage1, Barrage2, Barrage3, Barrage4 }
            : new System.Action<Transform>[] { Rapid5, Rapid6, Rapid7, Rapid8 };
        Save(barrage ? BARRAGE_NAMES[i] : RAPID_NAMES[i], list[i]);
        AssetDatabase.SaveAssets();
    }

    // 3 Ring: 고리 두 개가 차례로 퍼짐 + 반짝 + 탄피처럼 튀는 조각
    static void Barrage3(Transform r)
    {
        Burst(r, "Glow", glow, GOLD, 0.6f, BACK, 0, time: 0.2f, from: 0.6f, to: 1.6f, fade: 0.2f);
        Burst(r, "Ring1", softRing, LIGHT, 1f, FRONT, 5, time: 0.22f, from: 0.3f, to: 1.8f, fade: 0.3f);
        var r2 = Burst(r, "Ring2", softRing, GOLD, 0.9f, FRONT, 5, time: 0.25f, from: 0.4f, to: 2.6f, fade: 0.3f);
        r2.GetComponent<FxPart>().delay = 0.07f;
        Burst(r, "Gleam", gleam, LIGHT, 1f, FRONT, 7, time: 0.18f, from: 0.3f, to: 1.2f, fade: 0.4f);
        Shells(r, "Shells", spark, count: 6);
    }

    // 4 Smoke: 섬광 + 따뜻한 화약 연기가 퍼지며 사라짐 + 불티
    static void Barrage4(Transform r)
    {
        Burst(r, "Flash", burst8, LIGHT, 1f, FRONT, 6, time: 0.12f, from: 0.5f, to: 1.4f, fade: 0.3f);
        Burst(r, "Glow", glow, ORANGE, 0.7f, BACK, 0, time: 0.2f, from: 0.8f, to: 1.8f, fade: 0.1f);
        Smoke(r, "Smoke", puff, count: 8, speed: 2.2f, size: 0.6f, life: 0.5f, arc: 360f);
        Sparks(r, "Sparks", spark, count: 10, speed: 8f, size: 0.18f, life: 0.22f, arc: 360f, align: true);
    }
    #endregion

    #region 속사 5~8 (총구, 오른쪽 방향)
    // 5 Flash: 앞으로 길쭉한 섬광 + 작은 빛
    static void Rapid5(Transform r)
    {
        Burst(r, "Glow", glow, GOLD, 0.7f, BACK, 0, time: 0.1f, from: 0.4f, to: 0.8f, fade: 0.1f);
        var f = Burst(r, "Flash", spark, LIGHT, 1f, FRONT, 6, time: 0.09f, from: 0.5f, to: 1f, fade: 0.3f);
        f.transform.localScale = new Vector3(1.4f, 0.55f, 1f);
        f.transform.localPosition = new Vector3(0.25f, 0f, 0f);
        Sparks(r, "Sparks", spark, count: 4, speed: 7f, size: 0.12f, life: 0.12f, arc: 40f, align: true);
    }

    // 6 Star: 작은 별이 번쩍 + 앞쪽 부채꼴 불티
    static void Rapid6(Transform r)
    {
        Burst(r, "Star", star, LIGHT, 1f, FRONT, 6, time: 0.1f, from: 0.2f, to: 0.7f, fade: 0.3f).GetComponent<FxPart>().spinSpeed = 400f;
        Burst(r, "Glow", glow, ORANGE, 0.6f, BACK, 0, time: 0.12f, from: 0.3f, to: 0.8f, fade: 0.1f);
        Sparks(r, "Sparks", spark, count: 6, speed: 8f, size: 0.14f, life: 0.14f, arc: 60f, align: true);
    }

    // 7 Cone: 앞 빛줄기 + 위아래 ±30° 짧은 빛줄기 (총구 화염 모양)
    static void Rapid7(Transform r)
    {
        Burst(r, "Flash", disc, LIGHT, 0.9f, FRONT, 7, time: 0.08f, from: 0.2f, to: 0.45f, fade: 0.2f);
        float[] angs = { 0f, 32f, -32f };
        float[] lens = { 1f, 0.6f, 0.6f };
        for (int i = 0; i < angs.Length; i++)
        {
            var piv = new GameObject($"Ray{i}").transform;
            piv.SetParent(r, false);
            piv.localRotation = Quaternion.Euler(0, 0, angs[i]);
            var sr = Burst(piv, "Shape", ray, i == 0 ? LIGHT : GOLD, 1f, FRONT, 6, time: 0.1f, from: 0.3f, to: lens[i], fade: 0.3f);
            sr.transform.localPosition = new Vector3(0.3f * lens[i], 0f, 0f);
        }
    }

    // 8 Smoke: 섬광 + 앞으로 밀려나는 작은 화약 연기
    static void Rapid8(Transform r)
    {
        var f = Burst(r, "Flash", burst8, LIGHT, 1f, FRONT, 6, time: 0.09f, from: 0.2f, to: 0.6f, fade: 0.3f);
        f.transform.localScale = new Vector3(1.3f, 0.8f, 1f);
        Smoke(r, "Smoke", puff, count: 3, speed: 1.8f, size: 0.3f, life: 0.35f, arc: 30f);
        Sparks(r, "Sparks", dot, count: 4, speed: 6f, size: 0.08f, life: 0.12f, arc: 40f);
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

    static SpriteRenderer Burst(Transform parent, string name, Sprite sprite, Color color, float alpha, string layer, int order,
        float time, float from, float to, float fade)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.color = new Color(color.r, color.g, color.b, alpha);
        sr.sortingLayerName = layer;
        sr.sortingOrder = order;
        var p = go.AddComponent<FxPart>();
        p.burstTime = time;
        p.startScale = from;
        p.endScale = to;
        p.fadeFrom = fade;
        return sr;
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
        main.startColor = color;
        main.maxParticles = 40;
        var em = ps.emission;
        em.rateOverTime = 0f;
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

    // 원 둘레 방향(arc도, 오른쪽 가운데 기준)으로 튀는 불티
    static void Sparks(Transform parent, string name, Sprite sprite, int count, float speed, float size, float life, float arc, bool align = false)
    {
        var ps = NewParticles(parent, name, sprite, LIGHT);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.7f, life);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.6f, speed);
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size);
        ps.emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
        Arc(ps, arc, 0.05f);
        var lim = ps.limitVelocityOverLifetime;
        lim.enabled = true;
        lim.dampen = 0.25f;
        lim.limit = speed * 0.3f;
        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 1f), new Keyframe(1, 0f)));
        Fade(ps, LIGHT, GOLD);
        if (align)
            ps.GetComponent<ParticleSystemRenderer>().alignment = ParticleSystemRenderSpace.Velocity;
    }

    // 퍼지며 커지고 흐려지는 화약 연기
    static void Smoke(Transform parent, string name, Sprite sprite, int count, float speed, float size, float life, float arc)
    {
        var ps = NewParticles(parent, name, sprite, SMOKE);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.7f, life);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.5f, speed);
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.7f, size);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        ps.emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
        Arc(ps, arc, 0.1f);
        var lim = ps.limitVelocityOverLifetime;
        lim.enabled = true;
        lim.dampen = 0.15f;
        lim.limit = speed * 0.2f;
        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 0.6f), new Keyframe(1, 1.6f)));
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0.7f, 0f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        var rend = ps.GetComponent<ParticleSystemRenderer>();
        rend.sortingLayerName = BACK;
        rend.sortingOrder = 1;
    }

    // 탄피: 위로 튀었다가 떨어지는 작은 조각 (중력)
    static void Shells(Transform parent, string name, Sprite sprite, int count)
    {
        var ps = NewParticles(parent, name, sprite, GOLD);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.5f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(3f, 5f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.1f, 0.15f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.gravityModifier = 1.5f;
        ps.emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
        Arc(ps, 120f, 0.05f, 30f); // 위쪽 30~150°
        var rot = ps.rotationOverLifetime;
        rot.enabled = true;
        rot.z = new ParticleSystem.MinMaxCurve(-12f, 12f);
        Fade(ps, LIGHT, GOLD);
    }

    // arc = 퍼지는 각도. 360이 아니면 오른쪽(+x)을 가운데로 (start 지정 시 그 각도부터)
    static void Arc(ParticleSystem ps, float arc, float radius, float start = float.NaN)
    {
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = radius;
        shape.arc = arc;
        float from = float.IsNaN(start) ? (arc >= 360f ? 0f : -arc * 0.5f) : start;
        shape.rotation = new Vector3(0f, 0f, from);
    }

    static void Fade(ParticleSystem ps, Color a, Color b)
    {
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(a, 0f), new GradientColorKey(b, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
    }

    static void LoadSprites()
    {
        glow = Load("ImmuneGlow");
        dot = Load("ImmuneDot");
        softRing = Load("FxSoftRing");
        burst8 = Load("FxBurst8");
        ray = Load("FxRay");
        spark = Load("FxSpark1_White");
        star = Load("FxStar5");
        puff = Load("FxPuff");
        gleam = Load("FxGleam");
        disc = Load("FxSoftDisc");
    }

    static Sprite Load(string name)
    {
        var s = AssetDatabase.LoadAssetAtPath<Sprite>($"{SPRITE_DIR}/{name}.png");
        if (s == null)
            Debug.LogWarning($"[GunslingerFireEffectBuilder] 그림 없음: {SPRITE_DIR}/{name}.png");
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
            Debug.LogWarning("[GunslingerFireEffectBuilder] EffectMaker 설정 타입을 못 찾음 → EffectMaker 창에서 직접 칸을 고를 것");
            return;
        }
        object s = type.GetMethod("Load").Invoke(null, null);
        void Set(string field, object value) => type.GetField(field).SetValue(s, value);
        object Enum(string field, string v) => System.Enum.Parse(type.GetField(field).FieldType, v);
        var cells = new string[9];
        var targets = new int[9];
        int caster = (int)System.Enum.Parse(type.Assembly.GetType("EffectMaker.SpawnTarget"), "Caster");
        for (int i = 0; i < 9; i++)
        {
            cells[i] = i < 4 ? PathOf(BARRAGE_NAMES[i]) : i < 8 ? PathOf(RAPID_NAMES[i - 4]) : "";
            targets[i] = caster;
        }
        Set("cellPaths", cells);
        Set("cellTargets", targets);
        Set("usage", "총잡이 발사");
        Set("nameFilter", "");
        Set("casterType", Enum("casterType", "Slime"));
        Set("spawnTarget", Enum("spawnTarget", "Caster"));
        Set("followTarget", false);
        Set("interval", 0.5f);   // 난사 간격처럼 자주
        Set("loopTime", 0.5f);
        Set("maxLife", 0.8f);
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
