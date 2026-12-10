using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-10 사용자) 정보 창 초상화 카드 = 용사 정보 창 2번 후보 초상화처럼 (뒤 빛 + 발밑 그림자 + 색 자동 맞춤 ThumColorBackdrop)
//   대상: 열린 씬의 HeroInfoCanvas.thumImage · MinionInfoCanvas.minionPanel.thumImge (그림의 부모 = 카드 Bg(Mask))
//   카드 안에 Glow·Shadow만 추가/갱신, 위치·크기는 그림 칸 기준 (사용자가 옮긴 카드 위치는 그대로). 다시 실행해도 됨
public static class ThumBackdropBuilder
{
    [MenuItem("Tools/UI/Add Thum Color Backdrop To Info Canvases")]
    public static void RunOnScene()
    {
        int n = 0;
        var hero = Resources.FindObjectsOfTypeAll<HeroInfoCanvas>().FirstOrDefault(c => c.gameObject.scene.IsValid());
        if (hero != null && Install(hero.thumImage, true))
            n++;
        var minion = Resources.FindObjectsOfTypeAll<Lobby.MinionInfoCanvas>().FirstOrDefault(c => c.gameObject.scene.IsValid());
        if (minion != null && minion.minionPanel != null && Install(minion.minionPanel.thumImge, true))
            n++;
        Debug.Log($"[ThumBackdrop] 카드 {n}개에 뒤 빛·그림자·색 맞춤 추가 (씬 저장은 직접)");
    }

    // thum = 카드 Bg(Mask) 아래 그림
    public static bool Install(Image thum, bool undo)
    {
        if (thum == null || thum.transform.parent == null)
        {
            Debug.LogWarning("[ThumBackdrop] 그림(thum) 없음");
            return false;
        }
        RectTransform mask = (RectTransform)thum.transform.parent;
        Transform card = mask.parent != null ? mask.parent : mask;
        if (undo)
            Undo.RegisterFullObjectHierarchyUndo(card.gameObject, "Thum Backdrop");

        // 카드 바탕 밖으로 빛이 번지지 않게 Mask (Layer Lab CardFrame_02는 이름만 Bg(Mask)이고 Mask가 없음)
        if (mask.GetComponent<Mask>() == null && mask.GetComponent<Image>() != null)
            mask.gameObject.AddComponent<Mask>().showMaskGraphic = true;
        // 뒤 빛: 카드 바탕 가득 (Mask 안이라 넘치는 부분은 잘림)
        Image glow = Child(mask, "Glow", "FxCoreGlow");
        glow.rectTransform.anchorMin = glow.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        float size = Mathf.Max(mask.rect.width, mask.rect.height) * 1.15f;
        glow.rectTransform.sizeDelta = new Vector2(size, size);
        glow.rectTransform.anchoredPosition = new Vector2(0, mask.rect.height * 0.04f);
        glow.transform.SetSiblingIndex(0);

        // 발밑 그림자: 그림 칸 아래쪽
        Image shadow = Child(mask, "Shadow", "FxCoreGlow");
        shadow.color = new Color(0, 0, 0, 0.5f);
        shadow.rectTransform.anchorMin = shadow.rectTransform.anchorMax = new Vector2(0.5f, 0f);
        shadow.rectTransform.sizeDelta = new Vector2(mask.rect.width * 0.62f, mask.rect.height * 0.1f);
        shadow.rectTransform.anchoredPosition = new Vector2(0, mask.rect.height * 0.14f);
        shadow.transform.SetSiblingIndex(1);
        thum.transform.SetSiblingIndex(2);

        var backdrop = card.GetComponent<ThumColorBackdrop>() ?? card.gameObject.AddComponent<ThumColorBackdrop>();
        backdrop.thumImage = thum;
        backdrop.backImage = mask.GetComponent<Image>();
        backdrop.glowImage = glow;
        backdrop.borderImages = new[] { Find(card, "InnerBorder") }.Where(i => i != null).ToArray();
        backdrop.highlightImages = new[] { Find(card, "HightLight"), Find(card, "BorderHightLight") }.Where(i => i != null).ToArray();
        backdrop.Refresh();
        EditorUtility.SetDirty(backdrop);
        if (card.gameObject.scene.IsValid() && !EditorSceneManager.IsPreviewScene(card.gameObject.scene))
            EditorSceneManager.MarkSceneDirty(card.gameObject.scene);
        return true;
    }

    static Image Child(Transform parent, string name, string sprite)
    {
        Transform t = parent.Find(name);
        Image img = t != null ? t.GetComponent<Image>() : null;
        if (img == null)
            img = UiKit.Img(parent, name, sprite);
        img.sprite = UiKit.Sp(sprite);
        img.type = Image.Type.Simple;
        img.raycastTarget = false;
        return img;
    }

    static Image Find(Transform root, string name)
        => root.GetComponentsInChildren<Image>(true).FirstOrDefault(i => i.name == name);
}
