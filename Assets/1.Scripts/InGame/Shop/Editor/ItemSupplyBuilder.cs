using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// (2026-12-16 사용자) 상점 → 아이템 보급 (ItemSupplySystem) 씬·프리팹 반영
//   ① 보급 적 머리 위 상자 프리팹 Resources/Item/SupplyMark (없을 때만 만듦 → 이후엔 프리팹을 직접 고치면 됨)
//   ② 열린 InGame 씬의 LootCanvas: 골드 그림(GoldIcon) → 다이스 코인 그림, 보급 카드의 가격 칸(PricePanel/PriceRow) 끄기
//   ③ SingleGameUI 씬: 자원 줄의 골드 칸(CoinPanel) 끄기 (추가로 열어 저장 후 닫음, 이미 열려 있으면 저장 안 함)
//   (2026-12-16 사용자) 보급 적 = EnemyType.Supply → 메뉴 Tools/InGame/Create Supply Enemy (없는 것만 만듦, 있으면 그대로)
//     데이터 AddressableResources/EnemyData/Supply/{방어 타입}Supply (값 = EnemyData.csv Supply 행)
//     프리팹 3.Prefabs/Stage/0/Enemy/SupplyEnemy/{방어 타입}SupplyEnemy = {방어 타입}Enemy 프리팹 변형 (enemyType = Supply)
//     그림 Resources/Enemy/Supply/SupplyBody = 사용자가 넣은 프리팹 (메뉴는 만들지 않고 없으면 경고만) → StageData·EnemyData 다시 임포트
public static class ItemSupplyBuilder
{
    const string MARK_PREFAB = "Assets/Resources/Item/SupplyMark.prefab";
    const string MARK_SPRITE = "Assets/2.Sprites/Event/Item_Chest_01_Red.png";
    const string DICE_ICON = "Assets/Resources/Icons/Currency/DiceCoin.png";
    const string SINGLE_UI_SCENE = "Assets/4.Scenes/SingleGameUI.unity";
    const float MARK_SCALE = 0.45f;
    const string ENEMY_DATA_DIR = "Assets/AddressableResources/EnemyData/Supply";
    const string ENEMY_PREFAB_DIR = "Assets/3.Prefabs/Stage/0/Enemy";
    const string SUPPLY_PREFAB_DIR = ENEMY_PREFAB_DIR + "/SupplyEnemy";
    const string SUPPLY_BODY = "Assets/Resources/" + EnemyBodySkin.SUPPLY_PREFAB_PATH + ".prefab";
    static readonly DefenceType[] DEFENCES = { DefenceType.Normal, DefenceType.Armored, DefenceType.Ethereal, DefenceType.Light };

    [MenuItem("Tools/InGame/Create Supply Enemy")]
    public static void CreateSupplyEnemy()
    {
        CreateMarkPrefab();
        CreateLootDropPrefab();
        Directory.CreateDirectory(ENEMY_DATA_DIR);
        Directory.CreateDirectory(SUPPLY_PREFAB_DIR);
        Directory.CreateDirectory(Path.GetDirectoryName(SUPPLY_BODY));
        AssetDatabase.Refresh();

        if (!File.Exists(SUPPLY_BODY))
            Debug.LogWarning($"[ItemSupplyBuilder] 보급 적 그림 없음 → {SUPPLY_BODY}에 몬스터 그림 프리팹을 넣어 주세요");

        foreach (DefenceType d in DEFENCES)
        {
            string dataPath = $"{ENEMY_DATA_DIR}/{d}Supply.asset";
            if (!File.Exists(dataPath))
            {
                var data = ScriptableObject.CreateInstance<EnemyData>();
                data.type = EnemyType.Supply;
                data.defenceType = d;
                AssetDatabase.CreateAsset(data, dataPath);
                data.LoadData();
            }

            string prefabPath = $"{SUPPLY_PREFAB_DIR}/{d}SupplyEnemy.prefab";
            if (File.Exists(prefabPath))
                continue;
            var basePrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{ENEMY_PREFAB_DIR}/{d}Enemy.prefab");
            if (basePrefab == null)
            {
                Debug.LogWarning($"[ItemSupplyBuilder] {d}Enemy 프리팹 없음 → {d} 보급 적 건너뜀");
                continue;
            }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(basePrefab);
            go.name = $"{d}SupplyEnemy";
            go.GetComponent<Enemy>().enemyType = EnemyType.Supply;
            PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
            Object.DestroyImmediate(go);
            Debug.Log($"[ItemSupplyBuilder] 보급 적 프리팹: {prefabPath}");
        }
        AssetDatabase.SaveAssets();
        EditorApplication.ExecuteMenuItem("Tools/Data/Import EnemyData");
        EditorApplication.ExecuteMenuItem("Tools/Data/Import StageData");
    }

