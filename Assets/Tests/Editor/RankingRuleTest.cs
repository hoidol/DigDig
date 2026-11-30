using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

// 랭킹 규칙 (CLAUDE.md "랭킹", 2026-11-30 멀티 점수): 점수 계산, 순위 매기기, 목록 밖 표시, 닉네임, 점수 글씨
public class RankingRuleTest
{
    static RankData Data(string uid, int score, long updatedAt) => new RankData { uid = uid, nickname = uid, score = score, updatedAt = updatedAt };

    // 점수 = 우승 × 10 + 클리어 × 1 (1등 = 우승 + 클리어라 한 판에 11점)
    [Test]
    public void Score()
    {
        Assert.AreEqual(0, RankingManager.CalcScore(0, 0));
        Assert.AreEqual(3, RankingManager.CalcScore(0, 3));
        Assert.AreEqual(11, RankingManager.CalcScore(1, 1));
        Assert.AreEqual(25, RankingManager.CalcScore(2, 5));
        Assert.AreEqual(0, RankingManager.CalcScore(-1, -1), "음수 전적은 0");
    }

    // 점수 내림차순, 같은 점수면 먼저 달성한 사람이 위, 0점은 빠짐
    [Test]
    public void Order_ScoreThenEarlier()
    {
        var result = RankingManager.BuildResult(new[]
        {
            Data("late30", 30, 500), Data("s10", 10, 1), Data("early30", 30, 100), Data("s50", 50, 900), Data("zero", 0, 0),
        }, "early30", 0f);
        Assert.AreEqual(new[] { "s50", "early30", "late30", "s10" }, result.ranks.Select(r => r.uid).ToArray());
        Assert.AreEqual(new[] { 1, 2, 3, 4 }, result.ranks.Select(r => r.num).ToArray());
        Assert.AreEqual("early30", result.my.uid);
        Assert.AreEqual(2, result.my.num);
    }

    // 상위 100명만, 내가 그 밖이면 my = null
    [Test]
    public void Top100_MyOutside()
    {
        var datas = new List<RankData>();
        for (int i = 0; i < 130; i++)
            datas.Add(Data($"u{i}", 1000 - i, i));
        datas.Add(Data("me", 5, 0));
        var result = RankingManager.BuildResult(datas, "me", 0f);
        Assert.AreEqual(RankingManager.TOP_COUNT, result.ranks.Count);
        Assert.AreEqual("u0", result.ranks[0].uid);
        Assert.AreEqual(100, result.ranks[99].num);
        Assert.IsNull(result.my, "목록 밖이면 my 없음");
    }

    [Test]
    public void Empty()
    {
        var result = RankingManager.BuildResult(new RankData[0], "me", 0f);
        Assert.IsEmpty(result.ranks);
        Assert.IsNull(result.my);
    }

    // 목록 밖: 점수 있으면 "100+", 없으면 "-"
    [Test]
    public void OutOfRankLabel()
    {
        Assert.AreEqual("100+", RankingManager.GetOutOfRankLabel(12));
        Assert.AreEqual("-", RankingManager.GetOutOfRankLabel(0));
    }

    // 닉네임이 비었거나 기본값(GUID)이면 Guest#uid앞4자리
    [Test]
    public void Nickname()
    {
        Assert.AreEqual("슬라임왕", RankingManager.GetDisplayNickname("슬라임왕", "abcdef123"));
        Assert.AreEqual("Guest#abcd", RankingManager.GetDisplayNickname(System.Guid.NewGuid().ToString(), "abcdef123"));
        Assert.AreEqual("Guest#abcd", RankingManager.GetDisplayNickname("", "abcdef123"));
        Assert.AreEqual("Guest#ab", RankingManager.GetDisplayNickname(null, "ab"));
        Assert.AreEqual("Guest#????", RankingManager.GetDisplayNickname(null, null));
    }

    // 머리글에 점수가 있으므로 숫자만, 점수 없음은 "-"
    [Test]
    public void ScoreText()
    {
        Assert.AreEqual("37", RankingPanel.GetScoreText(37));
        Assert.AreEqual("-", RankingPanel.GetScoreText(0));
    }
}
