using System.IO;
using UnityEditor;
using UnityEngine;

// (2026-12-22 사용자) 제일검 효과 추가 후보 → EffectMaker로 비교
//   빈 곳 3군데: ① 검성의 자세 동안(지금은 버프 빛뿐) ② 자세 중 출혈 적 확정 치명타(일반 타격과 같음) ③ 검기 질주 끝(마무리 없음)
// - 메뉴 Tools/Hero/Create Swordmaster Fx Candidates (EffectMaker): 3.Prefabs/Effect/Swordmaster 에 후보 8개 (다시 실행하면 새로 만듦)
//     1~3 = 자세 오라 (반복, 제일검을 따라다님) / 4~5 = 확정 치명타 (한 번, 맞은 적) / 6~8 = 질주 끝 납도 (한 번)
//   + EffectMaker 설정(용도 "제일검", 시전자 = 슬라임, 1~3 Caster, 4~5 NearestEnemy, 6~8 Caster)
// - 메뉴 Tools/Hero/Use Swordmaster Stance Aura/N · Use Swordmaster Crit Fx/N · Use Swordmaster Dash End Fx/N
// 색 = 자세 금빛(drawColor) · 질주 하늘빛(swingColor) · 출혈 붉은빛
public static class SwordmasterFxBuilder
{
    const string DIR = "Assets/3.Prefabs/Effect/Swordmaster";
    const string MATERIAL_PATH = DIR + "/SwordmasterParticle.mat";
    const string SPRITE_DIR = "Assets/2.Sprites/Effect";
    const string STANCE_PREFAB = "Assets/3.Prefabs/Hero/Skill/Swordmaster/2_SwordStance.prefab";
    const string DASH_PREFAB = "Assets/3.Prefabs/Hero/Skill/Swordmaster/1_SwordDash.prefab";
    const string FRONT = "OverDefault";
    const string BACK = "UnderDefault";

    static readonly Color GOLD = new Color(1f, 0.85f, 0.35f, 1f);
    static readonly Color PALE = new Color(1f, 0.96f, 0.8f, 1f);
    static readonly Color SKY = new Color(0.6f, 0.85f, 1f, 1f);
    static readonly Color WHITE = new Color(0.95f, 0.98f, 1f, 1f);
    static readonly Color BLOOD = new Color(0.95f, 0.18f, 0.22f, 1f);

    public static readonly string[] AURA_NAMES = { "Stance_1_Qi", "Stance_2_Blades", "Stance_3_Seal" };
    public static readonly string[] CRIT_NAMES = { "Crit_4_CrossSlash", "Crit_5_Bloom" };
    public static readonly string[] END_NAMES = { "DashEnd_6_Sheath", "DashEnd_7_Iaido", "DashEnd_8_Wind" };

    static string PathOf(string name) => $"{DIR}/{name}.prefab";

    // (2026-12-22 사용자) 1 = "망령처럼 오로라가 올라오는 느낌(푸른빛)" → 셰이더 Slime/SpriteAura 사각형 / 2 = 금빛 + 푸른빛 X자 / 3 = 7 Iaido
    const string AURORA = "Stance_4_Aurora";
    const string CRIT_GOLD_BLUE = "Crit_9_GoldBlueX";
    const string AURA_QUAD = DIR + "/AuraQuad.png";
    const string AURORA_MAT = DIR + "/StanceAurora.mat";
    static readonly Color BLUE = new Color(0.3f, 0.6f, 1f, 1f);

    static Sprite glow, disc, ray, gleam, burst8, ring, dashRing, spark, blade, slash, crescent, flame, dust;
    static Material mat;

    #region 메뉴
    [MenuItem("Tools/Hero/Create Swordmaster Fx Candidates (EffectMaker)")]
    public static void CreateCandidates()
    {
        Directory.CreateDirectory(DIR);
        LoadSprites();
        mat = EnsureMaterial();
        System.Action<Transform>[] auras = { Aura1, Aura2, Aura3 };
        System.Action<Transform>[] crits = { Crit4, Crit5 };
        System.Action<Transform>[] ends = { End6, End7, End8 };
        for (int i = 0; i < 3; i++)
        {
            Save(AURA_NAMES[i], auras[i]);
            Save(END_NAMES[i], ends[i]);
        }
        for (int i = 0; i < 2; i++)
            Save(CRIT_NAMES[i], crits[i]);
        SaveSecondRound();
        AssetDatabase.SaveAssets();
        SetupEffectMaker();
        Debug.Log($"[SwordmasterFxBuilder] 후보 8개 → {DIR}. EffectMaker 칸 1~3 자세 오라 · 4~5 확정 치명타 · 6~8 질주 끝. 고르기 = Tools/Hero/Use Swordmaster Stance Aura/N · Crit Fx/N · Dash End Fx/N");
    }

