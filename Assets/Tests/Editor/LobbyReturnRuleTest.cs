using NUnit.Framework;

// 로비 보스 처치 연출: 처음 처치한 보스 판정 (LobbyReturnController). (2026-12-05) 보스 = 마지막 wave 하나
// (2026-12-29) 싱글 마지막 wave 50 → 45 (2026-12-23 사용자) 반영: 숫자 대신 GameSetting.LAST_WAVE 기준
public class LobbyReturnRuleTest
{
    static int LAST => GameSetting.LAST_WAVE; // 45
    static int BOSS_IDX => LAST - 1;           // 보스 wave의 waveIdx (44)

    [Test]
    public void DefeatedBossCount()
    {
        Assert.AreEqual(45, LAST);
        Assert.AreEqual(0, LobbyReturnController.GetDefeatedBossCount(0, false));
        Assert.AreEqual(0, LobbyReturnController.GetDefeatedBossCount(25, false));       // wave 25 = 엘리트
        Assert.AreEqual(0, LobbyReturnController.GetDefeatedBossCount(BOSS_IDX, false)); // 보스 진행 중
        Assert.AreEqual(1, LobbyReturnController.GetDefeatedBossCount(BOSS_IDX, true));  // 클리어
    }

    [Test]
    public void NextBossWave()
    {
        Assert.AreEqual(LAST, LobbyReturnController.GetNextBossWave(0));
        Assert.AreEqual(0, LobbyReturnController.GetNextBossWave(1)); // 다 잡음
    }

    [Test]
    public void NewlyDefeatedBossWave()
    {
        Assert.AreEqual(0, LobbyReturnController.GetNewlyDefeatedBossWave(0, 30, false));         // 25(엘리트)를 넘어도 보스 아님
        Assert.AreEqual(LAST, LobbyReturnController.GetNewlyDefeatedBossWave(0, BOSS_IDX, true)); // 마지막 보스(클리어)
        Assert.AreEqual(0, LobbyReturnController.GetNewlyDefeatedBossWave(1, BOSS_IDX, true));    // 이미 잡음
        Assert.AreEqual(0, LobbyReturnController.GetNewlyDefeatedBossWave(0, BOSS_IDX, false));   // 보스 wave에서 사망
    }

    // NextBoss 글씨 = 최종 보스면 Clear / 평소 보스 = 다음 보스, 다 잡았으면 최종 보스
    [Test]
    public void WaveLabels()
    {
        Assert.AreEqual($"Wave {LAST}", LobbyReturnController.GetWaveLabel(LAST));
        Assert.AreEqual("Clear", LobbyReturnController.GetNextWaveLabel(LAST));
        Assert.AreEqual(LAST, LobbyReturnController.GetDisplayBossWave(0));
        Assert.AreEqual(LAST, LobbyReturnController.GetDisplayBossWave(LAST));
    }
}
