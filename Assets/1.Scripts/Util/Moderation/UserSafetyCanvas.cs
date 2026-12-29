using Cysharp.Threading.Tasks;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-28 사용자) 신고·숨기기 창 (씬을 넘어 유지: Resources/Init/UserSafetyCanvas, StartSetting이 생성)
// 모양 = YesOrNoCanvas 복사 + 버튼 3개 (메뉴 Tools/Safety/Make UserSafetyCanvas Prefab). 모양은 프리팹에서 직접 수정
// 1) 유저 메뉴 OpenForUser — 클리어 팁 띠지 ⋯ 버튼(ClearTipTicker), 멀티 참가자 줄의 닉네임(MultiStatusRow), (2026-12-29) 멀티 대기실 참가자 줄(MultiWaitingRow)
//    제목 = 닉네임, 내용 = 그 사람 글 + 안내 / [신고하기](확인 창 → UserReport, 바로 숨김) [숨기기](BlockedUsers) [닫기]
// 2) 관리 OpenManage — 설정 창 [신고·숨김]
//    숨긴 유저 목록(줄 = rowTemplate 복사, [해제]) / [문의·신고](메일, 주소가 없으면 디스코드) [닫기]
public class UserSafetyCanvas : CanvasUI<UserSafetyCanvas>
{
    // 문의 메일 주소 (비어 있으면 [문의·신고]가 디스코드를 엶)
    public const string SUPPORT_EMAIL = "";
    const string MAIL_SUBJECT = "[BeHero] Report / Contact";

    public TMP_Text titleText;
    public TMP_Text bodyText;
    public Button reportButton;
    public Button hideButton;
    public Button contactButton;
    public Button closeButton;

    [Header("관리 화면 (숨긴 유저 목록)")]
    public GameObject listRoot;            // 목록 묶음 (스크롤)
    public Transform rowContainer;
    public UserSafetyRow rowTemplate;      // 꺼 둔 템플릿
    public TMP_Text emptyText;             // 숨긴 유저가 없을 때

    readonly List<UserSafetyRow> rows = new List<UserSafetyRow>();
    string targetUid, targetNickname, targetText, source, tipKey;
    bool wired;

    void Wire()
    {
        if (wired)
            return;
        wired = true;
        if (reportButton != null) reportButton.onClick.AddListener(OnClickedReport);
        if (hideButton != null) hideButton.onClick.AddListener(OnClickedHide);
        if (contactButton != null) contactButton.onClick.AddListener(OnClickedContact);
        if (closeButton != null) closeButton.onClick.AddListener(Close);
        if (reportButton == null || hideButton == null || closeButton == null)
            Debug.LogWarning("[UserSafetyCanvas] 버튼 연결 없음 → 메뉴 Tools/Safety/Make UserSafetyCanvas Prefab");
        if (rowTemplate != null)
            rowTemplate.gameObject.SetActive(false);
    }

    // 창이 없으면(프리팹을 아직 안 만듦) 경고만
    public static bool TryOpenForUser(string uid, string nickname, string text, string source, string tipKey = null)
    {
        if (Instance == null)
        {
            Debug.LogWarning("[UserSafetyCanvas] 창 없음 → 메뉴 Tools/Safety/Make UserSafetyCanvas Prefab");
            return false;
        }
        Instance.OpenForUser(uid, nickname, text, source, tipKey);
        return true;
    }

    public static bool TryOpenManage()
    {
        if (Instance == null)
        {
            Debug.LogWarning("[UserSafetyCanvas] 창 없음 → 메뉴 Tools/Safety/Make UserSafetyCanvas Prefab");
            return false;
        }
        Instance.OpenManage();
        return true;
    }

    public void OpenForUser(string uid, string nickname, string text, string source, string tipKey = null)
    {
        Wire();
        targetUid = uid;
        targetNickname = nickname ?? "";
        targetText = text ?? "";
        this.source = source;
        this.tipKey = tipKey;
        if (titleText != null) titleText.text = targetNickname;
        if (bodyText != null)
        {
            bodyText.gameObject.SetActive(true);
            string hint = TranslateManager.GetText("Safety_ActionHint");
            bodyText.text = string.IsNullOrEmpty(targetText) ? hint : $"\"{targetText}\"\n\n<size=80%>{hint}</size>";
        }
        SetActive(listRoot, false);
        SetActive(emptyText != null ? emptyText.gameObject : null, false);
        SetActive(reportButton != null ? reportButton.gameObject : null, true);
        SetActive(hideButton != null ? hideButton.gameObject : null, true);
        SetActive(contactButton != null ? contactButton.gameObject : null, false);
        OpenCanvas();
    }

