using System.Collections.Generic;

// (2026-12-18 사용자) 에픽 = 여러 효과 묶음: 에픽 자기 효과 + 재료 레어 효과 (만드는 곳 = ItemManager.Create)
//   칸·이름·설명은 이 아이템(에픽 데이터), 실제 효과는 parts가 함 → 모든 호출을 parts에 그대로 전달
public class ComboItem : Item
{
    readonly List<Item> parts = new List<Item>();
    public IReadOnlyList<Item> Parts => parts;

    public void AddPart(Item part)
    {
        if (part == null)
            return;
        part.ComboOwner = this;
        parts.Add(part);
    }

    // HUD 상태 = 발동 중인 효과 → 쿨타임 중인 효과 → 횟수가 있는 효과 순
    public override ItemStatus GetStatus()
    {
        ItemStatus best = default;
        int bestRank = 0;
        foreach (Item p in parts)
        {
            ItemStatus st = p.GetStatus();
            int rank = st.IsActive ? 3 : st.IsCooling ? 2 : st.count != null ? 1 : 0;
            if (rank > bestRank)
            {
                best = st;
                bestRank = rank;
            }
        }
        return best;
    }

    public override void OnEquip() { foreach (Item p in parts) p.OnEquip(); }
    public override void OnUnequip() { foreach (Item p in parts) p.Unequip(); }

    public override void Tick(float dt)
    {
        foreach (Item p in parts)
        {
            p.TickBuffs(dt);
            p.Tick(dt);
        }
    }

    public override void OnSlimeAttack(Weapon weapon) { foreach (Item p in parts) p.OnSlimeAttack(weapon); }
    public override void OnBulletFired(SlimeBulletObject bullet) { foreach (Item p in parts) p.OnBulletFired(bullet); }
    public override void BeforeHit(ItemHitContext hit) { foreach (Item p in parts) p.BeforeHit(hit); }
    public override void AfterHit(ItemHitContext hit) { foreach (Item p in parts) p.AfterHit(hit); }
    public override void OnAllyHit(Enemy enemy, AllyUnitDamageData damage) { foreach (Item p in parts) p.OnAllyHit(enemy, damage); }
    public override void OnSlimeDamaged(float amount) { foreach (Item p in parts) p.OnSlimeDamaged(amount); }
    public override void OnEnemyKilled(Enemy enemy, IAllyUnit killer) { foreach (Item p in parts) p.OnEnemyKilled(enemy, killer); }
    public override void OnEnemyLeaked(Enemy enemy) { foreach (Item p in parts) p.OnEnemyLeaked(enemy); }
    public override void OnSlimeMoved() { foreach (Item p in parts) p.OnSlimeMoved(); }
    public override void OnSkillUsed(int skillIndex) { foreach (Item p in parts) p.OnSkillUsed(skillIndex); }
    public override void OnWaveStart(int waveIdx) { foreach (Item p in parts) p.OnWaveStart(waveIdx); }
    public override void OnWaveEnd(int waveIdx) { foreach (Item p in parts) p.OnWaveEnd(waveIdx); }
    public override void OnBreakTimeStart(int nextWaveIdx) { foreach (Item p in parts) p.OnBreakTimeStart(nextWaveIdx); }
    public override void OnMinionSkillUsed(Minion minion) { foreach (Item p in parts) p.OnMinionSkillUsed(minion); }

    // (2026-12-19 사용자) 각인 짝 카드(A + B)도 이 묶음으로 만듦 (HeroCoreManager.Create)
    public override void OnSkillUsedAt(HeroSkillUsedEvent e) { foreach (Item p in parts) p.OnSkillUsedAt(e); }
    public override void OnSkillEnded(int skillIndex) { foreach (Item p in parts) p.OnSkillEnded(skillIndex); }
    public override float SkillValueMul(string kind) { float v = 1f; foreach (Item p in parts) v *= p.SkillValueMul(kind); return v; }
    public override float SkillValueAdd(string kind) { float v = 0f; foreach (Item p in parts) v += p.SkillValueAdd(kind); return v; }
    public override bool FreeSkillCast { get { foreach (Item p in parts) if (p.FreeSkillCast) return true; return false; } }

    public override float DotDamageMul(Enemy enemy)
    {
        float v = 1f;
        foreach (Item p in parts) v *= p.DotDamageMul(enemy);
        return v;
    }

    public override float ChargeTimeMul
    {
        get { float v = 1f; foreach (Item p in parts) v *= p.ChargeTimeMul; return v; }
    }

    public override float OrbitSpeedMul
    {
        get { float v = 1f; foreach (Item p in parts) v *= p.OrbitSpeedMul; return v; }
    }

    public override int ExtraEnemyCount { get { int v = 0; foreach (Item p in parts) v += p.ExtraEnemyCount; return v; } }
    public override int SwingBonusHits { get { int v = 0; foreach (Item p in parts) v += p.SwingBonusHits; return v; } }
    public override int OrbitBonusCount { get { int v = 0; foreach (Item p in parts) v += p.OrbitBonusCount; return v; } }
    public override float FreeRefreshChance { get { float v = 0f; foreach (Item p in parts) v += p.FreeRefreshChance; return v; } }
}
