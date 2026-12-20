using UnityEngine;

// (2026-12-14 사용자) 상점 아이템: 슬라임 체력·웨이브 흐름·정예 칸 구성 조건

// 광전사의 피: 슬라임 체력이 낮을수록 공격력 증가 (체력 Values[0]% 이하면 최대 +Values[1]%, 가득이면 0, 사이는 비례)
public class LowHpAttackItem : Item
{
    ItemBuff buff;
    public override void OnEquip() => buff = NewBuff(StatType.AttackPower, true);

    public override void Tick(float dt)
    {
        float low = Mathf.Clamp(Value(0, 30f) / 100f, 0f, 0.99f);
        float t = Mathf.Clamp01((1f - HpRatio) / (1f - low));
        buff.Set(Mathf.Round(Value(1, 40f) * t)); // 1% 단위로만 다시 걺
    }
}

// 불굴: 웨이브마다 처음으로 체력이 Values[0]% 아래로 떨어지면 Values[2]초간 공속 +Values[1]%
public class LowHpHasteItem : Item
{
    ItemBuff buff;
    bool used;

    public override void OnEquip() => buff = NewBuff(StatType.AttackSpeed, true);
    public override void OnWaveStart(int waveIdx) => used = false;

    public override void Tick(float dt)
    {
        if (used || !IsWave || HpRatio >= Value(0, 50f) / 100f)
            return;
        used = true;
        buff.SetFor(Value(2, 5f), Value(1, 100f));
    }
}

// 여유: 슬라임 체력이 가득이면 공격력 +Values[0]%
public class FullHpAttackItem : Item
{
    ItemBuff buff;
    public override void OnEquip() => buff = NewBuff(StatType.AttackPower, true);
    public override void Tick(float dt) => buff.Set(HpRatio >= 0.999f ? Value(0, 10f) : 0f);
}

// 마지막 방어선: 적이 경로 끝에 도착할 때마다 그 웨이브 동안 공격력 +Values[0]% (대상 = CSV Target)
public class LeakAttackItem : Item
{
    ItemBuff buff;
    int stacks;

    public override void OnEquip() => buff = NewBuff(StatType.AttackPower, true);

    public override void OnEnemyLeaked(Enemy enemy)
    {
        if (!IsWave)
            return;
        stacks++;
        buff.Set(Value(0, 5f) * stacks);
    }

    public override void OnWaveEnd(int waveIdx)
    {
        stacks = 0;
        buff.Clear();
    }
}

// 단일 종족: 정예 칸 미니언(2기 이상)이 모두 같은 종류면 정예 칸 공격 범위 +Values[0] (화면 값, 대상 = CSV Target)
public class SameEliteRangeItem : Item
{
    ItemBuff buff;
    float timer;

    public override void OnEquip() => buff = NewBuff(StatType.AttackRange, false);

    public override void Tick(float dt)
    {
        if ((timer -= dt) > 0f)
            return;
        timer = 0.5f;
        buff.Set(AllSame() ? Value(0, 50f) : 0f);
    }

    static bool AllSame()
    {
        var minions = EliteArea.Current != null ? EliteArea.Current.GetEliteMinions() : null;
        if (minions == null || minions.Count < 2)
            return false;
        string key = null;
        foreach (Minion m in minions)
        {
            if (m == null)
                continue;
            if (key == null)
                key = m.key;
            else if (m.key != key)
                return false;
        }
        return key != null;
    }
}

// 선제공격: 웨이브 시작 시 Values[0]초간 공속 +Values[1]% (대상 = CSV Target)
public class WaveStartHasteItem : Item
{
    ItemBuff buff;
    public override void OnEquip() => buff = NewBuff(StatType.AttackSpeed, true);
    public override void OnWaveStart(int waveIdx) => buff.SetFor(Value(0, 5f), Value(1, 50f));
}

// 장기전: 웨이브 시작 Values[0]초 뒤부터 Values[1]초마다 공격력 +Values[2]% (최대 Values[3]중첩, 웨이브 끝나면 사라짐)
public class WaveTimeAttackItem : Item
{
    ItemBuff buff;
    public override void OnEquip() => buff = NewBuff(StatType.AttackPower, true);

    public override void Tick(float dt)
    {
        float t = slime != null ? slime.itemSupply.WaveElapsed : 0f;
        int stacks = 0;
        if (IsWave && t >= Value(0, 30f))
            stacks = Mathf.Min(Mathf.RoundToInt(Value(3, 10f)), Mathf.FloorToInt((t - Value(0, 30f)) / Mathf.Max(0.1f, Value(1, 10f))) + 1);
        buff.Set(Value(2, 3f) * stacks);
    }
}

// 저주받은 인형: 웨이브마다 적 +Values[0]기 (BattleWave 소환 수)
public class ExtraEnemiesItem : Item
{
    public override int ExtraEnemyCount => Mathf.RoundToInt(Value(0, 5f));
}
