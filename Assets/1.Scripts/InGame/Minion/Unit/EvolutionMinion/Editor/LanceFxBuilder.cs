using UnityEditor;
using UnityEngine;
using static EvoFxKit;

// (2026-12-22 사용자 "다음 미니언 가자") 랜스(피어스 진화, PierceEvolution) 이펙트 후보 → EffectMaker로 비교
//   랜스 = 탄이 화면 끝에서 반사(관통 1 소모) + 발동 스킬: 원형 5방향 관통탄, 맞은 적 출혈
//   빈 곳 3군데: ① 발동(미니언 몸통, 지금 = 4갈래 별빛 하늘색 2.5배) ② 화면 끝 반사(지금 = 공용 파동 하늘색 0.5, 화면 밖이라 반쯤 안 보임)
//                ③ 스킬 관통탄에 맞은 적 출혈(지금 = 없음)
//   주제 = 흰 하늘색 창날, 출혈 = 붉은 베임
// - 메뉴 Tools/Minion/Create Lance Fx Candidates (EffectMaker): 3.Prefabs/Effect/Lance 에 후보 9개
//     1~3 발동 · 4~6 반사(+x = 화면 안쪽, EffectMaker는 적 쪽) · 7~9 출혈(+x = 탄 방향)
// - 메뉴 Tools/Minion/Use Lance Fx/N
public static class LanceFxBuilder
{
    const string DIR = "Assets/3.Prefabs/Effect/Lance";

    static readonly Color WHITE = Color.white;
    static readonly Color SKY = new Color(0.75f, 0.95f, 1f, 1f);
    static readonly Color CYAN = new Color(0.4f, 0.8f, 1f, 1f);
    static readonly Color RED = new Color(1f, 0.2f, 0.25f, 1f);
    static readonly Color DARK_RED = new Color(0.7f, 0.05f, 0.12f, 1f);

    public static readonly string[] NAMES =
    {
        "Cast_1_SpearStar", "Cast_2_Chevrons", "Cast_3_Gleam",
        "Bounce_4_Ricochet", "Bounce_5_Ping", "Bounce_6_Ripple",
        "Bleed_7_Slash", "Bleed_8_Spray", "Bleed_9_Streak",
    };
    static EffectType TypeOf(int i) => i < 3 ? EffectType.LanceCast : i < 6 ? EffectType.LanceBounce : EffectType.LanceBleedHit;
    static string PathOf(int i) => $"{DIR}/{NAMES[i]}.prefab";

    static Sprite blade, chevron, ray, moonDot;

    [MenuItem("Tools/Minion/Create Lance Fx Candidates (EffectMaker)")]
    public static void CreateCandidates()
    {
        LoadCommon(DIR);
        blade = Load("FxSharpBlade");
        chevron = Load("FxChevron");
        ray = Load("FxRay");
        moonDot = Load("FxMoonDisc"); // 꽉 찬 원 = 핏방울
        System.Action<Transform>[] builds = { Cast1, Cast2, Cast3, Bounce4, Bounce5, Bounce6, Bleed7, Bleed8, Bleed9 };
        float[] holds = { 0.55f, 0.55f, 0.55f, 0.35f, 0.35f, 0.4f, 0.4f, 0.5f, 0.4f };
        for (int i = 0; i < builds.Length; i++)
            Save(PathOf(i), builds[i], holds[i]);
        AssetDatabase.SaveAssets();
        ShowCandidates();
        Debug.Log($"[LanceFxBuilder] 후보 → {DIR}. EffectMaker 칸 1~3 발동 · 4~6 화면 끝 반사 · 7~9 출혈");
    }

    [MenuItem("Tools/Minion/Show Lance Fx Candidates (EffectMaker)")]
    public static void ShowCandidates()
    {
        var paths = new string[NAMES.Length];
        var targets = new string[NAMES.Length];
        for (int i = 0; i < NAMES.Length; i++)
        {
            paths[i] = PathOf(i);
            targets[i] = i < 3 ? "Caster" : i < 6 ? "CasterToEnemy" : "NearestEnemy";
        }
        SetCells(paths, targets, "랜스 (1~3 발동 · 4~6 화면 끝 반사(+x = 화면 안쪽, 여기선 적 쪽) · 7~9 스킬 관통탄 출혈)", DIR, 1.2f);
    }

    // (2026-12-22 사용자 확정) 발동 2 화살촉 · 반사 4 튕김 · 출혈 7 베임
    [MenuItem("Tools/Minion/Create & Apply Lance Fx (Chevrons · Ricochet · Slash)")]
    public static void CreateAndApplyChosen()
    {
        CreateCandidates();
        Use(1);
        Use(3);
        Use(6);
    }

