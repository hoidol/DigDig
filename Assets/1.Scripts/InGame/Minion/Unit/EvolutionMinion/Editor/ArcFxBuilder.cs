using UnityEditor;
using UnityEngine;
using static EvoFxKit;

// (2026-12-22 사용자 "다음 미니언 가자") 아크(썬더 진화, ThunderEvolution) 이펙트 후보 → EffectMaker로 비교
//   아크 = 발동 스킬: 구름 3개가 미니언 둘레를 돌며 1초마다 번개 (반경 0.7 피해 + 스턴)
//   이미 있는 것 = 구름 프리팹, 파란 번개(ThunderBlue)
//   빈 곳 3군데: ① 발동(미니언 자리, 지금 = 공용 원 두 개) ② 구름이 나타날 때·사라질 때(지금 = 없음, 툭 생김)
//                ③ 번개가 떨어진 땅(지금 = 공용 폭발 파랑 0.7)
//   주제 = 파란 전기 + 먹구름
// - 메뉴 Tools/Minion/Create Arc Fx Candidates (EffectMaker): 3.Prefabs/Effect/Arc 에 후보 9개
//     1~3 발동 · 4~6 구름 등장 · 7~9 번개 떨어진 땅(반경 0.7 = 크기 1)
// - 메뉴 Tools/Minion/Use Arc Fx/N
public static class ArcFxBuilder
{
    const string DIR = "Assets/3.Prefabs/Effect/Arc";

    static readonly Color WHITE = Color.white;
    static readonly Color BLUE = new Color(0.35f, 0.65f, 1f, 1f);
    static readonly Color PALE = new Color(0.75f, 0.9f, 1f, 1f);
    static readonly Color DEEP = new Color(0.25f, 0.4f, 1f, 1f);
    static readonly Color STORM = new Color(0.55f, 0.62f, 0.9f, 1f); // 먹구름 (푸른빛)

    public static readonly string[] NAMES =
    {
        "Cast_1_Thunderclap", "Cast_2_StormRing", "Cast_3_Charge",
        "Cloud_4_Puff", "Cloud_5_SparkPuff", "Cloud_6_Flash",
        "Strike_7_Scorch", "Strike_8_Shock", "Strike_9_Ripple",
    };
    static EffectType TypeOf(int i) => i < 3 ? EffectType.ArcCast : i < 6 ? EffectType.ArcCloud : EffectType.ArcStrike;
    static string PathOf(int i) => $"{DIR}/{NAMES[i]}.prefab";

    static Sprite bolt, cloud, crack;

    [MenuItem("Tools/Minion/Create Arc Fx Candidates (EffectMaker)")]
    public static void CreateCandidates()
    {
        LoadCommon(DIR);
        bolt = Load("FxBolt");
        cloud = Load("FxPuff"); // 흰 김 (FxToonCloud는 청록이라 파랑이 안 나옴)
        crack = Load("FxCrack");
        System.Action<Transform>[] builds = { Cast1, Cast2, Cast3, Cloud4, Cloud5, Cloud6, Strike7, Strike8, Strike9 };
        float[] holds = { 0.55f, 0.6f, 0.55f, 0.5f, 0.5f, 0.35f, 0.6f, 0.4f, 0.5f };
        for (int i = 0; i < builds.Length; i++)
            Save(PathOf(i), builds[i], holds[i]);
        AssetDatabase.SaveAssets();
        ShowCandidates();
        Debug.Log($"[ArcFxBuilder] 후보 → {DIR}. EffectMaker 칸 1~3 발동 · 4~6 구름 등장 · 7~9 번개 떨어진 땅");
    }

    [MenuItem("Tools/Minion/Show Arc Fx Candidates (EffectMaker)")]
    public static void ShowCandidates()
    {
        var paths = new string[NAMES.Length];
        var targets = new string[NAMES.Length];
        for (int i = 0; i < NAMES.Length; i++)
        {
            paths[i] = PathOf(i);
            targets[i] = i < 6 ? "Caster" : "NearestEnemy";
        }
        SetCells(paths, targets, "아크 (1~3 발동 · 4~6 구름 나타날 때·사라질 때 · 7~9 구름 번개가 떨어진 땅)", DIR, 1.2f);
    }

