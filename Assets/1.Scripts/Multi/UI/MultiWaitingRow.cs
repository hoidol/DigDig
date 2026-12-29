using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-29 사용자) 멀티 대기실 참가자 줄 하나 (MultiWaitingPanel이 씬의 템플릿을 복사, 방 인원 8칸)
// - 사람: 닉네임 · 방장 표시 · 나 표시(바탕 색) / 봇: 닉네임 [AI] / 빈자리: emptyObject("빈자리")
// - 닉네임을 누르면 신고·숨기기 창(UserSafetyCanvas) — 나·봇은 안 열림
// - 빠른 채팅 말풍선(chatBubble) = 그 사람이 보낸 말 (MultiChat)
public class MultiWaitingRow : MonoBehaviour
{
    public GameObject filledObject;   // 사람·봇이 있을 때 켜짐 (닉네임·표시들)
    public GameObject emptyObject;    // 빈자리일 때 켜짐
    public TMP_Text nicknameText;
    public Button nicknameButton;     // 신고·숨기기 (선택)
    public GameObject hostMark;       // 방장 (선택)
    public GameObject meMark;         // 나 (선택, 바탕 강조 등)
    public MultiChatBubble chatBubble;

    public string Uid { get; private set; }
    string nickname;
    bool canReport;
    Action<string, string> onReport;

    void Awake()
    {
        if (nicknameButton != null)
            nicknameButton.onClick.AddListener(() =>
            {
                if (canReport)
                    onReport?.Invoke(Uid, nickname);
            });
    }

    public void SetEmpty()
    {
        Uid = null;
        canReport = false;
        if (filledObject != null) filledObject.SetActive(false);
        if (emptyObject != null) emptyObject.SetActive(true);
        if (chatBubble != null) chatBubble.Hide();
    }

    public void Set(MultiPlayerState p, bool isMe, bool isHost, Action<string, string> report)
    {
        if (Uid != p.uid && chatBubble != null)
            chatBubble.Hide(); // 자리 주인이 바뀌면 지난 말풍선 지움
        Uid = p.uid;
        nickname = p.nickname;
        onReport = report;
        canReport = !isMe && !p.ai;
        if (filledObject != null) filledObject.SetActive(true);
        if (emptyObject != null) emptyObject.SetActive(false);
        if (nicknameText != null)
        {
            nicknameText.text = MultiGame.DisplayName(p);
            nicknameText.raycastTarget = canReport;
        }
        if (hostMark != null) hostMark.SetActive(isHost);
        if (meMark != null) meMark.SetActive(isMe);
    }
}
