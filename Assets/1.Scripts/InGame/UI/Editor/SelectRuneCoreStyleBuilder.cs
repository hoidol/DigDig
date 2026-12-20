using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-20 사용자) 룬 선택 창(SelectRuneCanvas)을 코어 선택 창(CoreCanvas) 디자인에 맞춤 (같은 씬의 CoreCanvas를 복사해서)
//   카드 = 코어 카드 모양 (어두운 카드 + 위 띠 + 아이콘 칸 + 라벨 "새 룬/보유 N칸" + 이름 + 설명), 룬 무늬·돌 칸은 아이콘 칸 안으로 옮김
//   제목 = 코어 제목 자리·글씨, 다시 뽑기 버튼 = 코어 다시 뽑기 색·테두리. 칸 선택 단계(Select_Tile_Bg)는 그대로
//   두 캔버스 크기 기준이 달라서(1080 / 1242) 코어 수치 × 비율로 옮김. 이미 바꾼 카드(Content 있음)는 건너뜀
public static class SelectRuneCoreStyleBuilder
{
    [MenuItem("Tools/InGame/Restyle SelectRune Like Core Canvas")]
    public static void Build()
    {
        CoreCanvas core = Object.FindFirstObjectByType<CoreCanvas>(FindObjectsInactive.Include);
        SelectRuneCanvas rune = Object.FindFirstObjectByType<SelectRuneCanvas>(FindObjectsInactive.Include);
        if (core == null || rune == null || rune.selectRuneContainer == null)
        {
            Debug.LogWarning("[SelectRuneCoreStyle] 씬에 CoreCanvas·SelectRuneCanvas(selectRuneContainer)가 다 있어야 함");
            return;
        }
        CoreCard coreCard = core.cards?.FirstOrDefault(c => c != null);
        if (coreCard == null)
        {
            Debug.LogWarning("[SelectRuneCoreStyle] CoreCanvas.cards 연결 없음");
            return;
        }
        float k = Ratio(core, rune);
        Undo.RegisterFullObjectHierarchyUndo(rune.gameObject, "Restyle SelectRune");
        Transform container = rune.selectRuneContainer.transform;

        // 카드 줄
        HorizontalLayoutGroup runeRow = container.GetComponentInChildren<HorizontalLayoutGroup>(true);
        HorizontalLayoutGroup coreRow = coreCard.transform.parent.GetComponent<HorizontalLayoutGroup>();
        if (runeRow != null && coreRow != null)
        {
            var rr = (RectTransform)runeRow.transform;
            var cr = (RectTransform)coreRow.transform;
            rr.pivot = cr.pivot;
            rr.anchoredPosition = cr.anchoredPosition * k;
            rr.sizeDelta = cr.sizeDelta * k;
            runeRow.spacing = coreRow.spacing * k;
            runeRow.childAlignment = coreRow.childAlignment;
            runeRow.childControlWidth = coreRow.childControlWidth;
            runeRow.childControlHeight = coreRow.childControlHeight;
            runeRow.childForceExpandWidth = coreRow.childForceExpandWidth;
            runeRow.childForceExpandHeight = coreRow.childForceExpandHeight;
        }

        int done = 0;
        foreach (SelectRunePanel panel in container.GetComponentsInChildren<SelectRunePanel>(true))
            if (RestyleCard(panel, coreCard, k))
                done++;

        RestyleTitle(rune, core, k);
        RestyleRefresh(container, core, k);

        if (rune.selectRuneContainer.GetComponent<UiDimFade>() == null)
            rune.selectRuneContainer.AddComponent<UiDimFade>();
        if (core.titleRoot == null && core.titleText != null)
            core.titleRoot = core.titleText.transform.parent as RectTransform;
        EditorUtility.SetDirty(core);
        EditorUtility.SetDirty(rune);
        EditorSceneManager.MarkSceneDirty(rune.gameObject.scene);
        Debug.Log($"[SelectRuneCoreStyle] 카드 {done}장 바꿈 (비율 {k:0.###}) → 씬 저장");
    }

    // 코어 캔버스 1 = 룬 캔버스 k (둘 다 화면 너비 기준이라 기준 너비 비율)
    static float Ratio(CoreCanvas core, SelectRuneCanvas rune)
    {
        CanvasScaler cs = core.GetComponent<CanvasScaler>();
        CanvasScaler rs = rune.GetComponent<CanvasScaler>();
        if (cs == null || rs == null || cs.referenceResolution.x <= 0f)
            return 1f;
        return rs.referenceResolution.x / cs.referenceResolution.x;
    }

