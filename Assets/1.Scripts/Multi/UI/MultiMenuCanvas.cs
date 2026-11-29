using UnityEngine;

// (2026-11-28) 로비 하단 [멀티플레이](MultiButton) → 작은 창: 멀티 플레이 참여 · 방 만들기 · 코드 입력 · 현재 전적
// 모양 = TrainingInfoCanvas 복사 (메뉴 Tools/Lobby/Setup Multi Menu Popup). 버튼 동작은 각 버튼의 MultiGameButton(mode), 전적 = MultiRecordText
// 매칭 대기가 시작되면(대기 창이 화면을 덮음) 이 창은 닫음
public class MultiMenuCanvas : CanvasUI<MultiMenuCanvas>
{
    public MultiCodeInputPanel codeInputPanel; // 코드 입력 창 (이 창 안, 맨 위)
    // (2026-11-28) 사용자 UI: [MULTI PLAY](PlayButton, 빠른 매칭) 안 에너지 소모 글씨 "-5" (= GameSetting.PLAY_COST_ENERGE). 연결 = 메뉴 Tools/Lobby/Connect Multi Menu
    public TMPro.TMP_Text energeCostText;

    void OnEnable()
    {
        if (energeCostText != null)
            energeCostText.text = $"-{GameSetting.PLAY_COST_ENERGE}";
    }

    void Update()
    {
        if (MultiMatchManager.Exists && MultiMatchManager.Instance.IsWaiting)
        {
            if (codeInputPanel != null && codeInputPanel.gameObject.activeSelf)
                codeInputPanel.gameObject.SetActive(false);
            CloseCanvas();
        }
    }
}
