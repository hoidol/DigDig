using System.Collections.Generic;
using UnityEngine;

// (2026-12-11 사용자) 미니언 특징(Role) 기준 = 시트 Json/MinionRoleData.csv 에서 직접 정함
//   열: Key(MinionData.csv Roles 열에 쓰는 이름, 예 Multi) / Group(분류·공격 방식·방해 효과·강화 효과) / Kr·En·Ja·ZhHans·ZhHant·Vi(화면 글씨) / Criteria(기준 설명, 기획용)
//   행을 추가·수정·삭제하면 코드 수정 없이 반영 (Tools/Data/Import All 또는 Play 시 자동)
// DataTableImporter가 CSV → Resources/MinionRoleData.asset
public class MinionRoleTable : ScriptableObject
{
    public const string RESOURCE_PATH = "MinionRoleData";
    public const string CSV_PATH = "MinionRoleData.csv";

    [System.Serializable]
    public class Row
    {
        public string key;
        public string group;
        public string kr;
        public string en;
        public string ja;
        public string zhHans;
        public string zhHant;
        public string vi; // (2026-12-24) 베트남어
        [TextArea] public string criteria;

        public string Get(LanguageType type)
        {
            string v;
            switch (type)
            {
                case LanguageType.kr: v = kr; break;
                case LanguageType.ja: v = ja; break;
                case LanguageType.zh: v = zhHans; break;
                case LanguageType.zhTw: v = zhHant; break;
                case LanguageType.vi: v = vi; break;
                default: v = en; break;
            }
            return string.IsNullOrEmpty(v) ? (string.IsNullOrEmpty(en) ? kr : en) : v;
        }
    }

    public List<Row> rows = new List<Row>();

    static MinionRoleTable instance;
    static Dictionary<string, Row> dic;

    public static MinionRoleTable Instance
    {
        get
        {
            if (instance == null)
            {
                instance = Resources.Load<MinionRoleTable>(RESOURCE_PATH);
                dic = null;
                if (instance == null)
                    Debug.LogWarning("[MinionRoleTable] Resources/MinionRoleData 없음 (Tools/Data/Import All 실행 필요)");
            }
            return instance;
        }
    }

    // key는 대소문자 구분 안 함
    public static Row Find(string key)
    {
        if (string.IsNullOrEmpty(key) || Instance == null)
            return null;
        if (dic == null)
        {
            dic = new Dictionary<string, Row>(System.StringComparer.OrdinalIgnoreCase);
            foreach (Row r in instance.rows)
                if (!string.IsNullOrEmpty(r.key) && !dic.ContainsKey(r.key))
                    dic.Add(r.key, r);
        }
        return dic.TryGetValue(key.Trim(), out Row row) ? row : null;
    }

#if UNITY_EDITOR
    const string ASSET_PATH = "Assets/Resources/" + RESOURCE_PATH + ".asset";

    public static int ImportAsset()
    {
        var data = UnityEditor.AssetDatabase.LoadAssetAtPath<MinionRoleTable>(ASSET_PATH);
        if (data == null)
        {
            data = CreateInstance<MinionRoleTable>();
            UnityEditor.AssetDatabase.CreateAsset(data, ASSET_PATH);
        }
        data.LoadData();
        instance = data;
        dic = null;
        return 1;
    }

    public void LoadData()
    {
        TableReader table = TableReader.Load(CSV_PATH);
        if (table == null) return;

        var list = new List<Row>();
        var keys = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
        foreach (TableReader.Row row in table.rows)
        {
            string key = row.Get("Key")?.Trim();
            if (string.IsNullOrEmpty(key))
                continue;
            if (!keys.Add(key))
            {
                Debug.LogWarning($"[MinionRoleTable] {row.lineNumber}줄 중복 Key 무시: {key}");
                continue;
            }
            list.Add(new Row
            {
                key = key,
                group = row.Get("Group"),
                kr = row.Get("Kr"),
                en = row.Get("En"),
                ja = row.Get("Ja"),
                zhHans = row.Get("ZhHans"),
                zhHant = row.Get("ZhHant"),
                vi = row.Get("Vi"),
                criteria = row.Get("Criteria"),
            });
        }
        rows = list;
        dic = null;
        UnityEditor.EditorUtility.SetDirty(this);
        Debug.Log($"[MinionRoleTable] LoadData 완료 ({list.Count}개)");
    }
#endif
}
