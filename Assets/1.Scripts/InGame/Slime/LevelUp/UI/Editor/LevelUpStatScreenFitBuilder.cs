using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-24 사용자) 스탯 변화 화면(StatChangeScreen) = 화면 가운데 + Contents 내용 크기에 창 크기 맞춤
//   StatChangeScreen: 가운데 고정(anchor·pivot 0.5) + VerticalLayoutGroup(위·아래 여백 PAD, Contents 높이 조절) + ContentSizeFitter(세로 Preferred)
//     → 창 바탕(Image)·Border(창에 꽉 차게 붙음)가 Contents 높이를 따라감. 가로 너비는 씬 값 그대로
//   Contents: 높이는 부모가 정하므로 자기 ContentSizeFitter 제거 (VerticalLayoutGroup은 그대로)
//   Contents 말고 다른 자식(HeaderText·Border·확인 버튼 등) = LayoutElement.ignoreLayout → 씬에 놓인 자리 그대로
//   열린 씬의 모든 LevelUpCanvas에 적용 (InGame·MultiGame). 씬 저장은 직접
public static class LevelUpStatScreenFitBuilder
{
    const int PAD = 35; // 창 위·아래 여백 (에디터에서 StatChangeScreen의 VerticalLayoutGroup Padding으로 수정)

    [MenuItem("Tools/InGame/Fit LevelUp Stat Screen To Contents")]
    public static void Apply()
    {
        int n = 0;
        foreach (var canvas in Object.FindObjectsByType<InGame.LevelUpCanvas>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            RectTransform root = canvas.statScreenRoot;
            RectTransform contents = canvas.curStatColumn != null ? canvas.curStatColumn.parent as RectTransform : null;
            if (contents == null || contents.parent != root)
                contents = root != null ? root.Find("Contents") as RectTransform : null;
            if (root == null || contents == null)
            {
                Debug.LogWarning($"[LevelUpStatScreenFit] {canvas.name}: StatChangeScreen/Contents 없음 → 건너뜀");
                continue;
            }

            Undo.RecordObject(root, "Fit stat screen");
            root.anchorMin = root.anchorMax = root.pivot = new Vector2(0.5f, 0.5f);
            root.anchoredPosition = Vector2.zero;

            foreach (Transform child in root)
            {
                if (child == contents)
                    continue;
                var le = child.GetComponent<LayoutElement>();
                if (le == null)
                    le = Undo.AddComponent<LayoutElement>(child.gameObject);
                Undo.RecordObject(le, "Fit stat screen");
                le.ignoreLayout = true;
            }
            var contentsLe = contents.GetComponent<LayoutElement>();
            if (contentsLe != null && contentsLe.ignoreLayout)
            {
                Undo.RecordObject(contentsLe, "Fit stat screen");
                contentsLe.ignoreLayout = false;
            }
            var contentsFitter = contents.GetComponent<ContentSizeFitter>();
            if (contentsFitter != null)
                Undo.DestroyObjectImmediate(contentsFitter);

            var vlg = root.GetComponent<VerticalLayoutGroup>();
            if (vlg == null)
                vlg = Undo.AddComponent<VerticalLayoutGroup>(root.gameObject);
            Undo.RecordObject(vlg, "Fit stat screen");
            vlg.padding = new RectOffset(0, 0, PAD, PAD);
            vlg.spacing = 0f;
            vlg.childAlignment = TextAnchor.UpperCenter;
            vlg.childControlWidth = false;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = false;
            vlg.childForceExpandHeight = false;

            var fitter = root.GetComponent<ContentSizeFitter>();
            if (fitter == null)
                fitter = Undo.AddComponent<ContentSizeFitter>(root.gameObject);
            Undo.RecordObject(fitter, "Fit stat screen");
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            if (canvas.curStatColumn != null)
                LayoutRebuilder.ForceRebuildLayoutImmediate(canvas.curStatColumn);
            LayoutRebuilder.ForceRebuildLayoutImmediate(root);
            EditorUtility.SetDirty(root);
            EditorSceneManager.MarkSceneDirty(canvas.gameObject.scene);
            n++;
            Debug.Log($"[LevelUpStatScreenFit] {canvas.gameObject.scene.name}: 창 크기 {root.rect.size} (Contents {contents.rect.size})");
        }
        Debug.Log($"[LevelUpStatScreenFit] {n}개 적용 (씬 저장은 직접)");
    }
}