    [MenuItem("Tools/Minion/Use Lance Fx/1 SpearStar")] static void U1() => Use(0);
    [MenuItem("Tools/Minion/Use Lance Fx/2 Chevrons")] static void U2() => Use(1);
    [MenuItem("Tools/Minion/Use Lance Fx/3 Gleam")] static void U3() => Use(2);
    [MenuItem("Tools/Minion/Use Lance Fx/4 Ricochet")] static void U4() => Use(3);
    [MenuItem("Tools/Minion/Use Lance Fx/5 Ping")] static void U5() => Use(4);
    [MenuItem("Tools/Minion/Use Lance Fx/6 Ripple")] static void U6() => Use(5);
    [MenuItem("Tools/Minion/Use Lance Fx/7 Slash")] static void U7() => Use(6);
    [MenuItem("Tools/Minion/Use Lance Fx/8 Spray")] static void U8() => Use(7);
    [MenuItem("Tools/Minion/Use Lance Fx/9 Streak")] static void U9() => Use(8);
    [MenuItem("Tools/Minion/Use Lance Fx/None Cast")] static void N1() => Remove(EffectType.LanceCast);
    [MenuItem("Tools/Minion/Use Lance Fx/None Bounce")] static void N2() => Remove(EffectType.LanceBounce);
    [MenuItem("Tools/Minion/Use Lance Fx/None Bleed")] static void N3() => Remove(EffectType.LanceBleedHit);

    public static void Use(int i) => EvoFxKit.Use(PathOf(i), TypeOf(i));

