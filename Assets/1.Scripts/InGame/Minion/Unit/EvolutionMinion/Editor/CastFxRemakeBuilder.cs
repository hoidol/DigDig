using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// (2026-12-28 사용자 "시전 이펙트부터 EffectMaker에 후보") 진화 미니언 시전 이펙트 다시 만들기 — 레퍼런스 톤
//   레퍼런스 = 크고 밝은 카툰풍 물기둥: 흰 중심 + 채도 높은 색 외곽, 바닥 물보라, 튀는 물방울, 여러 층
//   지금 시전 11개(아크·이클립스·폴아웃·피스트·플링·페블·잭팟·랜스·빅예티·시즈·슬래그)는 얇은 원·고리뿐이라 맵에 묻힘
//   → 공용 스타일 4개를 만들어 비교, 고르면 모두 미니언 색으로 적용 (2026-12-28 사용자 확정 = 3 물보라 폭발)
//   그림 = CartoonVFX9X ActionGameVFX 카툰 연기 시트(Smoke2_White_Sheet, 흰색이라 색 입힘) + 색별 충격·충격파·번개·불티 머티리얼
// - 메뉴 Tools/Minion/Create Cast Fx Remake Candidates (EffectMaker): 3.Prefabs/Effect/CastRemake 에 후보 8개
//     1~4 = 하늘색(아크·랜스·빅예티 색) · 5~8 = 같은 스타일 주황(폴아웃·피스트·시즈 색)
//     스타일: 1·5 솟는 기둥 · 2·6 회오리 · 3·7 물보라 폭발 · 4·8 낙뢰
// - 메뉴 Tools/Minion/Use Cast Fx Remake/N = 그 스타일로 시전 11개를 미니언 색마다 만들어 Resources/Effect/{Type}Effect 로 적용
public static class CastFxRemakeBuilder
{
    const string DIR = "Assets/3.Prefabs/Effect/CastRemake";
    const string MAT_DIR = "Assets/CartoonVFX9X/ActionGameVFX/Materias";
    const string FRONT = EvoFxKit.FRONT;
    const string BACK = EvoFxKit.BACK;

    public enum Style { Pillar, Vortex, Burst, Strike }
    static readonly string[] STYLE_NAMES = { "Pillar", "Vortex", "Burst", "Strike" };
    static readonly string[] STYLE_KR = { "솟는 기둥", "회오리", "물보라 폭발", "낙뢰" };

    // 팩 머티리얼 색 이름 + 색 입히기(흰 연기용): 밝은 · 주 · 짙은
    public struct Palette
    {
        public string key;
        public Color light, main, deep;
        public Palette(string key, Color light, Color main, Color deep) { this.key = key; this.light = light; this.main = main; this.deep = deep; }
    }
    static readonly Palette BLUE = new Palette("Blue", new Color(0.85f, 0.97f, 1f), new Color(0.3f, 0.8f, 1f), new Color(0.1f, 0.45f, 0.95f));
    static readonly Palette GREEN = new Palette("Green", new Color(0.9f, 1f, 0.85f), new Color(0.45f, 0.95f, 0.4f), new Color(0.15f, 0.6f, 0.25f));
    static readonly Palette PURPLE = new Palette("Purple", new Color(0.97f, 0.88f, 1f), new Color(0.75f, 0.45f, 1f), new Color(0.45f, 0.2f, 0.85f));
    static readonly Palette RED = new Palette("Red", new Color(1f, 0.95f, 0.8f), new Color(1f, 0.55f, 0.2f), new Color(0.85f, 0.2f, 0.1f));
    static readonly Palette YELLOW = new Palette("Yellow", new Color(1f, 1f, 0.85f), new Color(1f, 0.85f, 0.3f), new Color(0.95f, 0.55f, 0.1f));

    // 미니언 상징 색(각 진화 스크립트의 SkillColor) → 밝은 · 주 · 짙은. key = 팩 색 머티리얼(충격·충격파·불티) 중 가장 가까운 색
    static Palette FromColor(string key, Color c)
    {
        Color light = Color.Lerp(c, Color.white, 0.7f);
        Color deep = new Color(c.r * 0.7f, c.g * 0.7f, c.b * 0.75f);
        return new Palette(key, light, c, deep);
    }

