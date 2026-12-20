using UnityEngine;

// (2026-12-14 사용자) 상점 아이템: 골드·주사위 코인·상점 조건

// 부자의 검: 가진 골드 Values[0]당 용사 공격력 +Values[1]% (최대 +Values[2]%)
public class GoldAttackItem : Item
{
    ItemBuff buff;
    public override void OnEquip() => buff = NewBuff(StatType.AttackPower, true);

    public override void Tick(float dt)
    {
        if (slime == null)
            return;
        float per = Mathf.Max(1f, Value(0, 10f));
        buff.Set(Mathf.Min(Mathf.Floor(slime.coin / per) * Value(1, 1f), Value(2, 20f)));
    }
}

// 투자: 브레이크타임 시작 때 가진 골드의 Values[0]% 이자 (최대 +Values[1])
public class InterestItem : Item
{
    public override void OnBreakTimeStart(int nextWaveIdx)
    {
        if (slime == null)
            return;
        int gold = Mathf.Min(Mathf.FloorToInt(slime.coin * Value(0, 10f) / 100f), Mathf.RoundToInt(Value(1, 10f)));
        if (gold <= 0)
            return;
        slime.AddCoin(gold);
        EffectManager.PlayPopText((Vector2)slime.transform.position + Vector2.up, $"+{gold}", new Color(1f, 0.85f, 0.2f));
    }
}

// 도박꾼: 상점 갱신 시 Values[0]% 확률로 무료 (ItemSupply.TryRefresh)
public class FreeRefreshItem : Item
{
    public override float FreeRefreshChance => Value(0, 20f);
}

// 주사위 장인: 주사위 코인을 남기고 웨이브를 시작하면 남은 코인 1개당 그 웨이브 동안 공격력 +Values[0]%
public class DiceCoinAttackItem : Item
{
    ItemBuff buff;
    public override void OnEquip() => buff = NewBuff(StatType.AttackPower, true);
    public override void OnWaveStart(int waveIdx) => buff.Set(slime != null ? Value(0, 5f) * slime.diceCoin : 0f);
    public override void OnWaveEnd(int waveIdx) => buff.Clear();
}