    public void OpenManage()
    {
        Wire();
        targetUid = null;
        if (titleText != null) titleText.text = TranslateManager.GetText("Safety_ManageTitle");
        SetActive(bodyText != null ? bodyText.gameObject : null, false);
        SetActive(reportButton != null ? reportButton.gameObject : null, false);
        SetActive(hideButton != null ? hideButton.gameObject : null, false);
        SetActive(contactButton != null ? contactButton.gameObject : null, true);
        SetActive(listRoot, true);
        RefreshList();
        OpenCanvas();
    }

    void RefreshList()
    {
        IReadOnlyList<BlockedUser> list = BlockedUsers.All;
        if (emptyText != null)
        {
            emptyText.gameObject.SetActive(list.Count == 0);
            emptyText.text = TranslateManager.GetText("Safety_ManageEmpty");
        }
        if (rowTemplate == null)
        {
            if (list.Count > 0)
                Debug.LogWarning("[UserSafetyCanvas] rowTemplate 없음 → 메뉴 Tools/Safety/Make UserSafetyCanvas Prefab");
            return;
        }
        Transform parent = rowContainer != null ? rowContainer : rowTemplate.transform.parent;
        while (rows.Count < list.Count)
            rows.Add(Instantiate(rowTemplate, parent));
        for (int i = 0; i < rows.Count; i++)
        {
            bool active = i < list.Count;
            rows[i].gameObject.SetActive(active);
            if (active)
            {
                BlockedUser b = list[list.Count - 1 - i]; // 최근에 숨긴 순
                rows[i].Set(b.uid, b.nickname, OnClickedUnhide);
            }
        }
    }

    void OnClickedReport()
    {
        if (string.IsNullOrEmpty(targetUid))
            return;
        string uid = targetUid, nick = targetNickname, text = targetText, src = source, key = tipKey;
        string body = string.Format(TranslateManager.GetText("Safety_ReportConfirmBody"), nick);
        if (YesOrNoCanvas.Instance == null)
        {
            Report(uid, nick, text, src, key);
            return;
        }
        YesOrNoCanvas.Instance.OpenCanvas(TranslateManager.GetText("Safety_ReportConfirmTitle"), body, yes =>
        {
            if (yes)
                Report(uid, nick, text, src, key);
        });
    }

    void Report(string uid, string nick, string text, string src, string key)
    {
        UserReport.ReportAsync(uid, nick, text, src, key).Forget(); // 숨기기는 바로 됨, 서버 기록은 뒤에서
        ToastCanvas.Toast(TranslateManager.GetText("Safety_Reported"));
        CloseCanvas();
    }

    void OnClickedHide()
    {
        if (string.IsNullOrEmpty(targetUid))
            return;
        UserReport.HideAsync(targetUid, targetNickname, source).Forget(); // (2026-12-29) 바로 숨기고 서버에도 기록 (신고·숨김 누적 알림)
        ToastCanvas.Toast(TranslateManager.GetText("Safety_Hidden"));
        CloseCanvas();
    }

    void OnClickedUnhide(string uid, string nickname)
    {
        BlockedUsers.Remove(uid);
        ToastCanvas.Toast(string.Format(TranslateManager.GetText("Safety_Unhidden"), nickname));
        RefreshList();
    }

    void OnClickedContact()
    {
        if (string.IsNullOrEmpty(SUPPORT_EMAIL))
        {
            if (!string.IsNullOrEmpty(SettingCanvas.DISCORD_URL))
                Application.OpenURL(SettingCanvas.DISCORD_URL);
            return;
        }
        string uid = FirebaseManager.Instance != null && FirebaseManager.Instance.firebaseAuth != null && FirebaseManager.Instance.firebaseAuth.CurrentUser != null
            ? FirebaseManager.Instance.firebaseAuth.CurrentUser.UserId : "-";
        string body = $"\n\n----\nPlayer ID: {uid}\nVersion: {Application.version}\nDevice: {SystemInfo.deviceModel} / {SystemInfo.operatingSystem}";
        Application.OpenURL($"mailto:{SUPPORT_EMAIL}?subject={UnityEngine.Networking.UnityWebRequest.EscapeURL(MAIL_SUBJECT).Replace("+", "%20")}&body={UnityEngine.Networking.UnityWebRequest.EscapeURL(body).Replace("+", "%20")}");
    }

    void Close()
    {
        SoundManager.Play(SFXType.Click);
        CloseCanvas();
    }

    static void SetActive(GameObject go, bool active)
    {
        if (go != null)
            go.SetActive(active);
    }
}
