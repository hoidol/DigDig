using UnityEngine;

// (2026-12-06 사용자) 포커스 안내 블록: 씬 오브젝트(이름 또는 경로) 하나만 밝게 보여 주고 (글씨는 hint = 화면 위 안내 창)
// minShowTime 뒤 화면 아무 곳이나 누르면 다음 단계. 예) 주사위 코인 위치 보여 주기
public class FocusTutorialStep : TutorialStep
{
    [Header("밝게 보여 줄 씬 오브젝트 이름 또는 경로")]
    public string targetName = "DiceCoinPanel";
    [Range(0f, 1f)] public float dimMul = 1f;
    [Tooltip("이 시간(실제 초)이 지나야 눌러서 넘길 수 있음 (잘못 눌러 바로 넘어가지 않게)")]
    public float minShowTime = 0.8f;
    [Tooltip("(2026-12-11) 같이 밝게 보여 줄 두 번째 오브젝트 이름 또는 경로 (비우면 없음)")]
    public string extraTargetName;
    [Tooltip("(2026-12-11) 켜면 밝은 곳도 누를 수 없음 (보여 주기만, 예: 스킬 버튼을 눌러 스킬이 나가지 않게)")]
    public bool blockTouch;

    float shownTime;

    protected override void OnEnter()
    {
        GameObject target = TutorialSceneFinder.Find(targetName);
        if (target == null || Canvas == null)
        {
            Debug.LogError($"FocusTutorialStep 대상 없음 ({targetName})");
            Complete();
            return;
        }
        shownTime = 0f;
        SetBlock(blockTouch); // 끄면 포커스가 대상 밖 터치를 막음
        GameObject extra = string.IsNullOrEmpty(extraTargetName) ? null : TutorialSceneFinder.Find(extraTargetName);
        Canvas.ShowFocus(target.transform, dimMul, extra != null ? extra.transform : null);
    }

    void Update()
    {
        if (!IsActive)
            return;
        shownTime += Time.unscaledDeltaTime;
        if (shownTime >= minShowTime && Input.GetMouseButtonDown(0))
            Complete();
    }

    protected override void OnExit()
    {
        SetBlock(true);
        if (Canvas != null)
            Canvas.HideFocus();
    }
}
