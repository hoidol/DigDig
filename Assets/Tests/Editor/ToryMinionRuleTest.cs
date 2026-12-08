using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

// (2026-12-02) 잎새(Vine): 속박 확률 표·설명 자리·덩굴 경로 자르기
public class ToryMinionRuleTest
{
    [Test]
    public void RootChances_ByMergeLevel()
    {
        var data = ScriptableObject.CreateInstance<ToryMinionData>();
        CollectionAssert.AreEqual(new[] { 0.3f, 0.3f, 0.4f, 0.4f, 0.5f }, data.rootChances);
        // (2026-12-07) 시트 Values = 확률 · 시간 · 느려지는 양 → 이동속도 배율 = 1 - 값
        data.ApplyValuesSheet(MinionData.ParseSkillValues("0.2,2,0.7"));
        Assert.AreEqual(0.2f, data.rootChances[4], 0.001f);
        Assert.AreEqual(2f, data.rootDurations[0], 0.001f);
        Assert.AreEqual(0.3f, data.rootSlowRates[0], 0.001f);
        Assert.AreEqual(3, data.shootCount);
        Object.DestroyImmediate(data);
    }

    [Test]
    public void Description_NoPlaceholderLeft()
    {
        var data = ScriptableObject.CreateInstance<ToryMinionData>();
        data.key = "Tory";
        data.desc = "{0}% {1}초 {2}%"; // 번역이 없을 때 대체 글씨
        data.descValues = "0.3/0.3/0.4/0.4/0.5,3/3/4/4/5,0.5/0.5/0.6/0.6/0.7";
        for (int lv = 0; lv <= MinionData.MAX_MERGE_LEVEL; lv++)
            StringAssert.DoesNotContain("{", data.GetDescription(lv));
        StringAssert.Contains("70", data.GetDescription(4));
        Object.DestroyImmediate(data);
    }

    [Test]
    public void CutRoute_AroundPoint()
    {
        var route = new List<Vector2> { new Vector2(0, 0), new Vector2(10, 0), new Vector2(10, 10) };
        var result = new List<Vector2>();
        // 꺾이는 곳(거리 10) 양쪽 2씩 → (8,0) (10,0) (10,2)
        Assert.IsTrue(ToryEvolution.CutRoute(route, 8f, 12f, result));
        Assert.AreEqual(3, result.Count);
        Assert.AreEqual(new Vector2(8, 0), result[0]);
        Assert.AreEqual(new Vector2(10, 0), result[1]);
        Assert.AreEqual(new Vector2(10, 2), result[2]);
        // 경로 시작 앞은 잘림
        Assert.IsTrue(ToryEvolution.CutRoute(route, -3f, 2f, result));
        Assert.AreEqual(new Vector2(0, 0), result[0]);
        Assert.AreEqual(new Vector2(2, 0), result[result.Count - 1]);
        Assert.AreEqual(0.5f, ToryEvolution.DistanceToPolyline(new Vector2(9, 0.5f), result.Count > 0 ? new List<Vector2> { new Vector2(8, 0), new Vector2(10, 0) } : result), 1e-4f);
    }
}
