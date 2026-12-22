using System.IO;
using UnityEditor;
using UnityEngine;

// (2026-12-22) 진화 미니언 이펙트 후보 빌더 공용 부품 (JackpotFxBuilder 등, 슬래그는 SlagFxBuilder에 따로)
//   후보 = FxEffect 루트(풀링) + Body 아래 그림·파티클 → 고르면 Resources/Effect/{EffectType}Effect.prefab 로 복사
public static class EvoFxKit
{
    public const string RES = "Assets/Resources/Effect";
    public const string SPRITE_DIR = "Assets/2.Sprites/Effect";
    public const string QUAD_PATH = "Assets/3.Prefabs/Effect/Swordmaster/AuraQuad.png";
    public const string FRONT = "OverDefault";
    public const string BACK = "UnderDefault";

    public static Material particleMat;
    public static Sprite quad, glow, ring, softRing, spark, disc, star, gleam, impact;

    public static void LoadCommon(string dir)
    {
        Directory.CreateDirectory(dir);
        quad = AssetDatabase.LoadAssetAtPath<Sprite>(QUAD_PATH);
        glow = Load("FxSpark1_White");
        ring = Load("ImmuneRing");
        softRing = Load("FxSoftRing");
        spark = Load("ImmuneSpark");
        disc = Load("FxSoftDisc");
        star = Load("FxStar5");
        gleam = Load("FxGleam");
        impact = Load("FxImpact1_White");
        string matPath = dir + "/EvoParticle.mat";
        particleMat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (particleMat == null)
        {
            particleMat = new Material(Shader.Find("Sprites/Default"));
            AssetDatabase.CreateAsset(particleMat, matPath);
        }
    }

    public static Sprite Load(string name)
    {
        var s = AssetDatabase.LoadAssetAtPath<Sprite>($"{SPRITE_DIR}/{name}.png");
        if (s == null)
            Debug.LogWarning($"[EvoFxKit] 그림 없음: {SPRITE_DIR}/{name}.png");
        return s;
    }

    public static void Save(string path, System.Action<Transform> build, float hold)
    {
        var root = new GameObject(Path.GetFileNameWithoutExtension(path));
        try
        {
            var body = new GameObject("Body").transform;
            body.SetParent(root.transform, false);
            build(body);
            var fx = root.AddComponent<FxEffect>();
            fx.effectType = EffectType.HitSpark; // 후보용 (고르면 Use가 자리 EffectType으로 바꿈)
            fx.fadeIn = 0f;
            fx.hold = hold;
            fx.fadeOut = 0.1f;
            fx.body = body;
            fx.appearFrom = 1f;
            PrefabUtility.SaveAsPrefabAsset(root, path);
        }
        finally { Object.DestroyImmediate(root); }
    }

