using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-28 사용자) 상점 패키지 탭에 개발자 후원 칸 "개발자에게 커피 한 잔" (DevSupport, 소모성 인앱)
//   기존 "강제 광고 제거" 칸(RemoveAdPackagePanel)을 복사 → 프레임·제목·설명·버튼 모양 그대로, 그림·글씨·버튼 key만 바꿈
//   자리 = 패키지 탭 맨 아래 [구매 복원] 줄 바로 위 (없으면 맨 아래)
//   그림 = Assets/2.Sprites/Shop/DevSupport.png (커피 + 노트북 슬라임, 없으면 기본 슬라임 그림)
//   다시 실행하면 DevSupport 칸을 지우고 새로. 이후 모양은 씬에서 직접 수정
public static class DevSupportBuilder
{
    const string CARD_NAME = "DevSupport";
    const string IMAGE_PATH = "Assets/2.Sprites/Shop/DevSupport.png";
    const string FALLBACK_IMAGE_PATH = "Assets/2.Sprites/Hero/Slime.png";

    [MenuItem("Tools/Lobby/Add Dev Support To Shop")]
    public static void Build()
    {
        ShopCanvas shop = Object.FindFirstObjectByType<ShopCanvas>(FindObjectsInactive.Include);
        Transform contents = shop != null
            ? shop.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Package_Scroll")?.Find("Contents")
            : null;
        if (contents == null)
        {
            Debug.LogWarning("[DevSupportBuilder] ShopCanvas/…/Package_Scroll/Contents가 없음 (Lobby 씬을 열고 실행)");
            return;
        }
        RemoveAdPackagePanel src = contents.GetComponentInChildren<RemoveAdPackagePanel>(true);
        if (src == null)
        {
            Debug.LogWarning("[DevSupportBuilder] Package_Scroll/Contents 안 강제 광고 제거 칸(RemoveAdPackagePanel)이 없음");
            return;
        }
        Transform old = contents.Find(CARD_NAME);
        if (old != null)
            Undo.DestroyObjectImmediate(old.gameObject);

        GameObject go = Object.Instantiate(src.gameObject, contents);
        Undo.RegisterCreatedObjectUndo(go, "Dev Support");
        go.name = CARD_NAME;
        go.SetActive(true);
        Transform restore = contents.Find("RestorePurchasesRow");
        if (restore != null)
            go.transform.SetSiblingIndex(restore.GetSiblingIndex()); // [구매 복원] 바로 위
        else
            go.transform.SetAsLastSibling();

        foreach (ProductPanel p in go.GetComponents<ProductPanel>())
            Object.DestroyImmediate(p);
        var panel = go.AddComponent<DevSupportPanel>();
        string key = InAppProductInfo.DEV_SUPPORT_KEY;

        // 그림
        Sprite image = AssetDatabase.LoadAssetAtPath<Sprite>(IMAGE_PATH) ?? AssetDatabase.LoadAssetAtPath<Sprite>(FALLBACK_IMAGE_PATH);
        Image art = go.GetComponentsInChildren<Image>(true).FirstOrDefault(i => i.name == "Image" && i.transform.parent != null && (i.transform.parent.name == "Glow" || i.transform.parent.name == "Bg(Mask)"));
        if (art != null && image != null)
        {
            art.sprite = image;
            art.preserveAspect = true;
        }
        else
            Debug.LogWarning("[DevSupportBuilder] 그림 칸(ShopFrame_02/…/Glow/Image) 또는 그림을 못 찾음 → 씬에서 직접 넣기");

        // 제목
        var title = go.transform.Find("Text_Title");
        if (title != null)
        {
            var tmp = title.GetComponent<TMP_Text>();
            tmp.text = TranslateManager.GetText($"Product.{key}");
            var tt = title.GetComponent<TranslateText>();
            if (tt != null)
            {
                tt.key = $"Product.{key}";
                tt.formatArg = null;
            }
        }
        // 설명
        var desc = go.transform.Find("Text_Desc");
        if (desc != null)
        {
            var tmp = desc.GetComponent<TMP_Text>();
            foreach (TranslateText t in desc.GetComponents<TranslateText>())
                Object.DestroyImmediate(t); // 글씨는 DevSupportPanel.UpdatePanel이 넣음
            tmp.text = ProductData.GetDesc(key);
            panel.descText = tmp;
        }
        // 지급 아이템 줄 = 보상 없음
        Transform items = go.transform.Find("Group_Items");
        if (items != null)
            Object.DestroyImmediate(items.gameObject);

        // 버튼
        var btn = go.GetComponentInChildren<ProductPurchaseButton>(true);
        if (btn != null)
        {
            btn.key = key;
            btn.dailyLimit = 0;
            for (int i = btn.onPurchased.GetPersistentEventCount() - 1; i >= 0; i--)
                UnityEventTools.RemovePersistentListener(btn.onPurchased, i);
            UnityEventTools.AddPersistentListener(btn.onPurchased, panel.Purchased);
            EditorUtility.SetDirty(btn);
        }
        else
            Debug.LogWarning("[DevSupportBuilder] 복사한 칸에 ProductPurchaseButton이 없음");

        EditorUtility.SetDirty(panel);
        EditorSceneManager.MarkSceneDirty(shop.gameObject.scene);
        Selection.activeGameObject = go;
        Debug.Log("[DevSupportBuilder] 상점 패키지 탭에 개발자 후원 칸 추가 ([구매 복원] 위, 씬 저장은 직접)");
    }
}
