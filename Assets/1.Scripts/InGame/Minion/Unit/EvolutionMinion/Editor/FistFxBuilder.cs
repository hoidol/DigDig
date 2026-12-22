using UnityEditor;
using UnityEngine;
using static EvoFxKit;

// (2026-12-22 사용자 "다음") 피스트(버서커 진화, BerserkerEvolution) 이펙트 후보 → EffectMaker로 비교
//   피스트 = 발동 스킬: 4초 동안 초당 공격 범위 안 적 전부 할큄(피해 + 감속)
//   이미 있는 것 = 마구 할퀴는 그림 연출(ClawEffect 여러 개, 피해와 별개), 파워업 이펙트
//   빈 곳 3군데: ① 발동(미니언 자리, 지금 = 공용 원 두 개) ② 스킬 동안 미니언 광분 기운(지금 = 파워업만)
//                ③ 할퀴기 피해를 받은 적마다(지금 = 없음)
//   주제 = 붉은 광분 (할퀴기 색 연어빛 빨강)
// - 메뉴 Tools/Minion/Create Fist Fx Candidates (EffectMaker): 3.Prefabs/Effect/Fist 에 후보 9개
//     1~3 발동 · 4~6 광분 기운(반복, 미니언에 붙음) · 7~9 맞은 적
// - 메뉴 Tools/Minion/Use Fist Fx/N
public static class FistFxBuilder
{
    const string DIR = "Assets/3.Prefabs/Effect/Fist";

    static readonly Color WHITE = Color.white;
    static readonly Color CLAW = new Color(1f, 0.55f, 0.45f, 1f);
    static readonly Color RAGE = new Color(1f, 0.22f, 0.18f, 1f);
    static readonly Color ORANGE = new Color(1f, 0.6f, 0.25f, 1f);
    static readonly Color DARK = new Color(0.6f, 0.05f, 0.08f, 1f);

    public static readonly string[] NAMES =
    {
        "Cast_1_Roar", "Cast_2_ClawCross", "Cast_3_RageBurst",
        "Aura_4_RedAurora", "Aura_5_BloodFlame", "Aura_6_DarkRage",
        "Hit_7_ClawMark", "Hit_8_Bash", "Hit_9_Tear",
    };
    static EffectType TypeOf(int i) => i < 3 ? EffectType.FistCast : i < 6 ? EffectType.FistAura : EffectType.FistHit;
    static string PathOf(int i) => $"{DIR}/{NAMES[i]}.prefab";

    static Sprite ray, flame, puff;

