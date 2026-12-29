using System.Linq;
using NUnit.Framework;

// (2026-11-24) 슬라임 레벨 스탯: 유저 레벨 1당 1포인트, (2026-12-23) 9칸·칸마다 최대 5, 스탯 계산 (씬 없이)
public class SlimeLevelStatRuleTest
{
    [Test]
    public void TotalPoints_OnePerLevel()
    {
        Assert.AreEqual(0, UserSlimeManager.GetTotalPoints(0));
        Assert.AreEqual(5, UserSlimeManager.GetTotalPoints(5));
        Assert.AreEqual(30, UserSlimeManager.GetTotalPoints(30));
    }

    // (2026-12-23 사용자) 포인트는 공용, 칸마다 최대 5
    [Test]
    public void CanAddPoint_Order()
    {
        Assert.AreEqual(SlimeStatPointResult.Locked, UserSlimeManager.CanAddPoint(0, 1, 0, 5, 0), "Lv.0 = 잠김");
        Assert.AreEqual(SlimeStatPointResult.Success, UserSlimeManager.CanAddPoint(1, 1, 0, 5, 0), "Lv.1 = 1포인트");
        Assert.AreEqual(SlimeStatPointResult.NoPoint, UserSlimeManager.CanAddPoint(3, 1, 0, 5, 3), "Lv.3 = 다른 칸에 3포인트 썼으면 없음");
        Assert.AreEqual(SlimeStatPointResult.OptionFull, UserSlimeManager.CanAddPoint(30, 1, 5, 5, 5), "칸 최대 5");
        Assert.AreEqual(SlimeStatPointResult.Success, UserSlimeManager.CanAddPoint(30, 1, 4, 5, 20));
    }

    [Test]
    public void CalcStat_AddAndPercent()
    {
        Assert.AreEqual(17f, UserSlimeManager.CalcStat(15f, 2f, 0f), 0.0001f, "공격력 +1 × 2");
        Assert.AreEqual(65f * 1.04f, UserSlimeManager.CalcStat(65f, 0f, 4f), 0.0001f, "공속 +2% × 2 = 기본 × 1.04");
    }

    [Test]
    public void Setting_Valid()
    {
        var table = UnityEngine.ScriptableObject.CreateInstance<TranslateDataTable>();
        table.LoadData();
        var keys = new System.Collections.Generic.HashSet<string>(table.rows.Select(r => r.key));
        UnityEngine.Object.DestroyImmediate(table);

        var tiers = SlimeLevelStatSetting.Tiers;
        Assert.AreEqual(3, tiers.Length, "3줄");
        for (int i = 0; i < tiers.Length; i++)
        {
            Assert.AreEqual(1, tiers[i].unlockLevel, $"{i}번 묶음 Lv.1부터");
            Assert.AreEqual(LevelStatContainer.SLOTS_PER_TIER, tiers[i].options.Length, $"{i}번 묶음 3칸");
            foreach (var o in tiers[i].options)
            {
                // (2026-12-29) 칸마다 최대 = 기본 5, 칸별로 더 낮게 조정 가능 (설정 에셋에서 일부 칸 3·2)
                Assert.That(o.maxPoints, Is.InRange(1, SlimeLevelStatSetting.DEFAULT_MAX_POINTS), "칸마다 최대 1~5");
                if (o.kind == SlimeLevelStatSetting.OptionKind.Ability)
                {
                    Assert.IsTrue(keys.Contains($"HeroUpgrade.{o.ability}"), $"HeroUpgrade.{o.ability} 번역 없음");
                    Assert.IsTrue(keys.Contains($"HeroUpgrade.{o.ability}.Desc"), $"HeroUpgrade.{o.ability}.Desc 번역 없음");
                }
                else
                    Assert.IsTrue(keys.Contains($"{o.statType}_title"), $"{o.statType}_title 번역 없음");
                Assert.Greater(o.ValueAt(1), 0f, $"{i}번 묶음 1포인트 값");
            }
        }
        var first = tiers[0];
        Assert.AreEqual("+1%", first.options.First(o => o.statType == StatType.AttackPower).GetValueText(1));
        Assert.AreEqual("+2%", first.options.First(o => o.statType == StatType.AttackPower).GetValueText(2));
        Assert.AreEqual("+2%", first.options.First(o => o.statType == StatType.AttackSpeed).GetValueText(1));
        Assert.AreEqual("+15", first.options.First(o => o.statType == StatType.AttackRange).GetValueText(1));
        Assert.AreEqual("+30", first.options.First(o => o.statType == StatType.AttackRange).GetValueText(2));
    }

