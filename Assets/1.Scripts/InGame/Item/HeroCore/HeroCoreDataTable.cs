using System;
using System.Collections.Generic;
using UnityEngine;

// (2026-12-19 사용자) 각인 데이터 표 (Resources/HeroCoreData.asset). 열 설명 = HeroCoreData.cs
public class HeroCoreDataTable : ScriptableObject
{
    public const string RESOURCE_PATH = "HeroCoreData";
    public const string CSV_PATH = "HeroCoreData.csv";
    public const string ICON_FOLDER = "Assets/2.Sprites/Core"; // 각인 썸네일 (이름 = Key, 코어 = Engrave_{Key})

    static HeroCoreDataTable instance;
    public static HeroCoreDataTable Instance
    {
        get
        {
            if (instance == null)
                instance = Resources.Load<HeroCoreDataTable>(RESOURCE_PATH);
            return instance;
        }
    }

    public List<HeroCoreData> engraves = new List<HeroCoreData>();

#if UNITY_EDITOR
    const string ASSET_PATH = "Assets/Resources/" + RESOURCE_PATH + ".asset";

    public static int ImportAsset()
    {
        var data = UnityEditor.AssetDatabase.LoadAssetAtPath<HeroCoreDataTable>(ASSET_PATH);
        if (data == null)
        {
            data = CreateInstance<HeroCoreDataTable>();
            UnityEditor.AssetDatabase.CreateAsset(data, ASSET_PATH);
        }
        data.LoadData();
        return 1;
    }

    public void LoadData()
    {
        TableReader table = TableReader.Load(CSV_PATH);
        if (table == null) return;
        var list = new List<HeroCoreData>();
        foreach (TableReader.Row row in table.rows)
        {
            string key = row.Get("Key");
            if (string.IsNullOrEmpty(key))
                continue;
            var d = new HeroCoreData { key = key, className = row.Get("Class"), textKeyPrefix = "HeroCore" };
            if (!row.TryGetEnum("Slot", out d.slot))
                Debug.LogWarning($"[HeroCoreDataTable] {row.lineNumber}줄 {key} Slot '{row.Get("Slot")}' 알 수 없음 (A/B/Epic/Legend/Element/Branch/Infuse/Awaken)");
            if (!HeroCoreManager.HasClass(d.className))
                Debug.LogWarning($"[HeroCoreDataTable] {row.lineNumber}줄 {key} Class '{d.className}' 없음 (HeroCoreManager.FACTORY) → 효과 없음");
            var waves = new List<int>();
            foreach (string w in Split(row.Get("Wave"), '/'))
                if (int.TryParse(w, out int n))
                    waves.Add(n);
            d.waves = waves.ToArray();
            d.statText = row.Get("Stat")?.Trim() ?? "";
            var stats = new List<StatType>();
            foreach (string s in Split(d.statText, '/'))
                if (Enum.TryParse(s, true, out StatType st))
                    stats.Add(st);
            d.statTypes = stats.ToArray();
            if (stats.Count > 0) { d.hasStat = true; d.statType = stats[0]; }
            d.sheetName = row.Get("Name")?.Trim();
            d.sheetDesc = row.Get("Desc")?.Trim();
            d.values = ParseFloats(row.Get("Values"));
            d.skillTags = Split(row.Get("SkillTags"), '|');
            d.element = row.Get("Element")?.Trim() ?? "";
            d.branches = Split(row.Get("Branch"), '|');
            d.form = row.Get("Form")?.Trim() ?? "";
            d.anyTags = MinionTags.ParseAny(row.Get("AnyTags"), out string tagError);
            if (tagError != null)
                Debug.LogWarning($"[HeroCoreDataTable] {row.lineNumber}줄 {key} AnyTags 모르는 태그: {tagError}");
            d.grade = d.slot == HeroCoreSlot.Legend || d.slot == HeroCoreSlot.Awaken ? ItemGrade.Legend
                : d.slot == HeroCoreSlot.Epic || d.slot == HeroCoreSlot.Infuse ? ItemGrade.Epic : ItemGrade.Normal;
            d.target = d.slot == HeroCoreSlot.B && d.className == "DefenceDamage" ? ItemTarget.Both : ItemTarget.Hero;
            string icon = row.Get("Icon");
            if (!string.IsNullOrEmpty(icon))
            {
                // 각인 썸네일 폴더 우선(같은 이름 그림이 다른 폴더에 있어도 이걸 씀)
                d.icon = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>($"{ICON_FOLDER}/{icon}.png");
                if (d.icon == null)
                foreach (string guid in UnityEditor.AssetDatabase.FindAssets($"{icon} t:Sprite"))
                {
                    string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
                    if (System.IO.Path.GetFileNameWithoutExtension(path) == icon)
                    {
                        d.icon = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>(path);
                        break;
                    }
                }
                if (d.icon == null)
                    Debug.LogWarning($"[HeroCoreDataTable] {row.lineNumber}줄 {key} 그림 '{icon}' 없음");
            }
            list.Add(d);
        }
        engraves = list;
        UnityEditor.EditorUtility.SetDirty(this);
        Debug.Log($"[HeroCoreDataTable] LoadData 완료 ({list.Count}개)");
    }

    static float[] ParseFloats(string text)
    {
        var result = new List<float>();
        foreach (string s in Split(text, '/'))
            if (float.TryParse(s, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float v))
                result.Add(v);
        return result.ToArray();
    }
#endif

    static string[] Split(string text, char sep) => string.IsNullOrWhiteSpace(text)
        ? new string[0]
        : Array.FindAll(Array.ConvertAll(text.Split(sep), s => s.Trim()), s => s.Length > 0);
}
