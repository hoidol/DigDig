using UnityEditor;
using UnityEngine;

// (2026-12-12 사용자) 탄을 쏘는 미니언 프리팹(3.Prefabs/Minion)에 탄 발사 위치 FirePoint를 추가하고 Minion.firePoint에 연결
//   위치 = Root 아래, 처음엔 미니언 위치(지금과 같음) → 프리팹을 열어 FirePoint를 옮겨서 정함 (선택하면 빨간 원 표시, Root와 같이 좌우로 뒤집힘)
//   이미 연결돼 있으면 건드리지 않음 (여러 번 실행해도 됨)
public static class MinionFirePointBuilder
{
    const string FOLDER = "Assets/3.Prefabs/Minion/";
    // 탄을 쏘는 미니언 (회전체 Orbit·근접 Berserker·지뢰 Mine은 탄이 없어서 제외)
    static readonly string[] PREFABS =
    {
        "FlameMinion", "IceMinion", "IronMinion", "BounceMinion", "LightningMinion",
        "PierceMinion", "RandomMinion", "ToryMinion", "ThunderMinion", "MortarMinion",
    };

    [MenuItem("Tools/Minion/Add Fire Point To Bullet Minions")]
    public static void AddFirePoints()
    {
        int added = 0, skipped = 0;
        foreach (string name in PREFABS)
        {
            string path = FOLDER + name + ".prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
            {
                Debug.LogWarning($"[FirePoint] 프리팹 없음: {path}");
                continue;
            }
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                Minion minion = root.GetComponent<Minion>();
                if (minion == null)
                {
                    Debug.LogWarning($"[FirePoint] Minion 컴포넌트 없음: {path}");
                    continue;
                }
                if (minion.firePoint != null)
                {
                    skipped++;
                    continue;
                }
                Transform parent = minion.rootTr != null ? minion.rootTr : root.transform.Find("Root");
                if (parent == null)
                    parent = root.transform;
                Transform fp = parent.Find("FirePoint");
                if (fp == null)
                {
                    fp = new GameObject("FirePoint").transform;
                    fp.SetParent(parent, false);
                    fp.position = root.transform.position; // 지금과 같은 위치에서 시작
                }
                minion.firePoint = fp;
                PrefabUtility.SaveAsPrefabAsset(root, path);
                added++;
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"[FirePoint] 추가 {added}개 · 이미 있음 {skipped}개");
    }
}
