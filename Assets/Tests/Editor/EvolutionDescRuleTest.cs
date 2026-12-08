using System.IO;
using System.Linq;
using NUnit.Framework;

// (2026-11-26) MinionData.csv 진화 설명: 진화하는 종마다 설명이 있고, {0}… 자리가 MinionEvolutionSetting 수치 개수와 맞는지
// (2026-12-08) 설명 = 패시브(EvolutionMinionDesc ↔ GetDescArgs) + 스킬(EvolutionSkillDesc ↔ GetSkillDescArgs) 두 줄
public class EvolutionDescRuleTest
{
    static string[][] ReadSheet(out int keyIdx, out int passiveIdx, out int skillIdx)
    {
        string[] lines = File.ReadAllText("Assets/Json/MinionData.csv").TrimStart('﻿').Replace("\r\n", "\n").Split('\n');
        string[] header = lines[0].Split('\t');
        keyIdx = System.Array.FindIndex(header, h => string.Equals(h, "Key", System.StringComparison.OrdinalIgnoreCase));
        passiveIdx = System.Array.IndexOf(header, "EvolutionMinionDesc");
        skillIdx = System.Array.IndexOf(header, "EvolutionSkillDesc");
        return lines.Select(l => l.Split('\t')).ToArray();
    }

    static string Cell(string[] row, int idx) => idx >= 0 && row.Length > idx ? row[idx].Trim() : "";

    [Test]
    public void EvolutionDesc_FormatsWithConfigArgs()
    {
        string[][] rows = ReadSheet(out int keyIdx, out int passiveIdx, out int skillIdx);
        Assert.GreaterOrEqual(passiveIdx, 0, "EvolutionMinionDesc 열 없음");
        Assert.GreaterOrEqual(skillIdx, 0, "EvolutionSkillDesc 열 없음");
        var setting = UnityEngine.ScriptableObject.CreateInstance<MinionEvolutionSetting>(); // 코드 기본값 기준 (자리 수만 봄)
        foreach (string key in MinionEvolutionSetting.EVOLVING_KEYS)
        {
            string[] row = rows.FirstOrDefault(c => c.Length > keyIdx && c[keyIdx] == key);
            Assert.IsNotNull(row, $"{key} 행 없음");
            string passive = Cell(row, passiveIdx), skill = Cell(row, skillIdx);
            Assert.IsTrue(passive.Length > 0 || skill.Length > 0, $"{key} 진화 설명 없음");
            EvolutionConfig cfg = setting.Get(key);
            AssertFormats(key + " 패시브", passive, cfg.GetDescArgs());
            AssertFormats(key + " 스킬", skill, cfg.GetSkillDescArgs());
        }
    }

    static void AssertFormats(string label, string raw, object[] args)
    {
        if (string.IsNullOrEmpty(raw))
            return;
        string text = null;
        Assert.DoesNotThrow(() => text = string.Format(raw, args), $"{label}: {{n}} 자리가 수치 개수보다 많음");
        StringAssert.DoesNotContain("{", text, label);
    }

    // 번역: Minion.{Key}.Evolution(이름) · .EvolutionDesc(패시브) · .EvolutionSkillDesc(스킬) — 시트에 글씨가 있는 줄은 5개 언어 번역이 있고 수치 자리가 맞음
    [Test]
    public void EvolutionTranslation_AllLanguages()
    {
        var tr = File.ReadAllText("Assets/Json/Translate.csv").TrimStart('﻿').Replace("\r\n", "\n").Split('\n')
            .Select(l => l.Split('\t')).Where(c => c.Length >= 3).ToDictionary(c => c[0], c => c, System.StringComparer.Ordinal);
        string[][] rows = ReadSheet(out int keyIdx, out int passiveIdx, out int skillIdx);
        var setting = UnityEngine.ScriptableObject.CreateInstance<MinionEvolutionSetting>();
        foreach (string key in MinionEvolutionSetting.EVOLVING_KEYS)
        {
            Assert.IsTrue(tr.TryGetValue(MinionEvolutionData.NameKey(key), out var name), $"{key} 진화 이름 번역 없음");
            Assert.IsNotEmpty(name[1], $"{key} 진화 이름 Kr");
            string[] row = rows.FirstOrDefault(c => c.Length > keyIdx && c[keyIdx] == key);
            EvolutionConfig cfg = setting.Get(key);
            CheckTranslation(tr, MinionEvolutionData.DescKey(key), Cell(row, passiveIdx), cfg.GetDescArgs());
            CheckTranslation(tr, MinionEvolutionData.SkillDescKey(key), Cell(row, skillIdx), cfg.GetSkillDescArgs());
        }
    }

    static void CheckTranslation(System.Collections.Generic.Dictionary<string, string[]> tr, string trKey, string sheet, object[] args)
    {
        if (string.IsNullOrEmpty(sheet))
            return;
        Assert.IsTrue(tr.TryGetValue(trKey, out var cols), $"{trKey} 번역 없음");
        for (int lang = 1; lang < cols.Length && lang <= 5; lang++)
        {
            Assert.IsNotEmpty(cols[lang], $"{trKey} 언어 {lang} 비어 있음");
            string text = null;
            Assert.DoesNotThrow(() => text = string.Format(cols[lang], args), $"{trKey} 언어 {lang} 수치 자리");
            StringAssert.DoesNotContain("{", text, trKey);
        }
    }
}
