// (2026-12-07 사용자) 룬 선택 창 대기 블록 (RuneTutorial): 화면 블록을 풀고 플레이어가 직접 고르길 기다림
// waitFor = PickRune → 룬 카드를 골라 칸 선택 단계가 되면 다음 / PickTile → 칸을 골라 룬을 새기면 다음 (SelectRuneCanvas.PickCount)
// (칸 선택을 취소해 룬 카드 화면으로 돌아가도 PickTile은 계속 기다림)
public class WaitRuneSelectTutorialStep : TutorialStep
{
    public enum WaitFor { PickRune, PickTile }
    public WaitFor waitFor = WaitFor.PickRune;

    int startPickCount;

    protected override void OnEnter()
    {
        startPickCount = SelectRuneCanvas.PickCount;
        SetBlock(false);
        if (IsDone())
            Complete();
    }

    void Update()
    {
        if (IsActive && IsDone())
            Complete();
    }

    bool IsDone()
    {
        SelectRuneCanvas canvas = SelectRuneCanvas.Instance;
        bool open = canvas != null && canvas.gameObject.activeInHierarchy;
        return waitFor == WaitFor.PickRune
            ? !open || canvas.step == SelectRuneStep.SelectTile
            : SelectRuneCanvas.PickCount > startPickCount || !open;
    }

    protected override void OnExit()
    {
        SetBlock(true);
    }
}
