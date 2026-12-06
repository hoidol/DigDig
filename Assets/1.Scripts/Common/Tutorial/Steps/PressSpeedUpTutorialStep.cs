using System.Collections;
using UnityEngine;

// (2026-12-06 사용자) 배속 버튼 블록: 숨겨 둔 배속 버튼(SpeedUpButton)을 켜고 게임 시간을 멈춘 채(timeScale 0) 누를 때까지 기다림
// 포커스(버튼만 밝게·다른 곳 터치 막음)는 계속, 안내(손가락·화면 위 안내 창)는 uiShowTime(2초)만 보였다가 숨김
//   → 손가락이 배속 글씨(SpeedText)를 가려서. 누를 때마다 다시 2초 보임
// 배속이 targetSpeed(2배) 이상이 되면 다음 단계 (기본 배속 표 1 → 1.5 → 2 = 두 번 누름. 첫 번째 누름부터 게임이 다시 흐름)
public class PressSpeedUpTutorialStep : TutorialStep
{
    public float targetSpeed = 2f;
    [Tooltip("안내(손가락·안내 창)가 보이는 시간 (실제 초). 누를 때마다 다시 이만큼")]
    public float uiShowTime = 2f;

    SpeedUpButton button;
    float lastSpeed;
    float uiTimer;
    bool uiVisible;

    protected override void OnEnter()
    {
        button = FindObjectOfType<SpeedUpButton>(true);
        if (button == null)
        {
            Debug.LogError("PressSpeedUpTutorialStep 배속 버튼(SpeedUpButton) 없음");
            Complete();
            return;
        }
        button.gameObject.SetActive(true); // 튜토리얼 hideObjectNames로 숨겨 둔 버튼을 이 시점부터 보이게 (끝날 때 다시 끄지 않음)
        SetBlock(false); // 포커스가 버튼 밖 터치를 막음
        if (Canvas != null)
            Canvas.ShowFocus(button.transform);
        StartCoroutine(CoPause());
    }

    // 버튼이 처음 켜지면 Start에서 배속 1로 되돌리므로 한 프레임 뒤에 멈춤
    IEnumerator CoPause()
    {
        yield return null;
        HitStop.Cancel();
        lastSpeed = button.CurrentSpeed;
        if (lastSpeed < targetSpeed - 0.001f)
            Time.timeScale = 0f;
        ShowGuide();
    }

    void ShowGuide()
    {
        uiTimer = uiShowTime;
        uiVisible = true;
        if (Canvas == null)
            return;
        Canvas.PlayFingerTap(button.transform);
        if (!string.IsNullOrEmpty(hint))
            Canvas.ShowHint(DialogueTutorialStep.GetText(hint));
    }

    void HideGuide()
    {
        uiVisible = false;
        if (Canvas == null)
            return;
        Canvas.HideFinger();
        Canvas.HideHint();
    }

    void Update()
    {
        if (!IsActive || button == null)
            return;
        if (uiVisible)
        {
            uiTimer -= Time.unscaledDeltaTime;
            if (uiTimer <= 0f)
                HideGuide();
        }
        float speed = button.CurrentSpeed;
        if (Mathf.Abs(speed - lastSpeed) < 0.001f)
            return;
        lastSpeed = speed;
        if (speed >= targetSpeed - 0.001f)
        {
            Complete();
            return;
        }
        ShowGuide(); // 눌렀지만 아직 목표 배속 전 → 다시 2초 안내
    }

    protected override void OnExit()
    {
        StopAllCoroutines();
        SetBlock(true);
        if (Canvas != null)
        {
            Canvas.HideFinger();
            Canvas.HideFocus();
        }
        if (button != null && Time.timeScale == 0f)
            Time.timeScale = Mathf.Max(1f, button.CurrentSpeed); // 중간에 끝나도 멈춘 채로 두지 않음
    }
}
