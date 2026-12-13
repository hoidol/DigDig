using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-12 사용자) 같은 종 3장(잭팟) 축하 연출 오브젝트를 InGame 씬 MinionOfferPanel 아래에 만들고 MinionOfferSystem.jackpotFx에 연결
// 다시 실행하면 지우고 새로 (고른 형태 style은 유지). 모양·위치는 씬에서 수정
public static class OfferJackpotFxBuilder
{
    [MenuItem("Tools/InGame/Add Offer Jackpot Fx")]
    public static void Build()
    {
        var offer = Object.FindFirstObjectByType<MinionOfferSystem>(FindObjectsInactive.Include);
        if (offer == null)
        {
            Debug.LogWarning("[OfferJackpotFxBuilder] MinionOfferSystem 없음 (InGame 씬을 열고 실행)");
            return;
        }
        OfferJackpotFxStyle keepStyle = OfferJackpotFxStyle.Pop;
        if (offer.jackpotFx != null)
        {
            keepStyle = offer.jackpotFx.style;
            Undo.DestroyObjectImmediate(offer.jackpotFx.gameObject);
        }
        Transform panel = offer.transform; // MinionOfferPanel (700×250, 가운데 기준)

        RectTransform root = UiKit.Node(panel, "JackpotFx").Stretch();
        Undo.RegisterCreatedObjectUndo(root.gameObject, "Add Offer Jackpot Fx");
        var fx = root.gameObject.AddComponent<OfferJackpotFx>();
        fx.style = keepStyle;


        // 축하 연출 묶음 (처음엔 꺼 둠)
        RectTransform fxRoot = UiKit.Node(root, "Celebration").Stretch();
        var cg = fxRoot.gameObject.AddComponent<CanvasGroup>();
        cg.blocksRaycasts = false;
        cg.interactable = false;

        Image flash = UiKit.Img(fxRoot, "Flash", null, new Color(1f, 1f, 1f, 0f));
        flash.rectTransform.Center(0, 0, 4000, 6000);
        flash.gameObject.SetActive(false);

        Vector2 textPos = new Vector2(0, 230); // 카드 줄 위 (패널 가운데 기준)
        Image glow = UiKit.Img(fxRoot, "Glow", "FxCoreGlow", new Color(1f, 0.82f, 0.2f, 0.9f));
        glow.rectTransform.Center(textPos.x, textPos.y, 260, 260);
        glow.gameObject.SetActive(false);

        RectTransform rays = UiKit.Node(fxRoot, "Rays").Center(textPos.x, textPos.y, 10, 10);
        Image ray = UiKit.Img(rays, "Ray_Template", "FxRay", new Color(1f, 0.82f, 0.2f, 0.55f));
        ray.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(90, 520));
        ray.gameObject.SetActive(false);
        rays.gameObject.SetActive(false);

        RectTransform particles = UiKit.Node(fxRoot, "Particles").Stretch();
        Image confetti = UiKit.Img(particles, "Confetti_Template", null, Color.white);
        confetti.rectTransform.Center(0, 0, 22, 34);
        confetti.gameObject.SetActive(false);
        Image star = UiKit.Img(particles, "Star_Template", "Grade_Star_01", Color.white);
        star.rectTransform.Center(0, 0, 56, 56);
        star.preserveAspect = true;
        star.gameObject.SetActive(false);

        var big = UiKit.Label(fxRoot, "BigText", "대박!", 120, new Color(1f, 0.82f, 0.2f), TMPro.TextAlignmentOptions.Center, true);
        big.rectTransform.Center(textPos.x, textPos.y, 900, 180);
        big.fontStyle = TMPro.FontStyles.Bold;
        big.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
        fxRoot.gameObject.SetActive(false);

        fx.fxRoot = fxRoot;
        fx.flash = flash;
        fx.glow = glow;
        fx.raysRoot = rays;
        fx.rayTemplate = ray;
        fx.bigText = big;
        fx.confettiTemplate = confetti;
        fx.starTemplate = star;
        fx.shakeTarget = offer.transform as RectTransform;
        root.SetAsLastSibling();

        Undo.RecordObject(offer, "Link Jackpot Fx");
        offer.jackpotFx = fx;
        EditorUtility.SetDirty(offer);
        EditorUtility.SetDirty(fx);
        EditorSceneManager.MarkSceneDirty(offer.gameObject.scene);
        Selection.activeGameObject = root.gameObject;
        Debug.Log("[OfferJackpotFxBuilder] MinionOfferPanel/JackpotFx 생성·연결 (씬 저장은 직접)");
    }
}
