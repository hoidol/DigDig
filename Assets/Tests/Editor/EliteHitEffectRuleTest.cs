using NUnit.Framework;

// (2026-11-30) 정예 버프 "공격 시 확률" (가디언 쉴드 슬로우 · 제일검 출혈)
public class EliteHitEffectRuleTest
{
    [Test]
    public void StatType_Numbers_MatchPrefabs()
    {
        // 용사 프리팹 eliteBuffs에 번호로 저장됨 → 번호가 바뀌면 프리팹 값이 다른 스탯을 가리킴
        Assert.AreEqual(17, (int)StatType.SlowOnHitChance);
        Assert.AreEqual(18, (int)StatType.BleedOnHitChance);
    }

    // (2026-12-10) 출혈 간격 0.5초 → 1초: 초당 피해 = 올림(레벨/2) × 2 (총 피해 유지)
    [TestCase(1, 2f)]
    [TestCase(2, 2f)]
    [TestCase(3, 4f)]
    [TestCase(12, 12f)]
    public void BleedDamage_IsCeilHalfHeroLevel(int heroLevel, float expected)
    {
        Assert.AreEqual(expected, BleedEffect.GetDamage(heroLevel));
    }

    // (2026-12-12 사용자) 가디언 방패 돌진 속도 = 빼는 방식: 1 - 끄는 수 × 9% - 엘리트 40% - 보스 70%, 음수 = 뒤로 밀림
    [Test]
    public void GuardianChargeSpeed()
    {
        Assert.AreEqual(1f, OrcGuardianHero.ChargeSpeedMul(0, false, false, 0.09f, 0.4f, 0.7f), 1e-4f);
        Assert.AreEqual(0.82f, OrcGuardianHero.ChargeSpeedMul(2, false, false, 0.09f, 0.4f, 0.7f), 1e-4f);
        Assert.AreEqual(0.6f, OrcGuardianHero.ChargeSpeedMul(0, true, false, 0.09f, 0.4f, 0.7f), 1e-4f);
        Assert.AreEqual(0.3f, OrcGuardianHero.ChargeSpeedMul(0, false, true, 0.09f, 0.4f, 0.7f), 1e-4f);
        Assert.AreEqual(-0.08f, OrcGuardianHero.ChargeSpeedMul(12, false, false, 0.09f, 0.4f, 0.7f), 1e-4f);
    }
}
