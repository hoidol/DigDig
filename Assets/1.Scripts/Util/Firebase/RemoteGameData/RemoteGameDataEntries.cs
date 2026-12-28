using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using UnityEngine;

// (2026-12-17) 서버 게임 수치(RemoteGameData) 한 행 = 데이터 하나(에셋·용사 행·경험치 규칙)
//   Export = 지금 값을 열 이름(CSV 열 이름과 같게)으로 / Apply = 서버 값 중 있는 열만 덮어씀
//   처음 등록할 때 앱 값(baseline)을 기억 → 다른 값으로 바꿀 때마다 앱 값으로 되돌린 뒤 덮어씀 (멀티 방 값 ↔ 내 값)
// 새 표 추가 = 이 파일에 Entry 클래스 + 그 데이터가 로드되는 곳에서 RemoteGameData.Register + 내보내기 메뉴(RemoteGameDataExporter)
public abstract class RemoteDataEntry
{
    public abstract string Table { get; }
    public abstract string Key { get; }          // null = 행이 하나뿐인 표 (gameData/{표}/{열})
    public abstract object Target { get; }
    public virtual bool SharedInRoom => true;    // 멀티 방 값(방을 만들 때의 Firebase gameData)을 따를지

    public abstract Dictionary<string, object> Export();
    public abstract void Apply(Dictionary<string, object> fields);

    public bool Modified { get; set; }
    Dictionary<string, object> baseline;

    public virtual void CaptureBaseline() => baseline = Export();
    public virtual void RestoreBaseline()
    {
        if (baseline != null)
            Apply(baseline);
    }

    // ---- 값 읽기 (서버 = long/double/string/bool, 숫자 칸에 글씨로 넣어도 읽음)
    protected static bool TryFloat(Dictionary<string, object> d, string key, out float value)
    {
        value = 0f;
        if (d == null || !d.TryGetValue(key, out object v) || v == null)
            return false;
        if (v is string s)
            return float.TryParse(s.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out value);
        if (v is bool)
            return false;
        try { value = Convert.ToSingle(v, CultureInfo.InvariantCulture); return true; }
        catch { return false; }
    }

    protected static bool TryInt(Dictionary<string, object> d, string key, out int value)
    {
        value = 0;
        if (!TryFloat(d, key, out float f))
            return false;
        value = Mathf.RoundToInt(f);
        return true;
    }

    protected static bool TryString(Dictionary<string, object> d, string key, out string value)
    {
        value = null;
        if (d == null || !d.TryGetValue(key, out object v) || v == null)
            return false;
        value = v is string s ? s.Trim() : Convert.ToString(v, CultureInfo.InvariantCulture);
        return true;
    }

    protected static string JoinFloats(IEnumerable<float> values) => values == null ? "" : string.Join("/", values.Select(GameDataJson.FormatFloat));

    protected static float[] ParseFloats(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return new float[0];
        var list = new List<float>();
        foreach (string s in raw.Split('/'))
            if (float.TryParse(s.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float v))
                list.Add(v);
        return list.ToArray();
    }
}

// EnemyData.csv : key = "{Type}_{DefenceType}" (예 Normal_Armored)
public class EnemyDataEntry : RemoteDataEntry
{
    public const string TABLE = "EnemyData";
    readonly EnemyData data;
    public EnemyDataEntry(EnemyData data) => this.data = data;

    public override string Table => TABLE;
    public override string Key => MakeKey(data.type, data.defenceType);
    public override object Target => data;
    public static string MakeKey(EnemyType type, DefenceType defence) => $"{type}_{defence}";

    public override Dictionary<string, object> Export() => new Dictionary<string, object>
    {
        { "HpMultiplier", data.hpMultiplier },
        { "MoveSpeed", data.moveSpeed },
    };

    public override void Apply(Dictionary<string, object> f)
    {
        if (TryFloat(f, "HpMultiplier", out float v)) data.hpMultiplier = v;
        if (TryFloat(f, "MoveSpeed", out v)) data.moveSpeed = v;
    }
}

