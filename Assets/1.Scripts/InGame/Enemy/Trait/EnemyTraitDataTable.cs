using System.Collections.Generic;
using UnityEngine;

// (2026-12-28 사용자) 적 특성 수치. Json/EnemyTraitData.csv → DataTableImporter → Resources/EnemyTraitData.asset
// 열: Key(EnemyTraitType 이름) · SpeedMul · HpMul · CountMul · Scale · RegenPerSec · RegenPauseTime · ShieldHits · HideTime · ShowTime · RevealTime · FrostMul · StrongEnemy(1/0) · EliteWave(1/0) · EliteCount · EliteHpMul · WeakMinions(미니언 key "/") · WeakMul
public class EnemyTraitDataTable : ScriptableObject
{
    public const string RESOURCE_PATH = "EnemyTraitData";
    public const string CSV_PATH = "EnemyTraitData.csv";

    static EnemyTraitDataTable instance;
    public static EnemyTraitDataTable Instance
    {
        get
        {
            if (instance == null)
                instance = Resources.Load<EnemyTraitDataTable>(RESOURCE_PATH);
            return instance;
        }
    }

    public List<EnemyTraitData> datas = new List<EnemyTraitData>();

    public static EnemyTraitData Get(EnemyTraitType type)
    {
        if (type == EnemyTraitType.None || Instance == null)
            return null;
        foreach (EnemyTraitData d in Instance.datas)
            if (d.type == type)
                return d;
        return null;
    }

    // 판마다 뽑을 수 있는 특성 = CSV Pool 열이 1인 것
#if UNITY_EDITOR
    const string ASSET_PATH = "Assets/Resources/" + RESOURCE_PATH + ".asset";

    public static int ImportAsset()
    {
        var data = UnityEditor.AssetDatabase.LoadAssetAtPath<EnemyTraitDataTable>(ASSET_PATH);
        if (data == null)
        {
            data = CreateInstance<EnemyTraitDataTable>();
            UnityEditor.AssetDatabase.CreateAsset(data, ASSET_PATH);
        }
        data.LoadData();
        return 1;
    }

    public void LoadData()
    {
        TableReader table = TableReader.Load(CSV_PATH);
        if (table == null) return;

        var list = new List<EnemyTraitData>();
        foreach (TableReader.Row row in table.rows)
        {
            string key = row.Get("Key");
            if (string.IsNullOrEmpty(key))
                continue;
            if (!System.Enum.TryParse(key.Trim(), out EnemyTraitType type) || type == EnemyTraitType.None)
            {
                Debug.LogWarning($"[EnemyTraitDataTable] {row.lineNumber}줄 Key '{key}'는 EnemyTraitType에 없음 (무시)");
                continue;
            }
            var d = new EnemyTraitData { type = type };
            if (row.TryGetFloat("SpeedMul", out float f)) d.speedMul = f;
            if (row.TryGetFloat("HpMul", out f)) d.hpMul = f;
            if (row.TryGetFloat("CountMul", out f)) d.countMul = f;
            if (row.TryGetFloat("Scale", out f)) d.scale = f;
            if (row.TryGetFloat("RegenPerSec", out f)) d.regenPerSec = f;
            if (row.TryGetFloat("RegenPauseTime", out f)) d.regenPauseTime = f;
            if (row.TryGetInt("ShieldHits", out int n)) d.shieldHits = n;
            if (row.TryGetFloat("HideTime", out f)) d.hideTime = f;
            if (row.TryGetFloat("ShowTime", out f)) d.showTime = f;
            if (row.TryGetFloat("RevealTime", out f)) d.revealTime = f;
            if (row.TryGetFloat("FrostMul", out f)) d.frostMul = f;
            if (row.TryGetInt("StrongEnemy", out n)) d.strongEnemy = n != 0;
            if (row.TryGetInt("EliteWave", out n)) d.eliteWave = n != 0;
            if (row.TryGetInt("EliteCount", out n)) d.eliteCount = Mathf.Max(1, n);
            if (row.TryGetFloat("EliteHpMul", out f)) d.eliteHpMul = f;
            d.weakMinions = EnemyTraitData.ParseKeys(row.Get("WeakMinions"));
            if (row.TryGetFloat("WeakMul", out f)) d.weakMul = f;
            list.Add(d);
        }
        datas = list;
        UnityEditor.EditorUtility.SetDirty(this);
        Debug.Log($"[EnemyTraitDataTable] LoadData 완료 ({list.Count}개)");
    }
#endif
}