    // (2026-12-28 사용자 "3번으로 미니언 상징 색상이랑 맞게") 시전 이펙트 → 미니언 색
    //   색 = 진화 스크립트 SkillColor (아크는 SkillColor가 기본 노랑이라 아크 테마 파랑 = 파란 번개·ArcFxBuilder BLUE)
    static readonly (EffectType type, Palette pal, string kr)[] CASTS =
    {
        (EffectType.ArcCast, FromColor("Blue", new Color(0.35f, 0.65f, 1f)), "아크"),
        (EffectType.LanceCast, FromColor("Blue", new Color(0.6f, 0.9f, 1f)), "랜스"),           // PierceEvolution.FX_COLOR(0.75,0.95,1)보다 조금 진하게 (흰빛만이면 안 보임)
        (EffectType.YetiCast, FromColor("Blue", new Color(0.6f, 0.9f, 1f)), "빅예티"),
        (EffectType.EclipseCast, FromColor("Purple", new Color(0.8f, 0.6f, 1f)), "이클립스"),
        (EffectType.FalloutCast, FromColor("Red", new Color(1f, 0.55f, 0.2f)), "폴아웃"),
        (EffectType.FistCast, FromColor("Red", new Color(1f, 0.55f, 0.45f)), "피스트"),
        (EffectType.SiegeCast, FromColor("Red", new Color(1f, 0.6f, 0.25f)), "시즈"),
        (EffectType.SlagCast, FromColor("Red", new Color(1f, 0.45f, 0.15f)), "슬래그"),
        (EffectType.JackpotCast, FromColor("Yellow", new Color(1f, 0.85f, 0.3f)), "잭팟"),
        (EffectType.FlingCast, FromColor("Green", new Color(0.45f, 0.9f, 0.35f)), "플링"),
        (EffectType.PebbleCast, FromColor("Green", new Color(0.5f, 1f, 0.55f)), "페블"),
    };

    // (2026-12-28 사용자 확정) 3 물보라 폭발을 미니언 색으로
    [MenuItem("Tools/Minion/Create & Apply Cast Fx Remake (3 Burst)")]
    public static void CreateAndApplyChosen() => ApplyAll(Style.Burst);

    static string CandPath(int i) => $"{DIR}/Cast_{i + 1}_{STYLE_NAMES[i % 4]}_{(i < 4 ? "Blue" : "Red")}.prefab";

    [MenuItem("Tools/Minion/Create Cast Fx Remake Candidates (EffectMaker)")]
    public static void CreateCandidates()
    {
        System.IO.Directory.CreateDirectory(DIR);
        for (int i = 0; i < 8; i++)
            Save(CandPath(i), (Style)(i % 4), i < 4 ? BLUE : RED);
        AssetDatabase.SaveAssets();
        ShowCandidates();
        Debug.Log($"[CastFxRemakeBuilder] 후보 → {DIR}. EffectMaker 칸 1~4 하늘색 · 5~8 주황 (솟는 기둥 · 회오리 · 물보라 폭발 · 낙뢰)");
    }

    [MenuItem("Tools/Minion/Show Cast Fx Remake Candidates (EffectMaker)")]
    public static void ShowCandidates()
    {
        var paths = new string[8];
        var targets = new string[8];
        for (int i = 0; i < 8; i++)
        {
            paths[i] = CandPath(i);
            targets[i] = "Caster";
        }
        EvoFxKit.SetCells(paths, targets, "시전 이펙트 다시 (1~4 하늘색 · 5~8 주황: 솟는 기둥 · 회오리 · 물보라 폭발 · 낙뢰)", DIR, 1.6f);
    }

    [MenuItem("Tools/Minion/Use Cast Fx Remake/1 Pillar (all)")] static void U1() => ApplyAll(Style.Pillar);
    [MenuItem("Tools/Minion/Use Cast Fx Remake/2 Vortex (all)")] static void U2() => ApplyAll(Style.Vortex);
    [MenuItem("Tools/Minion/Use Cast Fx Remake/3 Burst (all)")] static void U3() => ApplyAll(Style.Burst);
    [MenuItem("Tools/Minion/Use Cast Fx Remake/4 Strike (all)")] static void U4() => ApplyAll(Style.Strike);

