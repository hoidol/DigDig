using System;
using System.Collections.Generic;
using UnityEngine;

// (2026-12-29 사용자) 미니언 장비 데이터. Json/MinionGearData.csv 한 행 = 장비 하나 → DataTableImporter가 Resources/MinionGearData.asset으로
//   열: Key · Kind(Transform 변환 / Affinity 상성 / Counter 대응) · Effect(효과 종류, MinionGearEffect 이름)
//       · AttackType(속성석: 잘 맞는 미니언의 공격 타입 + 그림 비울 때 아이콘) · DefenceType(속성석: 피해가 더 들어가는 방어 타입)
//       · Values("/"로 여러 값, 설명 {0}{1}{2})
//       · ResonanceTags(잘 맞는 미니언 태그, MinionTag 이름 "/" = 하나라도. 속성석은 비움 = 공격 타입이 AttackType 열과 같으면 잘 맞음)
//       · ResonanceValues(잘 맞는 미니언에 끼웠을 때 Values 대신 쓰는 값) · Icon(그림 이름, 비우면 속성석은 공격 타입 아이콘)
//       · Name(시트용 이름, 화면은 번역 우선) · Memo(설명용)
//   이름·설명 = 번역 MinionGear_{Key}_Name / _Desc({0}… = Values) / _Res(잘 맞는 미니언 설명, {0}… = ResonanceValues)
public class MinionGearDataTable : ScriptableObject
{
    public const string RESOURCE_PATH = "MinionGearData";
    public const string CSV_PATH = "MinionGearData.csv";

    static MinionGearDataTable instance;
    public static MinionGearDataTable Instance
    {
        get
        {
            if (instance == null)
                instance = Resources.Load<MinionGearDataTable>(RESOURCE_PATH);
            return instance;
        }
    }

    public List<MinionGearData> gears = new List<MinionGearData>();

    public MinionGearData Get(string key)
    {
        if (string.IsNullOrEmpty(key))
            return null;
        foreach (MinionGearData d in gears)
            if (d != null && d.key == key)
                return d;
        return null;
    }

#if UNITY_EDITOR
    const string ASSET_PATH = "Assets/Resources/" + RESOURCE_PATH + ".asset";

    // 에셋이 없으면 만든 뒤 CSV 반영 (DataTableImporter에서 호출)
    public static int ImportAsset()
    {
        var data = UnityEditor.AssetDatabase.LoadAssetAtPath<MinionGearDataTable>(ASSET_PATH);
        if (data == null)
        {
            data = CreateInstance<MinionGearDataTable>();
            UnityEditor.AssetDatabase.CreateAsset(data, ASSET_PATH);
        }
        data.LoadData();
        instance = data;
        return 1;
    }

    public void LoadData()
    {
        TableReader table = TableReader.Load(CSV_PATH);
        if (table == null) return;

        var list = new List<MinionGearData>();
        foreach (TableReader.Row row in table.rows)
        {
            string key = row.Get("Key");
            if (string.IsNullOrEmpty(key))
                continue;
            var d = new MinionGearData { key = key };
            if (row.TryGetEnum("Kind", out MinionGearKind kind)) d.kind = kind;
            else Debug.LogWarning($"[MinionGearDataTable] {row.lineNumber}줄 {key} Kind '{row.Get("Kind")}' 알 수 없음 (Transform/Affinity/Counter)");
            if (row.TryGetEnum("Effect", out MinionGearEffect effect)) d.effect = effect;
            else Debug.LogWarning($"[MinionGearDataTable] {row.lineNumber}줄 {key} Effect '{row.Get("Effect")}' 알 수 없음 → 효과 없음");
            if (!string.IsNullOrEmpty(row.Get("AttackType")) && row.TryGetEnum("AttackType", out AttackType at)) d.attackType = at;
            if (!string.IsNullOrEmpty(row.Get("DefenceType")))
            {
                if (row.TryGetEnum("DefenceType", out DefenceType dt)) d.defenceType = dt;
                else Debug.LogWarning($"[MinionGearDataTable] {row.lineNumber}줄 {key} DefenceType '{row.Get("DefenceType")}' 알 수 없음 (Normal/Armored/Ethereal/Light)");
            }
            d.values = ParseFloats(row.Get("Values"));
            d.resonanceValues = ParseFloats(row.Get("ResonanceValues"));
            d.resonanceTags = MinionTags.ParseAny(row.Get("ResonanceTags"), out string error);
            if (error != null)
                Debug.LogWarning($"[MinionGearDataTable] {row.lineNumber}줄 {key} ResonanceTags 모르는 태그: {error}");
            d.sheetName = row.Get("Name")?.Trim();
            string icon = row.Get("Icon");
            d.icon = FindSprite(icon);
            if (!string.IsNullOrEmpty(icon) && d.icon == null)
                Debug.LogWarning($"[MinionGearDataTable] {row.lineNumber}줄 {key} 그림 '{icon}' 없음");
            list.Add(d);
        }
        gears = list;
        UnityEditor.EditorUtility.SetDirty(this);
        Debug.Log($"[MinionGearDataTable] LoadData 완료 ({list.Count}개)");
    }

