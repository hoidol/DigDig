using System.Collections.Generic;
using UnityEngine;

// (2026-12-14 사용자) 상점 아이템: 처치 조건 (Enemy.Destroy → ItemSupply.NotifyEnemyKilled, killer = 마지막으로 때린 아군)
//   아이템 피해(폭사·파편 등)로 죽은 적은 연쇄 효과를 다시 일으키지 않음 (IsItemKill)

// 피의 축제: 용사가 Values[1]초 안에 Values[0]기 처치하면 Values[2]초간 공속 +Values[3]%
public class KillStreakHasteItem : Item
{
    readonly Queue<float> kills = new Queue<float>();
    ItemBuff buff;

    public override void OnEquip() => buff = NewBuff(StatType.AttackSpeed, true);

    public override void OnEnemyKilled(Enemy enemy, IAllyUnit killer)
    {
        if (!(killer is Slime))
            return;
        float now = Time.time;
        kills.Enqueue(now);
        while (kills.Count > 0 && now - kills.Peek() > Value(1, 3f))
            kills.Dequeue();
        if (kills.Count >= Value(0, 3f))
        {
            kills.Clear();
            buff.SetFor(Value(2, 5f), Value(3, 30f));
        }
    }
}

// 보급품: 용사가 처치하면 Values[0]% 확률로 골드 +Values[1]
public class KillGoldItem : Item
{
    public override void OnEnemyKilled(Enemy enemy, IAllyUnit killer)
    {
        if (!(killer is Slime) || slime == null || Random.Range(0f, 100f) >= Value(0, 10f))
            return;
        int gold = Mathf.Max(1, Mathf.RoundToInt(Value(1, 1f)));
        slime.AddCoin(gold);
        EffectManager.PlayPopText((Vector2)enemy.transform.position + Vector2.up * 0.8f, $"+{gold}", new Color(1f, 0.85f, 0.2f));
    }
}

// 영혼 수확: 용사 처치마다 공격력 +Values[0]% (그 웨이브 동안, 최대 +Values[1]%)
public class KillStackAttackItem : Item
{
    ItemBuff buff;
    int stacks;

    public override void OnEquip() => buff = NewBuff(StatType.AttackPower, true);

    public override void OnEnemyKilled(Enemy enemy, IAllyUnit killer)
    {
        if (!(killer is Slime))
            return;
        stacks++;
        buff.Set(Mathf.Min(Value(0, 0.5f) * stacks, Value(1, 5f)));
    }

    public override void OnWaveEnd(int waveIdx)
    {
        stacks = 0;
        buff.Clear();
    }
}

// 폭사: 용사가 처치한 적이 터져 반경 Values[1] 안 적에게 공격력 Values[0]% 피해
public class KillExplodeItem : Item
{
    public override void OnEnemyKilled(Enemy enemy, IAllyUnit killer)
    {
        if (!(killer is Slime) || IsItemKill(enemy))
            return;
        Vector2 pos = enemy.transform.position;
        float radius = Value(1, 1f);
        EffectManager.Instance?.Play(EffectType.SmallExplosion, pos);
        float damage = AttackPower * Value(0, 30f) / 100f;
        foreach (Enemy e in HeroSlimeAbility.EnemiesInRange(pos, radius))
            if (e != enemy)
                DealItemDamage(e, damage);
    }
}

// 파편: 용사가 처치한 적에서 파편 Values[0]개가 반경 Values[2] 안 랜덤 적에게 날아가 공격력 Values[1]% 피해
public class KillShardsItem : Item
{
    static readonly Color SHARD_COLOR = new Color(0.85f, 0.9f, 1f);

    public override void OnEnemyKilled(Enemy enemy, IAllyUnit killer)
    {
        if (!(killer is Slime) || IsItemKill(enemy))
            return;
        Vector2 from = enemy.transform.position;
        List<Enemy> near = HeroSlimeAbility.EnemiesInRange(from, Value(2, 2f));
        near.Remove(enemy);
        float damage = AttackPower * Value(1, 30f) / 100f;
        int count = Mathf.RoundToInt(Value(0, 2f));
        for (int i = 0; i < count && near.Count > 0; i++)
        {
            int idx = Random.Range(0, near.Count);
            Enemy target = near[idx];
            near.RemoveAt(idx);
            PlayShard(from, target.transform.position);
            DealItemDamage(target, damage);
        }
    }

    static void PlayShard(Vector2 from, Vector2 to)
    {
        LineRenderer lr = HeroSkillVisual.CreateLine("ItemShard", SHARD_COLOR, 0.05f);
        lr.positionCount = 2;
        lr.SetPosition(0, from);
        lr.SetPosition(1, to);
        HeroSkillVisual.Run(lr.gameObject, 0.15f, t => HeroSkillVisual.SetAlpha(lr, SHARD_COLOR, 1f - t));
    }
}

// 사냥 본능: 강적(엘리트·보스)을 용사나 정예 칸 미니언이 처치하면 다음 웨이브 동안 용사·정예 공격력 +Values[0]% (대상 = CSV Target)
public class StrongKillNextWaveItem : Item
{
    ItemBuff buff;
    bool pending;

    public override void OnEquip() => buff = NewBuff(StatType.AttackPower, true);

    public override void OnEnemyKilled(Enemy enemy, IAllyUnit killer)
    {
        if (enemy.IsEliteOrBoss && (killer is Slime || IsEliteMinion(killer)))
            pending = true;
    }

    public override void OnWaveStart(int waveIdx)
    {
        buff.Set(pending ? Value(0, 15f) : 0f);
        pending = false;
    }

    public override void OnWaveEnd(int waveIdx) => buff.Clear();
}

// 약점 사냥: 용사가 상성인 적을 처치하면 스킬 쿨타임 Values[0]% 충전
public class CounterKillChargeItem : Item
{
    public override void OnEnemyKilled(Enemy enemy, IAllyUnit killer)
    {
        if (!(killer is Slime) || slime == null || DefenceInfo.Get(slime.AttackType, enemy.DefenceType) <= 1.001f)
            return;
        HeroSlimeAbility hero = Hero;
        if (hero != null && !hero.IsFull)
            hero.AddChargeTime(hero.ChargeTime * Value(0, 2f) / 100f);
    }
}
