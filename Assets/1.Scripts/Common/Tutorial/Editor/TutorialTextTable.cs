using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

// (2026-12-26 사용자) 튜토리얼 창에서 번역 문구 읽기·저장 (Json/Translate.csv의 그 줄만 바꿈 → TranslateData 임포트 → 플레이 중이면 바로 반영)
public static class TutorialTextTable
{
    public static readonly string[] COLUMNS = { "Kr", "En", "Ja", "ZhHans", "ZhHant", "Vi" };
    public static readonly string[] LABELS = { "한국어", "영어", "일본어", "중국어(간)", "중국어(번)", "베트남어" };
    const string KEY_PREFIX = "Tutorial_";

    static Dictionary<string, string[]> texts;

    public static void Reload() => texts = null;

    // 6개 언어 (COLUMNS 순서). 없는 key면 null
    public static string[] Get(string key)
    {
        if (texts == null)
        {
            texts = new Dictionary<string, string[]>();
            TranslateDataTable table = Resources.Load<TranslateDataTable>(TranslateDataTable.RESOURCE_PATH);
            if (table != null)
                foreach (TranslateDataTable.Row r in table.rows)
                    texts[r.key] = new[] { r.kr, r.en, r.ja, r.zhHans, r.zhHant, r.vi }.Select(t => (t ?? "").Replace("\\n", "\n")).ToArray();
        }
        return !string.IsNullOrEmpty(key) && texts.TryGetValue(key, out string[] v) ? v : null;
    }

    // key가 없으면 마지막 Tutorial_ 줄 뒤에 새로 추가. 실패하면 이유(파일은 그대로), 성공하면 null
    public static string Save(string key, string[] values)
    {
        if (string.IsNullOrWhiteSpace(key) || key.Any(c => char.IsWhiteSpace(c) || c == '"' || c == ','))
            return "번역 key에는 공백·따옴표·쉼표를 쓸 수 없습니다.";
        if (values.Any(v => v.Contains('\t') || v.Contains('"')))
            return "문구에는 탭과 큰따옴표(\")를 쓸 수 없습니다.";

        string path = TableReader.GetFullPath("Translate.csv");
        List<string> lines = File.ReadAllText(path, Encoding.UTF8).Split('\n').ToList();
        int headerIdx = lines.FindIndex(l => !string.IsNullOrWhiteSpace(l));
        if (headerIdx < 0 || !lines[headerIdx].Contains('\t'))
            return "Translate.csv가 탭으로 나뉜 표가 아닙니다.";
        string[] headers = lines[headerIdx].TrimEnd('\r').Split('\t').Select(h => h.Trim()).ToArray();
        int Column(string name) => Array.FindIndex(headers, h => string.Equals(h, name, StringComparison.OrdinalIgnoreCase));
        int keyCol = Column("Key");
        int[] cols = COLUMNS.Select(Column).ToArray();
        if (keyCol < 0 || cols.Any(c => c < 0))
            return "Translate.csv에 Key 또는 언어 열이 없습니다.";

        string KeyOf(string line)
        {
            string[] c = line.Split('\t');
            return keyCol < c.Length ? c[keyCol].Trim() : "";
        }
        int lineIdx = lines.FindIndex(headerIdx + 1, l => KeyOf(l) == key);
        bool isNew = lineIdx < 0;
        string oldLine = isNew ? "" : lines[lineIdx];
        if (oldLine.Contains('"'))
            return "이 줄에는 따옴표가 있어 여기서 고칠 수 없습니다. Translate.csv에서 직접 고쳐 주세요.";

        List<string> cells = oldLine.TrimEnd('\r').Split('\t').ToList();
        while (cells.Count < headers.Length)
            cells.Add("");
        cells[keyCol] = key;
        for (int i = 0; i < cols.Length; i++)
        {
            string v = values[i].Replace("\r", "").Trim().Replace("\n", "\\n");
            if (v.Length > 0 && (v[0] == '+' || v[0] == '-' || v[0] == '\''))
                v = "'" + v; // 시트에서 수식으로 읽히지 않게 (TranslateDataTable.Cell이 뗌)
            cells[cols[i]] = v;
        }
        string newLine = string.Join("\t", cells) + (lines[headerIdx].EndsWith("\r") ? "\r" : "");
        if (isNew)
        {
            int last = lines.FindLastIndex(l => KeyOf(l).StartsWith(KEY_PREFIX));
            if (last < 0)
                last = headerIdx;
            if (last == lines.Count - 1) // 파일이 줄바꿈 없이 끝남
                newLine = newLine.TrimEnd('\r');
            lines.Insert(last + 1, newLine);
        }
        else
            lines[lineIdx] = newLine;

        File.WriteAllText(path, string.Join("\n", lines), new UTF8Encoding(false));
        DataTableImporter.ImportByName("TranslateData");
        Reload();
        ApplyToRunningGame(key, values);
        return null;
    }

    static void ApplyToRunningGame(string key, string[] v)
    {
        if (!Application.isPlaying)
            return;
        TranslateManager.Init();
        TranslateManager.translateDic[key] = new TranslateData { key = key, kr = v[0], en = v[1], ja = v[2], zhHans = v[3], zhHant = v[4], vi = v[5] };
    }
}
