using System;
using UnityEngine;

// (2026-12-03) 한 브레이크타임 안에 머지 N번 (예: 4번)
// 머지 = 필드 미니언끼리 합성 + 카드를 같은 미니언 위에 놓아 합성 (MergedMinionEvent). wave 중 머지는 안 셈
// 횟수는 브레이크타임이 시작될 때마다 0부터 (MissionContext.mergeCountThisBreak, InGameMissionSystem이 셈)
[Serializable]
public class MergeInBreakTimeMission : Mission
{
    [Tooltip("한 브레이크타임 안에 필요한 머지 횟수")]
    public int count = 4;

    public override string TitleKey => "Mission_MergeInBreakTime";
    protected override object[] GetTitleArgs() => new object[] { count };

    public override bool IsComplete(MissionContext ctx) => ctx.mergeCountThisBreak >= count;
    public override (int cur, int goal) GetProgress(MissionContext ctx) => (Math.Min(ctx.mergeCountThisBreak, count), count);
}
