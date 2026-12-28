using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// (2026-12-28 사용자) 잭팟 카드 2장을 쓰면 오른쪽에서 나오는 [광고 보고 주사위 코인 +3] 창 (JackpotAdCoinPanel)
//   SingleGameUI 씬 BottomGameCanvas 아래, 카드 창(높이 550) 위 오른쪽 끝. 열려 있지 않으면 SingleGameUI를 추가로 열고 만듦
//   다시 실행하면 지우고 새로. 모양·자리는 씬에서 직접 수정, 씬 저장은 직접
public static class JackpotAdCoinPanelBuilder
{
    const string SCENE_PATH = "Assets/4.Scenes/SingleGameUI.unity";
    const string NAME = "JackpotAdCoinPanel";

    [MenuItem("Tools/InGame/Add Jackpot Ad Coin Panel")]
    public static void Build()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("[JackpotAdCoinPanelBuilder] 플레이 중에는 실행 안 함");
            return;
        }
        Scene scene = SceneManager.GetSceneByPath(SCENE_PATH);
        if (!scene.isLoaded)
            scene = EditorSceneManager.OpenScene(SCENE_PATH, OpenSceneMode.Additive);
        MinionOfferSystem offer = null;
        foreach (GameObject r in scene.GetRootGameObjects())
            if ((offer = r.GetComponentInChildren<MinionOfferSystem>(true)) != null)
                break;
        if (offer == null)
        {
            Debug.LogWarning("[JackpotAdCoinPanelBuilder] SingleGameUI 씬에 MinionOfferSystem 없음");
            return;
        }
        Canvas canvas = offer.GetComponentInParent<Canvas>(true);
        Transform parent = canvas != null ? canvas.rootCanvas.transform : offer.transform.parent;

        Undo.RecordObject(offer, "Add Jackpot Ad Coin Panel");
        if (offer.jackpotAdCoinPanel != null)
            Undo.DestroyObjectImmediate(offer.jackpotAdCoinPanel.gameObject);
        Transform old = parent.Find(NAME);
        if (old != null)
            Undo.DestroyObjectImmediate(old.gameObject);

        // 그림: 광고 아이콘 = 다시 뽑기 버튼의 AD, 주사위 = DiceCoinPanel 아이콘
        Sprite adSprite = offer.rerollAdImage != null ? offer.rerollAdImage.sprite : null;
        Sprite diceSprite = offer.rerollDiceIcon != null ? offer.rerollDiceIcon.sprite : null;
        if (diceSprite == null)
            foreach (GameObject r in scene.GetRootGameObjects())
            {
                DiceCoinPanel dice = r.GetComponentInChildren<DiceCoinPanel>(true);
                if (dice == null) continue;
                foreach (Image img in dice.GetComponentsInChildren<Image>(true))
                    if (img.gameObject.name == "Image") { diceSprite = img.sprite; break; }
                break;
            }

        // 루트 = 자리(오른쪽 아래 기준, 카드 창 위), 몸통 = 버튼 (밀려 나옴)
        RectTransform root = UiKit.Node(parent, NAME).Place(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-16f, 580f), new Vector2(300f, 150f));
        JackpotAdCoinPanel panel = root.gameObject.AddComponent<JackpotAdCoinPanel>();

        RectTransform body = UiKit.Part(root, "Button_02_Green", "Body").Stretch();
        foreach (TMP_Text t in body.GetComponentsInChildren<TMP_Text>(true))
            Object.DestroyImmediate(t.gameObject);
        UiKit.NoRaycast(body.gameObject);
        Button button = UiKit.OnClick(body.gameObject, null, UiKit.Hit(body.gameObject));

        TextMeshProUGUI title = UiKit.Label(body, "TitleText", "광고 보고 받기", 34, Color.white, TextAlignmentOptions.Center, true);
        title.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -12f), new Vector2(270f, 44f));
        title.enableAutoSizing = true;
        title.fontSizeMin = 20;
        title.fontSizeMax = 34;
        title.Key("JackpotAd_Title");

        Image ad = UiKit.Img(body, "AdIcon", null, Color.white);
        ad.sprite = adSprite;
        ad.preserveAspect = true;
        ad.rectTransform.Place(new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(18f, 18f), new Vector2(64f, 64f));

        Image dice2 = UiKit.Img(body, "DiceIcon", null, Color.white);
        dice2.sprite = diceSprite;
        dice2.preserveAspect = true;
        dice2.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-14f, 14f), new Vector2(72f, 72f));

        TextMeshProUGUI amount = UiKit.Label(body, "AmountText", $"+{JackpotAdCoinPanel.AD_DICE_COIN}", 56, new Color(1f, 0.92f, 0.3f), TextAlignmentOptions.Left, true);
        amount.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0f, 0f), new Vector2(26f, 14f), new Vector2(110f, 72f));

        panel.body = body;
        panel.adButton = button;
        panel.amountText = amount;
        root.gameObject.SetActive(false); // 조건이 맞을 때만 켜짐
        Undo.RegisterCreatedObjectUndo(root.gameObject, "Add Jackpot Ad Coin Panel");

        offer.jackpotAdCoinPanel = panel;
        EditorUtility.SetDirty(offer);
        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = root.gameObject;
        if (adSprite == null) Debug.LogWarning("[JackpotAdCoinPanelBuilder] 광고 아이콘 그림 못 찾음 (rerollAdImage) → 씬에서 직접 넣기");
        if (diceSprite == null) Debug.LogWarning("[JackpotAdCoinPanelBuilder] 주사위 코인 그림 못 찾음 → 씬에서 직접 넣기");
        Debug.Log($"[JackpotAdCoinPanelBuilder] 생성: {parent.name}/{NAME} (꺼 둔 채, 씬 저장은 직접)");
    }
}
