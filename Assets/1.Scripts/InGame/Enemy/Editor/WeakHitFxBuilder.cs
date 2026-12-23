using System.IO;
using UnityEditor;
using UnityEngine;
using static EvoFxKit;

// (2026-12-23 사용자 "약점 공략하면 티나게") 약점 적중(방어 타입 상성 배율 > 1, 직접 공격) 때 적 몸에 뜨는 이펙트 후보 → EffectMaker로 비교
//   피해 숫자는 "약점!" 글씨 대신 숫자 뒤 "!"만, 손맛은 이 이펙트로. 색 = 상성표 약점 초록 계열 (치명타 빨강과 구분)
//   호출 = EnemyHitFx.PlayWeak (같은 적 0.25초 간격, 일반 적중 이펙트와 같이 나옴), 크기 1 = 보통 적
// - 메뉴 Tools/Effect/Weak Hit/Create Candidates (EffectMaker): 3.Prefabs/Effect/WeakHit 에 후보 3개
//     1 금 가기(Crack) · 2 방패 깨짐(Shatter) · 3 방어 약화 화살표(Chevron)
// - 메뉴 Tools/Effect/Weak Hit/Use N → Resources/Effect/WeakHitEffect
public static class WeakHitFxBuilder
{
    const string DIR = "Assets/3.Prefabs/Effect/WeakHit";

    static readonly Color WHITE = Color.white;
    static readonly Color GREEN = new Color(0.44f, 0.88f, 0.29f, 1f); // 6FE04A 근처 (ColorSetting.weakDamageColor)
    static readonly Color LIME = new Color(0.8f, 1f, 0.45f, 1f);
    static readonly Color DEEP = new Color(0.2f, 0.55f, 0.15f, 1f);

    public static readonly string[] NAMES = { "1_Crack", "2_Shatter", "3_Chevron" };
    static string PathOf(int i) => $"{DIR}/{NAMES[i]}.prefab";

    static Sprite crack, shard, chevron;

    [MenuItem("Tools/Effect/Weak Hit/Create Candidates (EffectMaker)")]
    public static void CreateCandidates()
    {
        LoadCommon(DIR);
        crack = Load("FxCrack");
        shard = Load("ImmuneShard");
        chevron = Load("FxChevron"); // 위를 가리킴
        System.Action<Transform>[] builds = { Crack, Shatter, Chevron };
        float[] holds = { 0.4f, 0.5f, 0.55f };
        for (int i = 0; i < builds.Length; i++)
            Save(PathOf(i), builds[i], holds[i]);
        AssetDatabase.SaveAssets();
        ShowCandidates();
        Debug.Log($"[WeakHitFxBuilder] 후보 → {DIR}. EffectMaker 칸 1 금 가기 · 2 방패 깨짐 · 3 방어 약화 화살표 (가장 가까운 적에게)");
    }

    [MenuItem("Tools/Effect/Weak Hit/Show Candidates (EffectMaker)")]
    public static void ShowCandidates()
    {
        var paths = new string[NAMES.Length];
        var targets = new string[NAMES.Length];
        for (int i = 0; i < NAMES.Length; i++)
        {
            paths[i] = PathOf(i);
            targets[i] = "NearestEnemy";
        }
        SetCells(paths, targets, "약점 적중 (1 금 가기 · 2 방패 깨짐 · 3 방어 약화 화살표)", DIR, 0.8f);
    }

    [MenuItem("Tools/Effect/Weak Hit/Use 1 Crack")] static void U1() => Use(0);
    [MenuItem("Tools/Effect/Weak Hit/Use 2 Shatter")] static void U2() => Use(1);
    [MenuItem("Tools/Effect/Weak Hit/Use 3 Chevron")] static void U3() => Use(2);
    [MenuItem("Tools/Effect/Weak Hit/None")] static void N() => Remove(EffectType.WeakHit);

    public static void Use(int i) => EvoFxKit.Use(PathOf(i), EffectType.WeakHit);

    // 1 금 가기: 흰 번쩍 → 초록 금이 쩍 갈라지고 조각이 튐
    static void Crack(Transform r)
    {
        Pop(r, "Flash", glow, WHITE, 0.7f, 0.12f, 0.4f, 12);
        Pop(r, "Impact", impact, LIME, 0.9f, 0.18f, 0.5f, 10);
        var c = Pop(r, "Crack", crack, GREEN, 1.1f, 0.35f, 0.7f, 11);
        c.GetComponent<FxPart>().fadeFrom = 0.55f;
        var c2 = Pop(r, "CrackCore", crack, WHITE, 0.95f, 0.2f, 0.7f, 12);
        c2.transform.localRotation = Quaternion.Euler(0f, 0f, 12f);
        Chips(r, "Chips", 8, 2.6f, 0.12f, 0.35f, 0.6f);
    }

    // 2 방패 깨짐: 초록 고리가 퍼지며 유리 조각이 사방으로 튀고 아래로 떨어짐
    static void Shatter(Transform r)
    {
        Pop(r, "Flash", glow, WHITE, 0.6f, 0.12f, 0.4f, 12);
        Pop(r, "Ring", ring, GREEN, 1.3f, 0.3f, 0.35f, 10);
        Pop(r, "SoftRing", softRing, LIME, 1.0f, 0.22f, 0.3f, 9);
        var ps = Chips(r, "Shards", 10, 3.2f, 0.16f, 0.5f, 1.4f);
        Spin(ps, 6f);
    }

    // 3 방어 약화 화살표: 적 머리 위에 초록 ▼ 두 개가 툭 떨어지며 사라짐 + 작은 번쩍
    static void Chevron(Transform r)
    {
        Pop(r, "Flash", gleam, LIME, 0.8f, 0.18f, 0.4f, 12);
        Pop(r, "Impact", impact, GREEN, 0.7f, 0.18f, 0.5f, 10);
        for (int i = 0; i < 2; i++)
        {
            var at = new Vector3(0f, 0.55f - i * 0.2f, 0f);
            var sr = Pop(r, $"Chevron{i}", chevron, i == 0 ? GREEN : LIME, 0.45f, 0.5f, 0.9f, 13 + i, at, Vector3.one);
            sr.transform.localRotation = Quaternion.Euler(0f, 0f, 180f); // 아래를 가리킴
            var p = sr.GetComponent<FxPart>();
            p.delay = i * 0.07f;
            p.moveFrom = new Vector3(0f, 0.25f, 0f); // 위에서 툭 내려옴
            p.moveTime = 0.15f;
            p.fadeFrom = 0.6f;
        }
    }

    // 사방으로 튀는 조각 (gravity > 0 = 아래로 떨어짐)
    static ParticleSystem Chips(Transform r, string name, int count, float speed, float size, float life, float gravity)
    {
        var ps = NewParticles(r, name, shard, GREEN, 11);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.7f, life);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.5f, speed);
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.gravityModifier = gravity;
        Burst(ps, count);
        ConeX(ps, 180f);
        Damp(ps, 0.25f, 1f);
        FadeColor(ps, LIME, DEEP);
        return ps;
    }
}
