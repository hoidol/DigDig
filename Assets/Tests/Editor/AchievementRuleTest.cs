using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

// 업적 규칙 (CLAUDE.md "업적"): 탭별 업적 목록(대상마다 2종 / 용사 탭은 용사마다 1 + 슬라임 1), id 중복 없음, 번역 key, 날짜 판단(DailyCheck)
public class AchievementRuleTest
{
    [TearDown]
    public void TearDown() => DailyCheck.NowForTest = null;

    [Test]
    public void Entries_PerTab()
    {
        var stage = AchievementManager.BuildStageEntries(new[] { "Normal_0", "Hard_0" });
        Assert.AreEqual(4, stage.Count, "스테이지마다 클리어 + 퍼펙트");
        Assert.AreEqual(AchievementKind.StageClear, stage[0].kind);
        Assert.AreEqual(AchievementKind.StagePerfect, stage[1].kind);
        Assert.IsTrue(stage.All(e => e.Tab == AchievementTab.Stage));

        var hero = AchievementManager.BuildHeroEntries(new[] { "Knight", "Ranger" });
        Assert.AreEqual(3, hero.Count, "용사마다 참용사 + 신화(슬라임) 하나");
        Assert.AreEqual(AchievementKind.SlimeClear, hero.Last().kind);
        Assert.AreEqual(AchievementEntry.SLIME_KEY, hero.Last().targetKey);
        Assert.IsTrue(hero.All(e => e.Tab == AchievementTab.Hero));
        Assert.AreEqual(1, AchievementManager.BuildHeroEntries(null).Count, "용사 데이터가 없어도 신화는 있음");

        var minion = AchievementManager.BuildMinionEntries(new[] { "Flame", "Ice", "Random" });
        Assert.AreEqual(6, minion.Count, "미니언마다 진화 + 편애");
        Assert.IsTrue(minion.All(e => e.Tab == AchievementTab.Minion));

        var all = stage.Concat(hero).Concat(minion).Select(e => e.Id).ToList();
        Assert.AreEqual(all.Count, all.Distinct().Count(), "id 중복");
        Assert.AreEqual("HeroMaxLevel:Knight", hero[0].Id, "저장 id 형식 = {종류}:{대상 key} (바꾸면 확인 기록이 끊김)");
    }

    // 타이틀·설명·탭 이름 번역 key
    [Test]
    public void TranslateKeys_InTranslateCsv()
    {
        var table = ScriptableObject.CreateInstance<TranslateDataTable>();
        table.LoadData();
        var keys = new HashSet<string>(table.rows.Select(r => r.key));
        UnityEngine.Object.DestroyImmediate(table);

        var need = new List<string> { "Achievement_Tab_Stage", "Achievement_Tab_Hero", "Achievement_Tab_Minion", "Achievement_Slime", "Achievement_TitleGot", "Stage_Title" };
        foreach (AchievementKind kind in Enum.GetValues(typeof(AchievementKind)))
        {
            need.Add(AchievementEntry.TitleKey(kind));
            need.Add(AchievementEntry.DescKey(kind));
        }
        var missing = need.Where(k => !keys.Contains(k)).ToList();
        Assert.IsEmpty(missing, "Translate.csv에 없는 key:\n" + string.Join("\n", missing));
    }

    // 날짜 판단: 기기 시간 자정 기준 (상품 하루 구매 제한·부활 횟수 등이 씀)
    [Test]
    public void DailyCheck_Midnight()
    {
        DailyCheck.NowForTest = new DateTime(2030, 3, 5, 23, 59, 59);
        string day = DailyCheck.Today;
        Assert.AreEqual("20300305", day);
        Assert.IsTrue(DailyCheck.IsToday(day));
        Assert.IsFalse(DailyCheck.IsToday(""), "저장된 날짜가 없으면 오늘이 아님");
        Assert.IsFalse(DailyCheck.IsToday((string)null));
        Assert.IsTrue(DailyCheck.IsToday(new DateTime(2030, 3, 5, 0, 0, 0)));

        DailyCheck.NowForTest = new DateTime(2030, 3, 6, 0, 0, 0);
        Assert.IsFalse(DailyCheck.IsToday(day), "자정이 지나면 다른 날");
        Assert.IsFalse(DailyCheck.IsToday(new DateTime(2030, 3, 5, 23, 59, 59)));
        Assert.AreEqual("20300306", DailyCheck.Today);
    }
}