    [MenuItem("Tools/Hero/Use Swordmaster Stance Aura/1 Qi")] static void UA1() => UseAura(0);
    [MenuItem("Tools/Hero/Use Swordmaster Stance Aura/2 Blades")] static void UA2() => UseAura(1);
    [MenuItem("Tools/Hero/Use Swordmaster Stance Aura/3 Seal")] static void UA3() => UseAura(2);
    [MenuItem("Tools/Hero/Use Swordmaster Stance Aura/4 Aurora")] static void UA4() => Apply(STANCE_PREFAB, AURORA, (r, fx) => r.GetComponent<SwordmasterStanceSkill>().stanceAuraFxPrefab = fx);
    [MenuItem("Tools/Hero/Use Swordmaster Crit Fx/9 GoldBlueX")] static void UC9() => Apply(STANCE_PREFAB, CRIT_GOLD_BLUE, (r, fx) => r.GetComponent<SwordmasterStanceSkill>().stanceCritFxPrefab = fx);

    // (2026-12-22 사용자) 오로라·금청 X자만 다시 만들고 셋 다 적용 (오로라 4 · X자 9 · 질주 끝 7)
    [MenuItem("Tools/Hero/Create & Apply Swordmaster Fx (Aurora · GoldBlueX · Iaido)")]
    public static void CreateAndApplySecondRound()
    {
        Directory.CreateDirectory(DIR);
        LoadSprites();
        mat = EnsureMaterial();
        SaveSecondRound();
        if (AssetDatabase.LoadAssetAtPath<GameObject>(PathOf(END_NAMES[1])) == null)
            Save(END_NAMES[1], End7);
        AssetDatabase.SaveAssets();
        UA4();
        UC9();
        UseEnd(1);
    }

    static void SaveSecondRound()
    {
        Save(AURORA, Aura4);
        Save(CRIT_GOLD_BLUE, Crit9);
    }

    [MenuItem("Tools/Hero/Use Swordmaster Stance Aura/None")] static void UA0() => UseAura(-1);
    [MenuItem("Tools/Hero/Use Swordmaster Crit Fx/4 CrossSlash")] static void UC4() => UseCrit(0);
    [MenuItem("Tools/Hero/Use Swordmaster Crit Fx/5 Bloom")] static void UC5() => UseCrit(1);
    [MenuItem("Tools/Hero/Use Swordmaster Crit Fx/None")] static void UC0() => UseCrit(-1);
    [MenuItem("Tools/Hero/Use Swordmaster Dash End Fx/6 Sheath")] static void UE6() => UseEnd(0);
    [MenuItem("Tools/Hero/Use Swordmaster Dash End Fx/7 Iaido")] static void UE7() => UseEnd(1);
    [MenuItem("Tools/Hero/Use Swordmaster Dash End Fx/8 Wind")] static void UE8() => UseEnd(2);
    [MenuItem("Tools/Hero/Use Swordmaster Dash End Fx/None")] static void UE0() => UseEnd(-1);

    public static void UseAura(int i) => Apply(STANCE_PREFAB, i < 0 ? null : AURA_NAMES[i], (r, fx) => r.GetComponent<SwordmasterStanceSkill>().stanceAuraFxPrefab = fx);
    public static void UseCrit(int i) => Apply(STANCE_PREFAB, i < 0 ? null : CRIT_NAMES[i], (r, fx) => r.GetComponent<SwordmasterStanceSkill>().stanceCritFxPrefab = fx);
    public static void UseEnd(int i) => Apply(DASH_PREFAB, i < 0 ? null : END_NAMES[i], (r, fx) => r.GetComponent<SwordmasterDashSkill>().dashEndFxPrefab = fx);

