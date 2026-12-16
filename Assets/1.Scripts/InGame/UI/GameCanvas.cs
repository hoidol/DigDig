using UnityEngine;
using TMPro;

public class GameCanvas : MonoBehaviour
{
    public TMP_Text waveText;
    // (2026-12-13) 슬라임 경험치바 = 하단 카드 창(BreaktimePanel/HeroExpBuyPanel) 안 → 싱글/멀티 UI 씬으로 옮겨짐. 여기서 만들지 않음
    //   (이전: 없으면 GameCanvas 맨 위에 생성 → UI 씬보다 먼저 시작해서 경험치바가 하나 더 생겼을 것)

    void Start()
    {
        // (2026-12-16 사용자) 웨이브 타이틀: 브레이크타임 = "WAVE N 전투 준비" → wave 시작 = "WAVE N"
        //   GameManager가 먼저 브레이크타임을 시작했을 수 있으니 지금 상태로 맞춤
        GameManager gm = GameManager.Instance;
        if (gm != null && gm.isBreakTime)
            SetPrepareText(gm.breakTimeNextWaveIdx);
        else
            SetWaveText(gm != null ? gm.waveIdx : 0);
        GameEventBus.Subscribe<WaveStartEvent>(OnWaveStartEvent);
        GameEventBus.Subscribe<BreakTimeStartEvent>(OnBreakTimeStartEvent);
    }

    void OnDestroy()
    {
        GameEventBus.Unsubscribe<WaveStartEvent>(OnWaveStartEvent);
        GameEventBus.Unsubscribe<BreakTimeStartEvent>(OnBreakTimeStartEvent);
    }

    void OnWaveStartEvent(WaveStartEvent e) => SetWaveText(e.waveIdx);
    void OnBreakTimeStartEvent(BreakTimeStartEvent e) => SetPrepareText(e.nextWaveIdx);

    public void SetWaveText(int waveIdx)
    {
        if (waveText != null)
            waveText.text = $"WAVE {waveIdx + 1}";
    }

    // 브레이크타임: 다음 wave 전투 준비 중
    public void SetPrepareText(int nextWaveIdx)
    {
        if (waveText != null)
            waveText.text = string.Format(TranslateManager.GetText("Wave_Prepare"), nextWaveIdx + 1);
    }
}
