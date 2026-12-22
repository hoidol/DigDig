using System.IO;
using UnityEditor;
using UnityEngine;

// (2026-12-22 사용자) 기사 스킬 이펙트 강화 후보 → EffectMaker로 비교
// - 메뉴 Tools/Hero/Create Knight Skill Fx Candidates (EffectMaker): 3.Prefabs/Effect/KnightSkill 에 후보 9개 (다시 실행하면 새로 만듦)
//     1~4 = 심판의 대검 착탄 (한 번, 반경 1.725 기준, 기존 착탄 이펙트·땅 갈라짐에 더해짐)
//     5~8 = 칼날 회오리 (반복, 기사를 따라다님, 반경 2.7 기준, 기존 칼 그림·고리에 더해짐)
//     9   = 칼날에 맞은 적 (한 번, 공용 Hit 대신)
//   + EffectMaker 설정(용도 "기사 스킬", 시전자 = 슬라임, 1~4 = NearestEnemy, 5~8 = Caster, 9 = NearestEnemy)
// - 메뉴 Tools/Hero/Use Knight Greatsword Fx/N · Use Knight Spin Fx/N · Use Knight Spin Hit Fx/N:
//   3.Prefabs/Hero/Skill/Knight/1_Greatsword(impactFxPrefab) · 2_SpinBlade(spinFxPrefab · spinHitFxPrefab)에 연결
// 색 = 기사 금빛·흰빛 (먼지는 따뜻한 갈색, 회색 금지)
public static class KnightSkillFxBuilder
{
    const string DIR = "Assets/3.Prefabs/Effect/KnightSkill";
    const string MATERIAL_PATH = DIR + "/KnightSkillParticle.mat";
    const string SPRITE_DIR = "Assets/2.Sprites/Effect";
    const string GREATSWORD_PREFAB = "Assets/3.Prefabs/Hero/Skill/Knight/1_Greatsword.prefab";
    const string SPIN_PREFAB = "Assets/3.Prefabs/Hero/Skill/Knight/2_SpinBlade.prefab";
    const string FRONT = "OverDefault";
    const string BACK = "UnderDefault";

    static readonly Color GOLD = new Color(1f, 0.82f, 0.35f, 1f);
    static readonly Color LIGHT = new Color(1f, 0.97f, 0.85f, 1f);
    static readonly Color ORANGE = new Color(1f, 0.6f, 0.2f, 1f);   // 기사 에너지 색 #FF9933 근처
    static readonly Color SKY = new Color(0.75f, 0.9f, 1f, 1f);     // 대검 범위 색 (areaColor) 근처
    static readonly Color DUST = new Color(0.85f, 0.7f, 0.5f, 1f);  // 흙먼지 (따뜻한 색)

    public static readonly string[] SWORD_NAMES = { "Greatsword_1_Pillar", "Greatsword_2_Shockwave", "Greatsword_3_Holy", "Greatsword_4_Quake" };
    public static readonly string[] SPIN_NAMES = { "Spin_5_Crescent", "Spin_6_Slash", "Spin_7_Tornado", "Spin_8_Edge" };
    public static readonly string[] HIT_NAMES = { "SpinHit_9_Slash" };
    // (2026-12-22 사용자) 1 Pillar + 3 Holy(하늘색 범위 원 빼고) 합친 것 + 칼까지 넣은 미리보기 (미리보기는 EffectMaker 전용, 게임엔 칼이 이미 있으니 칼 없는 쪽을 씀)
    const string SWORD_MIX = "Greatsword_10_PillarHoly";
    const string PREVIEW_SWORD_MIX = "Preview_Greatsword_10_WithSword";
    const string PREVIEW_SPIN5 = "Preview_Spin_5_WithSword";
    // (2026-12-22 사용자) 회오리 5는 너무 과함 → 도는 칼 자체에 붙는 이펙트 (칼 한 자루 기준: 원점 = 칼 피봇, +x = 칼끝, 반경 2.7일 때 칼끝 ≈ 1.85·손잡이 끝 ≈ -0.58)
    public static readonly string[] BLADE_NAMES = { "Blade_11_Glow", "Blade_12_Trail", "Blade_13_TrailGlow", "Blade_14_Sparks" };
    const float BLADE_TIP = 1.85f, BLADE_BASE = 0.25f;
    const string SWORD_SPRITE = "Assets/2.Sprites/Hero/Weapon/Knight_Sword.png";

    static string PathOf(string name) => $"{DIR}/{name}.prefab";

    static Sprite sword;
    static Sprite glow, disc, ray, gleam, star, burst8, ring, dashRing, spark, crescent, slash, spiral, dust, rock, puff;
    static Material mat;

    #region 메뉴
    [MenuItem("Tools/Hero/Create Knight Skill Fx Candidates (EffectMaker)")]
    public static void CreateCandidates()
    {
        Directory.CreateDirectory(DIR);
        LoadSprites();
        mat = EnsureMaterial();
        System.Action<Transform>[] swords = { Sword1, Sword2, Sword3, Sword4 };
        System.Action<Transform>[] spins = { Spin5, Spin6, Spin7, Spin8 };
        for (int i = 0; i < 4; i++)
        {
            Save(SWORD_NAMES[i], swords[i]);
            Save(SPIN_NAMES[i], spins[i]);
        }
        Save(HIT_NAMES[0], Hit9);
        SaveMixAndPreviews();
        AssetDatabase.SaveAssets();
        SetupEffectMaker();
        Debug.Log($"[KnightSkillFxBuilder] 후보 9개 → {DIR}. EffectMaker 씬을 플레이해서 비교 → Tools/Hero/Use Knight Greatsword Fx/N · Use Knight Spin Fx/N · Use Knight Spin Hit Fx/N");
    }