    static bool RestyleCard(SelectRunePanel panel, CoreCard coreCard, float k)
    {
        Transform card = panel.transform;
        if (card.Find("Content") != null)
            return false; // 이미 바꿈
        var cardRt = (RectTransform)card;
        var coreRt = (RectTransform)coreCard.transform;
        cardRt.sizeDelta = coreRt.sizeDelta * k;
        CopyImage(coreCard.GetComponent<Image>(), card.GetComponent<Image>());

        // 옛 테두리 그림 지움 (돌 칸·무늬는 옮겨 씀, 옛 설명 글씨는 새 글씨로)
        Image oldThum = panel.thumImage;
        Image oldTile = panel.tileBgImage;
        TMP_Text oldDesc = panel.descText;
        foreach (string n in new[] { "Bg", "InnerBorder1", "Border", "Glow" })
        {
            Transform t = card.Find(n);
            if (t != null)
                Object.DestroyImmediate(t.gameObject);
        }

        // 코어 카드의 자식(위 띠·테두리·내용) 복사
        foreach (Transform child in coreCard.transform)
        {
            GameObject copy = Object.Instantiate(child.gameObject, card);
            copy.name = child.name;
            ScaleTree(copy.transform, k);
        }
        Transform content = card.Find("Content");
        Transform iconBg = content != null ? content.Find("IconBg") : null;
        Transform newThum = iconBg != null ? iconBg.Find("Thum") : null;
        float iconSize = newThum != null ? ((RectTransform)newThum).sizeDelta.x * 1.05f : 160f;
        if (newThum != null)
            Object.DestroyImmediate(newThum.gameObject);
        if (iconBg != null)
        {
            if (oldTile != null)
                PutIn(oldTile.rectTransform, iconBg, iconSize);
            if (oldThum != null)
                PutIn(oldThum.rectTransform, iconBg, iconSize);
        }
        if (oldDesc != null)
            Object.DestroyImmediate(oldDesc.gameObject);

        panel.descText = Find<TMP_Text>(content, "DescText");
        panel.nameText = Find<TMP_Text>(content, "NameText");
        panel.gradeText = Find<TMP_Text>(content, "GradeText");
        Transform stripe = card.Find("GradeStripe");
        panel.gradeImage = stripe != null ? stripe.GetComponent<Image>() : null;
        if (panel.nameText != null)
            panel.nameText.text = "룬 이름";
        if (panel.gradeText != null)
            panel.gradeText.text = "새 룬";
        if (panel.descText != null)
            panel.descText.text = "룬 설명";
        EditorUtility.SetDirty(panel);
        return true;
    }

    static void PutIn(RectTransform rt, Transform parent, float size)
    {
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = new Vector2(size, size);
        rt.localScale = Vector3.one;
    }

    static T Find<T>(Transform root, string name) where T : Component
    {
        if (root == null)
            return null;
        Transform t = root.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == name);
        return t != null ? t.GetComponent<T>() : null;
    }

    // 위치·크기·글씨 크기 × k (이미지 테두리 두께 = pixelsPerUnitMultiplier도 맞춤)
    static void ScaleTree(Transform t, float k)
    {
        if (t is RectTransform rt)
        {
            rt.anchoredPosition *= k;
            rt.sizeDelta *= k;
        }
        if (t.TryGetComponent(out TMP_Text tx))
        {
            tx.fontSize *= k;
            tx.fontSizeMin *= k;
            tx.fontSizeMax *= k;
        }
        if (t.TryGetComponent(out Image img) && img.type == Image.Type.Sliced)
            img.pixelsPerUnitMultiplier /= k;
        foreach (Transform c in t)
            ScaleTree(c, k);
    }

    static void CopyImage(Image from, Image to)
    {
        if (from == null || to == null)
            return;
        to.sprite = from.sprite;
        to.type = from.type;
        to.color = from.color;
        to.pixelsPerUnitMultiplier = from.pixelsPerUnitMultiplier;
        to.raycastTarget = true; // 카드 눌림
    }

    static void RestyleTitle(SelectRuneCanvas rune, CoreCanvas core, float k)
    {
        TMP_Text title = null;
        foreach (Transform child in rune.selectRuneContainer.transform)
            if (child.TryGetComponent(out TMP_Text t)) { title = t; break; }
        if (title == null || core.titleText == null)
            return;
        RectTransform ribbon = core.titleText.transform.parent as RectTransform;
        var rt = title.rectTransform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        if (ribbon != null)
        {
            rt.anchoredPosition = (ribbon.anchoredPosition + core.titleText.rectTransform.anchoredPosition) * k;
            rt.sizeDelta = new Vector2(ribbon.sizeDelta.x * k * 1.3f, ribbon.sizeDelta.y * k);
        }
        TMP_Text src = core.titleText;
        title.font = src.font;
        title.fontSharedMaterial = src.fontSharedMaterial;
        title.color = src.color;
        title.enableAutoSizing = true;
        title.fontSizeMax = src.fontSize * k;
        title.fontSizeMin = src.fontSize * k * 0.5f;
        title.fontSize = src.fontSize * k;
        title.alignment = src.alignment;
        rune.titleRoot = rt;
    }

    static void RestyleRefresh(Transform container, CoreCanvas core, float k)
    {
        AdRefreshRuneButton btn = container.GetComponentInChildren<AdRefreshRuneButton>(true);
        if (btn == null || core.refreshButton == null)
            return;
        Transform art = core.refreshButton.transform.Find("Art");
        Image coreBg = art != null ? art.Find("Bg")?.GetComponent<Image>() : null;
        Image coreInner = art != null ? art.Find("InnerBorder1")?.GetComponent<Image>() : null;
        Image img = btn.GetComponent<Image>();
        CopyImage(coreBg, img);
        var rt = (RectTransform)btn.transform;
        rt.sizeDelta = new Vector2(Mathf.Max(rt.sizeDelta.x, ((RectTransform)core.refreshButton.transform).sizeDelta.x * k), rt.sizeDelta.y);
        // 카드 줄 바로 아래 (카드 줄 아래 끝 - 간격 - 버튼 반)
        HorizontalLayoutGroup runeRow = container.GetComponentInChildren<HorizontalLayoutGroup>(true);
        if (runeRow != null)
        {
            var rr = (RectTransform)runeRow.transform;
            float bottom = rr.anchoredPosition.y - rr.sizeDelta.y * rr.pivot.y;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(0f, bottom - 40f - rt.sizeDelta.y * 0.5f);
        }
        if (coreInner != null && btn.transform.Find("InnerBorder1") == null)
        {
            GameObject inner = Object.Instantiate(coreInner.gameObject, btn.transform);
            inner.name = "InnerBorder1";
            inner.transform.SetAsFirstSibling();
            ScaleTree(inner.transform, k);
            inner.GetComponent<Image>().raycastTarget = false;
        }
    }
}
