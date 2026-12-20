using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-19) 정예 칸 표시 마커 프리팹 만들기 (EliteArea가 Resources에서 읽어 정예 칸마다 복사)
// - 처음 모양 = 이전 코드와 같음: 타일 전체를 채우는 흰 Image, 용사 색으로 칠함(tintTargets)
// - 이미 있으면 덮어쓰지 않음 (사용자가 고친 모양 보존)
public static class EliteTileMarkerBuilder
{
    const string PREFAB_PATH = "Assets/Resources/" + EliteArea.MARKER_PREFAB_PATH + ".prefab";

    [MenuItem("Tools/UI/Create Elite Tile Marker Prefab")]
    public static void Create()
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(PREFAB_PATH) != null)
        {
            Debug.Log($"[EliteTileMarker] 이미 있음: {PREFAB_PATH}");
            Selection.activeObject = AssetDatabase.LoadAssetAtPath<GameObject>(PREFAB_PATH);
            return;
        }

        var root = new GameObject("EliteTileMarker", typeof(RectTransform), typeof(Image), typeof(EliteTileMarker));
        var rt = (RectTransform)root.transform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        rt.sizeDelta = Vector2.zero;

        var img = root.GetComponent<Image>();
        img.raycastTarget = false;
        img.color = new Color(1f, 0.85f, 0.3f, 0.35f);

        var marker = root.GetComponent<EliteTileMarker>();
        marker.tintTargets = new Graphic[] { img };

        GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, PREFAB_PATH);
        Object.DestroyImmediate(root);
        Selection.activeObject = saved;
        Debug.Log($"[EliteTileMarker] 만듦: {PREFAB_PATH}");
    }
}
