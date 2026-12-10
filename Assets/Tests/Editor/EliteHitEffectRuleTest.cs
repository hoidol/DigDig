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

    // (2026-11-30) 가디언 방패 돌진 속도: 끄는 적마다 ×0.9, 엘리트 닿음 ×0.4, 보스 닿음 ×0.1
    [Test]
    public void GuardianChargeSpeed()
    {
        var go = new UnityEngine.GameObject("t");
        var orc = go.AddComponent<OrcGuardianHero>();
        Assert.AreEqual(1f, orc.GetChargeSpeedMul(0, false, false), 1e-4f);
        Assert.AreEqual(0.81f, orc.GetChargeSpeedMul(2, false, false), 1e-4f);
        Assert.AreEqual(0.4f, orc.GetChargeSpeedMul(0, true, false), 1e-4f);
        Assert.AreEqual(0.1f, orc.GetChargeSpeedMul(0, false, true), 1e-4f);
        UnityEngine.Object.DestroyImmediate(go);
    }
}