    // 스타일 하나로 시전 전부를 미니언 색마다 만들어 적용 (후보 폴더에 {Type}_{스타일} 로 저장 → Resources로 복사)
    public static void ApplyAll(Style style)
    {
        System.IO.Directory.CreateDirectory(DIR);
        foreach (var c in CASTS)
        {
            string path = $"{DIR}/{c.type}_{STYLE_NAMES[(int)style]}.prefab";
            Save(path, style, c.pal);
            EvoFxKit.Use(path, c.type);
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"[CastFxRemakeBuilder] 시전 {CASTS.Length}개 = {STYLE_KR[(int)style]}");
    }

    public static void Save(string path, Style style, Palette pal)
    {
        float hold = style == Style.Strike ? 0.7f : 0.85f;
        EvoFxKit.Save(path, body =>
        {
            switch (style)
            {
                case Style.Pillar: Pillar(body, pal); break;
                case Style.Vortex: Vortex(body, pal); break;
                case Style.Burst: Burst(body, pal); break;
                case Style.Strike: Strike(body, pal); break;
            }
        }, hold);
    }

    #region 부품
    static readonly Dictionary<string, Material> matCache = new Dictionary<string, Material>();
    static Material Mat(string name)
    {
        if (matCache.TryGetValue(name, out var m) && m != null)
            return m;
        m = AssetDatabase.LoadAssetAtPath<Material>($"{MAT_DIR}/{name}.mat");
        if (m == null)
            Debug.LogWarning($"[CastFxRemakeBuilder] 머티리얼 없음: {MAT_DIR}/{name}.mat");
        matCache[name] = m;
        return m;
    }