    static float[] ParseFloats(string text)
    {
        var result = new List<float>();
        if (string.IsNullOrWhiteSpace(text))
            return result.ToArray();
        foreach (string s in text.Split('/'))
            if (float.TryParse(s.Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float v))
                result.Add(v);
        return result.ToArray();
    }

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

// 장비 계열 (카드 위 띠 글씨·색). 맨 뒤에만 추가
public enum MinionGearKind { Transform, Affinity, Counter }

// 장비 효과 종류 (CSV Effect). 에셋에 번호로 저장 → 맨 뒤에만 추가
public enum MinionGearEffect
{
    None,
    SplitShot,    // 갈래탄: 탄을 쏠 때 Values[0]% 확률로 한 발 더 (DoubleShotChance)
    Shrapnel,     // 파편촉: 적중 시 반경 Values[1] 안 다른 적 최대 Values[2]명에게 피해 Values[0]%
    Warhead,      // 폭발촉: 이 미니언이 처치한 적이 Values[2]% 확률로 터짐 (반경 Values[1], 공격력 Values[0]%)
    StatusHunter, // 추격타: 상태 이상(화상·냉기·슬로우·기절·독 등)에 걸린 적에게 피해 +Values[0]% (이전 Ember 불씨 자리, 2026-12-29 변경)
    DefenceHunter,// 속성석: DefenceType 열 방어 타입인 적에게 피해 +Values[0]%. 잘 맞음 = 공격 타입이 AttackType 열과 같은 미니언 (이전 AttackType = 공격 타입 바꾸기 자리)
    WeakEye,      // 약점 간파: 약점인 적에게 주는 피해 +Values[0]%
    GuardBreaker, // 파쇄추: 강적 면역 쉴드의 피해 감소를 Values[0]% 무시 (+ 잘 맞음 = 엘리트·보스 피해 +Values[1]%)
    GiantSlayer,  // 거인 사냥: 엘리트·보스 피해 +Values[0]% (EliteBossDamage)
    Executioner,  // 처형날: 체력 Values[0]% 이하인 적에게 피해 +Values[1]%
    FrostNeedle,  // 냉기침: 적중 시 Values[0]% 확률로 냉기 = Values[1]초 동안 이동속도 Values[2]% 감소 (ChillEffect)
}

[Serializable]
public class MinionGearData
{
    public string key;
    public MinionGearKind kind;
    public MinionGearEffect effect;
    public AttackType attackType;
    public DefenceType defenceType;
    public float[] values = new float[0];
    public MinionTag resonanceTags;
    public float[] resonanceValues = new float[0];
    public Sprite icon;
    public string sheetName;

    public string Name
    {
        get
        {
            string k = $"MinionGear_{key}_Name";
            return TranslateManager.GetTextOr(k, string.IsNullOrEmpty(sheetName) ? key : sheetName);
        }
    }

    // 그림 (CSV Icon, 비우면 속성석은 공격 타입 아이콘)
    public Sprite Icon => icon != null ? icon : effect == MinionGearEffect.DefenceHunter ? AttackInfo.GetSprite(attackType) : null;

    // 값 (잘 맞는 미니언이면 ResonanceValues, 칸이 없으면 Values → 기본값)
    public float GetValue(int index, bool resonant, float defaultValue = 0f)
    {
        if (resonant && resonanceValues != null && index < resonanceValues.Length)
            return resonanceValues[index];
        return values != null && index < values.Length ? values[index] : defaultValue;
    }

    public static string KindText(MinionGearKind kind) => TranslateManager.GetText($"MinionGear_Kind_{kind}");

    public static Color KindColor(MinionGearKind kind) => kind switch
    {
        MinionGearKind.Transform => new Color(1f, 0.6f, 0.25f),  // 변환 = 주황
        MinionGearKind.Affinity => new Color(0.45f, 0.75f, 1f),  // 상성 = 하늘
        _ => new Color(0.55f, 0.9f, 0.45f),                      // 대응 = 연두
    };

    public string GetDescription() => Format($"MinionGear_{key}_Desc", values);
    public string GetResonanceDescription() => Format($"MinionGear_{key}_Res", resonanceValues);

    static string Format(string textKey, float[] vals)
    {
        if (!TranslateManager.HasKey(textKey))
            return "";
        string text = TranslateManager.GetText(textKey);
        object[] args = new object[Mathf.Max(3, vals != null ? vals.Length : 0)];
        for (int i = 0; i < args.Length; i++)
            args[i] = vals != null && i < vals.Length ? vals[i].ToString("0.##") : "";
        try { return string.Format(text, args); }
        catch (FormatException) { return text; }
    }
}
