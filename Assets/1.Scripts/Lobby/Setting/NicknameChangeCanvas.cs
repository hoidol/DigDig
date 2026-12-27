using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-16 사용자) 닉네임 변경 창 (Lobby 씬, 설정 창 [닉네임 변경]으로 엶)
// 새 닉네임 입력 → [변경] : 변경권이 있으면 1장 사용, 없으면 먼저 결제($0.99, 인앱 NicknameChange) 후 바로 변경
//   규칙(글자 수·금칙어·같은 닉네임)은 결제 전에 확인 → 서버 중복(이미 사용 중)은 결제 후에 알 수 있어서, 그때는 변경권이 남고 다른 닉네임으로 다시
// 씬에 만들기 = 메뉴 Tools/Lobby/Add Nickname Change To Lobby Scene (다시 실행하면 지우고 새로, 모양은 씬에서 직접 수정)
public class NicknameChangeCanvas : CanvasUI<NicknameChangeCanvas>
{
    public TMP_Text currentText;      // 지금 닉네임
    public TMP_InputField inputField;
    public TMP_Text hintText;         // 규칙 안내·오류
    public Button confirmButton;
    public TMP_Text confirmText;      // "변경 $0.99" / "변경 (변경권 N장)"
    public Button closeButton;
    public Button dimButton;          // 바깥(어두운 바탕) 누르면 닫힘 (선택)

    // (2026-12-27 사용자) 모양 후보(NicknameChangeCanvasCandidates)용, 모두 선택 — 없는 모양은 비워 둠
    public TMP_Text currentNameText;  // 지금 닉네임 이름만
    public TMP_Text previewText;      // 입력하는 대로 바뀌는 새 닉네임 (비었으면 지금 닉네임 또는 emptyPreview)
    public string emptyPreview;       // 입력 전 previewText 글씨 (비우면 지금 닉네임)
    public TMP_Text countText;        // 글자 수 "3/10"

    bool busy;

    void Awake()
    {
        if (confirmButton != null)
            confirmButton.onClick.AddListener(() => ConfirmAsync().Forget());
        else
            Debug.LogWarning("[NicknameChangeCanvas] confirmButton 연결 없음 → 메뉴 Tools/Lobby/Add Nickname Change To Lobby Scene");
        if (closeButton != null)
            closeButton.onClick.AddListener(CloseCanvas);
        if (dimButton != null)
            dimButton.onClick.AddListener(CloseCanvas);
        if (inputField != null)
        {
            inputField.characterLimit = UserMyInfoManager.NICKNAME_MAX;
            inputField.onValueChanged.AddListener(_ =>
            {
                ShowHint();
                ShowPreview();
            });
        }
    }

    public override void OpenCanvas(System.Action closeCallback = null)
    {
        base.OpenCanvas(closeCallback);
        if (inputField != null)
            inputField.text = "";
        Refresh();
        ShowHint();
        ShowPreview();
    }

    public override void CloseCanvas()
    {
        if (busy) // 결제·서버 확인 중엔 안 닫힘
            return;
        base.CloseCanvas();
    }

    void ShowPreview()
    {
        string raw = inputField != null ? inputField.text.Trim() : "";
        if (previewText != null)
            previewText.text = raw.Length > 0 ? raw
                : string.IsNullOrEmpty(emptyPreview) ? UserDataManager.Instance.userMyInfoManager.userMyInfoData.nickname : emptyPreview;
        if (countText != null)
            countText.text = $"{raw.Length}/{UserMyInfoManager.NICKNAME_MAX}";
    }

    void Refresh()
    {
        if (currentNameText != null)
            currentNameText.text = UserDataManager.Instance.userMyInfoManager.userMyInfoData.nickname;
        if (currentText != null)
            currentText.text = string.Format(TranslateManager.GetText("NicknameChange_Current"), UserDataManager.Instance.userMyInfoManager.userMyInfoData.nickname);
        if (confirmText != null)
        {
            int tickets = NicknameChange.Tickets;
            confirmText.text = tickets > 0
                ? string.Format(TranslateManager.GetText("NicknameChange_UseTicket"), tickets)
                : string.Format(TranslateManager.GetText("NicknameChange_Buy"), NicknameChange.PriceText);
        }
        if (confirmButton != null)
            confirmButton.interactable = !busy;
    }

    void ShowHint()
    {
        if (hintText == null)
            return;
        hintText.color = new Color(0.55f, 0.5f, 0.48f);
        hintText.text = string.Format(TranslateManager.GetText("Nickname_Hint"), UserMyInfoManager.NICKNAME_MIN, UserMyInfoManager.NICKNAME_MAX);
    }

    void ShowError(string key)
    {
        if (hintText != null)
        {
            hintText.color = new Color(0.9f, 0.35f, 0.3f);
            hintText.text = string.Format(TranslateManager.GetText(key), UserMyInfoManager.NICKNAME_MIN, UserMyInfoManager.NICKNAME_MAX);
        }
        SoundManager.Play(SFXType.Fail_NotEnough);
    }

    async UniTask ConfirmAsync()
    {
        if (busy)
            return;
        string raw = inputField != null ? inputField.text : "";
        string error = NicknameChange.Validate(raw, true, out _);
        if (error != null)
        {
            ShowError(error);
            return;
        }
        busy = true;
        Refresh();
        try
        {
            if (NicknameChange.Tickets <= 0)
            {
                var paid = new UniTaskCompletionSource<bool>();
                NicknameChange.BuyTicket(ok => paid.TrySetResult(ok));
                if (!await paid.Task || NicknameChange.Tickets <= 0)
                    return; // 결제 취소·실패 (토스트는 결제 쪽에서)
            }
            error = await NicknameChange.ApplyAsync(raw, true);
        }
        finally
        {
            busy = false;
            if (this != null)
                Refresh();
        }
        if (this == null)
            return;
        if (error != null)
        {
            ShowError(error);
            return;
        }
        SoundManager.Play(SFXType.PurchaseComplete);
        ToastCanvas.Toast(TranslateManager.GetText("NicknameChange_Done"));
        CloseCanvas();
    }
}