// StageData.csv : key = StageData.key (Normal_0 · Hard_0 · MultiGame)
public class StageDataEntry : RemoteDataEntry
{
    public const string TABLE = "StageData";
    readonly StageData data;
    public StageDataEntry(StageData data) => this.data = data;

    public override string Table => TABLE;
    public override string Key => data.key;
    public override object Target => data;

    public override Dictionary<string, object> Export() => new Dictionary<string, object>
    {
        { "EnemyHp", data.enemyHp },
        { "AddHpRatioPerWave", data.addHpRatioPerWave },
        { "MultiHpPerWave", data.multiHpPerWave },
        { "CycleHpMuls", JoinFloats(data.cycleHpMuls) },
        { "BossDefenceType", data.bossDefenceType.ToString() },
        { "Traits", string.Join("/", data.traits ?? new EnemyTraitType[0]) },
    };

    public override void Apply(Dictionary<string, object> f)
    {
        if (TryFloat(f, "EnemyHp", out float v)) data.enemyHp = v;
        if (TryFloat(f, "AddHpRatioPerWave", out v)) data.addHpRatioPerWave = v;
        if (TryFloat(f, "MultiHpPerWave", out v)) data.multiHpPerWave = v;
        if (TryString(f, "CycleHpMuls", out string s)) data.cycleHpMuls = ParseFloats(s);
        if (TryString(f, "BossDefenceType", out s))
        {
            if (Enum.TryParse(s, out DefenceType d)) data.bossDefenceType = d;
            else Debug.LogWarning($"[RemoteGameData] StageData/{Key} BossDefenceType '{s}' 읽기 실패");
        }
        if (TryString(f, "Traits", out s)) data.traits = StageData.ParseTraits(s, $"StageData/{Key}");
    }
}

// MinionData.csv : key = 미니언 key. 기본 스탯(AttackPower…, "/"로 머지 레벨별) · Values · BaseSkillValues · BaseSkillCoolTime · Coin · ReinforceAttackPower
//   Values·BaseSkillValues는 CSV처럼 종마다 ApplyValuesSheet·ApplySkillSheet로 미니언 고유 수치에 들어감
//   되돌리기 = 기본 스탯 목록 복사본 + 미니언 클래스(FlameMinionData 등) 고유 수치 필드 복사본
public class MinionDataEntry : RemoteDataEntry
{
    public const string TABLE = "MinionData";
    static readonly StatType[] STAT_COLUMNS = { StatType.AttackPower, StatType.AttackSpeed, StatType.AttackRange, StatType.CritChance };
    readonly MinionData data;
    public MinionDataEntry(MinionData data) => this.data = data;

    public override string Table => TABLE;
    public override string Key => data.key;
    public override object Target => data;

    public override Dictionary<string, object> Export()
    {
        var d = new Dictionary<string, object>();
        foreach (StatType st in STAT_COLUMNS)
        {
            MinionStat stat = data.GetBaseStat(st);
            if (stat?.values != null && stat.values.Length > 0)
                d[st.ToString()] = string.Join("/", stat.values.Select(x => x?.Trim()));
        }
        d["Values"] = data.descValues ?? "";
        d["BaseSkillValues"] = data.baseSkillValues ?? "";
        d["BaseSkillCoolTime"] = data.skillCooltime;
        d["Coin"] = data.offerDiceCoinPrice;
        d["ReinforceAttackPower"] = data.reinforceAttackPowerPercent;
        return d;
    }

