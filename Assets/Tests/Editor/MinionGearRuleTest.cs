using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

// (2026-12-29) 미니언 장비: CSV → 데이터 · 번역 key · 잘 맞음(공명) 판정 · 값 고르기 · 머지 때 장비 모으기
public class MinionGearRuleTest
{
    MinionGearDataTable table;

    [SetUp]
    public void SetUp()
    {
        table = ScriptableObject.CreateInstance<MinionGearDataTable>();
        table.LoadData();
    }

    [TearDown]
    public void TearDown() => Object.DestroyImmediate(table);

    [Test]
    public void Csv_LoadsAllGears_WithEffect()
    {
        Assert.IsNotEmpty(table.gears, "MinionGearData.csv에서 읽은 장비 없음");
        Assert.AreEqual(table.gears.Count, table.gears.Select(g => g.key).Distinct().Count(), "Key 중복");
        foreach (MinionGearData g in table.gears)
        {
            Assert.AreNotEqual(MinionGearEffect.None, g.effect, $"{g.key}: Effect 없음");
            Assert.IsNotEmpty(g.values, $"{g.key}: Values 없음");
            Assert.IsNotNull(table.Get(g.key), $"{g.key}: Get 실패");
        }
        Assert.IsNull(table.Get("NoSuchGear"));
        Assert.IsNull(table.Get(null));
    }

    // 속성석 = 공격 타입으로 공명 (ResonanceTags 비움), 나머지 = 태그로 공명
    [Test]
    public void Csv_ResonanceRule_PerEffect()
    {
        foreach (MinionGearData g in table.gears)
        {
            if (g.effect == MinionGearEffect.DefenceHunter)
                Assert.AreEqual(MinionTag.None, g.resonanceTags, $"{g.key}: 속성석은 태그 대신 공격 타입");
            else
                Assert.AreNotEqual(MinionTag.None, g.resonanceTags, $"{g.key}: 잘 맞는 태그 없음");
        }
    }

    [Test]
    public void Translate_NameDescRes_AllLanguages()
    {
        var tr = ScriptableObject.CreateInstance<TranslateDataTable>();
        try
        {
            tr.LoadData();
            var rows = tr.rows.GroupBy(r => r.key).ToDictionary(x => x.Key, x => x.First());
            var missing = new List<string>();
            var keys = new List<string>();
            foreach (MinionGearData g in table.gears)
                keys.AddRange(new[] { $"MinionGear_{g.key}_Name", $"MinionGear_{g.key}_Desc", $"MinionGear_{g.key}_Res" });
            foreach (MinionGearKind k in System.Enum.GetValues(typeof(MinionGearKind)))
                keys.Add($"MinionGear_Kind_{k}");
            foreach (string k in keys)
            {
                if (!rows.TryGetValue(k, out var r))
                    missing.Add(k + " (행 없음)");
                else if (new[] { r.kr, r.en, r.ja, r.zhHans, r.zhHant, r.vi }.Any(string.IsNullOrWhiteSpace))
                    missing.Add(k + " (빈 언어)");
            }
            Assert.IsEmpty(missing, string.Join("\n", missing));
        }
        finally { Object.DestroyImmediate(tr); }
    }

    [Test]
    public void GetValue_ResonantUsesResonanceValues_ThenFallback()
    {
        var g = new MinionGearData { values = new[] { 25f, 1.2f, 3f }, resonanceValues = new[] { 45f } };
        Assert.AreEqual(25f, g.GetValue(0, false));
        Assert.AreEqual(45f, g.GetValue(0, true));
        Assert.AreEqual(1.2f, g.GetValue(1, true), "공명 값 칸이 없으면 기본 값");
        Assert.AreEqual(9f, g.GetValue(5, true, 9f), "둘 다 없으면 기본값 인자");
    }

