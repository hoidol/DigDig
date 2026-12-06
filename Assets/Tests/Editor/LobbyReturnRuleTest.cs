using NUnit.Framework;

// 로비 보스 처치 연출: 처음 처치한 보스 판정 (LobbyReturnController). (2026-12-05) 보스 = wave 50 하나
public class LobbyReturnRuleTest
{
    [Test]
    public void DefeatedBossCount()
    {
        Assert.AreEqual(0, LobbyReturnController.GetDefeatedBossCount(0, false));
        Assert.AreEqual(0, LobbyReturnController.GetDefeatedBossCount(25, false)); // wave 25 = 엘리트
        Assert.AreEqual(0, LobbyReturnController.GetDefeatedBossCount(49, false)); // wave 50 보스 진행 중
        Assert.AreEqual(1, LobbyReturnController.GetDefeatedBossCount(49, true));  // 클리어
    }

    [Test]
    public void NextBossWave()
    {
        Assert.AreEqual(50, LobbyReturnController.GetNextBossWave(0));
        Assert.AreEqual(0, LobbyReturnController.GetNextBossWave(1)); // 다 잡음
    }

    [Test]
    public void NewlyDefeatedBossWave()
    {
        Assert.AreEqual(0, LobbyReturnController.GetNewlyDefeatedBossWave(0, 30, false));   // 25(엘리트)를 넘어도 보스 아님
        Assert.AreEqual(50, LobbyReturnController.GetNewlyDefeatedBossWave(0, 49, true));   // 마지막 보스(클리어)
        Assert.AreEqual(0, LobbyReturnController.GetNewlyDefeatedBossWave(1, 49, true));    // 이미 잡음
        Assert.AreEqual(0, LobbyReturnController.GetNewlyDefeatedBossWave(0, 49, false));   // 보스 wave에서 사망
    }

    // NextBoss 글씨 = 최종 보스면 Clear / 평소 보스 = 다음 보스, 다 잡았으면 최종 보스
    [Test]
    public void WaveLabels()
    {
        Assert.AreEqual("Wave 50", LobbyReturnController.GetWaveLabel(50));
        Assert.AreEqual("Clear", LobbyReturnController.GetNextWaveLabel(50));
        Assert.AreEqual(50, LobbyReturnController.GetDisplayBossWave(0));
        Assert.AreEqual(50, LobbyReturnController.GetDisplayBossWave(50));
    }
}
