using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-07 사용자) 강적 면역 쉴드 쿨타임 바: 큰 체력바(Resources/UI/BigEnemyHpUI) 바로 아래 얇은 바
//   GuardCooltime (검은 바탕) > Fill (Filled 가로) → EnemyHpUI.guardCooltimeObject / guardCooltimeImage
//   다시 실행하면 지우고 새로 만듦. 모양·높이는 프리팹에서 직접 수정
public static class GuardCooltimeBarBuilder
{
    const string PATH = "Assets/Resources/UI/BigEnemyHpUI.prefab";
    const float HEIGHT = 7f;
    const float GAP = 2f;

    [MenuItem("Tools/Enemy/Add Guard Cooltime Bar To BigEnemyHpUI")]
    public static void Build()
    {
        GameObject root = PrefabUtility.LoadPrefabContents(PATH);
        try
        {
            var hpUI = root.GetComponent<EnemyHpUI>();
            Transform old = root.transform.Find("GuardCooltime");
            if (old != null)
                Object.DestroyImmediate(old.gameObject);

            var bg = new GameObject("GuardCooltime", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            bg.layer = root.layer;
            var bgRt = (RectTransform)bg.transform;
            bgRt.SetParent(root.transform, false);
            bgRt.anchorMin = new Vector2(0f, 0f);
            bgRt.anchorMax = new Vector2(1f, 0f);
            bgRt.pivot = new Vector2(0.5f, 1f);
            bgRt.anchoredPosition = new Vector2(0f, -GAP);
            bgRt.sizeDelta = new Vector2(0f, HEIGHT);
            var bgImg = bg.GetComponent<Image>();
            bgImg.color = new Color(0f, 0f, 0f, 0.85f);
            bgImg.raycastTarget = false;

            var fill = new GameObject("Fill", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            fill.layer = root.layer;
            var fRt = (RectTransform)fill.transform;
            fRt.SetParent(bgRt, false);
            fRt.anchorMin = Vector2.zero;
            fRt.anchorMax = Vector2.one;
            fRt.offsetMin = new Vector2(1.5f, 1.5f);
            fRt.offsetMax = new Vector2(-1.5f, -1.5f);
            var fImg = fill.GetComponent<Image>();
            fImg.type = Image.Type.Filled;
            fImg.fillMethod = Image.FillMethod.Horizontal;
            fImg.fillOrigin = (int)Image.OriginHorizontal.Left;
            fImg.fillAmount = 0.6f;
            fImg.color = new Color(0.75f, 0.85f, 1f, 1f);
            fImg.raycastTarget = false;

            if (hpUI != null)
            {
                hpUI.guardCooltimeObject = bg;
                hpUI.guardCooltimeImage = fImg;
            }
            PrefabUtility.SaveAsPrefabAsset(root, PATH);
            Debug.Log("[GuardCooltimeBar] BigEnemyHpUI에 GuardCooltime 추가");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }
}
