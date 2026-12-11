using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class WaveTimerPanel : MonoBehaviour
{
    // public GameObject waveObject;
    // public Image waveTimeBar;
    public TMP_Text timeText; // 현재 wave 남은 시간 "분:초"
    public GameObject timeRoot; // (2026-12-11) 타이머 묶음(바탕·아이콘 + timeText). 비우면 timeText만 켜고 끔 (UI Picker 후보 WaveHud)
    // WaveTimer waveTimer;

    void Start()
    {
        GameEventBus.Subscribe<WaveStartEvent>(OnWaveStartEvent);

        TimeObject.SetActive(false);
    }

    GameObject TimeObject => timeRoot != null ? timeRoot : timeText.gameObject;

    void OnWaveStartEvent(WaveStartEvent e)
    {
        // (2026-11-24) 카드 소환 모드는 wave 시간 제한이 없어 남은 시간을 보여 주지 않음
        if (GameSetting.USE_WAVE_MINION_OFFER)
            return;
        TimeObject.SetActive(true);
    }

    int shownSec = -1;

    void Update()
    {
        if (!GameManager.Instance.isPlaying)
            return;
        if (!TimeObject.activeSelf)
            return;

        int remainSec = Mathf.CeilToInt(GameManager.Instance.mainWaveTimer);
        if (shownSec != remainSec)
        {
            shownSec = remainSec;
            timeText.text = $"{remainSec / 60}:{remainSec % 60:00}";
        }
    }
}