    // arc 안에서 +x 쪽으로 퍼지는 조각 (arc ≥ 180 = 사방)
    static ParticleSystem Spray(Transform r, string name, Sprite s, Color from, Color to, int count, float speedMin, float speedMax, float sizeMin, float sizeMax, float life, float arc, float gravity = 0f, int order = 6)
    {
        var ps = NewParticles(r, name, s, from, order);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.7f, life);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speedMin, speedMax);
        main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
        main.gravityModifier = gravity;
        Burst(ps, count);
        ConeX(ps, arc);
        Damp(ps, 0.25f, 1f);
        FadeColor(ps, from, to);
        return ps;
    }

    // 가운데에서 떨어진 곳부터 밖으로 같은 속도로 뻗는 빛줄기 (글린트 햇살과 같은 방식 = 빨려 드는 느낌 없이)
    static ParticleSystem Rays(Transform r, string name, Color from, Color to, int count, float speed, float size, float startRadius, float length, int order)
    {
        var ps = NewParticles(r, name, ray != null ? ray : spark, from, order);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.22f, 0.28f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.85f, speed);
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.8f, size);
        Burst(ps, count);
        ConeX(ps, 180f);
        var shape = ps.shape;
        shape.radius = startRadius;
        FadeColor(ps, from, to);
        Stretch(ps, 0f, length);
        return ps;
    }

    #region ① 발동 1~3 (미니언 몸통)
    // 1 창 별: 하늘색 창날 5개가 원형으로 뻗어 나감(스킬 5방향) + 번쩍 + 고리
    static void Cast1(Transform r)
    {
        Pop(r, "Flash", glow, SKY, 1.4f, 0.2f, 0.4f, 5);
        for (int i = 0; i < 5; i++)
        {
            float a = 90f + i * 72f;
            var b = Pop(r, "Blade" + i, ray != null ? ray : glow, WHITE, 1f, 0.35f, 0.3f, 6, Quaternion.Euler(0f, 0f, a) * new Vector3(0.75f, 0f, 0f), new Vector3(0.3f, 1f, 1f));
            b.transform.localRotation = Quaternion.Euler(0f, 0f, a - 90f); // FxRay = 세로 그림
            var g = Pop(r, "BladeGlow" + i, ray != null ? ray : glow, CYAN, 1.1f, 0.35f, 0.3f, 5, Quaternion.Euler(0f, 0f, a) * new Vector3(0.75f, 0f, 0f), new Vector3(0.6f, 1f, 1f));
            g.transform.localRotation = Quaternion.Euler(0f, 0f, a - 90f);
        }
        Pop(r, "Ring", ring, CYAN, 2f, 0.3f, 0.2f, 4);
    }

    // 2 화살촉: 하늘색 화살촉 8개가 바깥을 보며 퍼져 나감 + 빛줄기
    static void Cast2(Transform r)
    {
        Pop(r, "Flash", glow, SKY, 1.2f, 0.2f, 0.4f, 5);
        for (int i = 0; i < 8; i++)
        {
            float a = i * 45f;
            var c = Pop(r, "Chevron" + i, chevron, i % 2 == 0 ? SKY : WHITE, 0.32f, 0.35f, 0.4f, 6, Quaternion.Euler(0f, 0f, a) * new Vector3(0.75f, 0f, 0f), Vector3.one);
            c.transform.localRotation = Quaternion.Euler(0f, 0f, a - 90f); // FxChevron = 위를 가리킴
        }
        Rays(r, "Rays", WHITE, SKY, 10, 5f, 0.16f, 0.5f, 2f, 4);
    }

    // 3 번뜩임: 큰 4갈래 반짝임이 돌며 커짐 + 하늘색 고리 두 겹
    static void Cast3(Transform r)
    {
        var g = Pop(r, "Gleam", gleam, SKY, 2f, 0.35f, 0.3f, 7);
        g.GetComponent<FxPart>().spinSpeed = 120f;
        Pop(r, "Flash", glow, CYAN, 1.3f, 0.2f, 0.4f, 5);
        Pop(r, "Ring", ring, SKY, 1.9f, 0.3f, 0.2f, 4);
        var r2 = Pop(r, "Ring2", softRing, CYAN, 1.4f, 0.3f, 0.2f, 4);
        r2.GetComponent<FxPart>().delay = 0.06f;
    }
    #endregion

    #region ② 화면 끝 반사 4~6 (+x = 화면 안쪽, 벽 = 세로)
    // 4 튕김: 벽에 납작한 반원 파동 + 안쪽으로 튀는 불꽃
    static void Bounce4(Transform r)
    {
        Pop(r, "Wall", softRing, SKY, 1.5f, 0.28f, 0.3f, 5, Vector3.zero, new Vector3(0.35f, 1f, 1f));
        Pop(r, "Flash", glow, WHITE, 0.9f, 0.15f, 0.5f, 6);
        var ps = Spray(r, "Sparks", spark, WHITE, SKY, 9, 3.5f, 5f, 0.1f, 0.15f, 0.28f, 100f);
        Stretch(ps, 0.05f, 1.5f);
    }

    // 5 팅: 하늘색 번쩍 + 작은 반짝임 + 안쪽을 가리키는 화살촉
    static void Bounce5(Transform r)
    {
        Pop(r, "Flash", glow, SKY, 0.8f, 0.18f, 0.4f, 5);
        var g = Pop(r, "Gleam", gleam, WHITE, 0.7f, 0.2f, 0.3f, 7);
        g.GetComponent<FxPart>().spinSpeed = 200f;
        var c = Pop(r, "Chevron", chevron, CYAN, 0.45f, 0.3f, 0.6f, 6, new Vector3(0.3f, 0f, 0f), Vector3.one);
        c.transform.localRotation = Quaternion.Euler(0f, 0f, -90f);
        var p = c.GetComponent<FxPart>();
        p.moveFrom = new Vector3(-0.25f, 0f, 0f);
        p.moveTime = 0.1f;
    }

    // 6 벽 물결: 벽을 따라 세로 물결 두 줄이 안쪽으로 밀려 나옴
    static void Bounce6(Transform r)
    {
        for (int i = 0; i < 2; i++)
        {
            var w = Pop(r, "Ripple" + i, ring, i == 0 ? WHITE : SKY, 1.1f - i * 0.25f, 0.3f, 0.3f, 5, new Vector3(0.1f + i * 0.12f, 0f, 0f), new Vector3(0.3f, 1f, 1f));
            w.GetComponent<FxPart>().delay = i * 0.07f;
        }
        Pop(r, "Flash", glow, SKY, 0.6f, 0.15f, 0.5f, 6);
    }
    #endregion

    #region ③ 출혈 7~9 (+x = 탄 방향)
    // 7 베임: 붉은 베인 자국이 탄 방향으로 + 핏방울
    static void Bleed7(Transform r)
    {
        var s = Pop(r, "Slash", blade, RED, 1.3f, 0.25f, 0.5f, 7, Vector3.zero, new Vector3(1f, 0.4f, 1f));
        s.transform.localRotation = Quaternion.Euler(0f, 0f, -20f);
        Pop(r, "Flash", glow, RED, 0.6f, 0.15f, 0.5f, 6);
        Spray(r, "Drops", moonDot, RED, DARK_RED, 7, 1.8f, 2.8f, 0.07f, 0.11f, 0.4f, 70f, 1.5f);
    }

    // 8 피 튐: 탄이 지나간 쪽으로 핏방울이 부채꼴로 튀어 떨어짐
    static void Bleed8(Transform r)
    {
        Pop(r, "Impact", impact, WHITE, 0.6f, 0.12f, 0.5f, 7);
        var ps = Spray(r, "Blood", moonDot, RED, DARK_RED, 14, 2.8f, 4.5f, 0.08f, 0.14f, 0.45f, 60f, 2f);
        Stretch(ps, 0.04f, 1.2f);
        Pop(r, "Splat", glow, RED, 0.9f, 0.2f, 0.4f, 5);
    }

    // 9 꿰뚫음: 탄 방향으로 붉은 줄이 길게 그어짐 + 흰 심
    static void Bleed9(Transform r)
    {
        var line = Pop(r, "Line", blade, RED, 1.8f, 0.25f, 0.3f, 6, new Vector3(0.2f, 0f, 0f), new Vector3(1f, 0.25f, 1f));
        var core = Pop(r, "Core", blade, WHITE, 1.3f, 0.2f, 0.3f, 7, new Vector3(0.2f, 0f, 0f), new Vector3(1f, 0.12f, 1f));
        Spray(r, "Drops", moonDot, RED, DARK_RED, 6, 1.2f, 2.2f, 0.07f, 0.1f, 0.4f, 100f, 1.5f);
    }
    #endregion
}
