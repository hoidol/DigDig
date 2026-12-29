using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

// 슬라임 유형 태그 (MinionData.csv Tags → MinionData.tags, CLAUDE.md "권능")
public class MinionTagTest
{
    static Dictionary<string, string> CsvTags()
    {
        TableReader table = TableReader.Load("MinionData.csv");
        Assert.IsNotNull(table, "MinionData.csv 없음");
        Assert.IsTrue(table.HasColumn("Tags"), "MinionData.csv에 Tags 열 없음 (시트 L열 + 다운로드 범위 A:L)");
        return table.rows.Where(r => r.Get("Key") != "").ToDictionary(r => r.Get("Key"), r => r.Get("Tags"));
    }

    [Test]
    public void Parse_SplitsByBar_AndReportsUnknown()
    {
        Assert.AreEqual(MinionTag.Shooter | MinionTag.Status, MinionTags.Parse(" Shooter | Status ", out string error));
        Assert.IsNull(error);
        Assert.AreEqual(MinionTag.None, MinionTags.Parse("", out error));
        Assert.AreEqual(MinionTag.Zone, MinionTags.Parse("Zone|Typo", out error));
        Assert.AreEqual("Typo", error);
        Assert.AreEqual("Shooter|Status", MinionTags.ToCsv(MinionTag.Shooter | MinionTag.Status));
    }

    [Test]
    public void CountMatching_CountsMinionsHavingTag()
    {
        var equipped = new[] { MinionTag.Shooter | MinionTag.Status, MinionTag.Zone | MinionTag.Status, MinionTag.Support };
        Assert.AreEqual(2, MinionTags.CountMatching(equipped, MinionTag.Status));
        Assert.AreEqual(1, MinionTags.CountMatching(equipped, MinionTag.Shooter));
        Assert.AreEqual(0, MinionTags.CountMatching(equipped, MinionTag.Heavy));
        Assert.AreEqual(0, MinionTags.CountMatching(equipped, MinionTag.None));
    }

    // 모든 슬라임: 아는 태그만, 형태는 정확히 하나
    [Test]
    public void Csv_EveryMinionHasOneForm()
    {
        var problems = new List<string>();
        foreach (var (key, raw) in CsvTags())
        {
            MinionTag tags = MinionTags.Parse(raw, out string error);
            if (error != null)
                problems.Add($"{key}: 모르는 태그 {error}");
            if (!MinionTags.HasSingleForm(tags))
                problems.Add($"{key}: 형태가 하나가 아님 ({raw})");
        }
        Assert.IsEmpty(problems, string.Join("\n", problems));
    }

    // (2026-12-29) 이전 = 형태·특성마다 최소 3종 → 미니언 수가 줄어(이전 미니언 Old 폴더) 맞지 않음
    //   지금 태그를 쓰는 곳 = 미니언 장비 "잘 맞음"(MinionGearData.csv ResonanceTags) → 장비가 반응하는 태그마다 미니언이 1종 이상
    [Test]
    public void Csv_EveryGearResonanceTagHasMinion()
    {
        var all = CsvTags().Values.Select(raw => MinionTags.Parse(raw, out _)).ToList();
        var gears = ScriptableObject.CreateInstance<MinionGearDataTable>();
        try
        {
            gears.LoadData();
            var problems = new List<string>();
            foreach (MinionGearData g in gears.gears)
            {
                if (g.resonanceTags == MinionTag.None)
                    continue; // 속성석 = 공격 타입으로 판정
                if (!all.Any(t => (t & g.resonanceTags) != 0))
                    problems.Add($"{g.key}: {MinionTags.ToCsv(g.resonanceTags)}");
            }
            Assert.IsEmpty(problems, $"잘 맞는 미니언이 하나도 없는 장비\n{string.Join("\n", problems)}");
        }
        finally { Object.DestroyImmediate(gears); }
    }

    // 에셋에 CSV 태그가 반영됐는지 (Tools/Data/Import MinionData, Play 시 자동)
    [Test]
    public void Assets_MatchCsv()
    {
        Dictionary<string, string> csv = CsvTags();
        var problems = new List<string>();
        foreach (string guid in AssetDatabase.FindAssets("t:MinionData"))
        {
            var data = AssetDatabase.LoadAssetAtPath<MinionData>(AssetDatabase.GUIDToAssetPath(guid));
            if (data == null || !csv.TryGetValue(data.key, out string raw))
                continue;
            MinionTag expected = MinionTags.Parse(raw, out _);
            if (data.tags != expected)
                problems.Add($"{data.key}: 에셋 {MinionTags.ToCsv(data.tags)} / CSV {raw}");
        }
        Assert.IsEmpty(problems, "에셋 태그가 CSV와 다름 (Import MinionData 필요)\n" + string.Join("\n", problems));
    }
}
