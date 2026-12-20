using System.Threading;
using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-19 사용자) 타이틀 업데이트 안내 창 (AppVersionCheck 결과)
//   강제(최소 버전 미만) = [업데이트]만, 눌러도 창은 그대로 (업데이트 전엔 못 들어감)
//   권장(최신 버전 미만) = [업데이트] / [나중에] → [나중에]면 계속 진행
// 씬 오브젝트 = 메뉴 Tools/Title/Add Update Popup To Title Scene (TitleManager.updatePopup에 연결)
public class AppUpdatePopup : MonoBehaviour
{
    public TMP_Text messageText;
    public TMP_Text versionText;   // "1.0.2 → 1.0.4" (선택)
    public Button updateButton;
    public Button laterButton;

    AppVersionCheck.Info info;
    bool later;

    void Awake()
    {
        if (updateButton != null)
            updateButton.onClick.AddListener(() => AppVersionCheck.OpenStore(info.storeUrl));
        if (laterButton != null)
            laterButton.onClick.AddListener(() => later = true);
    }

    // 권장이면 [나중에]를 누를 때 끝남. 강제면 끝나지 않음(창 유지)
    public async UniTask ShowAsync(AppVersionCheck.Info info, CancellationToken token)
    {
        this.info = info;
        later = false;
        bool required = info.result == AppVersionCheck.Result.Required;
        if (messageText != null)
            messageText.text = TranslateManager.GetText(required ? "Update_Required" : "Update_Optional");
        if (versionText != null)
            versionText.text = $"{info.current} → {(required ? info.latest ?? info.min : info.latest)}";
        if (laterButton != null)
            laterButton.gameObject.SetActive(!required);
        gameObject.SetActive(true);
        if (required)
        {
            await UniTask.WaitUntilCanceled(token).SuppressCancellationThrow();
            return;
        }
        await UniTask.WaitUntil(() => later, cancellationToken: token).SuppressCancellationThrow();
        if (this != null)
            gameObject.SetActive(false);
    }
}
