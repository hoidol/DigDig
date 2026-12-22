using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-22 사용자) 상점 패키지 탭 맨 아래(에너지 줄 아래) [구매 복원] 글씨 버튼. App Store 심사 = 비소모성 상품은 복원 수단 필요
//   씬 = ShopCanvas/…/Package_Scroll/Contents/RestorePurchasesRow, 메뉴 Tools/Lobby/Add Restore Purchases Button To Shop
//   iOS(와 에디터)에서만 보임. Android는 스토어 연결 때 구매 기록을 자동으로 받으므로 숨김
public class RestorePurchasesButton : MonoBehaviour
{
    public Button button;

    bool running;

    void Awake()
    {
#if UNITY_IOS || UNITY_EDITOR
        if (button != null)
            button.onClick.AddListener(OnClicked);
        else
            Debug.LogWarning("[RestorePurchasesButton] button 연결 없음 → 메뉴 Tools/Lobby/Add Restore Purchases Button To Shop");
#else
        gameObject.SetActive(false);
#endif
    }

    void OnClicked()
    {
        if (running)
            return;
        InAppPurchaseManager iap = InAppPurchaseManager.Instance;
        if (iap == null || !iap.IsInitialized)
        {
            ToastCanvas.Toast(TranslateManager.GetText("Purchase_Unavailable"));
            return;
        }
        running = true;
        BlockCanvas.Instance.OpenCanvas(TranslateManager.GetText("Restore_Running"));
        iap.RestorePurchases((success, restored) => OnRestored(success, restored).Forget());
    }

    async UniTaskVoid OnRestored(bool success, int restored)
    {
        await UniTask.SwitchToMainThread();
        running = false;
        BlockCanvas.Instance.CloseCanvas();
        if (!success)
            ToastCanvas.Toast(TranslateManager.GetText("Restore_Failed"));
        else if (restored > 0)
            ToastCanvas.Toast(string.Format(TranslateManager.GetText("Restore_Done"), restored));
        else
            ToastCanvas.Toast(TranslateManager.GetText("Restore_Nothing"));

        ShopCanvas shop = GetComponentInParent<ShopCanvas>(true);
        if (shop != null)
            shop.UpdateCanvas(); // 패키지 칸 "구매함"·용사·미니언 보유 갱신
    }
}
