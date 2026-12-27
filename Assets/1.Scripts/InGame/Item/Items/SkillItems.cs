using UnityEngine;

// (2026-12-14 사용자) 상점 아이템: 용사 스킬·에너지 조건 ("스킬 쿨타임" = 에너지 충전 시간)

// 시간의 모래시계: 용사 스킬 쿨타임(충전 시간) -Values[0]%, Target Both면 정예 칸 미니언 스킬 쿨타임도 -Values[0]% (= 스킬 속도 +)
public class SkillCooldownItem : Item
{
    public override float ChargeTimeMul => Mathf.Clamp(1f - Value(0, 12f) / 100f, 0.05f, 1f);

    public override void OnEquip()
    {
        if (Data == null || (Data.target != ItemTarget.Both && Data.target != ItemTarget.Elite))
            return;
        // 쿨타임 -12% = 진행 속도 ×(1/0.88) → SkillCooldownSpeed +13.6
        float speedUp = (1f / ChargeTimeMul - 1f) * 100f;
        NewBuff(StatType.SkillCooldownSpeed, false, false, true).Set(speedUp);
    }
}

// 처형인의 맹세: 스킬 발동 후 Values[0]초 안에 용사가 적을 처치하면 스킬 쿨타임 Values[1]% 즉시 회복 (발동 1번에 1번)
public class SkillKillRefundItem : Item
{
    float window;

    public override void OnSkillUsed(int skillIndex) => window = Value(0, 5f);
    public override void Tick(float dt) { if (window > 0f) window -= dt; }

    public override void OnEnemyKilled(Enemy enemy, IAllyUnit killer)
    {
        if (window <= 0f || !(killer is Slime))
            return;
        HeroSlimeAbility hero = Hero;
        if (hero == null || hero.IsFull)
            return;
        window = 0f;
        hero.AddChargeTime(hero.ChargeTime * Value(1, 50f) / 100f);
    }
}

// 각성의 여운: 스킬 발동 후 Values[0]초 동안 공격력 +Values[1]%, (2026-12-15) 공격 속도 +Values[2]% (비우면 없음)
public class SkillAttackUpItem : Item
{
    ItemBuff buff, speed;
    public override void OnEquip()
    {
        buff = NewBuff(StatType.AttackPower, true);
        speed = NewBuff(StatType.AttackSpeed, true);
    }

    public override void OnSkillUsed(int skillIndex)
    {
        buff.SetFor(Value(0, 3f), Value(1, 25f));
        speed.SetFor(Value(0, 3f), Value(2, 0f));
    }
}

// 공명: 스킬 발동 시 Values[0]초 동안 정예 칸 미니언 공속 +Values[1]% (대상 = CSV Target, 보통 Elite)
public class SkillEliteHasteItem : Item
{
    ItemBuff buff;
    public override void OnEquip() => buff = NewBuff(StatType.AttackSpeed, true);
    public override void OnSkillUsed(int skillIndex) => buff.SetFor(Value(0, 4f), Value(1, 12f));
}

// 마력 과부하: 에너지가 가득 찬 동안 공격력 +Values[0]% (스킬 해방 전엔 없음)
public class FullEnergyAttackItem : Item
{
    ItemBuff buff;
    public override void OnEquip() => buff = NewBuff(StatType.AttackPower, true);

    public override void Tick(float dt)
    {
        HeroSlimeAbility hero = Hero;
        buff.Set(hero != null && hero.UnlockedSkillCount > 0 && hero.IsFull ? Value(0, 20f) : 0f);
    }
}

// 빈 그릇: 에너지가 0개인 동안 공속 +Values[0]% (스킬 해방 전엔 없음)
public class EmptyEnergyHasteItem : Item
{
    ItemBuff buff;
    public override void OnEquip() => buff = NewBuff(StatType.AttackSpeed, true);

    public override void Tick(float dt)
    {
        HeroSlimeAbility hero = Hero;
        buff.Set(hero != null && hero.UnlockedSkillCount > 0 && hero.Charges == 0 ? Value(0, 15f) : 0f);
    }
}

// 포위망: 용사 공격 범위 안에 적이 Values[0]기 이상이면 스킬 쿨타임 -Values[1]%
public class CrowdChargeItem : Item
{
    bool active;
    float timer;

    public override float ChargeTimeMul => active ? Mathf.Clamp01(1f - Value(1, 10f) / 100f) : 1f;

    public override void Tick(float dt)
    {
        if ((timer -= dt) > 0f)
            return;
        timer = 0.3f;
        active = IsWave && slime != null && slime.statMgr != null
            && HeroSlimeAbility.EnemiesInRange(slime.transform.position, slime.statMgr.AttackRange).Count >= Value(0, 15f);
    }
}
