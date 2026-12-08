using UnityEditor;
using UnityEngine;

// (2026-12-08 사용자) 미니언 손잡이(쏘나 깃발 · 전도니 피뢰침) 프리팹 루트에 잡는 범위 CircleCollider2D(Trigger)를 넣고 DragHandle.grabCollider에 연결
// 반지름 = 예전 grabRadius × 1.2 (20% 넓게), 중심 = 손잡이 그림(첫 SpriteRenderer, 범위 표시 제외)의 가운데
// 이미 콜라이더가 있으면 다시 맞춤. 이후 범위는 프리팹 콜라이더에서 직접 조정
public static class DragHandleColliderBuilder
{
    const float RADIUS_MUL = 1.2f;
    static readonly string[] PREFABS =
    {
        "Assets/3.Prefabs/Minion/Parts/MortarFlag.prefab",
        "Assets/3.Prefabs/Minion/Parts/LightningRod.prefab",
    };

    [MenuItem("Tools/Minion/Add Grab Collider To Drag Handles")]
    public static void Build()
    {
        foreach (string path in PREFABS)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            if (root == null)
            {
                Debug.LogWarning($"[DragHandleCollider] 프리팹 없음 : {path}");
                continue;
            }
            var handle = root.GetComponent<MinionDragHandle>();
            if (handle == null)
            {
                Debug.LogWarning($"[DragHandleCollider] MinionDragHandle 없음 : {path}");
                PrefabUtility.UnloadPrefabContents(root);
                continue;
            }

            var col = root.GetComponent<CircleCollider2D>();
            if (col == null)
                col = root.AddComponent<CircleCollider2D>();
            col.isTrigger = true;
            col.radius = handle.grabRadius * RADIUS_MUL;
            col.offset = GetSpriteCenter(root.transform, handle.rangeTr);
            handle.grabCollider = col;

            string log = $"[DragHandleCollider] {path} : 반지름 {col.radius:0.##}, 중심 {col.offset}";
            PrefabUtility.SaveAsPrefabAsset(root, path);
            PrefabUtility.UnloadPrefabContents(root);
            Debug.Log(log);
        }
        AssetDatabase.SaveAssets();
    }

    // 손잡이 그림 가운데 (루트 기준). 범위 표시(rangeTr) 아래 그림은 제외
    static Vector2 GetSpriteCenter(Transform root, Transform rangeTr)
    {
        foreach (var sr in root.GetComponentsInChildren<SpriteRenderer>(true))
        {
            if (sr.sprite == null || (rangeTr != null && sr.transform.IsChildOf(rangeTr)))
                continue;
            Vector3 world = sr.transform.TransformPoint(sr.sprite.bounds.center);
            return root.InverseTransformPoint(world);
        }
        return Vector2.zero;
    }
}