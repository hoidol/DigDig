using System;
using System.Collections.Generic;
using UnityEngine;

// (2026-12-14 사용자) 상점 아이템 데이터. Json/ItemData.csv 한 행 = 아이템 하나 → DataTableImporter가 Resources/ItemData.asset으로
//   열: Key · Class(효과 클래스, ItemManager.FACTORY) · Grade(Normal/Rare/Epic/Legend = 1~4등급) · Price(골드, 상점에 나오는 1·2등급만) · Target(Hero/Elite/Both = 효과 대상)
//       · Stat(Stat·MultiStat 아이템, StatType 이름. MultiStat은 "/"로 여러 개 = Values 같은 순서) · Values("/"로 여러 값, 클래스마다 뜻이 다름) 
//       · 진열 조건 5열 ("/"로 여러 개, 비우면 조건 없음, 다 맞아야 진열):
//           Heroes(이 용사일 때만) · ExcludeHeroes(이 용사면 안 나옴)
//           · (2026-12-15 사용자) 태그 조건 (MinionTag 이름, 여러 개면 "하나라도"): HeroTags(용사가 이 태그 중 하나라도 있을 때만)
//             · ExcludeHeroTags(용사가 이 태그 중 하나라도 있으면 안 나옴) · MinionTags(장착 미니언 중 이 태그를 가진 종이 있을 때만)
//             · (2026-12-16 사용자) AnyTags(용사 또는 장착 미니언 중 누구라도 이 태그가 있을 때만 = 그 상태이상을 거는 아군이 있을 때)
//             용사 형태 태그 = Shooter(원거리)/Melee(근접)/Orbit(회전), 이전 AttackForms 열 대신
//       · Name(시트용 이름, 화면은 번역 우선) · MaxCount(같은 아이템 최대 보유 수, 비우면 1)
//       · (2026-12-16 사용자) Recipe(합성 재료 Key 3개 "A/B/C") — 4등급 구조:
//         일반·레어 = 비움 (레어는 합성 없이 보급 뽑기로만) · 에픽 = 일반 2 + 레어 1 · 레전드 = 에픽 2 + (레어 또는 일반) 1
//         재료 3개가 보유 칸에 모이면 자동 합성 (ItemSupply.AutoMerge). 규칙 위반은 임포트 때 경고만
//         (이전 2026-12-15: 재료 2개, 일반+일반 → 레어 · 일반+레어 → 에픽 · 에픽+에픽 → 레전드)
//       · Icon(그림 이름, 임포트 때 찾아서 연결) · Memo(설명용, 게임에선 안 씀)
//   이름·설명 = 번역 Item_{Key}_Name / Item_{Key}_Desc (설명의 {0}{1}{2} = Values)
public class ItemDataTable : ScriptableObject
{
    public const string RESOURCE_PATH = "ItemData";
    public const string CSV_PATH = "ItemData.csv";

    static ItemDataTable instance;
    public static ItemDataTable Instance
    {
        get
        {
            if (instance == null)
                instance = Resources.Load<ItemDataTable>(RESOURCE_PATH);
            return instance;
        }
    }

    public List<ItemData> items = new List<ItemData>();

#if UNITY_EDITOR
    const string ASSET_PATH = "Assets/Resources/" + RESOURCE_PATH + ".asset";

    // 에셋이 없으면 만든 뒤 CSV 반영 (DataTableImporter에서 호출)
    public static int ImportAsset()
    {
        var data = UnityEditor.AssetDatabase.LoadAssetAtPath<ItemDataTable>(ASSET_PATH);
        if (data == null)
        {
            data = CreateInstance<ItemDataTable>();
            UnityEditor.AssetDatabase.CreateAsset(data, ASSET_PATH);
        }
        data.LoadData();
        return 1;
    }