    static void Apply(string target, string name, System.Action<GameObject, GameObject> set)
    {
        GameObject fx = null;
        if (name != null)
        {
            fx = AssetDatabase.LoadAssetAtPath<GameObject>(PathOf(name));
            if (fx == null)
            {
                Debug.LogWarning($"[SwordmasterFxBuilder] 후보 없음: {PathOf(name)} → Create Swordmaster Fx Candidates 먼저");
                return;
            }
        }
        if (AssetDatabase.LoadAssetAtPath<GameObject>(target) == null)
        {
            Debug.LogWarning($"[SwordmasterFxBuilder] 스킬 프리팹 없음: {target}");
            return;
        }
        GameObject root = PrefabUtility.LoadPrefabContents(target);
        try
        {
            set(root, fx);
            PrefabUtility.SaveAsPrefabAsset(root, target);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        Debug.Log($"[SwordmasterFxBuilder] {Path.GetFileNameWithoutExtension(target)} = {(fx != null ? fx.name : "없음")}");
    }
    #endregion

    #region 자세 오라 1~3 (반복, 제일검 몸 약 1유닛 기준)
    // 1 Qi: 발밑 금빛 + 몸에서 금빛 검기가 불꽃처럼 피어오름 + 반짝이
    static void Aura1(Transform r)
    {
        var floor = Part(r, "Floor", glow, GOLD, 0.55f, BACK, 1, 1.8f, alphaPulse: 0.35f, speed: 6f);
        floor.transform.localScale = Vector3.Scale(floor.transform.localScale, new Vector3(1f, 0.45f, 1f));
        floor.transform.localPosition = new Vector3(0f, -0.35f, 0f);
        Rising(r, "Qi", flame, GOLD, rate: 14f, radius: 0.45f, size: 0.45f, life: 0.55f, speedY: 1.6f);
        Rising(r, "Sparkle", spark, PALE, rate: 12f, radius: 0.55f, size: 0.13f, life: 0.6f, speedY: 1f);
    }

    // 2 Blades: 금빛 칼날 4개가 천천히 몸 둘레를 돎 (칼끝 바깥) + 발밑 고리
    static void Aura2(Transform r)
    {
        Part(r, "Ring", dashRing, GOLD, 0.6f, BACK, 1, 1.7f, spin: -60f);
        var spin = new GameObject("Blades").transform;
        spin.SetParent(r, false);
        spin.gameObject.AddComponent<FxPart>().spinSpeed = 120f;
        for (int i = 0; i < 4; i++)
        {
            float a = i * 90f;
            var holder = new GameObject($"B{i}").transform;
            holder.SetParent(spin, false);
            holder.localRotation = Quaternion.Euler(0, 0, a);
            var b = Part(holder, "Blade", blade, GOLD, 0.95f, FRONT, 5, 0.6f, alphaPulse: 0.3f, speed: 8f);
            b.transform.localPosition = new Vector3(0.75f, 0f, 0f);
        }
        Rising(r, "Sparkle", spark, PALE, rate: 8f, radius: 0.6f, size: 0.12f, life: 0.5f, speedY: 0.6f);
    }

    // 3 Seal: 발밑에 금빛 검의 문양(두 겹 고리 + 십자 검광)이 돌고 + 테두리 반짝
    static void Aura3(Transform r)
    {
        var seal = new GameObject("Seal").transform;
        seal.SetParent(r, false);
        seal.localPosition = new Vector3(0f, -0.3f, 0f);
        seal.localScale = new Vector3(1f, 0.5f, 1f); // 바닥에 눕힌 느낌
        Part(seal, "Outer", ring, GOLD, 0.8f, BACK, 2, 2f, alphaPulse: 0.3f, speed: 5f);
        Part(seal, "Dash", dashRing, PALE, 0.7f, BACK, 3, 1.6f, spin: 90f);
        var cross = Part(seal, "Cross", gleam, GOLD, 0.9f, BACK, 4, 1.8f, spin: -45f);
        Part(r, "Glow", glow, GOLD, 0.35f, BACK, 0, 1.6f, alphaPulse: 0.4f, speed: 4f);
        Rising(r, "Sparkle", spark, GOLD, rate: 10f, radius: 0.7f, size: 0.12f, life: 0.6f, speedY: 0.8f);
    }
    #endregion

    // 4 Aurora (2026-12-22 사용자): 몸 뒤에서 푸른 오로라 커튼이 피어오름 + 앞쪽에 옅게 한 겹 + 푸른 빛 알갱이가 올라감
    static void Aura4(Transform r)
    {
        Sprite quad = EnsureAuraQuad();
        Material m = EnsureAuroraMaterial();
        var back = AuraQuad(r, "AuroraBack", quad, m, new Color(1f, 1f, 1f, 1f), BACK, 1, new Vector3(2f, 3.2f, 1f), new Vector3(0f, 1.1f, 0f)); // 발밑(-0.5)에서 머리 위까지
        var front = AuraQuad(r, "AuroraFront", quad, m, new Color(1f, 1f, 1f, 0.35f), FRONT, 2, new Vector3(1.5f, 2.6f, 1f), new Vector3(0f, 0.8f, 0f));
        var floor = Part(r, "Floor", glow, BLUE, 0.5f, BACK, 0, 1.6f, alphaPulse: 0.3f, speed: 5f);
        floor.transform.localScale = Vector3.Scale(floor.transform.localScale, new Vector3(1f, 0.4f, 1f));
        floor.transform.localPosition = new Vector3(0f, -0.4f, 0f);
        Rising(r, "Motes", spark, new Color(0.6f, 0.9f, 1f, 1f), rate: 12f, radius: 0.55f, size: 0.12f, life: 0.8f, speedY: 1.3f);
    }

    static SpriteRenderer AuraQuad(Transform parent, string name, Sprite sprite, Material m, Color color, string layer, int order, Vector3 size, Vector3 pos)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = size; // 그림 = 1유닛 사각형
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sharedMaterial = m;
        sr.color = color;
        sr.sortingLayerName = layer;
        sr.sortingOrder = order;
        return sr;
    }

