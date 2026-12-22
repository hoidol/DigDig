using UnityEditor;
using UnityEngine;
using static EvoFxKit;

// (2026-12-22 사용자 "다음") 시즈(롭 진화, RobEvolution) 이펙트 후보 → EffectMaker로 비교
//   시즈 = 발동 스킬: 깃발 범위 안 적 자리부터 경로를 따라 폭탄 3발을 차례로 쏨 (확률 스턴)
//   이미 있는 것 = 폭탄 탄·폭발(RobExplosion)
//   빈 곳 3군데: ① 발동(미니언 자리, 지금 = 공용 원 두 개) ② 폭탄을 쏠 때마다 발사 자리(지금 = 없음)
//                ③ 폭탄이 떨어질 자리 경고(지금 = 조준 원 선, 폭탄이 떨어질 때까지)
//   주제 = 주황 화약 · 붉은 경고
// - 메뉴 Tools/Minion/Create Siege Fx Candidates (EffectMaker): 3.Prefabs/Effect/Siege 에 후보 9개
//     1~3 발동 · 4~6 발사(+x = 쏘는 쪽) · 7~9 떨어질 자리 경고(반경 1 = 크기 1)
// - 메뉴 Tools/Minion/Use Siege Fx/N
public static class SiegeFxBuilder
{
    const string DIR = "Assets/3.Prefabs/Effect/Siege";

    static readonly Color WHITE = Color.white;
    static readonly Color ORANGE = new Color(1f, 0.6f, 0.25f, 1f);
    static readonly Color YELLOW = new Color(1f, 0.85f, 0.4f, 1f);
    static readonly Color RED = new Color(1f, 0.25f, 0.2f, 1f);
    static readonly Color SMOKE = new Color(0.6f, 0.5f, 0.45f, 1f);

    public static readonly string[] NAMES =
    {
        "Cast_1_Flare", "Cast_2_Salvo", "Cast_3_Lock",
        "Launch_4_Boom", "Launch_5_Plume", "Launch_6_Sparks",
        "Mark_7_Crosshair", "Mark_8_Incoming", "Mark_9_Danger",
    };
    static EffectType TypeOf(int i) => i < 3 ? EffectType.SiegeCast : i < 6 ? EffectType.SiegeLaunch : EffectType.SiegeMark;
    static string PathOf(int i) => $"{DIR}/{NAMES[i]}.prefab";

    static Sprite puff;

    [MenuItem("Tools/Minion/Create Siege Fx Candidates (EffectMaker)")]
    public static void CreateCandidates()
    {
        LoadCommon(DIR);
        puff = Load("FxPuff");
        System.Action<Transform>[] builds = { Cast1, Cast2, Cast3, Launch4, Launch5, Launch6, Mark7, Mark8, Mark9 };
        float[] holds = { 0.6f, 0.6f, 0.55f, 0.35f, 0.5f, 0.3f, 0.8f, 0.8f, 0.8f };
        for (int i = 0; i < builds.Length; i++)
        {
            Save(PathOf(i), builds[i], holds[i]);
            if (i >= 6) // 경고 = 나타났다 폭탄이 떨어질 때까지 (PlayFor) → 빨리 나타나고 빨리 사라짐
            {
                GameObject root = PrefabUtility.LoadPrefabContents(PathOf(i));
                try
                {
                    var fx = root.GetComponent<FxEffect>();
                    fx.fadeIn = 0.08f;
                    fx.fadeOut = 0.1f;
                    PrefabUtility.SaveAsPrefabAsset(root, PathOf(i));
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
        }
        AssetDatabase.SaveAssets();
        ShowCandidates();
        Debug.Log($"[SiegeFxBuilder] 후보 → {DIR}. EffectMaker 칸 1~3 발동 · 4~6 발사 · 7~9 떨어질 자리 경고");
    }

    [MenuItem("Tools/Minion/Show Siege Fx Candidates (EffectMaker)")]
    public static void ShowCandidates()
    {
        var paths = new string[NAMES.Length];
        var targets = new string[NAMES.Length];
        for (int i = 0; i < NAMES.Length; i++)
        {
            paths[i] = PathOf(i);
            targets[i] = i < 3 ? "Caster" : i < 6 ? "CasterToEnemy" : "NearestEnemy";
        }
        SetCells(paths, targets, "시즈 (1~3 발동 · 4~6 폭탄 쏠 때 · 7~9 폭탄 떨어질 자리 경고)", DIR, 1.2f);
    }

    // (2026-12-22 사용자 확정) 발동 3 조준 · 발사 4 쾅 · 경고 7 조준점
    [MenuItem("Tools/Minion/Create & Apply Siege Fx (Lock · Boom · Crosshair)")]
    public static void CreateAndApplyChosen()
    {
        CreateCandidates();
        Use(2);
        Use(3);
        Use(6);
    }

    [MenuItem("Tools/Minion/Use Siege Fx/1 Flare")] static void U1() => Use(0);
    [MenuItem("Tools/Minion/Use Siege Fx/2 Salvo")] static void U2() => Use(1);
    [MenuItem("Tools/Minion/Use Siege Fx/3 Lock")] static void U3() => Use(2);
    [MenuItem("Tools/Minion/Use Siege Fx/4 Boom")] static void U4() => Use(3);
    [MenuItem("Tools/Minion/Use Siege Fx/5 Plume")] static void U5() => Use(4);
    [MenuItem("Tools/Minion/Use Siege Fx/6 Sparks")] static void U6() => Use(5);
    [MenuItem("Tools/Minion/Use Siege Fx/7 Crosshair")] static void U7() => Use(6);
    [MenuItem("Tools/Minion/Use Siege Fx/8 Incoming")] static void U8() => Use(7);
    [MenuItem("Tools/Minion/Use Siege Fx/9 Danger")] static void U9() => Use(8);
    [MenuItem("Tools/Minion/Use Siege Fx/None Cast")] static void N1() => Remove(EffectType.SiegeCast);
    [MenuItem("Tools/Minion/Use Siege Fx/None Launch")] static void N2() => Remove(EffectType.SiegeLaunch);
    [MenuItem("Tools/Minion/Use Siege Fx/None Mark")] static void N3() => Remove(EffectType.SiegeMark);

    public static void Use(int i) => EvoFxKit.Use(PathOf(i), TypeOf(i));

    static ParticleSystem Spray(Transform r, string name, Sprite s, Color from, Color to, int count, float speedMin, float speedMax, float sizeMin, float sizeMax, float life, float arc, float gravity = 0f, int order = 6)
    {
        var ps = NewParticles(r, name, s, from, order);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.7f, life);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speedMin, speedMax);
        main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.gravityModifier = gravity;
        Burst(ps, count);
        ConeX(ps, arc);
        Damp(ps, 0.3f, 0.8f);
        FadeColor(ps, from, to);
        return ps;
    }