    [MenuItem("Tools/Minion/Create Fist Fx Candidates (EffectMaker)")]
    public static void CreateCandidates()
    {
        LoadCommon(DIR);
        ray = Load("FxRay");
        flame = Load("FxFlame"); // (FxToonFlame은 위쪽에 가는 줄이 보임)
        puff = Load("FxPuff");
        foreach (string old in new[] { "Aura_4_RageFlame", "Aura_5_Steam", "Aura_6_RedPulse" })
            AssetDatabase.DeleteAsset($"{DIR}/{old}.prefab");
        System.Action<Transform>[] builds = { Cast1, Cast2, Cast3, Aura4, Aura5, Aura6, Hit7, Hit8, Hit9 };
        float[] holds = { 0.55f, 0.5f, 0.55f, 0f, 0f, 0f, 0.35f, 0.3f, 0.35f };
        for (int i = 0; i < builds.Length; i++)
        {
            Save(PathOf(i), builds[i], holds[i]);
            if (holds[i] <= 0f) // 기운 = Stop까지 유지
            {
                GameObject root = PrefabUtility.LoadPrefabContents(PathOf(i));
                try
                {
                    var fx = root.GetComponent<FxEffect>();
                    fx.fadeIn = 0.1f;
                    fx.fadeOut = 0.3f;
                    PrefabUtility.SaveAsPrefabAsset(root, PathOf(i));
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
        }
        AssetDatabase.SaveAssets();
        ShowCandidates();
        Debug.Log($"[FistFxBuilder] 후보 → {DIR}. EffectMaker 칸 1~3 발동 · 4~6 광분 기운 · 7~9 맞은 적");
    }

    [MenuItem("Tools/Minion/Show Fist Fx Candidates (EffectMaker)")]
    public static void ShowCandidates()
    {
        var paths = new string[NAMES.Length];
        var targets = new string[NAMES.Length];
        for (int i = 0; i < NAMES.Length; i++)
        {
            paths[i] = PathOf(i);
            targets[i] = i < 6 ? "Caster" : "AllEnemies";
        }
        SetCells(paths, targets, "피스트 (1~3 발동 · 4~6 스킬 동안 미니언 광분 기운 · 7~9 할퀴기 맞은 적마다)", DIR, 1.2f);
    }

    // (2026-12-22 사용자 확정) 발동 2 X 할퀴기 · 기운 4 붉은 오로라 · 맞은 적 9 찢김(1.5배)
    [MenuItem("Tools/Minion/Create & Apply Fist Fx (ClawCross · RedAurora · Tear)")]
    public static void CreateAndApplyChosen()
    {
        CreateCandidates();
        Use(1);
        Use(3);
        Use(8);
    }

    [MenuItem("Tools/Minion/Use Fist Fx/1 Roar")] static void U1() => Use(0);
    [MenuItem("Tools/Minion/Use Fist Fx/2 ClawCross")] static void U2() => Use(1);
    [MenuItem("Tools/Minion/Use Fist Fx/3 RageBurst")] static void U3() => Use(2);
    [MenuItem("Tools/Minion/Use Fist Fx/4 RedAurora")] static void U4() => Use(3);
    [MenuItem("Tools/Minion/Use Fist Fx/5 BloodFlame")] static void U5() => Use(4);
    [MenuItem("Tools/Minion/Use Fist Fx/6 DarkRage")] static void U6() => Use(5);
    [MenuItem("Tools/Minion/Use Fist Fx/7 ClawMark")] static void U7() => Use(6);
    [MenuItem("Tools/Minion/Use Fist Fx/8 Bash")] static void U8() => Use(7);
    [MenuItem("Tools/Minion/Use Fist Fx/9 Tear")] static void U9() => Use(8);
    [MenuItem("Tools/Minion/Use Fist Fx/None Cast")] static void N1() => Remove(EffectType.FistCast);
    [MenuItem("Tools/Minion/Use Fist Fx/None Aura")] static void N2() => Remove(EffectType.FistAura);
    [MenuItem("Tools/Minion/Use Fist Fx/None Hit")] static void N3() => Remove(EffectType.FistHit);

    public static void Use(int i) => EvoFxKit.Use(PathOf(i), TypeOf(i));

    static ParticleSystem Scatter(Transform r, string name, Sprite s, Color from, Color to, int count, float speedMin, float speedMax, float sizeMin, float sizeMax, float life, float gravity = 0f, int order = 6)
    {
        var ps = NewParticles(r, name, s, from, order);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.7f, life);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speedMin, speedMax);
        main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.gravityModifier = gravity;
        Burst(ps, count);
        ConeX(ps, 180f);
        Damp(ps, 0.25f, 1f);
        FadeColor(ps, from, to);
        return ps;
    }

