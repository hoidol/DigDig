using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

// (2026-12-01) MinionData.csv unnlockLv·NeedToBuy → Resources/MinionUnlockSetting (MinionData 임포트 때 자동)
// - 자동 해금(NeedToBuy FALSE) + unnlockLv 0(빈칸) = 처음부터 보유 (initMinionKeys, CSV 순서)
// - 그 밖 = levelUnlocks: 자동은 그 레벨이 되면 보유, 인앱(NeedToBuy TRUE·가격)은 그 레벨부터 구매 가능 (빈칸 = 0 = 처음부터)
//   순서 = 자동(레벨 순) → 인앱(레벨 순) = 미니언 관리 화면 표시 순서
// CSV에 없는 미니언은 게임에서 안 씀 (GameSetting.IsUsedMinion)
public static class MinionUnlockSettingSync
{
    const string ASSET_PATH = "Assets/Resources/" + MinionUnlockSetting.RESOURCE_PATH + ".asset";

    public static void SyncFromCsv()
    {
        TableReader table = TableReader.Load("MinionData.csv");
        if (table == null || !table.HasColumn("Key"))
            return;
        bool hasNeedToBuy = table.HasColumn("NeedToBuy");
        var init = new List<string>();
        var levelAuto = new List<MinionUnlockSetting.LevelUnlock>();
        var levelPaid = new List<MinionUnlockSetting.LevelUnlock>();
        foreach (TableReader.Row row in table.rows)
        {
            string key = row.Get("Key");
            if (string.IsNullOrEmpty(key))
                continue;
            int lv = row.TryGetInt("unnlockLv", out int v) || row.TryGetInt("unlockLv", out v) ? v : 0;
            bool paid = hasNeedToBuy && UnitUnlock.ParseNeedToBuy(row.Get("NeedToBuy")) != UnitUnlockType.Auto;
            if (!paid && lv <= 0)
                init.Add(key);
            else
                (paid ? levelPaid : levelAuto).Add(new MinionUnlockSetting.LevelUnlock(lv, key));
        }
        if (init.Count < GameSetting.MINION_SLOT_COUNT)
            Debug.LogWarning($"[MinionUnlockSettingSync] 처음부터 보유하는 미니언 {init.Count}개 < 장착 칸 {GameSetting.MINION_SLOT_COUNT}개 (unnlockLv 0 + NeedToBuy FALSE 행을 늘릴 것)");

        var setting = AssetDatabase.LoadAssetAtPath<MinionUnlockSetting>(ASSET_PATH);
        if (setting == null)
        {
            setting = ScriptableObject.CreateInstance<MinionUnlockSetting>();
            AssetDatabase.CreateAsset(setting, ASSET_PATH);
        }
        string[] newInit = init.ToArray();
        var newLevel = levelAuto.OrderBy(e => e.level).Concat(levelPaid.OrderBy(e => e.level)).ToArray();
        bool same = setting.initMinionKeys != null && setting.initMinionKeys.SequenceEqual(newInit)
            && setting.levelUnlocks != null && setting.levelUnlocks.SequenceEqual(newLevel);
        if (same)
            return;
        setting.initMinionKeys = newInit;
        setting.levelUnlocks = newLevel;
        EditorUtility.SetDirty(setting);
        AssetDatabase.SaveAssets();
        Debug.Log($"[MinionUnlockSettingSync] 처음 보유 = {string.Join(", ", newInit)} / 레벨 해금 = {string.Join(", ", newLevel.Select(e => $"{e.key} Lv.{e.level}"))}");
    }
}
