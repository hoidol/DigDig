using System.Collections.Generic;

// (2026-12-14 사용자) 스탯 아이템: Values = 용사 값 / 정예 값 (%, 치명률은 %p)
//   공격력·공격 속도 = 곱하기(1 + 값/100), 그 외(치명률·강적 피해 등) = 더하기
//   Target Hero = 용사만, Elite = 정예 칸만, Both = 둘 다 (정예 칸 버프 = EliteArea 출처로 등록 → 칸 정보에 아이템 이름으로 표시)
public class StatItem : Item
{
    Buff heroBuff;
    bool eliteApplied;

    bool ToHero => Data.target != ItemTarget.Elite;
    bool ToElite => Data.target != ItemTarget.Hero;

    Buff MakeBuff(float value)
    {
        StatType st = Data.statType;
        bool mul = st == StatType.AttackPower || st == StatType.AttackSpeed;
        if (!mul && st == StatType.AttackRange)
            value /= StatData.RANGE_DISPLAY_MUL; // 공격 범위는 화면 값(×100)으로 적음
        return new Buff(st, mul ? 1f + value / 100f : value, mul ? StatOpType.Multiply : StatOpType.Add);
    }

    public override void OnEquip()
    {
        if (Data == null || !Data.hasStat || slime == null)
            return;
        if (ToHero)
        {
            heroBuff = MakeBuff(Value(0));
            slime.AddBuff(heroBuff);
        }
        if (ToElite)
        {
            // Both면 두 번째 값, Elite만이면 첫 번째 값
            float v = Data.target == ItemTarget.Both ? Value(1) : Value(0);
            EliteArea.GetOrCreate(slime).SetEliteBuffs(this, new List<Buff> { MakeBuff(v) });
            eliteApplied = true;
        }
    }

    public override void OnUnequip()
    {
        if (heroBuff != null && slime != null)
            slime.RemoveBuff(heroBuff);
        heroBuff = null;
        if (eliteApplied && slime != null)
            EliteArea.GetOrCreate(slime).RemoveEliteBuffs(this);
        eliteApplied = false;
    }
}
