// (2026-12-07 사용자) wave 시작 대기 블록: 안내 없이 플레이어가 Start를 눌러 wave가 시작되면 다음 단계
// 기다리는 동안 화면 블록을 풀어 둠 (카드 배치·레벨업 등 자유롭게). 이미 wave 중이면 바로 다음 단계
public class WaitWaveStartTutorialStep : TutorialStep
{
    protected override void OnEnter()
    {
        GameManager gm = GameManager.Instance;
        if (gm != null && !gm.isBreakTime)
        {
            Complete();
            return;
        }
        SetBlock(false);
        GameEventBus.Subscribe<WaveStartEvent>(OnWaveStart);
    }

    void OnWaveStart(WaveStartEvent e) => Complete();

    protected override void OnExit()
    {
        GameEventBus.Unsubscribe<WaveStartEvent>(OnWaveStart);
        SetBlock(true);
    }
}
