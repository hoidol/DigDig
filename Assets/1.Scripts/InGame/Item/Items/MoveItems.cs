using UnityEngine;

// (2026-12-14 사용자) 상점 아이템: 자리·이동 조건 (슬라임 칸 옮기기 = ItemSupply.OnTileObjectChanged, 웨이브 중만)

// 질풍의 발걸음: 웨이브 중 자리를 옮기면 Values[0]초간 공속 +Values[1]% (쿨타임 Values[2]초)
public class MoveHasteItem : Item
{
    ItemBuff buff;
    float cooldown;

    public override void OnEquip() => buff = NewBuff(StatType.AttackSpeed, true);
    public override void Tick(float dt) { if (cooldown > 0f) cooldown -= dt; }

    public override void OnSlimeMoved()
    {
        if (cooldown > 0f)
            return;
        cooldown = Value(2, 5f);
        buff.SetFor(Value(0, 2f), Value(1, 50f));
    }
}

// 기습: 웨이브 중 자리를 옮기면 다음 기본 공격 확정 치명타 (쿨타임 Values[0]초)
public class MoveCritItem : Item
{
    float cooldown;
    bool ready;

    public override void Tick(float dt) { if (cooldown > 0f) cooldown -= dt; }

    public override void OnSlimeMoved()
    {
        if (cooldown > 0f)
            return;
        cooldown = Value(0, 3f);
        ready = true;
    }

    public override void BeforeHit(ItemHitContext hit)
    {
        if (!ready || !hit.isBasic)
            return;
        hit.data.critChance = 100f;
        ready = false;
    }

    public override void OnWaveEnd(int waveIdx) => ready = false;
}

// 뿌리내리기: 웨이브 중 한 자리에 Values[0]초 이상 있으면 공격력 +Values[1]% (옮기면 처음부터)
public class RootedItem : Item
{
    ItemBuff buff;
    float still;

    public override void OnEquip() => buff = NewBuff(StatType.AttackPower, true);
    public override void OnSlimeMoved() => still = 0f;
    public override void OnWaveStart(int waveIdx) => still = 0f;

    public override void Tick(float dt)
    {
        if (IsWave)
            still += dt;
        buff.Set(IsWave && still >= Value(0, 5f) ? Value(1, 30f) : 0f);
    }
}

// 경로까지 거리(칸) 도우미: 슬라임 위치 ↔ 가장 가까운 적 경로 지점 / 칸 간격
public static class ItemPathUtil
{
    public static bool TryGetPathDistance(Slime slime, out float tiles)
    {
        tiles = 0f;
        if (slime == null || TileManager.Instance == null)
            return false;
        Vector2 pos = slime.transform.position;
        if (!HeroPathAvatar.FindNearestOnRoutes(pos, out _, out _, out Vector2 p))
            return false;
        float spacing = TileManager.Instance.TileSpacing;
        tiles = Vector2.Distance(pos, p) / (spacing > 0f ? spacing : 1f);
        return true;
    }
}

// 전선 사수: 적 경로와 맞닿은 칸(경로까지 Values[2]칸 이하)이면 공격력 +Values[0]%, 떨어진 칸이면 공격 범위 +Values[1]
public class FrontLineItem : Item
{
    ItemBuff attack, range;
    float timer;

    public override void OnEquip()
    {
        attack = NewBuff(StatType.AttackPower, true);
        range = NewBuff(StatType.AttackRange, false);
    }

    public override void Tick(float dt)
    {
        if ((timer -= dt) > 0f)
            return;
        timer = 0.3f;
        bool has = ItemPathUtil.TryGetPathDistance(slime, out float tiles);
        bool near = has && tiles <= Value(2, 1.1f);
        attack.Set(has && near ? Value(0, 15f) : 0f);
        range.Set(has && !near ? Value(1, 50f) : 0f);
    }
}

// 고지대: 경로에서 Values[0]칸 이상 떨어져 있으면 공격 범위 +Values[1]%, 공속 -Values[2]%
public class HighGroundItem : Item
{
    ItemBuff range, speed;
    float timer;

    public override void OnEquip()
    {
        range = NewBuff(StatType.AttackRange, true);
        speed = NewBuff(StatType.AttackSpeed, true);
    }

    public override void Tick(float dt)
    {
        if ((timer -= dt) > 0f)
            return;
        timer = 0.3f;
        bool far = ItemPathUtil.TryGetPathDistance(slime, out float tiles) && tiles >= Value(0, 2f);
        range.Set(far ? Value(1, 25f) : 0f);
        speed.Set(far ? -Value(2, 10f) : 0f);
    }
}

// 착지 충격: 웨이브 중 자리를 옮기면 새 자리 반경 Values[3] 안 적에게 공격력 Values[0]% 피해 + Values[1]초 스턴 (쿨타임 Values[2]초)
public class LandingShockItem : Item
{
    float cooldown;

    public override void Tick(float dt) { if (cooldown > 0f) cooldown -= dt; }

    public override void OnSlimeMoved()
    {
        if (cooldown > 0f || slime == null)
            return;
        cooldown = Value(2, 6f);
        Vector2 pos = slime.transform.position;
        float radius = Value(3, 1.5f);
        HeroSkillVisual.PlayRing(pos, radius, new Color(1f, 0.85f, 0.4f));
        float damage = AttackPower * Value(0, 100f) / 100f;
        foreach (Enemy e in HeroSlimeAbility.EnemiesInRange(pos, radius))
        {
            DealItemDamage(e, damage);
            if (e != null && e.CurHp > 0f)
                e.ApplyStatusEffect(new StunEffect(Value(1, 0.5f)));
        }
    }
}
