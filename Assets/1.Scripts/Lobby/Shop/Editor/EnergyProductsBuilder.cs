using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-20 사용자) 상점 패키지 탭 맨 위에 에너지 줄: 왼쪽 = $0.99 에너지 50 (EnergyFull) · 오른쪽 = 광고 보고 에너지 10, 하루 3번 (EnergyAd)
//   기존 "강제 광고 제거" 칸(RemoveAdPackagePanel)을 복사해 반 너비 칸 2개로 (프레임·버튼 모양 그대로, 그림 = 에너지 아이콘)
//   다시 실행하면 EnergyRow를 지우고 새로. 이후 모양은 씬에서 직접 수정
public static class EnergyProductsBuilder
{
    const string ROW_NAME = "EnergyRow";
    const float ROW_H = 370f;
    const float GAP = 30f;

    [MenuItem("Tools/Lobby/Add Energy Products To Shop")]
    public static void Build()
    {
        ShopCanvas shop = Object.FindFirstObjectByType<ShopCanvas>(FindObjectsInactive.Include);
        if (shop == null)
        {
            Debug.LogWarning("[EnergyProductsBuilder] ShopCanvas가 열린 씬에 없음 (Lobby 씬을 열고 실행)");
            return;
        }
        Transform contents = shop.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Package_Scroll")?.Find("Contents");
        RemoveAdPackagePanel src = contents != null ? contents.GetComponentInChildren<RemoveAdPackagePanel>(true) : null;
        if (src == null)
        {
            Debug.LogWarning("[EnergyProductsBuilder] Package_Scroll/Contents 안 강제 광고 제거 칸(RemoveAdPackagePanel)이 없음");
            return;
        }
        Transform old = contents.Find(ROW_NAME);
        if (old != null)
            Undo.DestroyObjectImmediate(old.gameObject);

        var row = new GameObject(ROW_NAME, typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
        Undo.RegisterCreatedObjectUndo(row, "Energy products");
        var rowRt = (RectTransform)row.transform;
        rowRt.SetParent(contents, false);
        rowRt.SetSiblingIndex(0);
        float width = ((RectTransform)src.transform).sizeDelta.x;
        rowRt.sizeDelta = new Vector2(width, ROW_H);
        var le = row.GetComponent<LayoutElement>();
        le.minHeight = le.preferredHeight = ROW_H;
        le.preferredWidth = width;
        var hlg = row.GetComponent<HorizontalLayoutGroup>();
        hlg.spacing = GAP;
        hlg.childAlignment = TextAnchor.MiddleCenter;
        hlg.childControlWidth = hlg.childControlHeight = false;
        hlg.childForceExpandWidth = hlg.childForceExpandHeight = false;

        float cardW = (width - GAP) * 0.5f;
        Sprite energy = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Resources/Icons/Currency/Energy.png");
        Sprite ad = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Resources/Icons/Currency/Ad.png");
        MakeCard(src.gameObject, rowRt, InAppProductInfo.ENERGY_FULL_KEY, InAppProductInfo.ENERGY_FULL_AMOUNT, 0, cardW, energy, null, 1.25f);
        MakeCard(src.gameObject, rowRt, InAppProductInfo.ENERGY_AD_KEY, InAppProductInfo.ENERGY_AD_AMOUNT, InAppProductInfo.ENERGY_AD_DAILY_LIMIT, cardW, energy, ad, 1f);

        EditorSceneManager.MarkSceneDirty(shop.gameObject.scene);
        Debug.Log("[EnergyProductsBuilder] 상점 에너지 줄 추가 (패키지 탭 맨 위, 씬 저장은 직접)");
    }

    static void MakeCard(GameObject src, RectTransform parent, string key, int amount, int dailyLimit, float w, Sprite image, Sprite priceIcon, float imageScale)
    {
        GameObject go = Object.Instantiate(src, parent);
        Undo.RegisterCreatedObjectUndo(go, "Energy products");
        go.name = key;
        go.SetActive(true);
        foreach (ProductPanel p in go.GetComponents<ProductPanel>())
            Object.DestroyImmediate(p);
        foreach (LayoutElement l in go.GetComponents<LayoutElement>())
            Object.DestroyImmediate(l);
        var rt = (RectTransform)go.transform;
        rt.sizeDelta = new Vector2(w, ROW_H);
        var panel = go.AddComponent<EnergyProductPanel>();
        panel.amount = amount;

        // 그림 = 위 가운데
        Transform art = go.transform.Find("ShopFrame_02");
        Transform bg = art != null ? art.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Bg(Mask)") : null;
        if (bg != null)
        {
            foreach (string n in new[] { "Glow", "Image" })
            {
                var t = bg.Find(n) as RectTransform;
                if (t == null)
                    continue;
                t.anchoredPosition = new Vector2(0f, 30f);
                if (n == "Image")
                {
                    t.sizeDelta = Vector2.one * 150f * imageScale;
                    var img = t.GetComponent<Image>();
                    img.sprite = image;
                    img.preserveAspect = true;
                }
                else
                    t.sizeDelta = Vector2.one * 320f * imageScale;
            }
        }

        // 제목 = 위 가운데
        var title = go.transform.Find("Text_Title") as RectTransform;
        if (title != null)
        {
            Place(title, new Vector2(0.5f, 1f), new Vector2(0f, -20f), new Vector2(w - 60f, 60f));
            var tmp = title.GetComponent<TMP_Text>();
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.text = TranslateManager.GetText($"Product.{key}");
            var tt = title.GetComponent<TranslateText>();
            if (tt != null)
            {
                tt.key = $"Product.{key}";
                tt.formatArg = null;
            }
        }
        // 설명 = 버튼 바로 위
        var desc = go.transform.Find("Text_Desc") as RectTransform;
        if (desc != null)
        {
            Place(desc, new Vector2(0.5f, 0f), new Vector2(0f, 122f), new Vector2(w - 60f, 46f));
            var tmp = desc.GetComponent<TMP_Text>();
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.text = string.Format(TranslateManager.GetText($"Product.{key}.Desc"), amount, dailyLimit);
            panel.descText = tmp;
        }
        Transform items = go.transform.Find("Group_Items");
        if (items != null)
            Object.DestroyImmediate(items.gameObject);

        // 버튼 = 아래 가운데
        var btnRt = go.GetComponentInChildren<ProductPurchaseButton>(true);
        Place((RectTransform)btnRt.transform, new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(300f, 100f));
        btnRt.key = key;
        btnRt.dailyLimit = dailyLimit;
        for (int i = btnRt.onPurchased.GetPersistentEventCount() - 1; i >= 0; i--)
            UnityEventTools.RemovePersistentListener(btnRt.onPurchased, i);
        UnityEventTools.AddPersistentListener(btnRt.onPurchased, panel.Purchased);

        if (priceIcon != null) // 광고 상품 = [광고 아이콘 + "광고"] (CurrencyDisplayPanel), 인앱 가격 글씨는 안 씀
        {
            TMP_Text priceText = btnRt.inAppPurchasePriceText;
            var group = new GameObject("AdPrice", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(CurrencyDisplayPanel));
            var gRt = (RectTransform)group.transform;
            gRt.SetParent(btnRt.transform, false);
            gRt.anchorMin = Vector2.zero;
            gRt.anchorMax = Vector2.one;
            gRt.offsetMin = new Vector2(10f, 14f);
            gRt.offsetMax = new Vector2(-10f, -10f);
            var g = group.GetComponent<HorizontalLayoutGroup>();
            g.spacing = 8f;
            g.childAlignment = TextAnchor.MiddleCenter;
            g.childControlWidth = g.childControlHeight = false;
            g.childForceExpandWidth = g.childForceExpandHeight = false;

            var icon = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            var iRt = (RectTransform)icon.transform;
            iRt.SetParent(gRt, false);
            iRt.sizeDelta = new Vector2(56f, 56f);
            var iImg = icon.GetComponent<Image>();
            iImg.sprite = priceIcon;
            iImg.preserveAspect = true;
            iImg.raycastTarget = false;

            TMP_Text label = priceText != null ? Object.Instantiate(priceText, gRt) : null;
            if (label != null)
            {
                label.name = "Text";
                var lRt = label.rectTransform;
                lRt.anchorMin = lRt.anchorMax = new Vector2(0.5f, 0.5f);
                lRt.sizeDelta = new Vector2(170f, 70f);
                label.enableAutoSizing = true;
                label.fontSizeMin = 10f;
                label.fontSizeMax = 46f;
                label.text = TranslateManager.GetText("Ad");
                label.gameObject.SetActive(true);
            }
            var cdp = group.GetComponent<CurrencyDisplayPanel>();
            cdp.currencyImage = iImg;
            cdp.valueText = label;
            btnRt.currencyDisplayPanel = cdp;
            btnRt.inAppPurchasePriceText = null;
            if (priceText != null)
                priceText.gameObject.SetActive(false);

            // 오늘 남은 횟수 "3/3" = 칸 오른쪽 위
            TMP_Text remain = title != null ? Object.Instantiate(title.GetComponent<TMP_Text>(), go.transform) : null;
            if (remain != null)
            {
                remain.name = "Text_DailyRemain";
                Object.DestroyImmediate(remain.GetComponent<TranslateText>());
                Place(remain.rectTransform, new Vector2(1f, 1f), new Vector2(-24f, -22f), new Vector2(110f, 50f), new Vector2(1f, 1f));
                remain.alignment = TextAlignmentOptions.Right;
                remain.enableAutoSizing = true;
                remain.fontSizeMin = 10f;
                remain.fontSizeMax = 36f;
                remain.text = $"{dailyLimit}/{dailyLimit}";
                btnRt.dailyRemainText = remain;
            }
        }
        EditorUtility.SetDirty(btnRt);
        EditorUtility.SetDirty(panel);
    }

    static void Place(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size, Vector2? pivot = null)
    {
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = pivot ?? anchor;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }
}
