using TMPro;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-29 사용자) 운영자 자유 채팅 입력 칸 (MultiChat.SendText → 받는 쪽은 운영자 uid일 때만 말풍선)
// 운영자 빌드(정의 기호 ADMIN_CHAT, ADMIN_CHAT=1 Tools/build-release.sh …)이면서 내 uid가 운영자일 때만 보임. 스토어 빌드에선 항상 꺼짐
// 씬: 채팅 메뉴(MultiWaitingPanel·MultiPlayersPanel의 chatMenu) 안 — 메뉴 Tools/Multi/Add Admin Chat Input (운영자 도구라 번역 key 없음)
public class MultiAdminChatInput : MonoBehaviour
{
    public TMP_InputField input;
    public Button sendButton;

    void Awake()
    {
        if (input != null)
            input.characterLimit = MultiChat.ADMIN_TEXT_MAX;
        if (sendButton != null)
            sendButton.onClick.AddListener(OnClickedSend);
        if (input != null)
            input.onSubmit.AddListener(_ => OnClickedSend());
    }

    void OnEnable()
    {
#if ADMIN_CHAT
        if (!MultiChat.IsMeAdmin)
            gameObject.SetActive(false);
#else
        gameObject.SetActive(false);
#endif
    }

    void OnClickedSend()
    {
        if (input == null || string.IsNullOrWhiteSpace(input.text))
            return;
        if (MultiChat.SendText(input.text))
            input.text = "";
        else
            Debug.LogWarning("[MultiAdminChatInput] 못 보냄 (쿨다운·방 밖·운영자 아님)");
    }
}