    // (2026-12-22 사용자 확정) 발동 1 천둥 · 구름 6 번쩍 · 땅 7 그을림
    [MenuItem("Tools/Minion/Create & Apply Arc Fx (Thunderclap · Flash · Scorch)")]
    public static void CreateAndApplyChosen()
    {
        CreateCandidates();
        Use(0);
        Use(5);
        Use(6);
    }

    [MenuItem("Tools/Minion/Use Arc Fx/1 Thunderclap")] static void U1() => Use(0);
    [MenuItem("Tools/Minion/Use Arc Fx/2 StormRing")] static void U2() => Use(1);
    [MenuItem("Tools/Minion/Use Arc Fx/3 Charge")] static void U3() => Use(2);
    [MenuItem("Tools/Minion/Use Arc Fx/4 Puff")] static void U4() => Use(3);
    [MenuItem("Tools/Minion/Use Arc Fx/5 SparkPuff")] static void U5() => Use(4);
    [MenuItem("Tools/Minion/Use Arc Fx/6 Flash")] static void U6() => Use(5);
    [MenuItem("Tools/Minion/Use Arc Fx/7 Scorch")] static void U7() => Use(6);
    [MenuItem("Tools/Minion/Use Arc Fx/8 Shock")] static void U8() => Use(7);
    [MenuItem("Tools/Minion/Use Arc Fx/9 Ripple")] static void U9() => Use(8);
    [MenuItem("Tools/Minion/Use Arc Fx/None Cast")] static void N1() => Remove(EffectType.ArcCast);
    [MenuItem("Tools/Minion/Use Arc Fx/None Cloud")] static void N2() => Remove(EffectType.ArcCloud);
    [MenuItem("Tools/Minion/Use Arc Fx/None Strike")] static void N3() => Remove(EffectType.ArcStrike);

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