    // 셰이더용 흰 사각형 그림 (Full Rect, 1유닛)
    static Sprite EnsureAuraQuad()
    {
        if (!File.Exists(AURA_QUAD))
        {
            var tex = new Texture2D(8, 8, TextureFormat.RGBA32, false);
            var px = new Color32[64];
            for (int i = 0; i < 64; i++) px[i] = new Color32(255, 255, 255, 255);
            tex.SetPixels32(px);
            File.WriteAllBytes(AURA_QUAD, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(AURA_QUAD);
            var ti = (TextureImporter)AssetImporter.GetAtPath(AURA_QUAD);
            ti.textureType = TextureImporterType.Sprite;
            ti.spritePixelsPerUnit = 8;
            ti.wrapMode = TextureWrapMode.Clamp;
            var ts = new TextureImporterSettings();
            ti.ReadTextureSettings(ts);
            ts.spriteMeshType = SpriteMeshType.FullRect;
            ti.SetTextureSettings(ts);
            ti.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(AURA_QUAD);
    }

    static Material EnsureAuroraMaterial()
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>(AURORA_MAT);
        if (m != null)
            return m; // 이미 있으면 손으로 고친 값 유지
        Shader sh = Shader.Find("Slime/SpriteAura");
        if (sh == null)
        {
            Debug.LogWarning("[SwordmasterFxBuilder] 셰이더 없음: Slime/SpriteAura");
            return null;
        }
        m = new Material(sh);
        AssetDatabase.CreateAsset(m, AURORA_MAT);
        return m;
    }

    #region 확정 치명타 4~5 (한 번, 맞은 적)
    // 4 CrossSlash: 금빛·붉은 X자 베기 + 흰 번쩍 + 붉은 피 알갱이
    static void Crit4(Transform r)
    {
        Burst(r, "Flash", glow, PALE, 1f, 6, time: 0.12f, from: 0.5f, to: 1.3f, fade: 0.1f);
        var a = Burst(r, "SlashA", slash, GOLD, 1f, 8, time: 0.18f, from: 0.6f, to: 1.4f, fade: 0.45f);
        a.transform.localRotation = Quaternion.Euler(0, 0, 45f);
        a.transform.localScale = Vector3.Scale(a.transform.localScale, new Vector3(1f, 0.4f, 1f));
        var b = Burst(r, "SlashB", slash, BLOOD, 1f, 7, time: 0.18f, from: 0.6f, to: 1.4f, fade: 0.45f);
        b.transform.localRotation = Quaternion.Euler(0, 0, -45f);
        b.transform.localScale = Vector3.Scale(b.transform.localScale, new Vector3(1f, 0.4f, 1f));
        b.GetComponent<FxPart>().delay = 0.05f;
        Sparks(r, "Blood", spark, BLOOD, count: 10, speed: 5f, size: 0.16f, life: 0.3f, gravity: 1.5f);
    }

    // 9 GoldBlueX (2026-12-22 사용자): 금빛 + 푸른빛 X자 베기 + 흰 번쩍 + 금·청 알갱이
    static void Crit9(Transform r)
    {
        Burst(r, "Flash", glow, PALE, 1f, 6, time: 0.12f, from: 0.5f, to: 1.4f, fade: 0.1f);
        var a = Burst(r, "SlashGold", slash, GOLD, 1f, 8, time: 0.18f, from: 0.6f, to: 1.5f, fade: 0.45f);
        a.transform.localRotation = Quaternion.Euler(0, 0, 45f);
        a.transform.localScale = Vector3.Scale(a.transform.localScale, new Vector3(1f, 0.4f, 1f));
        var b = Burst(r, "SlashBlue", slash, BLUE, 1f, 7, time: 0.18f, from: 0.6f, to: 1.5f, fade: 0.45f);
        b.transform.localRotation = Quaternion.Euler(0, 0, -45f);
        b.transform.localScale = Vector3.Scale(b.transform.localScale, new Vector3(1f, 0.4f, 1f));
        b.GetComponent<FxPart>().delay = 0.05f;
        Sparks(r, "GoldSparks", spark, GOLD, count: 6, speed: 5f, size: 0.15f, life: 0.28f, gravity: 0f);
        Sparks(r, "BlueSparks", spark, new Color(0.55f, 0.85f, 1f, 1f), count: 6, speed: 5f, size: 0.15f, life: 0.28f, gravity: 0f, delay: 0.05f);
    }

    // 5 Bloom: 붉은 8갈래 꽃처럼 터짐 + 금빛 4갈래 반짝 + 고리
    static void Crit5(Transform r)
    {
        Burst(r, "Bloom", burst8, BLOOD, 0.95f, 6, time: 0.2f, from: 0.3f, to: 1.3f, fade: 0.35f);
        Burst(r, "Gleam", gleam, GOLD, 1f, 8, time: 0.22f, from: 0.4f, to: 1.5f, fade: 0.35f);
        Burst(r, "Ring", ring, PALE, 1f, 7, time: 0.22f, from: 0.2f, to: 1.2f, fade: 0.3f);
        Sparks(r, "Sparks", spark, GOLD, count: 8, speed: 6f, size: 0.13f, life: 0.22f, gravity: 0f);
    }
    #endregion

    #region 질주 끝 6~8 (한 번, 납도)
    // 6 Sheath: 잠깐 멈췄다(0.12초) 가로로 긴 하늘빛 일섬이 번쩍 + 흰 번쩍 + 고리
    static void End6(Transform r)
    {
        var line = Burst(r, "Line", ray, WHITE, 1f, 8, time: 0.3f, from: 0.2f, to: 1f, fade: 0.4f);
        line.transform.localRotation = Quaternion.Euler(0, 0, 90f);
        line.transform.localScale = Vector3.Scale(line.transform.localScale, new Vector3(0.3f, 3.2f, 1f));
        line.GetComponent<FxPart>().delay = 0.12f;
        var line2 = Burst(r, "LineGlow", ray, SKY, 0.8f, 7, time: 0.35f, from: 0.2f, to: 1f, fade: 0.3f);
        line2.transform.localRotation = Quaternion.Euler(0, 0, 90f);
        line2.transform.localScale = Vector3.Scale(line2.transform.localScale, new Vector3(0.8f, 3.6f, 1f));
        line2.GetComponent<FxPart>().delay = 0.12f;
        var f = Burst(r, "Flash", glow, WHITE, 1f, 6, time: 0.15f, from: 0.5f, to: 1.4f, fade: 0.1f);
        f.GetComponent<FxPart>().delay = 0.12f;
        var g = Burst(r, "Ring", ring, SKY, 0.9f, 5, time: 0.3f, from: 0.3f, to: 2f, fade: 0.3f);
        g.GetComponent<FxPart>().delay = 0.12f;
    }

    // 7 Iaido: 세 방향 일섬이 차례로(0.06초 간격) 그어짐 + 마지막에 흰 번쩍·별 알갱이
    static void End7(Transform r)
    {
        float[] angles = { 20f, -35f, 75f };
        Color[] colors = { WHITE, SKY, PALE };
        for (int i = 0; i < 3; i++)
        {
            var s = Burst(r, $"Slash{i}", ray, colors[i], 1f, 7 + i, time: 0.22f, from: 0.3f, to: 1f, fade: 0.4f);
            s.transform.localRotation = Quaternion.Euler(0, 0, angles[i]);
            s.transform.localScale = Vector3.Scale(s.transform.localScale, new Vector3(0.22f, 2.2f, 1f));
            s.GetComponent<FxPart>().delay = i * 0.06f;
        }
        var f = Burst(r, "Flash", glow, WHITE, 1f, 6, time: 0.14f, from: 0.6f, to: 1.6f, fade: 0.1f);
        f.GetComponent<FxPart>().delay = 0.18f;
        Sparks(r, "Sparks", spark, SKY, count: 10, speed: 6f, size: 0.14f, life: 0.3f, gravity: 0f, delay: 0.18f);
    }

    // 8 Wind: 하늘빛 바람 초승달 두 개가 휘감으며 퍼지고 + 먼지가 둥글게 일어남
    static void End8(Transform r)
    {
        var a = Burst(r, "WindA", crescent, SKY, 0.9f, 6, time: 0.35f, from: 0.6f, to: 2.2f, fade: 0.35f);
        a.GetComponent<FxPart>().spinSpeed = -500f;
        var b = Burst(r, "WindB", crescent, WHITE, 0.8f, 7, time: 0.35f, from: 0.5f, to: 1.8f, fade: 0.35f);
        b.transform.localRotation = Quaternion.Euler(0, 0, 180f);
        b.GetComponent<FxPart>().spinSpeed = -500f;
        Burst(r, "Flash", glow, WHITE, 0.9f, 5, time: 0.14f, from: 0.5f, to: 1.2f, fade: 0.1f);
        Ground(r, "Dust", dust, new Color(0.85f, 0.75f, 0.6f, 1f), count: 10, speed: 3.5f, size: 0.5f, life: 0.5f);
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

    static SpriteRenderer Part(Transform parent, string name, Sprite sprite, Color color, float alpha, string layer, int order, float size,
        float spin = 0f, float alphaPulse = 0f, float scalePulse = 0f, float speed = 4f)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localScale = Vector3.one * size * UnitOf(sprite);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.color = new Color(color.r, color.g, color.b, alpha);
        sr.sortingLayerName = layer;
        sr.sortingOrder = order;
        if (spin != 0f || alphaPulse > 0f || scalePulse > 0f)
        {
            var p = go.AddComponent<FxPart>();
            p.spinSpeed = spin;
            p.alphaPulse = alphaPulse;
            p.scalePulse = scalePulse;
            p.pulseSpeed = speed;
        }
        return sr;
    }

    static SpriteRenderer Burst(Transform parent, string name, Sprite sprite, Color color, float alpha, int order,
        float time, float from, float to, float fade)
    {
        var sr = Part(parent, name, sprite, color, alpha, FRONT, order, 1f);
        var p = sr.gameObject.AddComponent<FxPart>();
        p.burstTime = time;
        p.startScale = from;
        p.endScale = to;
        p.fadeFrom = fade;
        return sr;
    }

    static ParticleSystem NewParticles(Transform parent, string name, Sprite sprite, Color color, bool loop, string layer, int order)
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
        main.startColor = color;
        main.maxParticles = 60;
        var sheet = ps.textureSheetAnimation;
        sheet.enabled = true;
        sheet.mode = ParticleSystemAnimationMode.Sprites;
        sheet.SetSprite(0, sprite);
        var rend = go.GetComponent<ParticleSystemRenderer>();
        rend.sharedMaterial = mat;
        rend.sortingLayerName = layer;
        rend.sortingOrder = order;
        return ps;
    }

