using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// (2026-12-08 사용자) 토리 진화(트리) 넝쿨 템플릿을 InGame 씬에 만듦 → 넝쿨 그림·범위는 씬에서 직접 수정
// ToryVine(PathSkillArea key "ToryVine", sceneTemplate) ─ Hor (BoxCollider2D 4 × 0.8) ─ Tile0~4 (정사각형 넝쿨 타일 0.8칸, 가로로 이어 붙임)
//                                                       └ Ver (BoxCollider2D 0.8 × 4, 꺼 둠) ─ Tile0~4 (90° 돌림)
// 처음 그림 = 둥근 사각형 초록(임시) → 넝쿨 타일 그림으로 교체. 다시 실행하면 지우고 새로
public static class ToryVineAreaBuilder
{
    const string PLACEHOLDER = "Assets/2.Sprites/roundSquare 1.png";
    const float TILE = 0.8f;
    const int COUNT = 5;

    [MenuItem("Tools/Minion/Add Tory Vine Area To InGame Scene")]
    static void Build()
    {
        var scene = EditorSceneManager.GetActiveScene();
        if (!scene.path.EndsWith("InGame.unity"))
        {
            EditorUtility.DisplayDialog("Tory Vine", "InGame 씬을 열고 실행하세요.", "확인");
            return;
        }
        foreach (GameObject r in scene.GetRootGameObjects())
            if (r.name == "ToryVine")
                Object.DestroyImmediate(r);

        var root = new GameObject("ToryVine");
        root.transform.position = new Vector3(-6.4f, 0f, 0f);
        PathSkillArea area = root.AddComponent<PathSkillArea>();
        area.key = ToryEvolution.AREA_KEY;
        area.sceneTemplate = true;
        area.hor = MakeAxis(root.transform, "Hor", false);
        area.ver = MakeAxis(root.transform, "Ver", true);
        area.ver.gameObject.SetActive(false);

        Undo.RegisterCreatedObjectUndo(root, "Add Tory Vine Area");
        Selection.activeGameObject = root;
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[ToryVine] InGame 씬에 ToryVine 템플릿 생성 (Hor/Ver 아래 Tile 그림을 넝쿨 타일로 교체)");
    }

    static Transform MakeAxis(Transform parent, string name, bool vertical)
    {
        var axis = new GameObject(name).transform;
        axis.SetParent(parent, false);
        var box = axis.gameObject.AddComponent<BoxCollider2D>();
        box.isTrigger = true;
        box.size = vertical ? new Vector2(TILE, TILE * COUNT) : new Vector2(TILE * COUNT, TILE);

        Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(PLACEHOLDER);
        for (int i = 0; i < COUNT; i++)
        {
            var tile = new GameObject($"Tile{i}");
            tile.transform.SetParent(axis, false);
            float at = (i - (COUNT - 1) * 0.5f) * TILE;
            tile.transform.localPosition = vertical ? new Vector3(0f, at, 0f) : new Vector3(at, 0f, 0f);
            tile.transform.localRotation = Quaternion.Euler(0f, 0f, vertical ? 90f : 0f);
            var sr = tile.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.color = new Color(0.35f, 0.75f, 0.25f, 0.85f);
            sr.sortingLayerName = "UnderDefault"; // 적 발밑
            if (sprite != null)
            {
                Vector2 size = sprite.bounds.size;
                tile.transform.localScale = new Vector3(TILE / Mathf.Max(0.01f, size.x), TILE / Mathf.Max(0.01f, size.y), 1f);
            }
        }
        return axis;
    }
}