    // 작은 번개 조각이 둘레에 번쩍번쩍 (방향 제각각, 짧게)
    static ParticleSystem Arcs(Transform r, string name, int count, float radius, float size, float life, float delaySpread)
    {
        var ps = NewParticles(r, name, bolt, WHITE, 7);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.6f, life);
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.42f, size * 0.6f); // (2026-12-22) 번개 조각 작게
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.duration = Mathf.Max(0.05f, delaySpread);
        var em = ps.emission;
        em.rateOverTime = 0f;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)Mathf.CeilToInt(count * 0.5f)), new ParticleSystem.Burst(delaySpread, (short)(count / 2)) });
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = radius;
        shape.radiusThickness = 0.3f;
        FadeColor(ps, WHITE, BLUE);
        return ps;
    }

    #region ① 발동 1~3 (미니언 자리)
    // 1 천둥: 파란 번쩍 + 둘레로 번개 조각이 튀고 + 고리
    static void Cast1(Transform r)
    {
        Pop(r, "Flash", glow, BLUE, 1.6f, 0.22f, 0.4f, 5);
        Pop(r, "Core", glow, WHITE, 0.7f, 0.15f, 0.5f, 6);
        Arcs(r, "Arcs", 8, 0.7f, 0.5f, 0.18f, 0.12f);
        Pop(r, "Ring", ring, BLUE, 2f, 0.3f, 0.2f, 4);
    }

    // 2 먹구름 고리: 푸른 먹구름이 둘레로 뭉게뭉게 퍼짐 + 반짝
    static void Cast2(Transform r)
    {
        var ps = Scatter(r, "Clouds", cloud, PALE, STORM, 8, 1.8f, 2.4f, 0.4f, 0.55f, 0.55f, 0f, 4);
        Damp(ps, 0.35f, 0.6f);
        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 0.5f), new Keyframe(1, 1.2f)));
        Pop(r, "Flash", glow, BLUE, 1.2f, 0.2f, 0.4f, 5);
        Arcs(r, "Arcs", 4, 0.6f, 0.4f, 0.15f, 0.2f);
    }

    // 3 충전: 전기 알갱이가 터져 나가고 위로 번개가 솟음
    static void Cast3(Transform r)
    {
        var up = Pop(r, "BoltUp", bolt, WHITE, 1.2f, 0.25f, 0.6f, 7, new Vector3(0f, 0.5f, 0f), new Vector3(0.7f, 1f, 1f));
        up.GetComponent<FxPart>().fadeFrom = 0.4f;
        Pop(r, "BoltGlow", glow, BLUE, 1.3f, 0.25f, 0.4f, 5, new Vector3(0f, 0.4f, 0f), new Vector3(0.6f, 1.2f, 1f));
        var ps = Scatter(r, "Sparks", spark, WHITE, BLUE, 12, 3f, 4.5f, 0.08f, 0.13f, 0.35f);
        Stretch(ps, 0.05f, 1.5f);
        Pop(r, "Ring", softRing, BLUE, 1.6f, 0.3f, 0.2f, 4);
    }
    #endregion

    #region ② 구름 나타날 때·사라질 때 4~6 (구름 자리)
    // 4 뭉게: 푸른 구름 김이 펑
    static void Cloud4(Transform r)
    {
        var ps = Scatter(r, "Puff", cloud, PALE, STORM, 6, 0.8f, 1.3f, 0.3f, 0.45f, 0.45f, 0f, 4);
        Damp(ps, 0.4f, 0.5f);
        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 0.6f), new Keyframe(1, 1.2f)));
    }

    // 5 찌릿 뭉게: 구름 김 + 작은 번개 조각
    static void Cloud5(Transform r)
    {
        Cloud4(r);
        Arcs(r, "Arcs", 4, 0.35f, 0.3f, 0.15f, 0.15f);
    }

    // 6 번쩍: 파란 번쩍 + 작은 고리
    static void Cloud6(Transform r)
    {
        Pop(r, "Flash", glow, BLUE, 1f, 0.2f, 0.4f, 5);
        Pop(r, "Core", glow, WHITE, 0.45f, 0.15f, 0.5f, 6);
        Pop(r, "Ring", softRing, PALE, 0.9f, 0.25f, 0.2f, 4);
    }
    #endregion

    #region ③ 번개 떨어진 땅 7~9 (반경 0.7 = 크기 1 → 지름 1.4)
    // 7 그을림: 바닥에 파랗게 탄 자국 + 전기 불꽃 + 고리
    static void Strike7(Transform r)
    {
        var sc = Pop(r, "Scorch", crack, DEEP, 1.4f, 0.6f, 0.7f, 1, new Vector3(0f, -0.05f, 0f), new Vector3(1f, 0.55f, 1f));
        sc.sortingLayerName = BACK;
        sc.GetComponent<FxPart>().fadeFrom = 0.5f;
        Pop(r, "Flash", glow, BLUE, 1.2f, 0.2f, 0.4f, 5);
        var ps = Scatter(r, "Sparks", spark, WHITE, BLUE, 10, 2.5f, 4f, 0.07f, 0.12f, 0.35f, 1f);
        Stretch(ps, 0.05f, 1.4f);
        Pop(r, "Ring", ring, BLUE, 1.4f, 0.25f, 0.2f, 4, new Vector3(0f, -0.05f, 0f), new Vector3(1f, 0.55f, 1f));
    }

    // 8 감전: 하얀 충격 + 번개 조각이 사방으로 번쩍
    static void Strike8(Transform r)
    {
        Pop(r, "Impact", impact, WHITE, 1f, 0.15f, 0.5f, 7);
        Pop(r, "Flash", glow, BLUE, 1.4f, 0.2f, 0.4f, 5);
        Arcs(r, "Arcs", 8, 0.55f, 0.45f, 0.16f, 0.1f);
    }

    // 9 땅 물결: 바닥으로 납작한 파란 고리 두 겹이 퍼짐 + 작은 번개 조각
    static void Strike9(Transform r)
    {
        for (int i = 0; i < 2; i++)
        {
            var w = Pop(r, "Ripple" + i, ring, i == 0 ? PALE : BLUE, 1.5f - i * 0.4f, 0.35f, 0.15f, 3, new Vector3(0f, -0.05f, 0f), new Vector3(1f, 0.5f, 1f));
            w.sortingLayerName = BACK;
            w.GetComponent<FxPart>().delay = i * 0.08f;
        }
        Pop(r, "Flash", glow, BLUE, 1f, 0.2f, 0.4f, 5);
        Arcs(r, "Arcs", 4, 0.5f, 0.35f, 0.15f, 0.12f);
    }
    #endregion
}