    [MenuItem("Tools/Hero/Use Knight Greatsword Fx/1 Pillar")] static void UG1() => UseSword(0);
    [MenuItem("Tools/Hero/Use Knight Greatsword Fx/2 Shockwave")] static void UG2() => UseSword(1);
    [MenuItem("Tools/Hero/Use Knight Greatsword Fx/3 Holy")] static void UG3() => UseSword(2);
    [MenuItem("Tools/Hero/Use Knight Greatsword Fx/4 Quake")] static void UG4() => UseSword(3);
    [MenuItem("Tools/Hero/Use Knight Greatsword Fx/10 Pillar+Holy")] static void UG10() => Apply(GREATSWORD_PREFAB, SWORD_MIX, (root, fx) => root.GetComponent<KnightGreatswordSkill>().impactFxPrefab = fx);

    // (2026-12-22) 합친 후보 + 칼 미리보기만 다시 만들고 EffectMaker 칸을 그 비교로 (다른 후보는 그대로)
    [MenuItem("Tools/Hero/Create Knight Fx Previews With Sword (EffectMaker)")]
    public static void CreatePreviews()
    {
        Directory.CreateDirectory(DIR);
        LoadSprites();
        mat = EnsureMaterial();
        SaveMixAndPreviews();
        AssetDatabase.SaveAssets();
        SetupPreviewCells();
        Debug.Log("[KnightSkillFxBuilder] 칼 미리보기 → EffectMaker 칸 1 = 대검 10(칼 포함) · 2 = 회오리 5(칼 포함) · 3 = 대검 10(칼 없음, 게임용) · 4 = 회오리 5(칼 없음) · 5 = 대검 1 · 6 = 대검 3");
    }

    static void SaveMixAndPreviews()
    {
        Save(SWORD_MIX, Sword10);
        Save(PREVIEW_SWORD_MIX, r => { PreviewGreatsword(r); Sword10(r); });
        Save(PREVIEW_SPIN5, r => { PreviewSpinSwords(r, null); Spin5(r); });
    }

    [MenuItem("Tools/Hero/Use Knight Greatsword Fx/None")] static void UG0() => UseSword(-1);
    [MenuItem("Tools/Hero/Use Knight Spin Fx/5 Crescent")] static void US5() => UseSpin(0);
    [MenuItem("Tools/Hero/Use Knight Spin Fx/6 Slash")] static void US6() => UseSpin(1);
    [MenuItem("Tools/Hero/Use Knight Spin Fx/7 Tornado")] static void US7() => UseSpin(2);
    [MenuItem("Tools/Hero/Use Knight Spin Fx/8 Edge")] static void US8() => UseSpin(3);
    [MenuItem("Tools/Hero/Use Knight Spin Fx/None")] static void US0() => UseSpin(-1);
    [MenuItem("Tools/Hero/Use Knight Spin Blade Fx/11 Glow")] static void UB11() => UseBlade(0);
    [MenuItem("Tools/Hero/Use Knight Spin Blade Fx/12 Trail")] static void UB12() => UseBlade(1);
    [MenuItem("Tools/Hero/Use Knight Spin Blade Fx/13 TrailGlow")] static void UB13() => UseBlade(2);
    [MenuItem("Tools/Hero/Use Knight Spin Blade Fx/14 Sparks")] static void UB14() => UseBlade(3);
    [MenuItem("Tools/Hero/Use Knight Spin Blade Fx/None")] static void UB0() => UseBlade(-1);
    public static void UseBlade(int i) => Apply(SPIN_PREFAB, i < 0 ? null : BLADE_NAMES[i], (root, fx) => root.GetComponent<KnightSpinSkill>().bladeFxPrefab = fx);

    // (2026-12-22) 칼에 붙는 회오리 후보 + 칼 미리보기 → EffectMaker 칸 1~4 = 칼 포함 11~14, 5 = 칼만 (지금 게임)
    [MenuItem("Tools/Hero/Create Knight Spin Blade Fx Candidates (EffectMaker)")]
    public static void CreateBladeCandidates()
    {
        Directory.CreateDirectory(DIR);
        LoadSprites();
        mat = EnsureMaterial();
        System.Action<Transform>[] blades = { Blade11, Blade12, Blade13, Blade14 };
        for (int i = 0; i < 4; i++)
        {
            int k = i;
            Save(BLADE_NAMES[i], blades[i]);
            Save("Preview_" + BLADE_NAMES[i], r => PreviewSpinSwords(r, blades[k]));
        }
        Save("Preview_Blade_0_SwordOnly", r => PreviewSpinSwords(r, null));
        AssetDatabase.SaveAssets();
        SetupBladeCells();
        Debug.Log("[KnightSkillFxBuilder] 칼 회오리 후보 → EffectMaker 칸 1~4 = 11 Glow · 12 Trail · 13 TrailGlow · 14 Sparks (칼 포함), 5 = 칼만(지금). 고르기 = Tools/Hero/Use Knight Spin Blade Fx/N");
    }

