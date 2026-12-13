using UnityEditor;
using UnityEngine;

// (2026-12-12 사용자) 적 화상 표시 새 후보 5개 → EffectMaker로 비교
// - 메뉴 Tools/Effect/Minion Review/1 부리 (Flame) - 화상 후보 2 (5)
//   칸 1 = 지금 게임(Burn_6_Crown) · 2~6 = 새 후보 Burn_7~11 (3.Prefabs/Effect/MinionReview/Flame, 없는 것만 만듦 = 직접 고친 값 보존)
// - 고르기 = 메뉴 "1 부리 (Flame) - Apply 화상 = N" → StatusEffect.prefab Flame 아래 BurnFx 교체 (크기 1.6, Burn_6과 같은 방식)
// - 그림·파티클은 흰색, 루트 FxTint 주황(BURN_COLOR)을 곱함
public static partial class CommonFxBuilder
{
    static readonly string[] BURN2_NAMES = { "Burn_7_Blaze", "Burn_8_FootRing", "Burn_9_Flicker", "Burn_10_HeadIcon", "Burn_11_Trail" };

    [MenuItem("Tools/Effect/Minion Review/1 부리 (Flame) - 화상 후보 2 (5)")]
    public static void ReviewFlameBurn2()
    {
        Prepare(SET3);
        string dir = $"{REVIEW_DIR}/Flame";
        System.IO.Directory.CreateDirectory(dir);
        AssetDatabase.Refresh();

        System.Action<Transform>[] builds = { Burn7, Burn8, Burn9, Burn10, Burn11 };
        for (int i = 0; i < BURN2_NAMES.Length; i++)
        {
            string path = $"{dir}/{BURN2_NAMES[i]}.prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) != null)
                continue;
            var root = new GameObject(BURN2_NAMES[i]);
            try
            {
                light.Clear();
                builds[i](root.transform);
                var tint = root.AddComponent<FxTint>();
                tint.color = BURN_COLOR;
                tint.lightParts = light.ToArray();
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { Object.DestroyImmediate(root); }
        }
        AssetDatabase.SaveAssets();

        var cells = new string[9];
        cells[0] = $"{dir}/Burn_6_Crown.prefab";
        for (int i = 0; i < BURN2_NAMES.Length; i++)
            cells[1 + i] = $"{dir}/{BURN2_NAMES[i]}.prefab";
        for (int i = 1 + BURN2_NAMES.Length; i < 9; i++)
            cells[i] = "";
        SetupEffectMaker(cells, review: "Flame");
        Debug.Log($"[CommonFxBuilder] 화상 후보 2 → EffectMaker 칸 1 지금(Burn_6) · 2 Blaze · 3 FootRing · 4 Flicker · 5 HeadIcon · 6 Trail ({dir})");
    }

    [MenuItem("Tools/Effect/Minion Review/1 부리 (Flame) - Apply 화상 = 7 Blaze")] static void AB7() => ApplyBurn2(0);
    [MenuItem("Tools/Effect/Minion Review/1 부리 (Flame) - Apply 화상 = 8 FootRing")] static void AB8() => ApplyBurn2(1);
    [MenuItem("Tools/Effect/Minion Review/1 부리 (Flame) - Apply 화상 = 9 Flicker")] static void AB9() => ApplyBurn2(2);
    [MenuItem("Tools/Effect/Minion Review/1 부리 (Flame) - Apply 화상 = 10 HeadIcon")] static void AB10() => ApplyBurn2(3);
    [MenuItem("Tools/Effect/Minion Review/1 부리 (Flame) - Apply 화상 = 11 Trail")] static void AB11() => ApplyBurn2(4);

    static void ApplyBurn2(int i) => ConnectStatusFx("Flame", $"{REVIEW_DIR}/Flame/{BURN2_NAMES[i]}.prefab", "BurnFx", STUN_GAME_SCALE);

    // 7 Blaze: 몸 전체를 감싸는 큰 불길 = 불꽃 그림 파티클이 몸 아래서 계속 솟아 위로 갈수록 작아짐 + 몸 뒤 뜨거운 빛
    static void Burn7(Transform r)
    {
        light.Add(Part(r, "Heat", softDisc, W, 0.4f, BACK, 0, scale: 0.75f, scalePulse: 0.08f, alphaPulse: 0.35f, speed: 11f).transform);
        var ps = NewParticles(r, "Blaze", flame, true);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.55f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.16f, 0.26f);
        main.startRotation = new ParticleSystem.MinMaxCurve(-0.25f, 0.25f);
        var em = ps.emission;
        em.rateOverTime = 22f;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.2f;
        shape.position = new Vector3(0f, -0.15f, 0f);
        shape.scale = new Vector3(1f, 0.35f, 1f);
        RiseVel(ps, 0.5f, 0.9f);
        ShrinkOverLife(ps);
        var embers = NewParticles(r, "Embers", dot, true);
        var em2 = embers.emission;
        em2.rateOverTime = 8f;
        var m2 = embers.main;
        m2.startLifetime = 0.6f;
        m2.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.05f);
        var sh2 = embers.shape;
        sh2.shapeType = ParticleSystemShapeType.Circle;
        sh2.radius = 0.2f;
        RiseVel(embers, 0.8f, 1.3f);
    }

    // 8 FootRing: 발밑 납작한 원을 따라 작은 불꽃 6개가 일렁이며 천천히 돎 (몸은 안 가림) + 바닥 달아오른 빛
    static void Burn8(Transform r)
    {
        light.Add(Part(r, "Floor", softDisc, W, 0.5f, BACK, 0, scale: 0.6f, alphaPulse: 0.3f, speed: 7f).transform);
        var ring = new GameObject("Ring").transform;
        ring.SetParent(r, false);
        ring.localPosition = new Vector3(0f, -0.14f, 0f); // 발밑 타원 (불꽃 그림 밑동이 바닥쯤)
        const int N = 6;
        for (int i = 0; i < N; i++)
        {
            var f = Plain(ring, $"Flame{i}", flame, W, 0.9f, FRONT, 4, 0.17f);
            var o = f.gameObject.AddComponent<FxOrbit>();
            o.radiusX = 0.28f;
            o.radiusY = 0.1f;
            o.speed = 45f;
            o.phase = 360f * i / N;
            o.depth = 0.3f;
        }
    }

    // 9 Flicker: 몸 여기저기에 작은 불꽃이 톡 피었다 꺼짐 (불붙은 자리가 계속 바뀜) — 몸 실루엣이 잘 보임
    static void Burn9(Transform r)
    {
        var ps = NewParticles(r, "Flicker", flame, true);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.4f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.1f, 0.17f);
        var em = ps.emission;
        em.rateOverTime = 14f;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(0.42f, 0.4f, 0f);
        RiseVel(ps, 0.15f, 0.3f);
        var sol = ps.sizeOverLifetime; // 톡 피었다 → 쪼그라듦
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 0.2f), new Keyframe(0.25f, 1.1f), new Keyframe(1, 0f)));
        var col = ps.colorOverLifetime;
        col.color = Fade(1f, 0.05f);
        var pops = NewParticles(r, "Pops", spark, true);
        var pm = pops.main;
        pm.startLifetime = 0.2f;
        pm.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.08f);
        var pe = pops.emission;
        pe.rateOverTime = 6f;
        var psh = pops.shape;
        psh.shapeType = ParticleSystemShapeType.Box;
        psh.scale = new Vector3(0.4f, 0.38f, 0f);
        ShrinkOverLife(pops);
    }

    // 10 HeadIcon: 머리 위 작은 불꽃 아이콘 하나 (상태 표시처럼 한눈에) + 아래로 떨어지는 불티 몇 개, 몸에는 아무것도 없음
    static void Burn10(Transform r)
    {
        var head = new GameObject("Head").transform;
        head.SetParent(r, false);
        head.localPosition = new Vector3(0f, HEAD_Y, 0f);
        var glowSr = Part(head, "Glow", softDisc, W, 0.45f, FRONT, 3, scale: 0.32f, scalePulse: 0.1f, alphaPulse: 0.3f, speed: 8f);
        light.Add(glowSr.transform);
        Part(head, "Flame", flame, W, 1f, FRONT, 5, scale: 0.22f, scalePulse: 0.1f, speed: 12f);
        var core = Part(head, "Core", flame, W, 0.9f, FRONT, 6, scale: 0.1f, scalePulse: 0.15f, speed: 16f, phase: 1f);
        core.transform.localPosition = new Vector3(0f, -0.02f, 0f);
        light.Add(core.transform);
        var drips = NewParticles(head, "Drips", dot, true);
        var dm = drips.main;
        dm.startLifetime = 0.45f;
        dm.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.04f);
        var de = drips.emission;
        de.rateOverTime = 5f;
        var dsh = drips.shape;
        dsh.shapeType = ParticleSystemShapeType.Circle;
        dsh.radius = 0.06f;
        RiseVel(drips, -0.5f, -0.3f);
    }

    // 11 Trail: 불꽃이 월드에 남아 적이 지나간 자리에 불 꼬리가 생김 (움직일 때 확 보이고, 멈추면 몸 위로 타오름)
    static void Burn11(Transform r)
    {
        var ps = NewParticles(r, "Trail", flame, true);
        var main = ps.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.5f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.22f);
        main.maxParticles = 80;
        var em = ps.emission;
        em.rateOverTime = 20f;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.15f;
        shape.position = new Vector3(0f, -0.05f, 0f);
        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.World;
        vel.x = new ParticleSystem.MinMaxCurve(0f, 0f);
        vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
        vel.y = new ParticleSystem.MinMaxCurve(0.3f, 0.6f);
        ShrinkOverLife(ps);
        var smoke = NewParticles(r, "Smoke", puff, true);
        var sm = smoke.main;
        sm.simulationSpace = ParticleSystemSimulationSpace.World;
        sm.startLifetime = 0.7f;
        sm.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.13f);
        sm.startColor = new Color(0.15f, 0.15f, 0.15f, 0.3f); // 연기 = 어둡게 (색을 거의 안 탐)
        var se = smoke.emission;
        se.rateOverTime = 5f;
        var ss = smoke.shape;
        ss.shapeType = ParticleSystemShapeType.Circle;
        ss.radius = 0.1f;
        ss.position = new Vector3(0f, 0.15f, 0f);
        var sv = smoke.velocityOverLifetime;
        sv.enabled = true;
        sv.space = ParticleSystemSimulationSpace.World;
        sv.x = new ParticleSystem.MinMaxCurve(0f, 0f);
        sv.z = new ParticleSystem.MinMaxCurve(0f, 0f);
        sv.y = new ParticleSystem.MinMaxCurve(0.3f, 0.5f);
        var sol = smoke.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 0.6f), new Keyframe(1, 1.6f)));
    }
}
