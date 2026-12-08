using UnityEditor;
using UnityEngine;

// (2026-12-08) 네크로멘서 망령 프리팹 만들기 → 3.Prefabs/SlimeAbility/Hero/HeroGhost.prefab + HeroNecromancer.ghostPrefab 연결
// 크기·정렬은 열린 씬의 슬라임 몸 기준(예전 실행 중 생성과 같게), 그림은 임시 = 네크로멘서 그림 반투명 보라 → 프리팹에서 교체
public static class HeroGhostPrefabBuilder
{
    const string PREFAB_PATH = "Assets/3.Prefabs/SlimeAbility/Hero/HeroGhost.prefab";
    const string HERO_PATH = "Assets/3.Prefabs/SlimeAbility/Hero/HeroNecromancer.prefab";
    const string SPRITE_PATH = "Assets/2.Sprites/Hero/Necromancer.png";

    [MenuItem("Tools/Hero/Create HeroGhost Prefab (Necromancer)")]
    public static void Create()
    {
        var root = new GameObject("HeroGhost");
        var ghost = root.AddComponent<HeroGhost>();
        var bodyGo = new GameObject("Body");
        bodyGo.transform.SetParent(root.transform, false);
        var sr = bodyGo.AddComponent<SpriteRenderer>();
        sr.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(SPRITE_PATH);
        sr.color = new Color(0.7f, 0.45f, 1f, 0.65f);

        SpriteRenderer src = null;
        var slime = Object.FindAnyObjectByType<Slime>(FindObjectsInactive.Include);
        if (slime != null)
            foreach (var r in slime.GetComponentsInChildren<SpriteRenderer>(true))
                if (r.sprite != null) { src = r; break; }
        if (src != null)
        {
            sr.sortingLayerID = src.sortingLayerID;
            sr.sortingOrder = src.sortingOrder + 10;
            Vector3 s = src.transform.lossyScale;
            bodyGo.transform.localScale = new Vector3(Mathf.Abs(s.x), Mathf.Abs(s.y), 1f);
        }
        else
            Debug.LogWarning("[HeroGhost] 열린 씬에 슬라임이 없어 크기·정렬은 기본값 → 프리팹에서 맞춰 주세요.");
        ghost.body = sr;

        var prefab = PrefabUtility.SaveAsPrefabAsset(root, PREFAB_PATH);
        Object.DestroyImmediate(root);

        var heroGo = PrefabUtility.LoadPrefabContents(HERO_PATH);
        var hero = heroGo.GetComponent<NecromancerHero>();
        if (hero != null)
        {
            hero.ghostPrefab = prefab.GetComponent<HeroGhost>();
            PrefabUtility.SaveAsPrefabAsset(heroGo, HERO_PATH);
        }
        else
            Debug.LogWarning("[HeroGhost] HeroNecromancer 프리팹에 NecromancerHero가 없음");
        PrefabUtility.UnloadPrefabContents(heroGo);
        AssetDatabase.SaveAssets();
        Debug.Log($"[HeroGhost] 프리팹 생성 {PREFAB_PATH} (scale {(src != null ? src.transform.lossyScale.ToString() : "1")})");
    }
}