    static void SetupBladeCells()
    {
        System.Type type = System.Type.GetType("EffectMaker.EffectMakerSettings, Slime.EffectMaker");
        if (type == null)
            return;
        object s = type.GetMethod("Load").Invoke(null, null);
        int caster = (int)System.Enum.Parse(type.Assembly.GetType("EffectMaker.SpawnTarget"), "Caster");
        var cells = new string[9];
        var targets = new int[9];
        for (int i = 0; i < 9; i++)
        {
            cells[i] = i < 4 ? PathOf("Preview_" + BLADE_NAMES[i]) : i == 4 ? PathOf("Preview_Blade_0_SwordOnly") : "";
            targets[i] = caster;
        }
        type.GetField("cellPaths").SetValue(s, cells);
        type.GetField("cellTargets").SetValue(s, targets);
        type.GetField("usage").SetValue(s, "기사 회오리 칼 이펙트 (1~4 = 11~14 · 5 = 칼만)");
        type.GetField("followTarget").SetValue(s, true);
        type.GetField("loopTime").SetValue(s, 2f);
        type.GetField("interval").SetValue(s, 2.4f);
        type.GetField("maxLife").SetValue(s, 2.5f);
        type.GetMethod("Save").Invoke(s, null);
    }

    [MenuItem("Tools/Hero/Use Knight Spin Hit Fx/9 Slash")] static void UH9() => UseHit(0);
    [MenuItem("Tools/Hero/Use Knight Spin Hit Fx/None (공용 Hit)")] static void UH0() => UseHit(-1);

    public static void UseSword(int i) => Apply(GREATSWORD_PREFAB, i < 0 ? null : SWORD_NAMES[i], (root, fx) => root.GetComponent<KnightGreatswordSkill>().impactFxPrefab = fx);
    public static void UseSpin(int i) => Apply(SPIN_PREFAB, i < 0 ? null : SPIN_NAMES[i], (root, fx) => root.GetComponent<KnightSpinSkill>().spinFxPrefab = fx);
    public static void UseHit(int i) => Apply(SPIN_PREFAB, i < 0 ? null : HIT_NAMES[i], (root, fx) => root.GetComponent<KnightSpinSkill>().spinHitFxPrefab = fx);

