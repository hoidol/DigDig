using UnityEditor;
using UnityEngine;

// (2026-12-12 사용자) 오빗 스킬 회전체 꼬리: OrbitOrb 프리팹에 자식 SkillTrail(보라 파티클)을 만들고 OrbitOrb.skillTrail에 연결
//   월드 기준(simulationSpace World) + 이동 거리마다 뿌림 → 회전체가 돌면 꼬리처럼 남음. 평소 꺼둠(playOnAwake 끔), 스킬 발동 때 OrbitOrb.SetSkillLook이 켬
//   다시 실행하면 SkillTrail을 지우고 새로 만듦 (수치·색은 만든 뒤 프리팹에서 직접 조정해도 됨)
public static class OrbitSkillTrailBuilder
{
    const string PREFAB = "Assets/3.Prefabs/Rune/Level1_Old/Prefabs/OrbitOrb.prefab"; // OrbitMinion.orbitOrbPrefab
    const string MATERIAL = "Assets/3.Prefabs/Effect/CommonFx/CommonFxParticle.mat";
    const string SPRITE = "Assets/2.Sprites/Effect/FxCoreGlow.png"; // 빛 알갱이
    const string NAME = "SkillTrail";
    // (2026-12-12 사용자) 보라·남색 빛: 알갱이마다 두 색 사이 랜덤
    static readonly Color PURPLE = new Color(0.75f, 0.4f, 1f, 1f);
    static readonly Color INDIGO = new Color(0.3f, 0.3f, 0.95f, 1f);

    [MenuItem("Tools/Minion/Add Orbit Skill Trail To OrbitOrb Prefab")]
    public static void Build()
    {
        GameObject root = PrefabUtility.LoadPrefabContents(PREFAB);
        try
        {
            var orb = root.GetComponent<OrbitOrb>();
            if (orb == null)
            {
                Debug.LogWarning($"[OrbitSkillTrailBuilder] OrbitOrb 컴포넌트 없음: {PREFAB}");
                return;
            }
            Transform old = root.transform.Find(NAME);
            if (old != null)
                Object.DestroyImmediate(old.gameObject);

            var go = new GameObject(NAME);
            go.transform.SetParent(root.transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.duration = 1f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.3f, 0.45f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.28f, 0.4f);
            main.startColor = new ParticleSystem.MinMaxGradient(PURPLE, INDIGO);
            main.maxParticles = 120;

            var emission = ps.emission;
            emission.rateOverTime = 12f; // 멈춰 있어도 조금
            emission.rateOverDistance = 18f; // 돌 때 꼬리

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.08f;

            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.6f, 0.6f, 1f), 1f) },
                new[] { new GradientAlphaKey(0.85f, 0f), new GradientAlphaKey(0f, 1f) });
            col.color = g;

            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(SPRITE);
            if (sprite != null)
            {
                var sheet = ps.textureSheetAnimation;
                sheet.enabled = true;
                sheet.mode = ParticleSystemAnimationMode.Sprites;
                sheet.SetSprite(0, sprite);
            }
            else
                Debug.LogWarning($"[OrbitSkillTrailBuilder] 그림 없음: {SPRITE}");

            var rend = go.GetComponent<ParticleSystemRenderer>();
            var mat = AssetDatabase.LoadAssetAtPath<Material>(MATERIAL);
            if (mat != null)
                rend.sharedMaterial = mat;
            else
                Debug.LogWarning($"[OrbitSkillTrailBuilder] 머티리얼 없음: {MATERIAL}");
            rend.sortingLayerName = "OverDefault"; // 회전체(OverDefault 0·아이콘 1) 바로 아래 = 꼬리가 회전체를 덮지 않음
            rend.sortingOrder = -1;

            orb.skillTrail = ps;
            PrefabUtility.SaveAsPrefabAsset(root, PREFAB);
            Debug.Log($"[OrbitSkillTrailBuilder] {PREFAB}에 {NAME} 추가 + OrbitOrb.skillTrail 연결");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }
}
