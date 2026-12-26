using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Android;
using UnityEditor.Callbacks;
using UnityEngine;
#if UNITY_IOS
using UnityEditor.iOS.Xcode;
#endif

// (2026-12-18 사용자) 기기 언어별 앱 정보 (빌드 때 Translate.csv에서 읽음)
// - App_Name = 홈 화면 앱 이름 (한 용사가 될거야 · 영 Be a Hero! · 일 勇者になるんだ！ · 중 我要成为勇者 / 我要成為勇者). 목록에 없는 언어 = 영어
//   Android: launcher res/values{-ko,-ja,-b+zh+Hans,-b+zh+Hant}/strings.xml app_name (기본 values = 영어)
//   iOS: Info.plist CFBundleDisplayName = 영어 + {언어}.lproj/InfoPlist.strings
// - ATT_Description = iOS 추적 허용 창 문구 → {언어}.lproj/InfoPlist.strings NSUserTrackingUsageDescription
//   (기본 영어 = GoogleMobileAdsSettings User Tracking Usage Description, GMA PListProcessor가 씀 → 문구를 바꾸면 둘 다)
// PlayerSettings productName(BeHero)은 그대로 (저장 경로 등에 쓰임). 스토어 등록 이름은 Play Console·App Store Connect에서 따로
public class AppLocalizationBuildStep : IPostGenerateGradleAndroidProject
{
    const string TRANSLATE_CSV = "Assets/Json/Translate.csv";
    const string APP_NAME_KEY = "App_Name";
    const string ATT_KEY = "ATT_Description";
    const string DEFAULT_COLUMN = "En";

    // Translate.csv 열 → Android 리소스 접미사 / iOS 언어 폴더
    static readonly (string column, string android, string ios)[] LANGS =
    {
        ("En", "en", "en"), ("Kr", "ko", "ko"), ("Ja", "ja", "ja"),
        ("ZhHans", "b+zh+Hans", "zh-Hans"), ("ZhHant", "b+zh+Hant", "zh-Hant"),
        ("Vi", "vi", "vi"), // (2026-12-24) 베트남어
    };

    public int callbackOrder => 200;

    // ---- Android
    public void OnPostGenerateGradleAndroidProject(string unityLibraryPath)
    {
        Dictionary<string, string> names = ReadRow(APP_NAME_KEY);
        if (names.Count == 0)
        {
            Debug.LogWarning($"[AppLocalization] {TRANSLATE_CSV}에 {APP_NAME_KEY}가 없음 → 앱 이름 = productName");
            return;
        }
        string res = Path.Combine(unityLibraryPath, "..", "launcher", "src", "main", "res");
        if (!Directory.Exists(res))
        {
            Debug.LogWarning($"[AppLocalization] launcher res 폴더 없음 : {res}");
            return;
        }
        if (names.TryGetValue(DEFAULT_COLUMN, out string def) && !string.IsNullOrWhiteSpace(def))
            WriteAndroidAppName(Path.Combine(res, "values"), def);
        foreach (var (column, android, _) in LANGS)
            if (names.TryGetValue(column, out string name) && !string.IsNullOrWhiteSpace(name))
                WriteAndroidAppName(Path.Combine(res, $"values-{android}"), name);
        Debug.Log("[AppLocalization] Android 언어별 앱 이름 적용");
    }

    static void WriteAndroidAppName(string dir, string name)
    {
        Directory.CreateDirectory(dir);
        string file = Path.Combine(dir, "strings.xml");
        string entry = $"<string name=\"app_name\">{EscapeAndroid(name)}</string>";
        if (File.Exists(file))
        {
            string xml = File.ReadAllText(file);
            var re = new Regex("<string name=\"app_name\"[^>]*>.*?</string>", RegexOptions.Singleline);
            xml = re.IsMatch(xml) ? re.Replace(xml, entry, 1) : xml.Replace("</resources>", $"  {entry}\n</resources>");
            File.WriteAllText(file, xml);
        }
        else
        {
            File.WriteAllText(file, $"<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<resources>\n  {entry}\n</resources>\n");
        }
    }

    static string EscapeAndroid(string s) =>
        s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\\", "\\\\").Replace("'", "\\'").Replace("\"", "\\\"");

    // ---- iOS
#if UNITY_IOS
    [PostProcessBuild(200)] // GMA PListProcessor(기본 순서) 뒤
    public static void OnPostProcessBuild(BuildTarget target, string path)
    {
        if (target != BuildTarget.iOS)
            return;
        Dictionary<string, string> names = ReadRow(APP_NAME_KEY);
        Dictionary<string, string> att = ReadRow(ATT_KEY);

        string projPath = PBXProject.GetPBXProjectPath(path);
        var proj = new PBXProject();
        proj.ReadFromFile(projPath);
        string targetGuid = proj.GetUnityMainTargetGuid();

        var languages = new List<string>();
        foreach (var (column, _, ios) in LANGS)
        {
            var lines = new List<string>();
            if (names.TryGetValue(column, out string name) && !string.IsNullOrWhiteSpace(name))
                lines.Add($"\"CFBundleDisplayName\" = \"{EscapeStrings(name)}\";");
            if (att.TryGetValue(column, out string text) && !string.IsNullOrWhiteSpace(text))
                lines.Add($"\"NSUserTrackingUsageDescription\" = \"{EscapeStrings(text)}\";");
            if (lines.Count == 0)
                continue;
            languages.Add(ios);
            string rel = $"{ios}.lproj/InfoPlist.strings";
            string file = Path.Combine(path, rel);
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            File.WriteAllText(file, string.Join("\n", lines) + "\n");
            if (!proj.ContainsFileByProjectPath(rel))
                proj.AddFileToBuild(targetGuid, proj.AddFile(rel, rel, PBXSourceTree.Source));
        }
        proj.WriteToFile(projPath);

        string plistPath = Path.Combine(path, "Info.plist");
        var plist = new PlistDocument();
        plist.ReadFromFile(plistPath);
        if (names.TryGetValue(DEFAULT_COLUMN, out string def) && !string.IsNullOrWhiteSpace(def))
            plist.root.SetString("CFBundleDisplayName", def);
        // 앱이 지원하는 언어 목록 (이게 있어야 기기 언어에 맞는 lproj를 고름)
        PlistElementArray arr = plist.root.CreateArray("CFBundleLocalizations");
        foreach (string l in languages)
            arr.AddString(l);
        plist.WriteToFile(plistPath);
        Debug.Log($"[AppLocalization] iOS 앱 이름·추적 허용 문구 {languages.Count}개 언어 ({string.Join(", ", languages)})");
    }

    static string EscapeStrings(string s) => s.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n");
#endif

    // ---- Translate.csv 한 줄 (열 이름 → 값)
    static Dictionary<string, string> ReadRow(string key)
    {
        var result = new Dictionary<string, string>();
        if (!File.Exists(TRANSLATE_CSV))
            return result;
        string[] lines = File.ReadAllLines(TRANSLATE_CSV);
        if (lines.Length == 0)
            return result;
        string[] header = lines[0].TrimStart('\uFEFF').TrimEnd('\r').Split('\t');
        foreach (string raw in lines)
        {
            if (!raw.StartsWith(key + "\t"))
                continue;
            string[] cells = raw.TrimEnd('\r').Split('\t');
            for (int i = 1; i < header.Length && i < cells.Length; i++)
                result[header[i].Trim()] = cells[i];
            break;
        }
        return result;
    }
}
