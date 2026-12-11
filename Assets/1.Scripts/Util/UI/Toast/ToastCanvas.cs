using System.Collections.Generic;
using UnityEngine;

public class ToastCanvas : MonoSingleton<ToastCanvas>
{
    public ToastPanel toastPanelPrefab;
    public RectTransform initRectTr;

    readonly StackPoolingSystem<ToastPanel> pool = new();
    readonly HashSet<string> showingMessages = new(); // 현재 보여지고 있는 메시지

    void Awake()
    {
        pool.prefab = toastPanelPrefab;
    }

    public static void Toast(string message)
    {
        Instance.ShowToast(message);
    }

    void ShowToast(string message)
    {
        // 같은 메시지가 이미 떠 있으면 생성 안 함
        if (!showingMessages.Add(message))
            return;

        // (2026-12-11 사용자) 토스트 칸이 비면 튜토리얼 다음 단계 소리 (지금 = 같은 소리)
        SoundManager.Play(SoundManager.HasClip(SFXType.Toast) ? SFXType.Toast : SFXType.TutorialNext);
        ToastPanel toastPanel = pool.Get(initRectTr.position, transform);
        toastPanel.Toast(message, OnToastComplete);
    }

    void OnToastComplete(ToastPanel toastPanel)
    {
        showingMessages.Remove(toastPanel.messageText.text);
        pool.Return(toastPanel);
    }
}
