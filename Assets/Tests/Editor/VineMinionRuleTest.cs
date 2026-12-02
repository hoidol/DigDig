using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

// (2026-12-02) 잎새(Vine): 속박 확률 표·설명 자리·덩굴 경로 자르기
public class VineMinionRuleTest
{
    [Test]
    public void RootChances_ByMergeLevel()
    {
        var data = ScriptableObject.CreateInstance<VineMinionData>();
        CollectionAssert.AreEqual(new[] { 7f, 12f, 17f, 22f, 27f }, data.rootChances);
        Assert.AreEqual(3, data.shootCount);
        Object.DestroyImmediate(data);
    }

    [Test]
    public void Description_NoPlaceholderLeft()
    {
        var data = ScriptableObject.CreateInstance<VineMinionData>();
        data.key = "Vine";
        data.desc = "{0}기 {1}% {2}초 {3}% {4}%"; // 번역이 없을 때 대체 글씨
        for (int lv = 0; lv <= MinionData.MAX_MERGE_LEVEL; lv++)
            StringAssert.DoesNotContain("{", data.GetDescription(lv));
        StringAssert.Contains("27", data.GetDescription(4));
        Object.DestroyImmediate(data);
    }

    [Test]
    public void CutRoute_AroundPoint()
    {
        var route = new List<Vector2> { new Vector2(0, 0), new Vector2(10, 0), new Vector2(10, 10) };
        var result = new List<Vector2>();
        // 꺾이는 곳(거리 10) 양쪽 2씩 → (8,0) (10,0) (10,2)
        Assert.IsTrue(VineEvolution.CutRoute(route, 8f, 12f, result));
        Assert.AreEqual(3, result.Count);
        Assert.AreEqual(new Vector2(8, 0), result[0]);
        Assert.AreEqual(new Vector2(10, 0), result[1]);
        Assert.AreEqual(new Vector2(10, 2), result[2]);
        // 경로 시작 앞은 잘림
        Assert.IsTrue(VineEvolution.CutRoute(route, -3f, 2f, result));
        Assert.AreEqual(new Vector2(0, 0), result[0]);
        Assert.AreEqual(new Vector2(2, 0), result[result.Count - 1]);
        Assert.AreEqual(0.5f, VineEvolution.DistanceToPolyline(new Vector2(9, 0.5f), result.Count > 0 ? new List<Vector2> { new Vector2(8, 0), new Vector2(10, 0) } : result), 1e-4f);
    }
}
