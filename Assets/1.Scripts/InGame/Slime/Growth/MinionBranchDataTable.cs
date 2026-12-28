using System.Collections.Generic;
using UnityEngine;

// (2026-12-28 사용자) 미니언 갈래 카드. Json/MinionBranchData.csv → DataTableImporter → Resources/MinionBranchData.asset
// 열: Key(미니언 key) · Branch(A/B) · Name(번역 MinionBranch.{Key}.{Branch}가 없을 때 글씨) · Stats("AttackSpeed:30;AttackPower:-15")
public class MinionBranchDataTable : ScriptableObject
{
    public const string RESOURCE_PATH = "MinionBranchData";
    public const string CSV_PATH = "MinionBranchData.csv";

    static MinionBranchDataTable instance;
    public static MinionBranchDataTable Instance
    {
        get
        {
            if (instance == null)
                instance = Resources.Load<MinionBranchDataTable>(RESOURCE_PATH);
            return instance;
        }
    }

    public List<MinionBranchData> datas = new List<MinionBranchData>();

#if UNITY_EDITOR
    const string ASSET_PATH = "Assets/Resources/" + RESOURCE_PATH + ".asset";

    public static int ImportAsset()
    {
        var data = UnityEditor.AssetDatabase.LoadAssetAtPath<MinionBranchDataTable>(ASSET_PATH);
        if (data == null)
        {
            data = CreateInstance<MinionBranchDataTable>();
            UnityEditor.AssetDatabase.CreateAsset(data, ASSET_PATH);
        }
        data.LoadData();
        return 1;
    }

    public void LoadData()
    {
        TableReader table = TableReader.Load(CSV_PATH);
        if (table == null) return;

        var list = new List<MinionBranchData>();
        foreach (TableReader.Row row in table.rows)
        {
            string key = row.Get("Key");
            string branch = row.Get("Branch").ToUpperInvariant();
            if (string.IsNullOrEmpty(key))
                continue;
            if (branch != "A" && branch != "B")
            {
                Debug.LogWarning($"[MinionBranchDataTable] {row.lineNumber}줄 {key} Branch '{branch}'는 A/B만 (무시)");
                continue;
            }
            list.Add(new MinionBranchData
            {
                minionKey = key,
                branch = branch,
                rawName = row.Get("Name"),
                stats = MinionBranchSystem.ParseStats(row.Get("Stats"), $"{key}.{branch}"),
            });
        }
        datas = list;
        UnityEditor.EditorUtility.SetDirty(this);
        Debug.Log($"[MinionBranchDataTable] LoadData 완료 ({list.Count}개)");
    }
#endif
}