    public override void Apply(Dictionary<string, object> f)
    {
        foreach (StatType st in STAT_COLUMNS)
        {
            if (!TryString(f, st.ToString(), out string raw) || string.IsNullOrWhiteSpace(raw))
                continue;
            if (st == StatType.AttackPower)
                raw = MinionData.ToMergeLinear(raw);
            var stat = new MinionStat { statType = st, values = raw.Split('/').Select(v => v.Trim()).ToArray() };
            int idx = data.baseMinionStats.FindIndex(s => s.statType == st);
            if (idx >= 0) data.baseMinionStats[idx] = stat;
            else data.baseMinionStats.Add(stat);
        }
        if (TryString(f, "Values", out string values))
        {
            data.descValues = values;
            float[][] parsed = MinionData.ParseSkillValues(values);
            if (parsed.Length > 0)
                data.ApplyValuesSheet(parsed);
        }
        if (TryString(f, "BaseSkillValues", out string skillValues))
        {
            data.baseSkillValues = skillValues;
            float[][] parsed = MinionData.ParseSkillValues(skillValues);
            if (parsed.Length > 0)
                data.ApplySkillSheet(parsed);
        }
        if (TryFloat(f, "BaseSkillCoolTime", out float cool)) data.skillCooltime = Mathf.Max(0f, cool);
        if (TryInt(f, "Coin", out int coin)) data.offerDiceCoinPrice = coin;
        if (TryFloat(f, "ReinforceAttackPower", out float rp)) data.reinforceAttackPowerPercent = rp;
    }

    List<MinionStat> baseStats;
    readonly List<(FieldInfo field, object value)> subclassFields = new List<(FieldInfo, object)>();

    public override void CaptureBaseline()
    {
        base.CaptureBaseline();
        baseStats = CloneStats(data.baseMinionStats);
        subclassFields.Clear();
        for (Type t = data.GetType(); t != null && t != typeof(MinionData); t = t.BaseType)
        {
            foreach (FieldInfo field in t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
            {
                bool serialized = (field.IsPublic && !field.IsNotSerialized) || field.IsDefined(typeof(SerializeField), false);
                if (serialized && IsPlainDataType(field.FieldType))
                    subclassFields.Add((field, CloneValue(field.GetValue(data))));
            }
        }
    }

    public override void RestoreBaseline()
    {
        base.RestoreBaseline();
        if (baseStats != null)
            data.baseMinionStats = CloneStats(baseStats);
        foreach (var (field, value) in subclassFields)
            field.SetValue(data, CloneValue(value));
    }

    static List<MinionStat> CloneStats(List<MinionStat> src) => src?.Select(s => new MinionStat
    {
        statType = s.statType,
        values = s.values != null ? (string[])s.values.Clone() : null,
    }).ToList() ?? new List<MinionStat>();

    static bool IsPlainDataType(Type t)
    {
        if (t.IsArray)
            return IsPlainDataType(t.GetElementType());
        if (t.IsGenericType && t.GetGenericTypeDefinition() == typeof(List<>))
            return IsPlainDataType(t.GetGenericArguments()[0]);
        return t.IsPrimitive || t.IsEnum || t == typeof(string) || t == typeof(Vector2) || t == typeof(Vector3) || t == typeof(Color);
    }

    static object CloneValue(object v)
    {
        if (v is Array arr)
            return arr.Clone();
        if (v is IList list)
            return Activator.CreateInstance(v.GetType(), list);
        return v;
    }
}

// HeroData.csv : key = 용사 key. 스탯 열(AttackPower·MaxHp…) · Add{스탯} · InitBuffValue · AddBuffValue · Skill1Value~Skill3Value("기본/강화" 쉼표로)
//   되돌리기 = 그 용사 행 전체 JSON 복사본 (에셋 참조 없는 일반 클래스)
public class HeroDataEntry : RemoteDataEntry
{
    public const string TABLE = "HeroData";
    readonly HeroDataTable.HeroData data;
    public HeroDataEntry(HeroDataTable.HeroData data) => this.data = data;

    public override string Table => TABLE;
    public override string Key => data.key;
    public override object Target => data;

    public override Dictionary<string, object> Export()
    {
        var d = new Dictionary<string, object>();
        foreach (StatType st in HeroDataTable.STAT_COLUMNS)
        {
            if (data.TryGetStat(st, out float v))
                d[st.ToString()] = v;
            float add = data.GetAdd(st);
            if (add != 0f)
                d["Add" + st] = add;
        }
        d["InitBuffValue"] = data.eliteBuffInit;
        d["AddBuffValue"] = data.eliteBuffAdd;
        for (int i = 0; i < data.skills.Count; i++)
            d[$"Skill{i + 1}Value"] = FormatSkill(data.skills[i]);
        return d;
    }

