using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

// Assets/Json 테이블을 데이터 SO에 일괄 반영한다. (각 SO의 LoadData 호출)
// - Tools/Data/Import All     : 전부 다시 반영
// - Tools/Data/Import Changed : 원본 테이블이 바뀐 데이터만 반영 (Play 진입 시 PreGameStartEditor가 자동 호출)
public static class DataTableImporter
{
    static readonly string[] ASSET_ROOTS = { "Assets/AddressableResources", "Assets/Resources/SlimeData" };
    const string MENU_ROOT = "Tools/Data/";
    const string AUTO_IMPORT_MENU = MENU_ROOT + "Auto Import On Play";

    class Entry
    {
        public readonly string name;
        public readonly string[] sources; // Assets/Json 기준 파일 또는 폴더(하위 *.csv 전체)
        public readonly Func<int> import; // 반영한 에셋 개수 반환

        public Entry(string name, string[] sources, Func<int> import)
        {
            this.name = name;
            this.sources = sources;
            this.import = import;
        }
    }

    // 새 데이터 타입은 여기에 한 줄 추가
    static readonly Entry[] entries =
    {
        new Entry("CharacterData", new[] { "SlimeData.csv" }, () => LoadAll<SlimeData>(d => d.LoadData())),
        new Entry("EnemyData", new[] { "EnemyData.csv" }, () => LoadAll<EnemyData>(d => d.LoadData())),
        new Entry("EnemyTraitData", new[] { EnemyTraitDataTable.CSV_PATH }, EnemyTraitDataTable.ImportAsset), // (2026-12-28 사용자) 적 특성
        new Entry("StageData", new[] { "StageData.csv" }, () => LoadAll<StageData>(d => d.LoadData())),
        new Entry("MinionRoleData", new[] { MinionRoleTable.CSV_PATH }, MinionRoleTable.ImportAsset), // (2026-12-11) MinionData보다 먼저 (Roles 이름 확인)
        new Entry("MinionData", new[] { "MinionData.csv" }, () => { int n = LoadAll<MinionData>(d => d.LoadData()); MinionUnlockSettingSync.SyncFromCsv(); MinionEvolutionSettingSync.SyncFromCsv(); return n; }),
        new Entry("RuneData", new[] { "RuneData.csv" }, () => LoadAll<RuneData>(d => d.LoadData())),
        new Entry("ProductData", new[] { "ProductData.csv" }, ProductDataTable.ImportAsset),
        new Entry("HeroData", new[] { HeroDataTable.CSV_PATH }, HeroDataTable.ImportAsset),
        new Entry("ItemData", new[] { ItemDataTable.CSV_PATH }, ItemDataTable.ImportAsset), // (2026-12-14) 상점 아이템
        new Entry("HeroCoreData", new[] { HeroCoreDataTable.CSV_PATH }, HeroCoreDataTable.ImportAsset), // (2026-12-19 사용자) 각인 (보급품)
        new Entry("MinionBranchData", new[] { MinionBranchDataTable.CSV_PATH }, MinionBranchDataTable.ImportAsset), // (2026-12-28 사용자) 미니언 갈래 카드
        new Entry("TranslateData", new[] { "Translate.csv" }, TranslateDataTable.ImportAsset),
    };

    static string PrefKey(string name) => $"DataTableImporter:{Application.dataPath}:{name}";

    public static bool AutoImportOnPlay
    {
        get => EditorPrefs.GetBool(PrefKey("AutoImportOnPlay"), true);
        set => EditorPrefs.SetBool(PrefKey("AutoImportOnPlay"), value);
    }

    [MenuItem(MENU_ROOT + "Import All", priority = 0)]
    public static void ImportAll() => Import(entries, true);

    [MenuItem(MENU_ROOT + "Import Changed", priority = 1)]
    public static void ImportChanged() => Import(entries, false);

    [MenuItem(AUTO_IMPORT_MENU, priority = 20)]
    static void ToggleAutoImportOnPlay()
    {
        AutoImportOnPlay = !AutoImportOnPlay;
        Debug.Log($"[DataTableImporter] Play 시 자동 반영: {(AutoImportOnPlay ? "ON" : "OFF")}");
    }

    [MenuItem(AUTO_IMPORT_MENU, true)]
    static bool ToggleAutoImportOnPlayValidate()
    {
        UnityEditor.Menu.SetChecked(AUTO_IMPORT_MENU, AutoImportOnPlay);
        return true;
    }