    // (2026-12-23 사용자) 9칸 구성
    [Test]
    public void Tiers_NineOptions()
    {
        var tiers = SlimeLevelStatSetting.Tiers;
        CollectionAssert.AreEqual(new[] { StatType.AttackPower, StatType.AttackSpeed, StatType.AttackRange }, tiers[0].options.Select(o => o.statType), "1줄 = 용사");
        CollectionAssert.AreEqual(new[] { HeroUpgradeAbility.EliteMinionAttack, HeroUpgradeAbility.EliteMinionAttackSpeed, HeroUpgradeAbility.HeroSkillCharge },
            tiers[1].options.Select(o => o.ability), "2줄 = 정예병");
        Assert.AreEqual(StatType.CritChance, tiers[2].options[0].statType);
        Assert.AreEqual(StatType.MaxHp, tiers[2].options[1].statType);
        Assert.AreEqual(HeroUpgradeAbility.FreeReroll, tiers[2].options[2].ability);
    }

    [Test]
    public void ValueAt_PerPointTable()
    {
        var dice = SlimeLevelStatSetting.StatOption.Ability(HeroUpgradeAbility.EliteBossDiceChance, 1f, "%", 5, 6, 7, 8, 9);
        Assert.AreEqual(0f, dice.ValueAt(0));
        Assert.AreEqual(5f, dice.ValueAt(1));
        Assert.AreEqual(9f, dice.ValueAt(5));
        Assert.AreEqual(9f, dice.ValueAt(7), "표보다 많으면 마지막 값");
        var reroll = SlimeLevelStatSetting.StatOption.Ability(HeroUpgradeAbility.BreakRerollChance, 1f, "%", 3, 4, 5, 6, 7);
        Assert.AreEqual(3f, reroll.ValueAt(1));
        Assert.AreEqual(7f, reroll.ValueAt(5));
        var linear = SlimeLevelStatSetting.StatOption.Ability(HeroUpgradeAbility.FirstOfferLv2Chance, 15f, "%");
        Assert.AreEqual(75f, linear.ValueAt(5), "선형 = 포인트 × 값");
        Assert.AreEqual("+75%", linear.GetValueText(5));
    }

    [Test]
    public void Conditions_FormAndType()
    {
        var forms = new System.Collections.Generic.List<MinionTag> { MinionTag.Shooter, MinionTag.Zone, MinionTag.Orbit, MinionTag.Support, MinionTag.Special | MinionTag.Chance };
        Assert.IsTrue(HeroUpgradeSystem.IsFormVariety(forms));
        forms[4] = MinionTag.Shooter;
        Assert.IsFalse(HeroUpgradeSystem.IsFormVariety(forms), "형태 겹침");
        Assert.IsTrue(HeroUpgradeSystem.IsPureType(Enumerable.Repeat(AttackType.Magic, 5).ToList()));
        Assert.IsFalse(HeroUpgradeSystem.IsPureType(new System.Collections.Generic.List<AttackType> { AttackType.Magic, AttackType.Magic, AttackType.Magic, AttackType.Magic, AttackType.Physic }));
        Assert.IsTrue(HeroUpgradeSystem.Roll(5f, 0.04f));
        Assert.IsFalse(HeroUpgradeSystem.Roll(5f, 0.05f));
        Assert.IsFalse(HeroUpgradeSystem.Roll(0f, 0f), "0%는 항상 실패");
        Assert.AreEqual(0.55f, HeroUpgradeSystem.ApplyResistEase(0.5f, 5f), 0.0001f, "내성 +5%p");
        Assert.AreEqual(1f, HeroUpgradeSystem.ApplyResistEase(0.9f, 25f), 0.0001f, "최대 100%");
        Assert.AreEqual(1.5f, HeroUpgradeSystem.ApplyResistEase(1.5f, 25f), 0.0001f, "약점엔 적용 안 함");
    }

    [Test]
    public void Weakness_OnlyAboveOne()
    {
        HeroUpgradeSystem.End();
        Assert.AreEqual(1.5f, HeroUpgradeSystem.ApplyWeakness(1.5f), 0.0001f, "조건이 안 되면 그대로");
    }
}