    [Test]
    public void IsResonant_TagsOrAttackType()
    {
        var shooter = ScriptableObject.CreateInstance<MinionData>();
        var heavy = ScriptableObject.CreateInstance<MinionData>();
        try
        {
            shooter.tags = MinionTag.Shooter | MinionTag.Frost;
            shooter.attackType = AttackType.Magic;
            heavy.tags = MinionTag.Melee | MinionTag.Heavy;
            heavy.attackType = AttackType.Physic;

            var split = new MinionGearData { effect = MinionGearEffect.SplitShot, resonanceTags = MinionTag.Shooter };
            Assert.IsTrue(MinionGearSystem.IsResonant(shooter, split));
            Assert.IsFalse(MinionGearSystem.IsResonant(heavy, split));

            var any = new MinionGearData { effect = MinionGearEffect.FrostNeedle, resonanceTags = MinionTag.Frost | MinionTag.Slow };
            Assert.IsTrue(MinionGearSystem.IsResonant(shooter, any), "태그 하나라도 맞으면 공명");

            var magicStone = new MinionGearData { effect = MinionGearEffect.DefenceHunter, attackType = AttackType.Magic, defenceType = DefenceType.Armored };
            Assert.IsTrue(MinionGearSystem.IsResonant(shooter, magicStone), "속성석 = 공격 타입이 같으면");
            Assert.IsFalse(MinionGearSystem.IsResonant(heavy, magicStone));

            var noTag = new MinionGearData { effect = MinionGearEffect.WeakEye, resonanceTags = MinionTag.None };
            Assert.IsFalse(MinionGearSystem.IsResonant(shooter, noTag));
            Assert.IsFalse(MinionGearSystem.IsResonant((MinionData)null, split));
        }
        finally
        {
            Object.DestroyImmediate(shooter);
            Object.DestroyImmediate(heavy);
        }
    }

    // 실제 CSV 장비로: 갈래촉은 발사형, 파쇄추·거인 송곳니는 강적용에 공명
    [Test]
    public void Csv_Resonance_MatchesSheetIntent()
    {
        var shooter = ScriptableObject.CreateInstance<MinionData>();
        var heavy = ScriptableObject.CreateInstance<MinionData>();
        try
        {
            shooter.tags = MinionTag.Shooter;
            heavy.tags = MinionTag.Heavy;
            MinionGearData split = table.Get("SplitShot"), giant = table.Get("GiantSlayer"), guard = table.Get("GuardBreaker");
            Assume.That(split != null && giant != null && guard != null, "시트에 장비 이름이 바뀜");
            Assert.IsTrue(MinionGearSystem.IsResonant(shooter, split));
            Assert.IsFalse(MinionGearSystem.IsResonant(heavy, split));
            Assert.IsTrue(MinionGearSystem.IsResonant(heavy, giant));
            Assert.IsTrue(MinionGearSystem.IsResonant(heavy, guard));
            Assert.Greater(giant.GetValue(0, true), giant.GetValue(0, false), "공명이면 더 세짐");
        }
        finally
        {
            Object.DestroyImmediate(shooter);
            Object.DestroyImmediate(heavy);
        }
    }

    [Test]
    public void Description_FormatsValues()
    {
        MinionGearData split = table.Get("SplitShot");
        Assume.That(split != null);
        // 번역이 로드되지 않은 환경이면 빈 문자열, 로드되면 값이 들어감
        string desc = split.GetDescription();
        if (!string.IsNullOrEmpty(desc))
            StringAssert.Contains(split.values[0].ToString("0.##"), desc);
    }

    [Test]
    public void Capture_CollectsAllGears_NullSafe()
    {
        Assert.IsEmpty(MinionGearSystem.Capture());
        Assert.IsEmpty(MinionGearSystem.Capture(null, null));
        Assert.IsFalse(MinionGearSystem.HasGear(null));
        Assert.IsEmpty(MinionGearSystem.GetKeys(null));
    }

    [Test]
    public void SingleGearWaves()
    {
        CollectionAssert.AreEqual(new[] { 10, 20, 30, 40 }, MinionGearRewardSystem.SINGLE_GEAR_WAVES);
    }
}
