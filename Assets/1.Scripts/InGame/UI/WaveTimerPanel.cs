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
    [Header("(2026-12-20 사용자) wave 종류 아이콘 (2.Sprites/Icons)")]
    public Image icon; // 타이머 옆 아이콘 (Tools/InGame/Set Wave Timer Icons 로 연결)
    public Sprite normalIcon; // 일반 wave = UI_Play_Skull_01
    public Sprite eliteIcon; // 엘리트 wave = UI_Play_Skull_04
    [Tooltip("보스 wave 아이콘. 비우면 엘리트 아이콘")] public Sprite bossIcon;

    void Start()
    {
        GameEventBus.Subscribe<WaveStartEvent>(OnWaveStartEvent);

        TimeObject.SetActive(false);
    }

    GameObject TimeObject => timeRoot != null ? timeRoot : timeText.gameObject;

    void OnWaveStartEvent(WaveStartEvent e)
    {
        // (2026-11-24) 카드 소환 모드는 wave 시간 제한이 없어 남은 시간을 보여 주지 않음
        // (2026-12-24 사용자) 싱글 연속 진행 = 90초 제한 → 남은 시간 표시 (마지막 wave 보스는 제한 없음 → 숨김)
        bool show = !GameSetting.USE_WAVE_MINION_OFFER || (WaveFlow.IsSingleContinuous && !GameManager.IsLastWave(e.waveIdx));
        TimeObject.SetActive(show);
        if (!show)
            return;
        SetIcon(e.waveType);
    }

    void SetIcon(WaveType type)
    {
        if (icon == null)
            return;
        Sprite s = type == WaveType.Battle ? normalIcon
            : type == WaveType.Boss && bossIcon != null ? bossIcon
            : eliteIcon;
        if (s != null)
            icon.sprite = s;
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