    // (2026-12-16 사용자) 전리품 상자 프리팹 Resources/Item/LootDrop (없을 때만 만듦 → 이후엔 프리팹을 직접 고치면 됨)
    const string LOOT_DROP_PREFAB = "Assets/Resources/" + LootDrop.PREFAB_PATH + ".prefab";
    const float LOOT_DROP_SCALE = 0.6f;

    [MenuItem("Tools/InGame/Create Loot Drop")]
    public static void CreateLootDropPrefab()
    {
        if (File.Exists(LOOT_DROP_PREFAB))
        {
            Debug.Log($"[ItemSupplyBuilder] 이미 있음 → 그대로: {LOOT_DROP_PREFAB}");
            return;
        }
        Directory.CreateDirectory(Path.GetDirectoryName(LOOT_DROP_PREFAB));
        var root = new GameObject("LootDrop");
        var drop = root.AddComponent<LootDrop>();
        var body = new GameObject("Body");
        body.transform.SetParent(root.transform, false);
        body.transform.localPosition = new Vector3(0f, 0.25f, 0f);
        body.transform.localScale = Vector3.one * LOOT_DROP_SCALE;
        var sr = body.AddComponent<SpriteRenderer>();
        sr.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(MARK_SPRITE);
        sr.sortingLayerName = "OverDefault";
        sr.sortingOrder = 10;
        drop.body = body.transform;
        PrefabUtility.SaveAsPrefabAsset(root, LOOT_DROP_PREFAB);
        Object.DestroyImmediate(root);
        Debug.Log($"[ItemSupplyBuilder] 전리품 상자 프리팹 생성: {LOOT_DROP_PREFAB}");
    }

    [MenuItem("Tools/InGame/Convert Item Shop To Supply")]
    public static void Convert()
    {
        CreateMarkPrefab();
        ConvertShopCanvas();
        HideCoinPanel();
    }

    static void CreateMarkPrefab()
    {
        if (File.Exists(MARK_PREFAB))
            return;
        Directory.CreateDirectory(Path.GetDirectoryName(MARK_PREFAB));
        var go = new GameObject("SupplyMark");
        go.transform.localScale = Vector3.one * MARK_SCALE;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(MARK_SPRITE);
        sr.sortingLayerName = "OverDefault";
        sr.sortingOrder = 10;
        PrefabUtility.SaveAsPrefabAsset(go, MARK_PREFAB);
        Object.DestroyImmediate(go);
        Debug.Log($"[ItemSupplyBuilder] 보급 표시 프리팹 생성: {MARK_PREFAB}");
    }

    static void ConvertShopCanvas()
    {
        Sprite dice = AssetDatabase.LoadAssetAtPath<Sprite>(DICE_ICON);
        int found = 0;
        foreach (LootCanvas c in Object.FindObjectsByType<LootCanvas>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            found++;
            foreach (Image img in c.GetComponentsInChildren<Image>(true))
                if (img.name == "GoldIcon" && dice != null)
                {
                    Undo.RecordObject(img, "Supply Icon");
                    img.sprite = dice;
                }
            foreach (ItemShopCard card in c.cards)
            {
                if (card == null || card.priceText == null)
                    continue;
                Transform t = card.priceText.transform;
                Transform panel = FindUp(t, card.transform, "PricePanel");
                Transform target = panel != null && panel.GetComponentInChildren<Button>(true) == null ? panel : FindUp(t, card.transform, "PriceRow") ?? t;
                Undo.RecordObject(target.gameObject, "Hide Price");
                target.gameObject.SetActive(false);
            }
            EditorSceneManager.MarkSceneDirty(c.gameObject.scene);
        }
        Debug.Log(found > 0 ? $"[ItemSupplyBuilder] LootCanvas {found}개 → 보급 창 (씬 저장 필요)" : "[ItemSupplyBuilder] 열린 씬에 LootCanvas 없음 → InGame 씬을 열고 다시 실행");
    }

    static Transform FindUp(Transform from, Transform stop, string name)
    {
        for (Transform t = from; t != null && t != stop; t = t.parent)
            if (t.name == name)
                return t;
        return null;
    }

    static void HideCoinPanel()
    {
        Scene scene = SceneManager.GetSceneByPath(SINGLE_UI_SCENE);
        bool openedHere = !scene.IsValid() || !scene.isLoaded;
        if (openedHere)
            scene = EditorSceneManager.OpenScene(SINGLE_UI_SCENE, OpenSceneMode.Additive);
        int n = 0;
        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (CoinPanel p in root.GetComponentsInChildren<CoinPanel>(true))
            {
                Undo.RecordObject(p.gameObject, "Hide CoinPanel");
                p.gameObject.SetActive(false);
                n++;
            }
        EditorSceneManager.MarkSceneDirty(scene);
        if (openedHere)
        {
            EditorSceneManager.SaveScene(scene);
            EditorSceneManager.CloseScene(scene, true);
        }
        Debug.Log($"[ItemSupplyBuilder] SingleGameUI 골드 칸 {n}개 끔" + (openedHere ? " (저장함)" : " (열린 씬 → 저장 필요)"));
    }
}
