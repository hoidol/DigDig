using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

// (2026-11-30) 5개 언어(Kr·En·Ja·ZhHans·ZhHant): 모든 행이 다 채워졌는지, {0} 자리·색 태그가 언어마다 같은지, 기기 언어 → 게임 언어
public class TranslateLanguageTest
{
    TranslateDataTable table;

    [SetUp]
    public void SetUp()
    {
        table = ScriptableObject.CreateInstance<TranslateDataTable>();
        table.LoadData();
    }

    [TearDown]
    public void TearDown() => Object.DestroyImmediate(table);

    static string[] Columns(TranslateDataTable.Row r) => new[] { r.kr, r.en, r.ja, r.zhHans, r.zhHant };
    static readonly string[] NAMES = { "Kr", "En", "Ja", "ZhHans", "ZhHant" };

    [Test]
    public void AllLanguages_Filled()
    {
        var empty = table.rows.SelectMany(r => Columns(r).Select((v, i) => (r.key, i, v)))
            .Where(e => string.IsNullOrEmpty(e.v)).Select(e => $"{e.key}({NAMES[e.i]})").ToList();
        Assert.IsEmpty(empty, "번역이 빈 칸: " + string.Join(", ", empty.Take(30)));
    }

    static readonly System.Collections.Generic.Dictionary<string, string> KR_ONLY_PLACEHOLDERS = new System.Collections.Generic.Dictionary<string, string>
    {
        { "HeroHud_PickPositionCount", "1" },
    };

    [Test]
    public void Placeholders_Match()
    {
        // (2026-12-29) 한국어 조사(을/를 등) 자리 = Kr에만 있는 자리표시 → 다른 언어는 빼도 됨 (HeroSkillHud: {1} = KoreanObjectParticle)
        string KrWithoutParticle(string key, string krSet) => KR_ONLY_PLACEHOLDERS.TryGetValue(key, out string only)
            ? string.Join(",", krSet.Split(',').Where(x => x != only)) : krSet;
        var ph = new Regex(@"\{(\d+)(?::[^}]*)?\}");
        var tag = new Regex(@"</?color[^>]*>");
        string Set(Regex re, string s, int g) => string.Join(",", re.Matches(s ?? "").Cast<Match>().Select(m => m.Groups[g].Value).Distinct().OrderBy(x => x));
        var bad = new System.Collections.Generic.List<string>();
        foreach (var r in table.rows)
        {
            string[] c = Columns(r);
            for (int i = 1; i < c.Length; i++)
            {
                if (string.IsNullOrEmpty(c[i]))
                    continue;
                if (Set(ph, c[i], 1) != Set(ph, c[0], 1) && Set(ph, c[i], 1) != KrWithoutParticle(r.key, Set(ph, c[0], 1)))
                    bad.Add($"{r.key}({NAMES[i]}) {{n}}");
                if (Set(tag, c[i], 0) != Set(tag, c[0], 0))
                    bad.Add($"{r.key}({NAMES[i]}) color");
            }
        }
        Assert.IsEmpty(bad, "Kr과 다른 자리표시/색 태그: " + string.Join(", ", bad.Take(30)));
    }

    [Test]
    public void SystemLanguage_Maps()
    {
        Assert.AreEqual(LanguageType.kr, TranslateManager.FromSystemLanguage(SystemLanguage.Korean));
        Assert.AreEqual(LanguageType.ja, TranslateManager.FromSystemLanguage(SystemLanguage.Japanese));
        Assert.AreEqual(LanguageType.zh, TranslateManager.FromSystemLanguage(SystemLanguage.ChineseSimplified));
        Assert.AreEqual(LanguageType.zh, TranslateManager.FromSystemLanguage(SystemLanguage.Chinese));
        Assert.AreEqual(LanguageType.zhTw, TranslateManager.FromSystemLanguage(SystemLanguage.ChineseTraditional));
        Assert.AreEqual(LanguageType.en, TranslateManager.FromSystemLanguage(SystemLanguage.French));
        CollectionAssert.AreEqual(TranslateManager.SUPPORTED, SettingCanvas.LANGUAGES);
        Assert.AreEqual(2, CjkFontFallback.GetFirstFontIndex(LanguageType.zhTw));
        Assert.AreEqual(1, CjkFontFallback.GetFirstFontIndex(LanguageType.zh));
        Assert.AreEqual(0, CjkFontFallback.GetFirstFontIndex(LanguageType.ja));
    }

    [Test]
    public void CjkFonts_Exist()
    {
        foreach (string name in CjkFontFallback.FONT_NAMES)
            Assert.IsNotNull(Resources.Load<TMPro.TMP_FontAsset>(CjkFontFallback.RESOURCE_DIR + name), name + " 없음 → Tools/Translate/Create CJK Fallback Fonts");
    }
}