    [MenuItem(MENU_ROOT + "Import CharacterData", priority = 39)]
    static void ImportCharacterData() => ImportByName("CharacterData");

    [MenuItem(MENU_ROOT + "Import EnemyData", priority = 40)]
    static void ImportEnemyData() => ImportByName("EnemyData");

    [MenuItem(MENU_ROOT + "Import StageData", priority = 41)]
    static void ImportStageData() => ImportByName("StageData");

    [MenuItem(MENU_ROOT + "Import EnemyTraitData", priority = 41)]
    static void ImportEnemyTraitData() => ImportByName("EnemyTraitData");

    [MenuItem(MENU_ROOT + "Import MinionData", priority = 42)]
    static void ImportMinionData() => ImportByName("MinionData");

    [MenuItem(MENU_ROOT + "Import MinionRoleData", priority = 42)]
    static void ImportMinionRoleData() => ImportByName("MinionRoleData");

    [MenuItem(MENU_ROOT + "Import RuneData", priority = 43)]
    static void ImportRuneData() => ImportByName("RuneData");

    [MenuItem(MENU_ROOT + "Import HeroData", priority = 46)]
    static void ImportHeroData() => ImportByName("HeroData");
    [MenuItem(MENU_ROOT + "Import ProductData", priority = 44)]
    static void ImportProductData() => ImportByName("ProductData");

    [MenuItem(MENU_ROOT + "Import ItemData", priority = 47)]
    static void ImportItemData() => ImportByName("ItemData");

    [MenuItem(MENU_ROOT + "Import MinionBranchData", priority = 48)]
    static void ImportMinionBranchData() => ImportByName("MinionBranchData");

    [MenuItem(MENU_ROOT + "Import TranslateData", priority = 45)]
    static void ImportTranslateData() => ImportByName("TranslateData");

    public static void ImportByName(string name) => Import(entries.Where(e => e.name == name), true); // 테스트에서도 씀 (바뀐 CSV를 확실히 반영)

    static void Import(IEnumerable<Entry> targets, bool force)
    {
        var results = new List<string>();
        foreach (Entry entry in targets)
        {
            if (!force && EditorPrefs.GetString(PrefKey(entry.name)) == GetStamp(entry))
                continue;

            try
            {
                int count = entry.import();
                // LoadData 중 임시 CSV가 생성될 수 있어서 반영 후에 다시 계산해서 저장
                EditorPrefs.SetString(PrefKey(entry.name), GetStamp(entry));
                results.Add($"{entry.name} {count}개");
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                Debug.LogError($"[DataTableImporter] {entry.name} 반영 실패 (다음 Import 때 다시 시도)");
            }
        }

        if (results.Count == 0) return;

        AssetDatabase.SaveAssets();
        Debug.Log($"[DataTableImporter] 데이터 반영 완료: {string.Join(", ", results)}");
    }

    // ASSET_ROOTS 아래 T 타입(자식 클래스 포함) SO 전부 LoadData
    static int LoadAll<T>(Action<T> load) where T : ScriptableObject
    {
        int count = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:ScriptableObject", ASSET_ROOTS))
        {
            if (AssetDatabase.LoadAssetAtPath<ScriptableObject>(AssetDatabase.GUIDToAssetPath(guid)) is T data)
            {
                load(data);
                count++;
            }
        }
        return count;
    }

    // 원본 테이블들의 수정 시각/크기를 이어 붙인 값. 이전 반영 때와 다르면 변경된 것으로 본다.
    static string GetStamp(Entry entry)
    {
        var sb = new StringBuilder();
        foreach (string source in entry.sources)
        {
            string fullPath = TableReader.GetFullPath(source);
            IEnumerable<string> files = Directory.Exists(fullPath)
                ? Directory.GetFiles(fullPath, "*.csv").OrderBy(f => f, StringComparer.Ordinal)
                : new[] { fullPath };

            foreach (string file in files)
            {
                var info = new FileInfo(file);
                sb.Append(source).Append('/').Append(info.Name).Append(':');
                sb.Append(info.Exists ? $"{info.LastWriteTimeUtc.Ticks}_{info.Length}" : "none").Append('|');
            }
        }
        return sb.ToString();
    }
}