    static void Apply(string target, string name, System.Action<GameObject, GameObject> set)
    {
        GameObject fx = null;
        if (name != null)
        {
            fx = AssetDatabase.LoadAssetAtPath<GameObject>(PathOf(name));
            if (fx == null)
            {
                Debug.LogWarning($"[KnightSkillFxBuilder] 후보 없음: {PathOf(name)} → Create Knight Skill Fx Candidates 먼저");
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
        Debug.Log($"[KnightSkillFxBuilder] {Path.GetFileNameWithoutExtension(target)} 이펙트 = {(fx != null ? fx.name : "없음")}");
    }
    #endregion

    #region 심판의 대검 1~4 (착탄 한 번, 반경 1.725 = 지름 약 3.5)
    // 1 Pillar: 하늘에서 내리꽂힌 빛기둥이 남았다 사라짐 + 번쩍 + 금빛 충격파 + 위로 튀는 불티
    static void Sword1(Transform r)
    {
        var pillar = Burst(r, "Pillar", ray, LIGHT, 1f, FRONT, 4, time: 0.45f, from: 1f, to: 1f, fade: 0.2f);
        pillar.transform.localScale = new Vector3(0.9f, 6f, 1f) * UnitOf(ray);
        pillar.transform.localPosition = new Vector3(0f, 2.6f, 0f);
        var pillar2 = Burst(r, "PillarGlow", ray, GOLD, 0.7f, FRONT, 3, time: 0.55f, from: 1f, to: 1.3f, fade: 0.1f);
        pillar2.transform.localScale = new Vector3(2f, 6.5f, 1f) * UnitOf(ray);
        pillar2.transform.localPosition = new Vector3(0f, 2.8f, 0f);
        Burst(r, "Flash", glow, LIGHT, 1f, FRONT, 6, time: 0.16f, from: 1.5f, to: 3.2f, fade: 0.1f);
        Burst(r, "Wave", ring, GOLD, 1f, BACK, 5, time: 0.35f, from: 0.4f, to: 3.8f, fade: 0.3f);
        Sparks(r, "Embers", spark, count: 18, speed: 7f, size: 0.22f, life: 0.5f, arc: 140f, rotZ: 20f, gravity: 1.2f);
    }

    // 2 Shockwave: 충격파 고리 두 겹이 범위 끝까지 + 8갈래 섬광 + 땅을 따라 퍼지는 흙먼지
    static void Sword2(Transform r)
    {
        Burst(r, "Flash", glow, LIGHT, 1f, FRONT, 6, time: 0.14f, from: 1.2f, to: 2.6f, fade: 0.1f);
        Burst(r, "Burst8", burst8, GOLD, 1f, FRONT, 7, time: 0.22f, from: 0.4f, to: 2.2f, fade: 0.35f);
        Burst(r, "Wave1", ring, LIGHT, 1f, BACK, 5, time: 0.3f, from: 0.3f, to: 3.6f, fade: 0.3f);
        var w2 = Burst(r, "Wave2", ring, ORANGE, 0.9f, BACK, 4, time: 0.4f, from: 0.3f, to: 4.2f, fade: 0.3f);
        w2.GetComponent<FxPart>().delay = 0.08f;
        Ground(r, "Dust", dust, DUST, count: 14, speed: 5f, size: 0.7f, life: 0.6f);
    }

    // 3 Holy: 거대한 십자 반짝 + 사방으로 뻗는 빛줄기 8개 + 하늘색 범위 원이 빛나며 사라짐
    static void Sword3(Transform r)
    {
        Burst(r, "Area", disc, SKY, 0.45f, BACK, 2, time: 0.5f, from: 3.2f, to: 3.6f, fade: 0.2f);
        Burst(r, "Cross", gleam, LIGHT, 1f, FRONT, 8, time: 0.35f, from: 0.6f, to: 3.4f, fade: 0.35f);
        for (int i = 0; i < 8; i++)
        {
            var piv = new GameObject($"Ray{i}").transform;
            piv.SetParent(r, false);
            piv.localRotation = Quaternion.Euler(0f, 0f, i * 45f + 22.5f);
            var sr = Burst(piv, "Shape", ray, GOLD, 0.9f, FRONT, 6, time: 0.3f, from: 0.3f, to: 1f, fade: 0.3f);
            sr.transform.localScale = new Vector3(0.25f, 1.6f, 1f) * UnitOf(ray);
            sr.transform.localPosition = new Vector3(0f, 1f, 0f);
        }
        Burst(r, "Flash", glow, LIGHT, 1f, FRONT, 5, time: 0.16f, from: 1f, to: 2.4f, fade: 0.1f);
        Sparks(r, "Sparkle", spark, count: 14, speed: 4f, size: 0.25f, life: 0.6f, arc: 360f);
    }

    // 4 Quake: 땅을 내려찍는 충격 별 + 돌 조각이 튀어 떨어짐 + 흙먼지 둘레 + 주황 열기
    static void Sword4(Transform r)
    {
        Burst(r, "Heat", glow, ORANGE, 0.8f, BACK, 3, time: 0.4f, from: 1.5f, to: 3.4f, fade: 0.2f);
        Burst(r, "Impact", star, LIGHT, 1f, FRONT, 7, time: 0.2f, from: 0.6f, to: 2.4f, fade: 0.3f);
        Burst(r, "Wave", ring, GOLD, 0.9f, BACK, 5, time: 0.3f, from: 0.4f, to: 3.4f, fade: 0.3f);
        Sparks(r, "Rocks", rock, count: 12, speed: 8f, size: 0.28f, life: 0.6f, arc: 160f, rotZ: 10f, gravity: 3f, color: DUST, spin: true);
        Ground(r, "Dust", dust, DUST, count: 16, speed: 4f, size: 0.8f, life: 0.7f);
    }
    // 10 Pillar+Holy (2026-12-22 사용자): 1의 빛기둥·충격파·불티 + 3의 십자 반짝·빛줄기 8개·반짝이 (3의 하늘색 범위 원은 뺌)
    static void Sword10(Transform r)
    {
        var pillar = Burst(r, "Pillar", ray, LIGHT, 1f, FRONT, 4, time: 0.45f, from: 1f, to: 1f, fade: 0.2f);
        pillar.transform.localScale = new Vector3(0.9f, 6f, 1f) * UnitOf(ray);
        pillar.transform.localPosition = new Vector3(0f, 2.6f, 0f);
        var pillar2 = Burst(r, "PillarGlow", ray, GOLD, 0.7f, FRONT, 3, time: 0.55f, from: 1f, to: 1.3f, fade: 0.1f);
        pillar2.transform.localScale = new Vector3(2f, 6.5f, 1f) * UnitOf(ray);
        pillar2.transform.localPosition = new Vector3(0f, 2.8f, 0f);
        Burst(r, "Cross", gleam, LIGHT, 1f, FRONT, 8, time: 0.35f, from: 0.6f, to: 3.4f, fade: 0.35f);
        for (int i = 0; i < 8; i++)
        {
            var piv = new GameObject($"Ray{i}").transform;
            piv.SetParent(r, false);
            piv.localRotation = Quaternion.Euler(0f, 0f, i * 45f + 22.5f);
            var sr = Burst(piv, "Shape", ray, GOLD, 0.9f, FRONT, 6, time: 0.3f, from: 0.3f, to: 1f, fade: 0.3f);
            sr.transform.localScale = new Vector3(0.25f, 1.6f, 1f) * UnitOf(ray);
            sr.transform.localPosition = new Vector3(0f, 1f, 0f);
        }
        Burst(r, "Flash", glow, LIGHT, 1f, FRONT, 5, time: 0.16f, from: 1.5f, to: 3.2f, fade: 0.1f);
        Burst(r, "Wave", ring, GOLD, 1f, BACK, 5, time: 0.35f, from: 0.4f, to: 3.8f, fade: 0.3f);
        Sparks(r, "Embers", spark, count: 18, speed: 7f, size: 0.22f, life: 0.5f, arc: 140f, rotZ: 20f, gravity: 1.2f);
        Sparks(r, "Sparkle", spark, count: 14, speed: 4f, size: 0.25f, life: 0.6f, arc: 360f);
    }

    // 미리보기 전용: 대검이 위에서 빠르게 떨어져 칼끝이 땅(원점)에 박힘 (게임 HeroGreatSwordDrop 칼 그림 대신, 크기 비슷하게 길이 약 2.4)
    static void PreviewGreatsword(Transform r)
    {
        if (sword == null)
            return;
        const float scale = 2f;
        float tip = (1f - sword.pivot.x / sword.rect.width) * sword.bounds.size.x * scale; // 피봇(손잡이 쪽) → 칼끝 거리
        var go = new GameObject("PreviewSword");
        go.transform.SetParent(r, false);
        go.transform.localPosition = new Vector3(0f, tip - 0.25f, 0f); // 칼끝이 살짝 박힘
        go.transform.localRotation = Quaternion.Euler(0f, 0f, -90f);   // 칼끝 = 아래
        go.transform.localScale = Vector3.one * scale;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sword;
        sr.sortingLayerName = FRONT;
        sr.sortingOrder = 2;
        var p = go.AddComponent<FxPart>();
        p.burstTime = 2.2f;
        p.startScale = p.endScale = 1f;
        p.fadeFrom = 0.85f;
        p.moveFrom = new Vector3(0f, 6f, 0f);
        p.moveTime = 0.12f;
    }

    // 미리보기 전용: 게임 HeroSpinBlade처럼 칼 2자루가 반경 2.7 × 0.6 자리에서 칼끝 바깥으로, 스킬 프리팹 spinRotateSpeed(900도/초)로 돎
    static void PreviewSpinSwords(Transform r, System.Action<Transform> bladeFx)
    {
        if (sword == null)
            return;
        const float radius = 2.7f;
        var spinCfg = AssetDatabase.LoadAssetAtPath<GameObject>(SPIN_PREFAB)?.GetComponent<KnightSpinSkill>();
        var spin = Spinner(r, "PreviewSwords", -(spinCfg != null ? spinCfg.spinRotateSpeed : 900f));
        float size = Mathf.Max(sword.bounds.size.x, sword.bounds.size.y);
        for (int i = 0; i < 2; i++)
        {
            float a = i * 180f;
            var holder = new GameObject($"Blade{i}").transform; // 게임 bladeFxPrefab 자리와 같음 (칼 피봇, 칼끝 방향)
            holder.SetParent(spin, false);
            holder.localPosition = Quaternion.Euler(0, 0, a) * Vector3.right * radius * 0.6f;
            holder.localRotation = Quaternion.Euler(0, 0, a);
            bladeFx?.Invoke(holder);
            var go = new GameObject("Sword");
            go.transform.SetParent(holder, false);
            go.transform.localScale = Vector3.one * (radius * 0.9f / size);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sword;
            sr.sortingLayerName = FRONT;
            sr.sortingOrder = 6;
        }
    }
    #endregion

    #region 칼날 회오리 5~8 (반복, 반경 2.7)
    // 5 Crescent: 금빛 초승달 칼날 3개가 빠르게 돌며 잔상 + 바닥 빛
    static void Spin5(Transform r)
    {
        Part(r, "Floor", disc, GOLD, 0.18f, BACK, 1, scale: 5.2f, alphaPulse: 0.3f, speed: 8f);
        var spinA = Spinner(r, "ArcsA", -1100f);
        for (int i = 0; i < 3; i++)
        {
            var c = Part(spinA, $"Arc{i}", crescent, LIGHT, 0.9f, FRONT, 5, scale: 3.6f);
            c.transform.localRotation = Quaternion.Euler(0, 0, i * 120f);
        }
        var spinB = Spinner(r, "ArcsB", -1100f);
        spinB.localRotation = Quaternion.Euler(0, 0, -25f);
        for (int i = 0; i < 3; i++)
        {
            var c = Part(spinB, $"Trail{i}", crescent, GOLD, 0.45f, FRONT, 4, scale: 4.4f);
            c.transform.localRotation = Quaternion.Euler(0, 0, i * 120f);
        }
    }

    // 6 Slash: 하얀 베기 자국이 사방에서 번쩍번쩍 + 빠르게 도는 바람 선
    static void Spin6(Transform r)
    {
        var spin = Spinner(r, "Wind", -900f);
        for (int i = 0; i < 2; i++)
        {
            var c = Part(spin, $"Wind{i}", slash, LIGHT, 0.6f, FRONT, 4, scale: 4.8f);
            c.transform.localRotation = Quaternion.Euler(0, 0, i * 180f);
        }
        SlashFlashes(r, "Slashes", slash, rate: 14f, radius: 1.6f, size: 1.4f, life: 0.18f);
        Orbit(r, "Speed", spark, rate: 40f, radius: 2.3f, size: 0.18f, life: 0.35f, orbit: -9f, color: GOLD);
    }

    // 7 Tornado: 소용돌이가 돌고 둘레로 흙먼지가 빨려 들 듯 돎 + 안쪽 빛
    static void Spin7(Transform r)
    {
        Part(r, "Glow", glow, LIGHT, 0.35f, BACK, 1, scale: 3.4f, alphaPulse: 0.3f, speed: 10f);
        Part(r, "Spiral", spiral, LIGHT, 0.55f, FRONT, 4, scale: 5f, spin: -720f);
        Part(r, "Spiral2", spiral, GOLD, 0.35f, FRONT, 3, scale: 4f, spin: -500f);
        Orbit(r, "Dust", dust, rate: 26f, radius: 2.5f, size: 0.7f, life: 0.6f, orbit: -6f, color: DUST);
    }

    // 8 Edge: 범위 끝에 빛나는 점선 고리가 돌고, 둘레를 따라 불티 + 초승달 칼날 2개
    static void Spin8(Transform r)
    {
        Part(r, "EdgeGlow", ring, GOLD, 0.7f, BACK, 2, scale: 5.5f, alphaPulse: 0.4f, speed: 12f);
        Part(r, "Dash", dashRing, LIGHT, 0.9f, FRONT, 5, scale: 5.4f, spin: -360f);
        var spin = Spinner(r, "Arcs", -1300f);
        for (int i = 0; i < 2; i++)
        {
            var c = Part(spin, $"Arc{i}", crescent, LIGHT, 0.85f, FRONT, 6, scale: 4.2f);
            c.transform.localRotation = Quaternion.Euler(0, 0, i * 180f);
        }
        Orbit(r, "Embers", spark, rate: 30f, radius: 2.7f, size: 0.22f, life: 0.4f, orbit: -8f, color: ORANGE);
    }
    #endregion

    #region 칼에 붙는 회오리 11~14 (칼 한 자루 기준, 칼과 같이 돎)
    // 칼날 위 길게 늘린 빛 (칼 뒤에 깔림)
    static SpriteRenderer BladeGlow(Transform r, Color color, float alpha, float thick, int order)
    {
        float len = BLADE_TIP - BLADE_BASE + 0.4f;
        var sr = Part(r, "BladeGlow", glow, color, alpha, FRONT, order, alphaPulse: 0.25f, speed: 18f);
        sr.transform.localScale = new Vector3(len, thick, 1f) * UnitOf(glow);
        sr.transform.localPosition = new Vector3((BLADE_TIP + BLADE_BASE) * 0.5f, 0f, 0f);
        return sr;
    }

    // 칼날 자국 (TrailRenderer, 월드 공간이라 돌면 호를 그림)
    static void BladeTrail(Transform r, string name, float x, Color color, float width, float time, float alpha)
    {
        var go = new GameObject(name);
        go.transform.SetParent(r, false);
        go.transform.localPosition = new Vector3(x, 0f, 0f);
        var tr = go.AddComponent<TrailRenderer>();
        tr.sharedMaterial = mat;
        tr.time = time;
        tr.minVertexDistance = 0.05f;
        tr.widthMultiplier = width;
        tr.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f));
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(LIGHT, 0f), new GradientColorKey(color, 0.4f), new GradientColorKey(color, 1f) },
            new[] { new GradientAlphaKey(alpha, 0f), new GradientAlphaKey(0f, 1f) });
        tr.colorGradient = g;
        tr.sortingLayerName = FRONT;
        tr.sortingOrder = 4;
        tr.numCapVertices = 2;
    }

    // 11 Glow: 칼날이 금빛으로 빛나며 깜빡임 + 칼끝 빛
    static void Blade11(Transform r)
    {
        BladeGlow(r, GOLD, 0.75f, 0.55f, 5);
        var tip = Part(r, "TipGlow", glow, LIGHT, 0.9f, FRONT, 7, scale: 0.6f, alphaPulse: 0.3f, speed: 20f);
        tip.transform.localPosition = new Vector3(BLADE_TIP, 0f, 0f);
    }

    // 12 Trail (2026-12-22 사용자 수정): 칼끝 한 점 말고 칼날 표면 전체에서 자국 → 칼날을 따라 자국 BLADE_TRAIL_COUNT개를 겹쳐 띠처럼,
    //   칼끝 쪽이 진하고 손잡이(아래) 쪽으로 갈수록 연하게 (칼끝도 가장 진한 곳보다 살짝 연하게 = 칼끝만 튀지 않게)
    const int BLADE_TRAIL_COUNT = 7;
    static void Blade12(Transform r)
    {
        BladeSurfaceTrail(r, time: 0.15f, minAlpha: 0.08f, maxAlpha: 0.6f);
    }

    static void BladeSurfaceTrail(Transform r, float time, float minAlpha, float maxAlpha)
    {
        float from = BLADE_BASE + 0.1f, to = BLADE_TIP - 0.1f;
        float gap = (to - from) / (BLADE_TRAIL_COUNT - 1);
        for (int i = 0; i < BLADE_TRAIL_COUNT; i++)
        {
            float t = i / (float)(BLADE_TRAIL_COUNT - 1);           // 0 = 손잡이 쪽, 1 = 칼끝
            float a = Mathf.Lerp(minAlpha, maxAlpha, Mathf.Pow(t, 1.3f));
            if (t > 0.85f)
                a *= 0.85f;                                           // 칼끝은 살짝 덜
            Color c = Color.Lerp(GOLD, LIGHT, t);
            BladeTrail(r, $"Trail{i}", Mathf.Lerp(from, to, t), c, gap * 1.4f, time, a);
        }
    }

    // 13 TrailGlow: 11 빛 + 12 자국 (조금 약하게)
    static void Blade13(Transform r)
    {
        BladeGlow(r, GOLD, 0.55f, 0.45f, 5);
        BladeSurfaceTrail(r, time: 0.15f, minAlpha: 0.06f, maxAlpha: 0.5f);
    }

    // 14 Sparks: 칼날 빛(약하게) + 칼끝에서 불티가 흩날림 (월드 공간)
    static void Blade14(Transform r)
    {
        BladeGlow(r, GOLD, 0.45f, 0.4f, 5);
        var ps = NewParticles(r, "TipSparks", spark, ORANGE, true);
        ps.transform.localPosition = new Vector3(BLADE_TIP * 0.9f, 0f, 0f);
        var main = ps.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.15f, 0.3f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 1.5f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.18f);
        var em = ps.emission;
        em.rateOverTime = 35f;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.15f;
        FadeOut(ps, LIGHT, ORANGE);
    }
    #endregion

    #region 칼날 적중 9
    // 9 Slash: 빠른 베기 자국 + 번쩍 + 불티 몇 개 (게임이 매번 랜덤 각도로 돌림)
    static void Hit9(Transform r)
    {
        Burst(r, "Flash", glow, LIGHT, 0.9f, FRONT, 6, time: 0.1f, from: 0.4f, to: 0.9f, fade: 0.1f);
        var s = Burst(r, "Slash", slash, LIGHT, 1f, FRONT, 7, time: 0.16f, from: 0.5f, to: 1.1f, fade: 0.4f);
        s.transform.localScale = Vector3.Scale(s.transform.localScale, new Vector3(1f, 0.5f, 1f));
        Sparks(r, "Sparks", spark, count: 6, speed: 5f, size: 0.14f, life: 0.18f, arc: 360f);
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

    // 그림의 긴 쪽 = 1 유닛이 되는 배율 (그림마다 픽셀 단위가 달라서)
    static float UnitOf(Sprite s) => s != null ? 1f / Mathf.Max(0.01f, Mathf.Max(s.bounds.size.x, s.bounds.size.y)) : 1f;

    static Transform Spinner(Transform parent, string name, float speed)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent, false);
        t.gameObject.AddComponent<FxPart>().spinSpeed = speed;
        return t;
    }

    // scale = 유닛 크기 (긴 쪽)
    static SpriteRenderer Part(Transform parent, string name, Sprite sprite, Color color, float alpha, string layer, int order,
        float scale = 1f, float spin = 0f, float scalePulse = 0f, float alphaPulse = 0f, float speed = 4f)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localScale = Vector3.one * scale * UnitOf(sprite);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.color = new Color(color.r, color.g, color.b, alpha);
        sr.sortingLayerName = layer;
        sr.sortingOrder = order;
        if (spin != 0f || scalePulse != 0f || alphaPulse != 0f)
        {
            var p = go.AddComponent<FxPart>();
            p.spinSpeed = spin;
            p.scalePulse = scalePulse;
            p.alphaPulse = alphaPulse;
            p.pulseSpeed = speed;
        }
        return sr;
    }

    static SpriteRenderer Burst(Transform parent, string name, Sprite sprite, Color color, float alpha, string layer, int order,
        float time, float from, float to, float fade)
    {
        var sr = Part(parent, name, sprite, color, alpha, layer, order);
        var p = sr.gameObject.AddComponent<FxPart>();
        p.burstTime = time;
        p.startScale = from;
        p.endScale = to;
        p.fadeFrom = fade;
        return sr;
    }

    static ParticleSystem NewParticles(Transform parent, string name, Sprite sprite, Color color, bool loop)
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
        main.maxParticles = 80;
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

    static void FadeOut(ParticleSystem ps, Color from, Color to)
    {
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(from, 0f), new GradientColorKey(to, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.5f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
    }

    // 한 번에 튀는 알갱이 (arc = 퍼지는 각도, 위(+y) 가운데 기준 = rotZ로 돌림)
    static void Sparks(Transform parent, string name, Sprite sprite, int count, float speed, float size, float life, float arc,
        float rotZ = 0f, float gravity = 0f, Color? color = null, bool spin = false)
    {
        Color c = color ?? LIGHT;
        var ps = NewParticles(parent, name, sprite, c, false);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.6f, life);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.5f, speed);
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.5f, size);
        main.gravityModifier = gravity;
        if (spin)
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        var em = ps.emission;
        em.rateOverTime = 0f;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.2f;
        shape.arc = arc;
        shape.rotation = new Vector3(0f, 0f, 90f - arc * 0.5f + rotZ);
        var lim = ps.limitVelocityOverLifetime;
        lim.enabled = true;
        lim.dampen = 0.15f;
        lim.limit = speed * 0.4f;
        if (spin)
        {
            var rol = ps.rotationOverLifetime;
            rol.enabled = true;
            rol.z = new ParticleSystem.MinMaxCurve(-6f, 6f);
        }
        FadeOut(ps, c, color.HasValue ? c : GOLD);
    }

    // 땅을 따라 둥글게 퍼지는 흙먼지
    static void Ground(Transform parent, string name, Sprite sprite, Color color, int count, float speed, float size, float life)
    {
        var ps = NewParticles(parent, name, sprite, color, false);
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
        shape.radius = 0.4f;
        var lim = ps.limitVelocityOverLifetime;
        lim.enabled = true;
        lim.dampen = 0.3f;
        lim.limit = speed * 0.2f;
        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 0.6f), new Keyframe(1, 1.3f)));
        FadeOut(ps, color, color);
        ps.GetComponent<ParticleSystemRenderer>().sortingLayerName = BACK;
    }

    // 둘레를 도는 알갱이 (반복)
    static void Orbit(Transform parent, string name, Sprite sprite, float rate, float radius, float size, float life, float orbit, Color color)
    {
        var ps = NewParticles(parent, name, sprite, color, true);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.7f, life);
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        var em = ps.emission;
        em.rateOverTime = rate;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = radius;
        shape.radiusThickness = 0.3f;
        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.Local;
        vel.x = vel.y = vel.z = 0f;
        vel.orbitalZ = orbit;
        FadeOut(ps, color, color);
    }

    // 범위 안 랜덤 자리에서 번쩍이는 베기 자국 (반복)
    static void SlashFlashes(Transform parent, string name, Sprite sprite, float rate, float radius, float size, float life)
    {
        var ps = NewParticles(parent, name, sprite, LIGHT, true);
        var main = ps.main;
        main.startLifetime = life;
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        var em = ps.emission;
        em.rateOverTime = rate;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = radius;
        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 0.5f), new Keyframe(1, 1.2f)));
        FadeOut(ps, LIGHT, GOLD);
    }

    static void LoadSprites()
    {
        sword = AssetDatabase.LoadAssetAtPath<Sprite>(SWORD_SPRITE);
        if (sword == null)
            Debug.LogWarning($"[KnightSkillFxBuilder] 칼 그림 없음: {SWORD_SPRITE}");
        glow = Load("FxSpark1_White");
        disc = Load("FxSoftDisc");
        ray = Load("FxRay");
        gleam = Load("FxGleam");
        star = Load("FxImpact1_White");
        burst8 = Load("FxBurst8");
        ring = Load("ImmuneRing");
        dashRing = Load("ImmuneDashRing");
        spark = Load("ImmuneSpark");
        crescent = Load("FxSharpCrescent");
        slash = Load("FxToonSlash");
        spiral = Load("FxSpiral");
        dust = Load("FxToonDust");
        rock = Load("FxRockChunk");
        puff = Load("FxPuff");
    }

    static Sprite Load(string name)
    {
        var s = AssetDatabase.LoadAssetAtPath<Sprite>($"{SPRITE_DIR}/{name}.png");
        if (s == null)
            Debug.LogWarning($"[KnightSkillFxBuilder] 그림 없음: {SPRITE_DIR}/{name}.png");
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

    // 칼 미리보기 비교 칸
    static void SetupPreviewCells()
    {
        System.Type type = System.Type.GetType("EffectMaker.EffectMakerSettings, Slime.EffectMaker");
        if (type == null)
            return;
        object s = type.GetMethod("Load").Invoke(null, null);
        System.Type targetType = type.Assembly.GetType("EffectMaker.SpawnTarget");
        int caster = (int)System.Enum.Parse(targetType, "Caster");
        int enemy = (int)System.Enum.Parse(targetType, "NearestEnemy");
        string[] names = { PREVIEW_SWORD_MIX, PREVIEW_SPIN5, SWORD_MIX, SPIN_NAMES[0], SWORD_NAMES[0], SWORD_NAMES[2] };
        bool[] isSpin = { false, true, false, true, false, false };
        var cells = new string[9];
        var targets = new int[9];
        for (int i = 0; i < 9; i++)
        {
            cells[i] = i < names.Length ? PathOf(names[i]) : "";
            targets[i] = i < names.Length && isSpin[i] ? caster : enemy;
        }
        type.GetField("cellPaths").SetValue(s, cells);
        type.GetField("cellTargets").SetValue(s, targets);
        type.GetField("usage").SetValue(s, "기사 스킬 칼 미리보기 (1 대검 10+칼 · 2 회오리 5+칼 · 3·4 칼 없음 · 5 대검 1 · 6 대검 3)");
        type.GetField("followTarget").SetValue(s, true);
        type.GetField("interval").SetValue(s, 2.4f);
        type.GetField("loopTime").SetValue(s, 2f);
        type.GetField("maxLife").SetValue(s, 2.5f);
        type.GetMethod("Save").Invoke(s, null);
    }

    static void SetupEffectMaker()
    {
        System.Type type = System.Type.GetType("EffectMaker.EffectMakerSettings, Slime.EffectMaker");
        if (type == null)
        {
            Debug.LogWarning("[KnightSkillFxBuilder] EffectMaker 설정 타입을 못 찾음 → EffectMaker 창에서 직접 칸을 고를 것");
            return;
        }
        object s = type.GetMethod("Load").Invoke(null, null);
        void Set(string field, object value) => type.GetField(field).SetValue(s, value);
        object Enum(string field, string v) => System.Enum.Parse(type.GetField(field).FieldType, v);
        System.Type targetType = type.Assembly.GetType("EffectMaker.SpawnTarget");
        int caster = (int)System.Enum.Parse(targetType, "Caster");
        int enemy = (int)System.Enum.Parse(targetType, "NearestEnemy");
        var cells = new string[9];
        var targets = new int[9];
        for (int i = 0; i < 9; i++)
        {
            cells[i] = i < 4 ? PathOf(SWORD_NAMES[i]) : i < 8 ? PathOf(SPIN_NAMES[i - 4]) : PathOf(HIT_NAMES[0]);
            targets[i] = i >= 4 && i < 8 ? caster : enemy;
        }
        Set("cellPaths", cells);
        Set("cellTargets", targets);
        Set("usage", "기사 스킬 (1~4 대검 착탄 · 5~8 회오리 · 9 칼날 적중)");
        Set("nameFilter", "");
        Set("casterType", Enum("casterType", "Slime"));
        Set("spawnTarget", Enum("spawnTarget", "Caster"));
        Set("followTarget", true);
        Set("interval", 1.6f);
        Set("loopTime", 2f);
        Set("maxLife", 2.5f);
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
