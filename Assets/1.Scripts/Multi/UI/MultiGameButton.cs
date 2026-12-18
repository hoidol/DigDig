using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// (2026-11-27) 로비 멀티 버튼 (BattleCanvas, 메뉴 Tools/Lobby/Add Multi Game Buttons)
// mode Quick = [멀티 게임](빠른 매칭) · Create = 작은 글씨 [방만들기](새 방, 코드로만 입장) · Code = 작은 글씨 [코드입력](코드 창)
// 누르면 안내 "온라인 게임 중에는 배속 상품 기능을 사용할 수 없습니다" → 참여 (방 찾는 중 강제 광고, ForcedAdSystem) → 대기 (오른쪽 위 N/8, 기다리는 동안 로컬 게임 가능)
// 대기 중이면 [멀티 게임] 글씨 = "매칭 취소" (누르면 취소), 방만들기·코드입력은 잠김
[RequireComponent(typeof(Button))]
public class MultiGameButton : MonoBehaviour
{
    public MultiMatchManager.JoinMode mode = MultiMatchManager.JoinMode.Quick;
    public TMP_Text labelText;
    public MultiCodeInputPanel codeInputPanel; // mode Code

    Button button;

    void Awake()
    {
        button = GetComponent<Button>();
        button.onClick.AddListener(OnClicked);
    }

    void OnEnable() => Refresh();

    void Update() => Refresh();

    void Refresh()
    {
        bool waiting = MultiMatchManager.Exists && MultiMatchManager.Instance.IsWaiting;
        if (mode != MultiMatchManager.JoinMode.Quick)
        {
            if (button != null)
                button.interactable = !waiting;
            return;
        }
        if (labelText == null)
            return;
        // (2026-12-11 사용자) "멀티 플레이 참여" → "참여하기" (가운데 정렬은 씬 글씨)
        string text = TranslateManager.GetText(waiting ? "Multi_CancelButton" : "Multi_Join");
        if (labelText.text != text)
            labelText.text = text;
    }

    // 안내 팝업 → Yes면 실행
    public static void ConfirmThen(System.Action action)
    {
        YesOrNoCanvas.Instance.OpenCanvas(TranslateManager.GetText("Multi_NoticeTitle"), TranslateManager.GetText("Multi_NoticeBody"), yes =>
        {
            if (yes)
                action?.Invoke();
        });
    }

    // (2026-11-28) 멀티 판도 에너지 소모(InGame으로 들어갈 때) → 참여 전에 모자라면 막음
    static bool CheckEnerge()
    {
        if (EnergeManager.CanPlay(EnergeManager.Current))
            return true;
        SoundManager.Play(SFXType.Fail_NotEnough);
        ToastCanvas.Toast(TranslateManager.GetText("Multi_EnergeNotEnough")); // (2026-12-11 사용자) "에너지가 부족합니다."
        return false;
    }

    void OnClicked()
    {
        bool waiting = MultiMatchManager.Exists && MultiMatchManager.Instance.IsWaiting;
        if (!waiting && MultiMenuButton.BlockIfLocked()) // (2026-12-11) 레벨 3 미만 (하단 버튼 외 경로 대비)
            return;
        if (!waiting && !CheckEnerge())
            return;
        switch (mode)
        {
            case MultiMatchManager.JoinMode.Quick:
                if (waiting)
                    MultiMatchManager.Instance.Cancel().Forget();
                else
                    ConfirmThen(() => MultiMatchManager.Instance.Join().Forget());
                break;
            case MultiMatchManager.JoinMode.Create:
                if (!waiting)
                    ConfirmThen(() => MultiMatchManager.Instance.CreateRoom().Forget());
                break;
            case MultiMatchManager.JoinMode.Code:
                if (waiting)
                    break;
                if (codeInputPanel != null)
                    codeInputPanel.Open();
                else
                    Debug.LogWarning("[MultiGameButton] codeInputPanel 없음 — 메뉴 Tools/Lobby/Add Multi Game Buttons");
                break;
        }
    }
}
