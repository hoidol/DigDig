using System;

// (2026-12-13 사용자) 멀티 전용 미션: 방에서 가장 먼저 엘리트·보스를 처치 → 주사위 코인 +1 (한 명만, 다른 유저는 못 받음)
// 처치 순간 서버에 차지(IMultiBackend.ClaimAsync "firstElite")를 요청 → 내가 차지 = 완료, 다른 유저가 먼저 차지 = 실패
// 상태는 InGameMissionSystem이 MissionContext.multiFirstElite에 채움 (멀티에서만 미션 목록에 추가)
[Serializable]
public class MultiFirstEliteKillMission : Mission
{
    public const string CLAIM_KEY = "firstElite";

    public override string TitleKey => "Mission_MultiFirstElite";

    public override bool IsComplete(MissionContext ctx) => ctx.multiFirstElite == MissionContext.ClaimState.Mine;
    public override bool IsFailed(MissionContext ctx) => ctx.multiFirstElite == MissionContext.ClaimState.Other;
}