    public override void Apply(Dictionary<string, object> f)
    {
        foreach (StatType st in HeroDataTable.STAT_COLUMNS)
        {
            if (TryFloat(f, st.ToString(), out float v))
                SetStat(data.stats, st, v);
            if (TryFloat(f, "Add" + st, out float add))
                SetStat(data.addStats, st, add);
        }
        if (TryFloat(f, "InitBuffValue", out float init)) data.eliteBuffInit = init;
        if (TryFloat(f, "AddBuffValue", out float addBuff)) data.eliteBuffAdd = addBuff;
        for (int i = 0; i < 3; i++)
        {
            if (!TryString(f, $"Skill{i + 1}Value", out string text))
                continue;
            while (data.skills.Count <= i)
                data.skills.Add(new HeroDataTable.HeroSkill { desc = "" });
            var parsed = HeroDataTable.HeroSkill.Parse("", text);
            data.skills[i].values = parsed.values;
            data.skills[i].enhancedValues = parsed.enhancedValues;
        }
    }

    static void SetStat(List<HeroDataTable.HeroStat> list, StatType st, float value)
    {
        var s = list.FirstOrDefault(e => e.statType == st);
        if (s != null) s.value = value;
        else list.Add(new HeroDataTable.HeroStat { statType = st, value = value });
    }

    static string FormatSkill(HeroDataTable.HeroSkill s)
    {
        var parts = new List<string>();
        for (int i = 0; i < s.values.Count; i++)
        {
            float v = s.values[i];
            float e = i < s.enhancedValues.Count ? s.enhancedValues[i] : v;
            parts.Add(v == e ? GameDataJson.FormatFloat(v) : $"{GameDataJson.FormatFloat(v)}/{GameDataJson.FormatFloat(e)}");
        }
        return string.Join(",", parts);
    }

    string baselineJson;
    public override void CaptureBaseline() => baselineJson = JsonUtility.ToJson(data);
    public override void RestoreBaseline()
    {
        if (!string.IsNullOrEmpty(baselineJson))
            JsonUtility.FromJsonOverwrite(baselineJson, data);
    }
}

// 유저 경험치 규칙 (UserExpConfig) : gameData/UserExp/{BaseExp · ExpPerLevel · ExpPerWave · LevelExps("50/75/…")}
//   계정 성장이라 멀티 방 값을 따르지 않음
public class UserExpEntry : RemoteDataEntry
{
    public const string TABLE = "UserExp";
    public static readonly UserExpEntry Instance = new UserExpEntry();
    static readonly object target = new object();

    public override string Table => TABLE;
    public override string Key => null;
    public override object Target => target;
    public override bool SharedInRoom => false;

    public override Dictionary<string, object> Export() => new Dictionary<string, object>
    {
        { "BaseExp", UserExpConfig.baseExp },
        { "ExpPerLevel", UserExpConfig.expPerLevel },
        { "ExpPerWave", UserExpConfig.expPerWave },
        { "LevelExps", UserExpConfig.levelExps != null ? string.Join("/", UserExpConfig.levelExps) : "" },
    };

    public override void Apply(Dictionary<string, object> f)
    {
        if (TryInt(f, "BaseExp", out int b)) UserExpConfig.baseExp = b;
        if (TryInt(f, "ExpPerLevel", out int p)) UserExpConfig.expPerLevel = p;
        if (TryFloat(f, "ExpPerWave", out float w)) UserExpConfig.expPerWave = Mathf.Max(0f, w);
        if (TryString(f, "LevelExps", out string s))
        {
            int[] exps = ParseFloats(s).Select(Mathf.RoundToInt).ToArray();
            UserExpConfig.levelExps = exps.Length > 0 ? exps : null;
        }
    }

    public override void CaptureBaseline() { }
    public override void RestoreBaseline() => UserExpConfig.ResetToDefault();
}