    static ParticleSystem PS(Transform parent, string name, string mat, int tilesX, int tilesY, int order, string layer = FRONT)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.playOnAwake = true;
        main.loop = false;
        main.duration = 0.2f;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        main.startColor = Color.white;
        main.maxParticles = 120;
        var em = ps.emission;
        em.rateOverTime = 0f;
        var shape = ps.shape;
        shape.enabled = false;
        if (tilesX * tilesY > 1)
        {
            var sheet = ps.textureSheetAnimation;
            sheet.enabled = true;
            sheet.mode = ParticleSystemAnimationMode.Grid;
            sheet.numTilesX = tilesX;
            sheet.numTilesY = tilesY;
            // 연기 시트는 뒤쪽 프레임이 가는 실처럼 흩어짐 → 빽빽한 앞쪽 65%만 (번개·충격 시트는 끝까지)
            float last = mat.StartsWith("Smoke") ? 0.65f : 1f;
            sheet.frameOverTime = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0f, 1f, last));
        }
        var rend = go.GetComponent<ParticleSystemRenderer>();
        rend.sharedMaterial = Mat(mat);
        rend.sortingLayerName = layer;
        rend.sortingOrder = order;
        return ps;
    }

    static void Life(ParticleSystem ps, float min, float max) { var m = ps.main; m.startLifetime = new ParticleSystem.MinMaxCurve(min, max); }
    static void Size(ParticleSystem ps, float min, float max) { var m = ps.main; m.startSize = new ParticleSystem.MinMaxCurve(min, max); }
    static void Speed(ParticleSystem ps, float min, float max) { var m = ps.main; m.startSpeed = new ParticleSystem.MinMaxCurve(min, max); }
    static void RandRot(ParticleSystem ps) { var m = ps.main; m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f); }

    static void BurstAt(ParticleSystem ps, int count, float time = 0f)
    {
        var em = ps.emission;
        em.SetBursts(new[] { new ParticleSystem.Burst(time, (short)count) });
    }

    static void Rate(ParticleSystem ps, float rate, float duration)
    {
        var m = ps.main;
        m.duration = duration;
        var em = ps.emission;
        em.rateOverTime = rate;
    }

    static void Grow(ParticleSystem ps, float from, float to)
    {
        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, from, 1f, to));
    }

    // 흰 → 밝은 → 주 → 짙은 색, 끝에 사라짐
    static void Fade(ParticleSystem ps, Color a, Color b, Color c, float alpha = 1f)
    {
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(a, 0f), new GradientColorKey(b, 0.35f), new GradientColorKey(c, 1f) },
            new[] { new GradientAlphaKey(alpha, 0f), new GradientAlphaKey(alpha * 0.9f, 0.55f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
    }

    static void Damp(ParticleSystem ps, float dampen, float limit)
    {
        var lim = ps.limitVelocityOverLifetime;
        lim.enabled = true;
        lim.dampen = dampen;
        lim.limit = limit;
    }

    // 위쪽(+y) 원뿔
    static void ConeUp(ParticleSystem ps, float angle, float radius)
    {
        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = angle;
        shape.radius = radius;
        shape.rotation = new Vector3(-90f, 0f, 0f);
    }

    // 바닥에 납작하게 퍼지는 원 (화면 XY, 세로 flat 배)
    static void FlatRing(ParticleSystem ps, float radius, float flat)
    {
        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = radius;
        shape.radiusThickness = 1f;
        shape.scale = new Vector3(1f, flat, 1f);
    }

    static ParticleSystem Single(Transform r, string name, string mat, int tx, int ty, float w, float h, float life, int order, Vector3 pos, string layer = FRONT, float delay = 0f)
    {
        var ps = PS(r, name, mat, tx, ty, order, layer);
        ps.transform.localPosition = pos;
        var m = ps.main;
        m.startSize3D = true;
        m.startSizeX = w;
        m.startSizeY = h;
        m.startSizeZ = 1f;
        m.startSpeed = 0f;
        m.startLifetime = life;
        BurstAt(ps, 1, delay);
        return ps;
    }

    // 바닥 물보라: 카툰 연기 덩어리가 납작한 고리로 퍼짐 (색 바깥 + 흰 안쪽)
    static void GroundSplash(Transform r, Palette p, int count, float speed, float size, float y = -0.05f)
    {
        var outer = PS(r, "SplashOuter", "Smoke2_White_Sheet_Alpha", 3, 2, 3);
        outer.transform.localPosition = new Vector3(0f, y, 0f);
        BurstAt(outer, count);
        FlatRing(outer, 0.15f, 0.4f);
        Life(outer, 0.45f, 0.6f);
        Speed(outer, speed * 0.8f, speed);
        Size(outer, size * 0.75f, size);
        RandRot(outer);
        Grow(outer, 0.6f, 1.25f);
        Damp(outer, 0.25f, 0.6f);
        Fade(outer, p.light, p.main, p.deep);

        var inner = PS(r, "SplashInner", "Smoke2_White_Sheet", 3, 2, 4);
        inner.transform.localPosition = new Vector3(0f, y, 0f);
        BurstAt(inner, Mathf.Max(4, count / 2));
        FlatRing(inner, 0.1f, 0.4f);
        Life(inner, 0.3f, 0.4f);
        Speed(inner, speed * 0.5f, speed * 0.7f);
        Size(inner, size * 0.5f, size * 0.7f);
        RandRot(inner);
        Grow(inner, 0.6f, 1.1f);
        Damp(inner, 0.25f, 0.6f);
        Fade(inner, Color.white, p.light, p.main);
    }

    // 튀는 물방울(불티): 위로 솟았다 떨어짐
    static void Droplets(Transform r, Palette p, int count, float speedMin, float speedMax, float angle)
    {
        var ps = PS(r, "Droplets", $"Spark_{p.key}", 1, 1, 7);
        BurstAt(ps, count);
        ConeUp(ps, angle, 0.2f);
        Life(ps, 0.45f, 0.7f);
        Speed(ps, speedMin, speedMax);
        Size(ps, 0.12f, 0.22f);
        var m = ps.main;
        m.gravityModifier = 2.2f;
        var rend = ps.GetComponent<ParticleSystemRenderer>();
        rend.renderMode = ParticleSystemRenderMode.Stretch;
        rend.velocityScale = 0.04f;
        rend.lengthScale = 1.5f;
        Fade(ps, Color.white, p.light, p.main);
    }

    static void BaseFlash(Transform r, Palette p, float size)
    {
        Single(r, "Flash", $"Flare_Single_{p.key}", 1, 1, size, size, 0.16f, 6, Vector3.zero);
        var glow = Single(r, "Glow", "Glow_White3", 1, 1, size * 0.6f, size * 0.6f, 0.2f, 7, Vector3.zero);
        Fade(glow, Color.white, p.light, p.main);
    }

    static void Shockwave(Transform r, Palette p, float size, float delay = 0f)
    {
        var sw = Single(r, "Shockwave", $"Shockwave1_Sheet_{p.key}", 4, 4, size, size * 0.42f, 0.4f, 2, new Vector3(0f, -0.05f, 0f), FRONT, delay);
        Fade(sw, Color.white, Color.white, Color.white);
    }
    #endregion

    #region 스타일
    // 1 솟는 기둥: 바닥에서 카툰 연기 기둥이 높이 솟음 (흰 심 + 색 외곽) + 바닥 물보라 + 물방울 + 번쩍
    static void Pillar(Transform r, Palette p)
    {
        // 속도를 넓게 흩어 입자가 기둥 높이 전체에 고르게 깔리게 (감속 없음 → 끊긴 덩어리가 위로 날아가지 않음)
        var outer = PS(r, "PillarOuter", "Smoke2_White_Sheet_Alpha", 3, 2, 4);
        Rate(outer, 130f, 0.45f);
        ConeUp(outer, 3f, 0.3f);
        Life(outer, 0.4f, 0.55f);
        Speed(outer, 2.5f, 6.5f);
        Size(outer, 1f, 1.4f);
        RandRot(outer);
        Grow(outer, 0.8f, 1.2f);
        Fade(outer, p.light, p.main, p.deep);

        var core = PS(r, "PillarCore", "Smoke2_White_Sheet", 3, 2, 5);
        Rate(core, 110f, 0.42f);
        ConeUp(core, 2f, 0.12f);
        Life(core, 0.35f, 0.5f);
        Speed(core, 2.5f, 6.5f);
        Size(core, 0.6f, 0.85f);
        RandRot(core);
        Grow(core, 0.8f, 1.1f);
        Fade(core, Color.white, p.light, p.main);

        GroundSplash(r, p, 18, 3.8f, 0.9f);
        Droplets(r, p, 20, 5f, 9f, 30f);
        BaseFlash(r, p, 2.6f);
        Shockwave(r, p, 3f);
    }

    // 2 회오리: 연기·빛 줄이 빙글빙글 돌며 솟는 소용돌이 기둥 + 바닥 거품 고리 + 물방울
    static void Vortex(Transform r, Palette p)
    {
        ParticleSystem Swirl(string name, string mat, int tx, int ty, int order, float rate, float sizeMin, float sizeMax, Color a, Color b, Color c)
        {
            var ps = PS(r, name, mat, tx, ty, order);
            Rate(ps, rate, 0.45f);
            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.35f;
            shape.radiusThickness = 0f;
            shape.rotation = new Vector3(90f, 0f, 0f); // XZ 바닥 원 → Y축으로 돌면 화면에서 좌우로 흔들리며 솟음
            Life(ps, 0.5f, 0.65f);
            Speed(ps, 0f, 0f);
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.Local;
            // x·y·z는 같은 모드여야 함 (둘 다 TwoConstants)
            vel.x = new ParticleSystem.MinMaxCurve(0f, 0f);
            vel.y = new ParticleSystem.MinMaxCurve(2.5f, 6f);
            vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
            vel.orbitalX = new ParticleSystem.MinMaxCurve(0f);
            vel.orbitalY = new ParticleSystem.MinMaxCurve(11f);
            vel.orbitalZ = new ParticleSystem.MinMaxCurve(0f);
            vel.radial = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0f, 1f, 1.2f));
            Size(ps, sizeMin, sizeMax);
            RandRot(ps);
            Grow(ps, 0.6f, 1.2f);
            Fade(ps, a, b, c);
            return ps;
        }
        Swirl("VortexOuter", "Smoke2_White_Sheet_Alpha", 3, 2, 4, 120f, 0.8f, 1.1f, p.light, p.main, p.deep);
        Swirl("VortexCore", "Smoke2_White_Sheet", 3, 2, 5, 90f, 0.5f, 0.7f, Color.white, p.light, p.main);
        var streak = Swirl("VortexStreak", $"Spark_{p.key}", 1, 1, 6, 40f, 0.12f, 0.18f, Color.white, p.light, p.main);
        var rend = streak.GetComponent<ParticleSystemRenderer>();
        rend.renderMode = ParticleSystemRenderMode.Stretch;
        rend.velocityScale = 0.08f;
        rend.lengthScale = 2f;

        GroundSplash(r, p, 18, 3.5f, 0.85f);
        Droplets(r, p, 12, 4f, 7f, 40f);
        BaseFlash(r, p, 1.8f);
    }

    // 3 물보라 폭발: 기둥 없이 바닥에서 크게 터짐 — 충격 시트 + 위로 솟는 물보라 + 넓은 고리 + 충격파
    static void Burst(Transform r, Palette p)
    {
        Single(r, "Impact", $"Impact_Sheet_3_{p.key}", 2, 1, 2.4f, 2.4f, 0.25f, 6, new Vector3(0f, 0.15f, 0f));
        BaseFlash(r, p, 2.4f);

        var up = PS(r, "Fountain", "Smoke2_White_Sheet_Alpha", 3, 2, 4);
        BurstAt(up, 16);
        ConeUp(up, 32f, 0.2f);
        Life(up, 0.45f, 0.6f);
        Speed(up, 4f, 6f);
        Damp(up, 0.2f, 1f);
        Size(up, 0.75f, 1.05f);
        RandRot(up);
        Grow(up, 0.6f, 1.2f);
        var m = up.main;
        m.gravityModifier = 1.2f;
        Fade(up, p.light, p.main, p.deep);

        var upCore = PS(r, "FountainCore", "Smoke2_White_Sheet", 3, 2, 5);
        BurstAt(upCore, 7);
        ConeUp(upCore, 22f, 0.1f);
        Life(upCore, 0.3f, 0.4f);
        Speed(upCore, 3.5f, 5f);
        Damp(upCore, 0.2f, 1f);
        Size(upCore, 0.5f, 0.7f);
        RandRot(upCore);
        Fade(upCore, Color.white, p.light, p.main);

        GroundSplash(r, p, 22, 4.5f, 1f);
        Droplets(r, p, 20, 5f, 8.5f, 45f);
        Shockwave(r, p, 3.2f);
    }

    // 4 낙뢰: 위에서 굵은 번개가 내리꽂힘 + 땅 충격 + 바닥 물보라 + 갈라짐
    static void Strike(Transform r, Palette p)
    {
        Single(r, "Bolt", $"Lightning_{p.key}_9_Sheet", 2, 2, 1.8f, 3.4f, 0.22f, 8, new Vector3(0f, 1.5f, 0f));
        Single(r, "Bolt2", $"Lightning_{p.key}_9_Sheet", 2, 2, 1.4f, 3f, 0.18f, 8, new Vector3(0.1f, 1.4f, 0f), FRONT, 0.12f);
        Single(r, "Impact", $"Impact_Sheet_1_{p.key}", 2, 1, 2f, 2f, 0.22f, 6, new Vector3(0f, 0.1f, 0f));
        BaseFlash(r, p, 2.4f);
        var crack = Single(r, "Crack", "Ground_Crack_8", 1, 1, 2f, 0.9f, 0.8f, 1, new Vector3(0f, -0.05f, 0f), BACK);
        Fade(crack, Color.white, Color.white, Color.white);
        GroundSplash(r, p, 18, 3.8f, 0.9f);
        Droplets(r, p, 14, 4f, 7f, 50f);
        Shockwave(r, p, 2.6f);
    }
    #endregion
}