    public void LoadData()
    {
        TableReader table = TableReader.Load(CSV_PATH);
        if (table == null) return;

        var list = new List<ItemData>();
        foreach (TableReader.Row row in table.rows)
        {
            string key = row.Get("Key");
            if (string.IsNullOrEmpty(key))
                continue;
            var d = new ItemData { key = key, className = row.Get("Class") };
            if (!ItemManager.HasClass(d.className))
                Debug.LogWarning($"[ItemDataTable] {row.lineNumber}줄 {key} Class '{d.className}' 없음 (ItemManager.FACTORY에 추가) → 효과 없음");
            if (row.TryGetEnum("Grade", out ItemGrade grade)) d.grade = grade;
            else Debug.LogWarning($"[ItemDataTable] {row.lineNumber}줄 {key} Grade '{row.Get("Grade")}' 알 수 없음 → Normal");
            if (row.TryGetInt("Price", out int price)) d.price = price;
            d.maxCount = row.TryGetInt("MaxCount", out int maxCount) && maxCount > 0 ? maxCount : 1;
            d.sheetName = row.Get("Name")?.Trim();
            if (!string.IsNullOrEmpty(row.Get("Target")) && row.TryGetEnum("Target", out ItemTarget target)) d.target = target;
            var stats = new List<StatType>();
            foreach (string s in Split(row.Get("Stat")))
            {
                if (Enum.TryParse(s, true, out StatType st)) stats.Add(st);
                else Debug.LogWarning($"[ItemDataTable] {row.lineNumber}줄 {key} Stat '{s}' 알 수 없음");
            }
            d.statTypes = stats.ToArray();
            if (stats.Count > 0) { d.hasStat = true; d.statType = stats[0]; }
            d.recipe = Split(row.Get("Recipe"));
            d.values = ParseFloats(row.Get("Values"));
            d.heroes = Split(row.Get("Heroes"));
            d.excludeHeroes = Split(row.Get("ExcludeHeroes"));
            d.heroTags = ParseTags(row, "HeroTags", key);
            d.excludeHeroTags = ParseTags(row, "ExcludeHeroTags", key);
            d.minionTags = ParseTags(row, "MinionTags", key);
            d.anyTags = ParseTags(row, "AnyTags", key);
            string icon = row.Get("Icon");
            d.icon = FindSprite(icon);
            if (!string.IsNullOrEmpty(icon) && d.icon == null)
                Debug.LogWarning($"[ItemDataTable] {row.lineNumber}줄 {key} 그림 '{icon}' 없음");
            list.Add(d);
        }
        items = list;
        CheckRecipes(list);
        UnityEditor.EditorUtility.SetDirty(this);
        Debug.Log($"[ItemDataTable] LoadData 완료 ({list.Count}개)");
    }

    // 레시피 규칙 검사 (경고만, 데이터는 그대로 씀)
    //   (2026-12-17 사용자) 일반 = 재료 없음 · 레어 = 일반 2 · 에픽 = 레어 2 · 레전드 = 에픽 2 (이전: 재료 3개)
    static void CheckRecipes(List<ItemData> list)
    {
        var byKey = new Dictionary<string, ItemData>();
        foreach (ItemData d in list)
            byKey[d.key] = d;
        foreach (ItemData d in list)
        {
            string[] r = d.recipe ?? new string[0];
            if (d.grade == ItemGrade.Normal)
            {
                if (r.Length > 0)
                    Debug.LogWarning($"[ItemDataTable] {d.key}({d.grade}): 일반 아이템은 Recipe를 비워야 함");
                continue;
            }
            if (r.Length == 0)
            {
                Debug.LogWarning($"[ItemDataTable] {d.key}({d.grade}): Recipe 비어 있음 → 합성으로 못 만듦");
                continue;
            }
            if (r.Length != ItemManager.RECIPE_COUNT)
                Debug.LogWarning($"[ItemDataTable] {d.key}: Recipe 재료 {r.Length}개 (정확히 {ItemManager.RECIPE_COUNT}개)");
            var grades = new List<ItemGrade>();
            foreach (string k in r)
            {
                if (byKey.TryGetValue(k, out ItemData m))
                    grades.Add(m.grade);
                else
                    Debug.LogWarning($"[ItemDataTable] {d.key}: Recipe 재료 '{k}' 없는 Key");
            }
            if (grades.Count != ItemManager.RECIPE_COUNT)
                continue;
            bool ok = grades.TrueForAll(g => g == d.grade - 1);
            if (!ok)
                Debug.LogWarning($"[ItemDataTable] {d.key}({d.grade}): 재료 등급 {string.Join("+", grades)}이 규칙에 안 맞음 (레어 = 일반 2, 에픽 = 레어 2, 레전드 = 에픽 2)");
        }
    }

    static float[] ParseFloats(string text)
    {
        var result = new List<float>();
        foreach (string s in Split(text))
            if (float.TryParse(s, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float v))
                result.Add(v);
        return result.ToArray();
    }

    static MinionTag ParseTags(TableReader.Row row, string column, string key)
    {
        MinionTag tags = MinionTags.ParseAny(row.Get(column), out string error);
        if (error != null)
            Debug.LogWarning($"[ItemDataTable] {row.lineNumber}줄 {key} {column} 모르는 태그: {error} (MinionTag 이름, 예: Shooter/Melee/Frost/Bleed/Heavy)");
        return tags;
    }

    static string[] Split(string text) => string.IsNullOrWhiteSpace(text)
        ? new string[0]
        : Array.FindAll(Array.ConvertAll(text.Split('/'), s => s.Trim()), s => s.Length > 0);

    // 그림 이름 → Sprite (같은 이름이 크기별로 여러 개면 256 폴더 우선)
    static Sprite FindSprite(string name)
    {
        if (string.IsNullOrEmpty(name))
            return null;
        string best = null;
        foreach (string guid in UnityEditor.AssetDatabase.FindAssets($"{name} t:Sprite"))
        {
            string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
            if (System.IO.Path.GetFileNameWithoutExtension(path) != name)
                continue;
            if (best == null || path.Contains("/256/"))
                best = path;
        }
        return best != null ? UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>(best) : null;
    }
#endif
}