    public static void Use(string src, EffectType type)
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(src) == null)
        {
            Debug.LogWarning($"[EvoFxKit] 후보 없음: {src} → 후보 만들기 먼저");
            return;
        }
        string dst = $"{RES}/{type}Effect.prefab";
        AssetDatabase.DeleteAsset(dst);
        AssetDatabase.CopyAsset(src, dst);
        GameObject root = PrefabUtility.LoadPrefabContents(dst);
        try
        {
            root.name = Path.GetFileNameWithoutExtension(dst);
            root.GetComponent<FxEffect>().effectType = type;
            PrefabUtility.SaveAsPrefabAsset(root, dst);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        Debug.Log($"[EvoFxKit] {type} = {Path.GetFileNameWithoutExtension(src)}");
    }

    public static void Remove(EffectType type)
    {
        AssetDatabase.DeleteAsset($"{RES}/{type}Effect.prefab");
        Debug.Log($"[EvoFxKit] {type} = 없음");
    }

    public static void SetCells(string[] paths, string[] targetNames, string usage, string folder, float interval = 1.2f)
    {
        System.Type type = System.Type.GetType("EffectMaker.EffectMakerSettings, Slime.EffectMaker");
        if (type == null)
        {
            Debug.LogWarning("[EvoFxKit] EffectMaker 설정 타입을 못 찾음");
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
        }
        Set("cellPaths", cells);
        Set("cellTargets", targets);
        Set("usage", usage);
        Set("nameFilter", "");
        Set("casterType", Enum("casterType", "Minion"));
        Set("spawnTarget", Enum("spawnTarget", "Caster"));
        Set("followTarget", false);
        Set("interval", interval);
        Set("loopTime", 1.5f);
        Set("maxLife", 1.5f);
        Set("effectScale", 1f);
        Set("offsetY", 0f);
        Set("enemySpeed", 40f);
        string folders = (string)type.GetField("folders").GetValue(s);
        if (!folders.Contains(folder) && !folders.Contains("Assets/3.Prefabs/Effect"))
            Set("folders", folders + ";" + folder);
        type.GetMethod("Save").Invoke(s, null);
    }

    public static float UnitOf(Sprite s) => s != null ? 1f / Mathf.Max(0.01f, Mathf.Max(s.bounds.size.x, s.bounds.size.y)) : 1f;

    // 한 번 커지며 사라지는 그림 (size = 지름, shape = 가로·세로 비율)
    public static SpriteRenderer Pop(Transform parent, string name, Sprite sprite, Color color, float size, float time, float from, int order, Vector3 pos, Vector3 shape)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = Vector3.Scale(shape, Vector3.one * UnitOf(sprite) * size);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.color = color;
        sr.sortingLayerName = FRONT;
        sr.sortingOrder = order;
        var p = go.AddComponent<FxPart>();
        p.burstTime = time;
        p.startScale = from;
        p.endScale = 1f;
        p.fadeFrom = 0.3f;
        return sr;
    }

    public static SpriteRenderer Pop(Transform parent, string name, Sprite sprite, Color color, float size, float time, float from, int order) =>
        Pop(parent, name, sprite, color, size, time, from, order, Vector3.zero, Vector3.one);

    public static ParticleSystem NewParticles(Transform parent, string name, Sprite sprite, Color color, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.playOnAwake = true;
        main.loop = false;
        main.duration = 0.1f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        main.startColor = color;
        main.maxParticles = 60;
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

    public static void Burst(ParticleSystem ps, int count, float delay = 0f)
    {
        var em = ps.emission;
        em.rateOverTime = 0f;
        em.SetBursts(new[] { new ParticleSystem.Burst(delay, (short)count) });
    }

    // +x 쪽 원뿔(arc = 반각) 또는 사방(arc ≥ 180)
    public static void ConeX(ParticleSystem ps, float arc)
    {
        var shape = ps.shape;
        if (arc >= 180f)
        {
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.05f;
            return;
        }
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = arc;
        shape.radius = 0.02f;
        shape.rotation = new Vector3(0f, 90f, 0f); // 원뿔 +z → +x
    }

    public static void FadeColor(ParticleSystem ps, Color from, Color to)
    {
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(from, 0f), new GradientColorKey(to, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.85f, 0.6f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
    }

    public static void Stretch(ParticleSystem ps, float velocityScale = 0.06f, float lengthScale = 2f)
    {
        var rend = ps.GetComponent<ParticleSystemRenderer>();
        rend.renderMode = ParticleSystemRenderMode.Stretch;
        rend.velocityScale = velocityScale;
        rend.lengthScale = lengthScale;
    }

    public static void Damp(ParticleSystem ps, float dampen = 0.2f, float limit = 1f)
    {
        var lim = ps.limitVelocityOverLifetime;
        lim.enabled = true;
        lim.dampen = dampen;
        lim.limit = limit;
    }

    public static void Spin(ParticleSystem ps, float speed)
    {
        var rot = ps.rotationOverLifetime;
        rot.enabled = true;
        rot.z = new ParticleSystem.MinMaxCurve(-speed, speed);
    }
}