    static ParticleSystem Grow(ParticleSystem ps, float from, float to)
    {
        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, from), new Keyframe(1, to)));
        return ps;
    }

    // 계속 남는 그림 (burstTime 0 = 반복 맥박)
    static FxPart Hold(Transform r, string name, Sprite s, Color c, float size, int order, Vector3 pos, Vector3 shape, float alphaPulse = 0f, float scalePulse = 0f, float spin = 0f)
    {
        var sr = Pop(r, name, s, c, size, 0f, 1f, order, pos, shape);
        var p = sr.GetComponent<FxPart>();
        p.alphaPulse = alphaPulse;
        p.scalePulse = scalePulse;
        p.spinSpeed = spin;
        p.pulseSpeed = 14f;
        return p;
    }

    #region ① 발동 1~3 (미니언 자리)
    // 1 신호탄: 붉은 불빛이 위로 솟아 번쩍 + 주황 고리
    static void Cast1(Transform r)
    {
        var f = Pop(r, "Flare", glow, RED, 0.6f, 0.45f, 1f, 7, new Vector3(0f, 0.9f, 0f), Vector3.one);
        var p = f.GetComponent<FxPart>();
        p.moveFrom = new Vector3(0f, -0.8f, 0f);
        p.moveTime = 0.18f;
        p.fadeFrom = 0.6f;
        var trail = Pop(r, "Trail", glow, ORANGE, 1f, 0.35f, 1f, 6, new Vector3(0f, 0.5f, 0f), new Vector3(0.18f, 1f, 1f));
        trail.GetComponent<FxPart>().fadeFrom = 0.2f;
        Pop(r, "Flash", glow, ORANGE, 1.2f, 0.2f, 0.4f, 5);
        Pop(r, "Ring", ring, ORANGE, 1.8f, 0.3f, 0.2f, 4);
    }

    // 2 일제 사격: 화약 연기가 둥글게 퍼지고 불꽃이 튐
    static void Cast2(Transform r)
    {
        var s = Spray(r, "Smoke", puff, ORANGE, SMOKE, 9, 1.6f, 2.2f, 0.35f, 0.5f, 0.6f, 180f, -0.2f, 4);
        Grow(s, 0.6f, 1.3f);
        var sp = Spray(r, "Sparks", spark, YELLOW, ORANGE, 10, 3f, 4.5f, 0.08f, 0.12f, 0.35f, 180f, 1f);
        Stretch(sp, 0.05f, 1.3f);
        Pop(r, "Flash", glow, YELLOW, 1.2f, 0.18f, 0.4f, 5);
    }

    // 3 조준: 조준선 십자가 커졌다 딱 맞춰지며 고리
    static void Cast3(Transform r)
    {
        for (int i = 0; i < 4; i++)
        {
            float a = i * 90f;
            var t = Pop(r, "Tick" + i, quad, ORANGE, 0.35f, 0.4f, 1f, 6, Quaternion.Euler(0f, 0f, a) * new Vector3(0.55f, 0f, 0f), new Vector3(1f, 0.18f, 1f));
            t.transform.localRotation = Quaternion.Euler(0f, 0f, a);
            var p = t.GetComponent<FxPart>();
            p.moveFrom = Quaternion.Euler(0f, 0f, a) * new Vector3(0.5f, 0f, 0f);
            p.moveTime = 0.15f;
        }
        Pop(r, "Ring", ring, ORANGE, 1.4f, 0.35f, 1.6f, 5).GetComponent<FxPart>().endScale = 1f;
        Pop(r, "Flash", glow, YELLOW, 0.8f, 0.2f, 0.4f, 4);
    }
    #endregion

    #region ② 발사 4~6 (+x = 쏘는 쪽)
    // 4 쾅: 쏘는 쪽으로 번쩍 + 연기 한 덩이
    static void Launch4(Transform r)
    {
        Pop(r, "Flash", glow, YELLOW, 1.3f, 0.15f, 0.5f, 6, new Vector3(0.2f, 0f, 0f), new Vector3(1.4f, 0.8f, 1f));
        var s = Spray(r, "Smoke", puff, ORANGE, SMOKE, 6, 1f, 2f, 0.35f, 0.5f, 0.5f, 50f, -0.3f, 4);
        Grow(s, 0.6f, 1.3f);
    }

    // 5 연기 기둥: 쏘는 쪽으로 화약 연기가 길게 뿜어짐
    static void Launch5(Transform r)
    {
        var s = Spray(r, "Plume", puff, YELLOW, SMOKE, 10, 2f, 3.8f, 0.28f, 0.45f, 0.55f, 25f, -0.2f, 4);
        Grow(s, 0.5f, 1.4f);
        Pop(r, "Flash", glow, ORANGE, 0.7f, 0.15f, 0.5f, 6);
    }

    // 6 불똥: 쏘는 쪽으로 불똥이 부채꼴로 튐 + 작은 고리
    static void Launch6(Transform r)
    {
        var sp = Spray(r, "Sparks", spark, YELLOW, ORANGE, 14, 4f, 6.5f, 0.11f, 0.17f, 0.3f, 60f, 1f);
        Stretch(sp, 0.05f, 1.4f);
        Pop(r, "Flash", glow, YELLOW, 0.7f, 0.15f, 0.5f, 6);
        Pop(r, "Ring", softRing, ORANGE, 1f, 0.2f, 0.3f, 5);
    }
    #endregion

    #region ③ 떨어질 자리 경고 7~9 (반경 1 = 크기 1 → 지름 2, 폭탄이 떨어질 때까지)
    // 7 조준점: 주황 원 + 십자선 + 가운데 점이 깜빡임
    static void Mark7(Transform r)
    {
        Hold(r, "Ring", ring, ORANGE, 2f, 3, Vector3.zero, Vector3.one, 0.3f);
        Hold(r, "Inner", ring, RED, 0.8f, 3, Vector3.zero, Vector3.one, 0.4f, 0.1f);
        for (int i = 0; i < 4; i++)
        {
            float a = i * 90f;
            var t = Pop(r, "Tick" + i, quad, ORANGE, 0.4f, 0f, 1f, 4, Quaternion.Euler(0f, 0f, a) * new Vector3(0.75f, 0f, 0f), new Vector3(1f, 0.12f, 1f));
            t.transform.localRotation = Quaternion.Euler(0f, 0f, a);
        }
        Hold(r, "Dot", glow, RED, 0.35f, 5, Vector3.zero, Vector3.one, 0.6f);
    }

    // 8 다가옴: 바깥 원에서 고리가 가운데로 계속 줄어듦 (곧 떨어짐) + 붉은 점
    static void Mark8(Transform r)
    {
        Hold(r, "Edge", ring, RED, 2f, 3, Vector3.zero, Vector3.one, 0.3f);
        var ps = NewParticles(r, "Shrink", ring, ORANGE, 4);
        var main = ps.main;
        main.loop = true;
        main.duration = 0.3f;
        main.startLifetime = 0.3f;
        main.startSpeed = 0f;
        main.startSize = 2f;
        var em = ps.emission;
        em.rateOverTime = 1f / 0.3f;
        var shape = ps.shape;
        shape.enabled = false;
        Grow(ps, 1f, 0.1f);
        FadeColor(ps, ORANGE, RED);
        Hold(r, "Dot", glow, RED, 0.4f, 5, Vector3.zero, Vector3.one, 0.5f);
    }

    // 9 위험 구역: 붉은 반투명 원판이 맥박 침 + 테두리
    static void Mark9(Transform r)
    {
        var disc2 = Hold(r, "Zone", disc, new Color(1f, 0.3f, 0.2f, 0.45f), 2f, 2, Vector3.zero, Vector3.one, 0.4f);
        disc2.GetComponent<SpriteRenderer>().sortingLayerName = BACK;
        Hold(r, "Edge", ring, RED, 2f, 3, Vector3.zero, Vector3.one, 0.3f);
        Hold(r, "Glow", glow, ORANGE, 1.2f, 3, Vector3.zero, Vector3.one, 0.5f, 0.08f);
    }
    #endregion
}