    static void Fade(ParticleSystem ps, Color from, Color to)
    {
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(from, 0f), new GradientColorKey(to, 1f) },
            new[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0.8f, 0.4f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
    }

    // 위로 피어오름 (반복, 월드 공간 = 움직이면 뒤에 남음)
    static void Rising(Transform parent, string name, Sprite sprite, Color color, float rate, float radius, float size, float life, float speedY)
    {
        var ps = NewParticles(parent, name, sprite, color, true, FRONT, 6);
        var main = ps.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.6f, life);
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.5f, size);
        var em = ps.emission;
        em.rateOverTime = rate;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = radius;
        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.World;
        vel.x = new ParticleSystem.MinMaxCurve(-0.1f, 0.1f);
        vel.y = new ParticleSystem.MinMaxCurve(speedY * 0.5f, speedY);
        vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 1f), new Keyframe(1, 0.2f)));
        Fade(ps, PALE, color);
    }

    // 한 번에 튀는 알갱이
    static void Sparks(Transform parent, string name, Sprite sprite, Color color, int count, float speed, float size, float life, float gravity, float delay = 0f)
    {
        var ps = NewParticles(parent, name, sprite, color, false, FRONT, 9);
        var main = ps.main;
        main.startDelay = delay;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.6f, life);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.5f, speed);
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size);
        main.gravityModifier = gravity;
        var em = ps.emission;
        em.rateOverTime = 0f;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.05f;
        var lim = ps.limitVelocityOverLifetime;
        lim.enabled = true;
        lim.dampen = 0.2f;
        lim.limit = speed * 0.35f;
        Fade(ps, color, color);
    }

    // 땅을 따라 둥글게 퍼지는 먼지
    static void Ground(Transform parent, string name, Sprite sprite, Color color, int count, float speed, float size, float life)
    {
        var ps = NewParticles(parent, name, sprite, color, false, BACK, 2);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.7f, life);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.6f, speed);
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        var em = ps.emission;
        em.rateOverTime = 0f;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.3f;
        var lim = ps.limitVelocityOverLifetime;
        lim.enabled = true;
        lim.dampen = 0.3f;
        lim.limit = speed * 0.2f;
        Fade(ps, color, color);
    }

    static void LoadSprites()
    {
        glow = Load("FxSpark1_White");
        disc = Load("FxSoftDisc");
        ray = Load("FxRay");
        gleam = Load("FxGleam");
        burst8 = Load("FxBurst8");
        ring = Load("ImmuneRing");
        dashRing = Load("ImmuneDashRing");
        spark = Load("ImmuneSpark");
        blade = Load("FxSharpBlade");
        slash = Load("FxToonSlash");
        crescent = Load("FxSharpCrescent");
        flame = Load("FxToonFlame");
        dust = Load("FxToonDust");
    }

    static Sprite Load(string name)
    {
        var s = AssetDatabase.LoadAssetAtPath<Sprite>($"{SPRITE_DIR}/{name}.png");
        if (s == null)
            Debug.LogWarning($"[SwordmasterFxBuilder] 그림 없음: {SPRITE_DIR}/{name}.png");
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
            Debug.LogWarning("[SwordmasterFxBuilder] EffectMaker 설정 타입을 못 찾음 → EffectMaker 창에서 직접 칸을 고를 것");
            return;
        }
        object s = type.GetMethod("Load").Invoke(null, null);
        void Set(string field, object value) => type.GetField(field).SetValue(s, value);
        object Enum(string field, string v) => System.Enum.Parse(type.GetField(field).FieldType, v);
        System.Type targetType = type.Assembly.GetType("EffectMaker.SpawnTarget");
        int caster = (int)System.Enum.Parse(targetType, "Caster");
        int enemy = (int)System.Enum.Parse(targetType, "NearestEnemy");
        string[] names = { AURA_NAMES[0], AURA_NAMES[1], AURA_NAMES[2], CRIT_NAMES[0], CRIT_NAMES[1], END_NAMES[0], END_NAMES[1], END_NAMES[2] };
        var cells = new string[9];
        var targets = new int[9];
        for (int i = 0; i < 9; i++)
        {
            cells[i] = i < names.Length ? PathOf(names[i]) : "";
            targets[i] = i == 3 || i == 4 ? enemy : caster;
        }
        Set("cellPaths", cells);
        Set("cellTargets", targets);
        Set("usage", "제일검 (1~3 자세 오라 · 4~5 확정 치명타 · 6~8 질주 끝)");
        Set("nameFilter", "");
        Set("casterType", Enum("casterType", "Slime"));
        Set("spawnTarget", Enum("spawnTarget", "Caster"));
        Set("followTarget", true);
        Set("interval", 1.2f);
        Set("loopTime", 2f);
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
