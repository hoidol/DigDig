using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class SpeedUpButton : ButtonUI
{
    public float[] speeds = {1,1.5f,2f};
    public float[] speedUpSpeeds = {1,1.5f,2f,3f,5f}; // GameSpeedUp 상품 구매 시
    public TMP_Text speedText;
    int speedIndex = 0;
    public float CurrentSpeed => speeds != null && speeds.Length > 0 ? speeds[speedIndex] : 1f; // (2026-12-06) 튜토리얼 배속 단계가 확인
    void Start()
    {
        // (2026-12-13 사용자) 멀티 = 배속 버튼 숨김, (2026-12-17 사용자) 속도는 MULTI_TIME_SCALE(1.5배) 고정
        if (MultiGame.IsActive)
        {
            Time.timeScale = MultiGame.MULTI_TIME_SCALE;
            gameObject.SetActive(false);
            return;
        }
        if (UserDataManager.Instance.IsGameSpeedUp)
            speeds = speedUpSpeeds;
        SetSpeed(0);
    }

    void SetSpeed(int idx)
    {
        speedIndex = idx  % speeds.Length;

        Time.timeScale = speeds[speedIndex];
        speedText.text = $"X{speeds[speedIndex]}";
    }

    public override void OnClickedBtn()
    {        
        SetSpeed(speedIndex+1);
    }
    
}