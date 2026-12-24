using UnityEngine;
using UnityEngine.UI;

// Start Wave(Next) 버튼 블록 (2026-11-30): 브레이크타임 Next 버튼만 누를 수 있게 포커스 + 손가락 터치 → 눌러서 wave가 시작되면 다음 단계
// 이 단계 동안 Next 확인 팝업(주사위 코인 남음 등)은 띄우지 않음
public class PressNextWaveTutorialStep : TutorialStep
{
    bool focused;

    protected override void OnEnter()
    {
        MinionOfferSystem system = MinionOfferSystem.Instance;
        // (2026-12-24 사용자) SingleGameUI에서 Next 버튼 삭제 → 버튼이 없으면 이 단계에서 바로 wave 시작
        if (GameManager.Instance != null && GameManager.Instance.isBreakTime && (system == null || system.nextButton == null))
        {
            GameManager.Instance.EndBreakTime();
            Complete();
            return;
        }
        if (system == null || system.nextButton == null || GameManager.Instance == null || !GameManager.Instance.isBreakTime)
        {
            Debug.LogError("PressNextWaveTutorialStep 브레이크타임 Next 버튼 없음");
            Complete();
            return;
        }
        system.skipNextWarning = true;
        focused = false;
        GameEventBus.Subscribe<WaveStartEvent>(OnWaveStart);
        SetBlock(false); // 포커스가 버튼 밖 터치를 막음
    }

    // Next 버튼은 MinionOfferSystem.Update가 켜므로 켜진 뒤에 포커스
    void Update()
    {
        if (!IsActive || Canvas == null)
            return;
        Button next = MinionOfferSystem.Instance != null ? MinionOfferSystem.Instance.nextButton : null;
        bool visible = next != null && next.gameObject.activeInHierarchy;
        if (visible && !focused)
        {
            focused = true;
            Canvas.ShowFocus(next.transform);
            Canvas.PlayFingerTap(next.transform);
        }
        else if (!visible && focused)
        {
            focused = false;
            Canvas.HideFinger();
        }
    }

    void OnWaveStart(WaveStartEvent e) => Complete();

    protected override void OnExit()
    {
        GameEventBus.Unsubscribe<WaveStartEvent>(OnWaveStart);
        if (MinionOfferSystem.Instance != null)
            MinionOfferSystem.Instance.skipNextWarning = false;
        SetBlock(true);
        if (Canvas != null)
        {
            Canvas.HideFinger();
            Canvas.HideFocus();
        }
    }
}
