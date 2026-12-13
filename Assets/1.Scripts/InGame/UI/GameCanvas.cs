using UnityEngine;
using TMPro;

public class GameCanvas : MonoBehaviour
{
    public TMP_Text waveText;
    // (2026-12-13) 슬라임 경험치바 = 하단 카드 창(BreaktimePanel/HeroExpBuyPanel) 안 → 싱글/멀티 UI 씬으로 옮겨짐. 여기서 만들지 않음
    //   (이전: 없으면 GameCanvas 맨 위에 생성 → UI 씬보다 먼저 시작해서 경험치바가 하나 더 생겼을 것)

    void Start()
    {

        waveText.text = $"WAVE 1";
        GameEventBus.Subscribe<WaveStartEvent>(OnWaveStartEvent);
    }

    void OnWaveStartEvent(WaveStartEvent e) => SetWaveText(e.waveIdx);

    public void SetWaveText(int waveIdx)
    {
        if (waveText != null)
            waveText.text = $"WAVE {waveIdx + 1}";
    }
}
