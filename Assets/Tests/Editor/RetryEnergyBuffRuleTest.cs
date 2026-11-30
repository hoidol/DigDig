using NUnit.Framework;

// (2026-11-30) 지난 판 실패 → 광고 보면 이번 판 용사 에너지 최대 6 (RetryEnergyBuff)
public class RetryEnergyBuffRuleTest
{
    [TearDown]
    public void Cleanup() => RetryEnergyBuff.ClearRecordForTest();

    [Test]
    public void RecordResult_FailOnly()
    {
        RetryEnergyBuff.ClearRecordForTest();
        Assert.IsFalse(RetryEnergyBuff.LastGameFailed);
        RetryEnergyBuff.RecordResult(false);
        Assert.IsTrue(RetryEnergyBuff.LastGameFailed, "실패하면 기록");
        RetryEnergyBuff.RecordResult(true);
        Assert.IsFalse(RetryEnergyBuff.LastGameFailed, "클리어하면 지움");
    }

    [Test]
    public void ApplyMax()
    {
        RetryEnergyBuff.ClearRecordForTest();
        Assert.AreEqual(2, RetryEnergyBuff.ApplyMax(2), "버프 없으면 그대로");
        RetryEnergyBuff.Activate();
        Assert.AreEqual(RetryEnergyBuff.ENERGY_MAX, RetryEnergyBuff.ApplyMax(2));
        Assert.AreEqual(6, RetryEnergyBuff.ApplyMax(5));
        Assert.AreEqual(0, RetryEnergyBuff.ApplyMax(0), "스킬 해방 전(0)은 그대로");
    }
}
