using System.Collections;
using UnityEngine;

// 브레이크타임 대기 블록 (2026-11-30): wave를 치르고 다음 브레이크타임(nextWaveIdx >= minNextWaveIdx)이 시작되면 다음 단계
// 기다리는 동안 화면 블록을 풀어 둠 (전투 중 조작·실패 화면·부활 가능). 카드 지급이 끝난 다음 프레임에 넘어감
public class WaitBreakTimeTutorialStep : TutorialStep
{
    [Header("이 wave(0부터) 이상의 브레이크타임을 기다림. 1 = wave 1을 치른 뒤 wave 2 브레이크타임")]
    public int minNextWaveIdx = 1;

    protected override void OnEnter()
    {
        GameManager gm = GameManager.Instance;
        if (gm != null && gm.isBreakTime && gm.breakTimeNextWaveIdx >= minNextWaveIdx)
        {
            Complete();
            return;
        }
        SetBlock(false);
        GameEventBus.Subscribe<BreakTimeStartEvent>(OnBreakTimeStart);
    }

    void OnBreakTimeStart(BreakTimeStartEvent e)
    {
        if (e.nextWaveIdx >= minNextWaveIdx)
            StartCoroutine(CoComplete());
    }

    IEnumerator CoComplete()
    {
        yield return null; // 카드·주사위 코인 지급(MinionOfferSystem.OnBreakTimeStart) 뒤
        Complete();
    }

    protected override void OnExit()
    {
        StopAllCoroutines();
        GameEventBus.Unsubscribe<BreakTimeStartEvent>(OnBreakTimeStart);
        SetBlock(true);
    }
}