public enum ItemGrade { Normal, Rare, Epic, Legend } // 1~4등급, 맨 뒤에만 추가 (2026-12-15 사용자 Legend)

// 효과 대상: 용사(슬라임 공격·스탯) / 정예 칸 미니언 / 둘 다
public enum ItemTarget { Hero, Elite, Both, None } // None = 전투 대상 없음 (골드·상점·적 수 등), 맨 뒤에만 추가

[Serializable]
public class ItemData
{
    public string key;
    public string className;
    public ItemGrade grade;
    public int price = 20;
    public int maxCount = 1;     // 같은 아이템 최대 보유 수 (CSV MaxCount, 비우면 1)
    public string sheetName;     // CSV Name (번역 Item_{Key}_Name이 없을 때만 씀)
    public ItemTarget target = ItemTarget.Hero;
    public bool hasStat;
    public StatType statType;                            // 첫 번째 Stat (StatItem)
    public StatType[] statTypes = new StatType[0];       // (2026-12-15) Stat 열 전부 (MultiStatItem, Values 같은 순서)
    public float[] values = new float[0];
    public string[] recipe = new string[0];              // (2026-12-16 사용자) 합성 재료 Key 3개 (CSV Recipe "A/B/C"). 일반·레어 = 비움
    public string[] heroes = new string[0];              // 이 용사일 때만
    public MinionTag heroTags;                           // (2026-12-15 사용자) 용사가 이 태그 중 하나라도 있을 때만 (None = 조건 없음)
    public string[] excludeHeroes = new string[0];       // 이 용사면 안 나옴
    public MinionTag excludeHeroTags;                    // 용사가 이 태그 중 하나라도 있으면 안 나옴
    public MinionTag minionTags;                         // (2026-12-15 사용자) 장착 미니언 중 이 태그 하나라도 있을 때만 (None = 조건 없음)
    public MinionTag anyTags;                            // (2026-12-16 사용자) 용사 또는 장착 미니언 중 누구라도 이 태그 하나라도 있을 때만 (상태이상 강화 레어)
    public Sprite icon;

    // (2026-12-19 사용자) 각인(HeroCoreData)은 번역 key 앞부분 = "HeroCore", 시트 설명(sheetDesc)이 있으면 번역이 없을 때 그걸 씀
    public string textKeyPrefix = "Item";
    public string sheetDesc;
    public string NameKey => $"{textKeyPrefix}_{key}_Name";
    public string DescKey => $"{textKeyPrefix}_{key}_Desc";
    public string Name => TranslateManager.GetTextOr(NameKey, string.IsNullOrEmpty(sheetName) ? key : sheetName);

    // (2026-12-18) 값만 바꾼 복사본 (에픽 안에 든 효과용, ItemManager.Create)
    public ItemData WithValues(float[] newValues)
    {
        var c = (ItemData)MemberwiseClone();
        c.values = newValues ?? new float[0];
        return c;
    }

    public float GetValue(int index, float defaultValue = 0f) => values != null && index >= 0 && index < values.Length ? values[index] : defaultValue;

    // 설명 = 번역 문장의 {0}{1}{2}에 Values (소수점 뒤 0 없이)
    public string Description
    {
        get
        {
            string format = (string.IsNullOrEmpty(sheetDesc) ? TranslateManager.GetText(DescKey) : TranslateManager.GetTextOr(DescKey, sheetDesc)).Replace("\\n", "\n");
            var args = new object[Mathf.Max(3, values?.Length ?? 0)];
            for (int i = 0; i < args.Length; i++)
                args[i] = values != null && i < values.Length ? values[i].ToString("0.##") : "";
            try { return string.Format(format, args); }
            catch (FormatException) { return format; }
        }
    }

    // 진열 조건을 모두 만족하면 true. 용사가 없으면 "~일 때만"은 실패, "~면 안 나옴"은 통과
    public bool CanAppearFor(HeroSlimeAbility hero)
    {
        string heroKey = hero != null ? hero.HeroDataKey : null;
        MinionTag heroTagSet = hero != null ? hero.Tags : MinionTag.None;
        if (heroes != null && heroes.Length > 0 && !ContainsKey(heroes, heroKey))
            return false;
        if (excludeHeroes != null && ContainsKey(excludeHeroes, heroKey))
            return false;
        if (!MinionTags.HasAny(heroTagSet, heroTags))
            return false;
        if (excludeHeroTags != MinionTag.None && (heroTagSet & excludeHeroTags) != MinionTag.None)
            return false;
        if (minionTags != MinionTag.None && !MinionTags.HasAny(MinionTags.EquippedUnion(), minionTags))
            return false;
        if (anyTags != MinionTag.None && !MinionTags.HasAny(heroTagSet | MinionTags.EquippedUnion(), anyTags))
            return false;
        return true;
    }

    static bool ContainsKey(string[] keys, string heroKey)
    {
        if (string.IsNullOrEmpty(heroKey))
            return false;
        foreach (string h in keys)
            if (string.Equals(h, heroKey, StringComparison.OrdinalIgnoreCase))
                return true;
        return false;
    }
}
