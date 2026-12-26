using System.Collections.Generic;
using UnityEngine;

// 번역 데이터. Json/Translate.csv(구글 시트, Key / Kr / En / Ja / ZhHans / ZhHant / Vi) 한 행 = 문구 하나 (2026-11-30 일본어·중국어 간체·번체 추가)
// DataTableImporter가 CSV → Resources/TranslateData.asset, TranslateManager가 처음 GetText 할 때 불러옴
public class TranslateDataTable : ScriptableObject
{
    public const string RESOURCE_PATH = "TranslateData";

    [System.Serializable]
    public class Row
    {
        public string key;
        public string kr;
        public string en;
        public string ja;
        public string zhHans; // 중국어 간체 (중국 본토)
        public string zhHant; // 중국어 번체 (대만·홍콩)
        public string vi;     // (2026-12-24) 베트남어
    }

    public List<Row> rows = new List<Row>();

#if UNITY_EDITOR
    const string ASSET_PATH = "Assets/Resources/" + RESOURCE_PATH + ".asset";

    // 에셋이 없으면 만든 뒤 CSV 반영 (DataTableImporter에서 호출)
    public static int ImportAsset()
    {
        var data = UnityEditor.AssetDatabase.LoadAssetAtPath<TranslateDataTable>(ASSET_PATH);
        if (data == null)
        {
            data = CreateInstance<TranslateDataTable>();
            UnityEditor.AssetDatabase.CreateAsset(data, ASSET_PATH);
        }
        data.LoadData();
        return 1;
    }

    // (2026-12-11 사용자) 시트에서 +·-로 시작하는 글이 수식으로 계산되지 않게 CSV에 앞에 '를 붙임 → 읽을 때 맨 앞 ' 하나를 뗌
    static string Cell(TableReader.Row row, string column)
    {
        string v = row.Get(column);
        return v.Length > 0 && v[0] == '\'' ? v.Substring(1) : v;
    }

    public void LoadData()
    {
        TableReader table = TableReader.Load("Translate.csv");
        if (table == null) return;

        var list = new List<Row>();
        var keys = new HashSet<string>();
        foreach (TableReader.Row row in table.rows)
        {
            string key = row.Get("Key");
            if (string.IsNullOrEmpty(key))
                continue;
            if (!keys.Add(key))
            {
                Debug.LogWarning($"[TranslateDataTable] {row.lineNumber}줄 중복 key 무시: {key}");
                continue;
            }
            list.Add(new Row { key = key, kr = Cell(row, "Kr"), en = Cell(row, "En"), ja = Cell(row, "Ja"), zhHans = Cell(row, "ZhHans"), zhHant = Cell(row, "ZhHant"), vi = Cell(row, "Vi") });
        }
        rows = list;
        UnityEditor.EditorUtility.SetDirty(this);
        Debug.Log($"[TranslateDataTable] LoadData 완료 ({list.Count}개)");
    }
#endif
}
