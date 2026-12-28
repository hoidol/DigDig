using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-28 사용자) 숨긴 유저 한 줄 (UserSafetyCanvas 관리 화면이 템플릿을 복사): 닉네임 · [해제]
public class UserSafetyRow : MonoBehaviour
{
    public TMP_Text nicknameText;
    public Button unhideButton;

    string uid, nickname;
    Action<string, string> onUnhide;

    void Awake()
    {
        if (unhideButton != null)
            unhideButton.onClick.AddListener(() => onUnhide?.Invoke(uid, nickname));
    }

    public void Set(string uid, string nickname, Action<string, string> unhide)
    {
        this.uid = uid;
        this.nickname = nickname;
        onUnhide = unhide;
        if (nicknameText != null)
            nicknameText.text = string.IsNullOrEmpty(nickname) ? uid : nickname;
    }
}