    static ParticleSystem Loop(Transform r, string name, Sprite s, Color from, Color to, float rate, float life, float sizeMin, float sizeMax, float radius, int order)
    {
        var ps = NewParticles(r, name, s, from, order);
        var main = ps.main;
        main.loop = true;
        main.duration = 1f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.7f, life);
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
        main.maxParticles = 100;
        var em = ps.emission;
        em.rateOverTime = rate;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = radius;
        FadeColor(ps, from, to);
        return ps;
    }

    // 할퀸 자국 세 줄 (FxRay = 세로 그림 → 대각선으로)
    static void ClawMarks(Transform r, Color c, float size, float time, int order)
    {
        for (int i = 0; i < 3; i++)
        {
            var m = Pop(r, "Claw" + i, ray != null ? ray : glow, c, size, time, 0.3f, order, new Vector3((i - 1) * 0.16f * size, (i - 1) * -0.06f * size, 0f), new Vector3(0.25f, 1f, 1f));
            m.transform.localRotation = Quaternion.Euler(0f, 0f, -35f);
            m.GetComponent<FxPart>().delay = i * 0.03f;
            m.GetComponent<FxPart>().fadeFrom = 0.5f;
        }
    }

    #region ① 발동 1~3 (미니언 자리)
    // 1 포효: 붉은 충격파 고리 세 겹이 퍼짐 + 번쩍
    static void Cast1(Transform r)
    {
        Pop(r, "Flash", glow, RAGE, 1.4f, 0.22f, 0.4f, 5);
        for (int i = 0; i < 3; i++)
        {
            var w = Pop(r, "Roar" + i, ring, i == 1 ? ORANGE : RAGE, 2.2f - i * 0.45f, 0.35f, 0.15f, 4);
            w.GetComponent<FxPart>().delay = i * 0.07f;
        }
    }

    // 2 X 할퀴기: 큰 할퀸 자국 두 묶음이 X자로 + 번쩍
    static void Cast2(Transform r)
    {
        Pop(r, "Flash", glow, CLAW, 1.3f, 0.2f, 0.4f, 5);
        var a = new GameObject("A").transform;
        a.SetParent(r, false);
        ClawMarks(a, WHITE, 1.3f, 0.35f, 7);
        var b = new GameObject("B").transform;
        b.SetParent(r, false);
        b.localRotation = Quaternion.Euler(0f, 0f, 70f);
        ClawMarks(b, RAGE, 1.3f, 0.35f, 6);
        Pop(r, "Ring", softRing, RAGE, 1.8f, 0.3f, 0.2f, 4);
    }

    // 3 분노 폭발: 붉은 불꽃이 위로 확 치솟고 불똥이 튐
    static void Cast3(Transform r)
    {
        var f = Pop(r, "Flame", flame, RAGE, 1.3f, 0.4f, 0.4f, 6, new Vector3(0f, 0.3f, 0f), new Vector3(0.9f, 1.2f, 1f));
        f.GetComponent<FxPart>().fadeFrom = 0.4f;
        Pop(r, "Core", flame, ORANGE, 0.8f, 0.35f, 0.4f, 7, new Vector3(0f, 0.2f, 0f), new Vector3(0.8f, 1.1f, 1f));
        var ps = Scatter(r, "Embers", spark, ORANGE, RAGE, 12, 3f, 4.5f, 0.08f, 0.13f, 0.4f, -0.5f);
        Stretch(ps, 0.05f, 1.4f);
        Pop(r, "Ring", ring, RAGE, 1.8f, 0.3f, 0.2f, 4, new Vector3(0f, -0.15f, 0f), new Vector3(1f, 0.45f, 1f));
    }
    #endregion

    #region ② 광분 기운 4~6 (반복, 미니언에 붙음)
    // (2026-12-22 사용자 "광분 기운 아우라로 다시") = 검성 자세 오로라와 같은 셰이더(Slime/SpriteAura)로 몸 뒤에서 붉은 기운이 피어오름
    //   (이전 4~6 = 불꽃 그림·김·맥박 → 아우라 3종으로 바꿈)
    static Material AuraMat(string name, Color low, Color high, float speed, float columns, float width, float cut, float intensity)
    {
        string path = $"{DIR}/{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            Shader sh = Shader.Find("Slime/SpriteAura");
            if (sh == null)
            {
                Debug.LogWarning("[FistFxBuilder] 셰이더 없음: Slime/SpriteAura");
                return null;
            }
            m = new Material(sh);
            AssetDatabase.CreateAsset(m, path);
        }
        m.SetColor("_ColorLow", low);
        m.SetColor("_ColorHigh", high);
        m.SetFloat("_Speed", speed);
        m.SetFloat("_Columns", columns);
        m.SetFloat("_Width", width);
        m.SetFloat("_Cut", cut);
        m.SetFloat("_Intensity", intensity);
        EditorUtility.SetDirty(m);
        return m;
    }

    static SpriteRenderer AuraQuad(Transform parent, string name, Material m, float alpha, string layer, int order, Vector3 size, Vector3 pos)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = size; // 그림 = 1유닛 사각형
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = quad;
        sr.sharedMaterial = m;
        sr.color = new Color(1f, 1f, 1f, alpha);
        sr.sortingLayerName = layer;
        sr.sortingOrder = order;
        return sr;
    }

    static void Rising(Transform r, string name, Color from, Color to, float rate, float size)
    {
        var ps = Loop(r, name, spark, from, to, rate, 0.7f, size * 0.7f, size, 0.4f, 6);
        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.Local;
        vel.x = new ParticleSystem.MinMaxCurve(0f);
        vel.y = new ParticleSystem.MinMaxCurve(1.2f, 1.8f);
        vel.z = new ParticleSystem.MinMaxCurve(0f);
    }

    static void FloorGlow(Transform r, Color c)
    {
        var g = Pop(r, "Floor", glow, c, 1.3f, 0f, 1f, 0, new Vector3(0f, -0.3f, 0f), new Vector3(1f, 0.4f, 1f));
        g.sortingLayerName = BACK;
        var p = g.GetComponent<FxPart>();
        p.alphaPulse = 0.35f;
        p.pulseSpeed = 8f;
    }

    // 4 붉은 오로라: 몸 뒤로 붉은 오로라 커튼이 피어오름 + 앞쪽 옅게 한 겹 + 불똥이 올라감
    static void Aura4(Transform r)
    {
        Material m = AuraMat("FistAuraRed", new Color(0.9f, 0.1f, 0.08f, 1f), new Color(1f, 0.6f, 0.35f, 1f), 1.6f, 6f, 0.8f, 0.35f, 1.3f);
        AuraQuad(r, "AuraBack", m, 1f, BACK, 1, new Vector3(1.4f, 2.2f, 1f), new Vector3(0f, 0.65f, 0f));
        AuraQuad(r, "AuraFront", m, 0.35f, FRONT, 2, new Vector3(1.05f, 1.8f, 1f), new Vector3(0f, 0.5f, 0f));
        FloorGlow(r, RAGE);
        Rising(r, "Embers", ORANGE, RAGE, 10f, 0.1f);
    }

    // 5 핏빛 불길: 가늘고 빠르게 일렁이는 붉은·주황 불길 기운 (끊김 많게)
    static void Aura5(Transform r)
    {
        Material m = AuraMat("FistAuraFlame", new Color(1f, 0.2f, 0.05f, 1f), new Color(1f, 0.8f, 0.3f, 1f), 2.6f, 8f, 0.85f, 0.38f, 1.6f);
        AuraQuad(r, "AuraBack", m, 1f, BACK, 1, new Vector3(1.3f, 2f, 1f), new Vector3(0f, 0.6f, 0f));
        AuraQuad(r, "AuraFront", m, 0.4f, FRONT, 2, new Vector3(1f, 1.6f, 1f), new Vector3(0f, 0.45f, 0f));
        Rising(r, "Embers", new Color(1f, 0.85f, 0.4f, 1f), ORANGE, 16f, 0.09f);
    }

    // 6 검붉은 광기: 아래는 검붉고 위로 갈수록 붉게, 넓고 느리게 + 발밑 맥박
    static void Aura6(Transform r)
    {
        Material m = AuraMat("FistAuraDark", new Color(0.45f, 0.02f, 0.05f, 1f), new Color(1f, 0.25f, 0.2f, 1f), 1.1f, 4f, 0.95f, 0.25f, 1.6f);
        AuraQuad(r, "AuraBack", m, 1f, BACK, 1, new Vector3(1.6f, 2.3f, 1f), new Vector3(0f, 0.7f, 0f));
        AuraQuad(r, "AuraFront", m, 0.3f, FRONT, 2, new Vector3(1.2f, 1.9f, 1f), new Vector3(0f, 0.55f, 0f));
        FloorGlow(r, DARK);
        Rising(r, "Embers", RAGE, DARK, 8f, 0.1f);
    }
    #endregion

    #region ③ 할퀴기 맞은 적 7~9
    // 7 할퀸 자국: 흰·붉은 세 줄 자국
    static void Hit7(Transform r)
    {
        ClawMarks(r, WHITE, 0.8f, 0.28f, 7);
        Pop(r, "Flash", glow, RAGE, 0.7f, 0.18f, 0.4f, 6);
    }

    // 8 퍽: 붉은 충격 + 작은 파편
    static void Hit8(Transform r)
    {
        Pop(r, "Impact", impact, WHITE, 0.8f, 0.14f, 0.5f, 7);
        Pop(r, "Flash", glow, RAGE, 0.8f, 0.18f, 0.4f, 6);
        Scatter(r, "Bits", spark, CLAW, RAGE, 6, 2.5f, 3.5f, 0.07f, 0.11f, 0.25f);
    }

    // 9 찢김: 할퀸 자국 + 붉은 조각이 튐
    // (2026-12-22 사용자) 1.5배 크게
    static void Hit9(Transform r)
    {
        const float K = 1.5f;
        ClawMarks(r, CLAW, 0.75f * K, 0.28f, 7);
        var ps = Scatter(r, "Shreds", spark, RAGE, DARK, 7, 2f * K, 3f * K, 0.08f * K, 0.12f * K, 0.35f, 1.2f);
        Stretch(ps, 0.04f, 1.2f);
    }
    #endregion
}
