using UnityEngine;

//플레이어가 공격하면 같이 방향으로 쏨
//충돌 안하게 하자
// (2026-11-26) 진화 = MinionEvolutionSetting + EvolutionMinion/Behaviours (예전 [각성] 효과 삭제)
public class OrbitMinion : Minion, IRotationDirectionUnit
{
    public override HitFxStyle HitFxStyle => HitFxStyle.Debris; // (2026-12-05 사용자) 적중 이펙트 = 파편만

    // 회전 방향 설정 (설정 버튼). 타겟을 노리지 않으므로 타겟 방식 버튼은 숨김
    public RotationDirection RotationDirection => orbitMachine.rotationDirection;
    public void SetRotationDirection(RotationDirection direction) => orbitMachine.rotationDirection = direction;
    public override bool UseFindTarget => false;
    public const RotationDirection DEFAULT_ROTATION = RotationDirection.Clockwise; // (2026-12-06 사용자, 이전 반시계)

    public OrbitMachine orbitMachine;
    public OrbitMinionData orbitMinionData;
    public int orbitCount;
    public float rotationSpeed;
    public float radius; // (2026-11-30) = 공격 범위 AttackRange (MinionData.csv, 사거리 버프·강화 카드 반영)

    public override void Spawn(Vector2 pos, int lv)
    {
        orbitMinionData = MinionManager.Instance.GetMinionData(key) as OrbitMinionData;
        base.Spawn(pos, lv);
    }

    public override void InitMinion()
    {
        orbitCount = orbitMinionData.orbitCount.GetByMergeLevel(mergeLevel);

        base.InitMinion();

        //회전 머신 설정
        orbitMachine.damage = AttackPower;
        orbitMachine.attackType = AttackType;
        orbitMachine.owner = this;
        orbitMachine.rotationDirection = DEFAULT_ROTATION; // (2026-12-06 사용자) 도나 기본 회전 = 시계 방향

        Debug.Log($"OrbitMinion InitMinion() {key} MergeLevel {mergeLevel} AttackPower {AttackPower}");
        for (int i = 0; i < orbitCount; i++)
            orbitMachine.AddOrbit();
    }

    public override void StartDrag()
    {
        base.StartDrag();
        orbitMachine.gameObject.SetActive(false);
    }
    public override void EndDrag(Tile t)
    {
        base.EndDrag(t);
        orbitMachine.gameObject.SetActive(true);
    }

    public override void UpdateMinion()
    {
        base.UpdateMinion();
        orbitMachine.damage = AttackPower;
        // 회전 속도 = 공속 (버프 반영 후 값). 공격 타이머와 같은 기준: AttackSpeed가 ATTACK_SPEED_PER_SECOND일 때 orbitRotationSpeed
        rotationSpeed = orbitMinionData.orbitRotationSpeed * AttackSpeed / GameSetting.ATTACK_SPEED_PER_SECOND;
        orbitMachine.rotationSpeed = rotationSpeed;
        // 회전 반경 = 공격 범위 (버프 반영 후 값)
        radius = AttackRange;
        orbitMachine.SetRadius(radius);
        Debug.Log($"OrbitMinion UpdateMinion() {key} MergeLevel {mergeLevel} AttackPower {AttackPower}");
        orbitMachine.UpdateOrbitMachine();
    }
    // 발사 없음. 타이머만 리셋 (안 하면 attackTimer가 1 이상으로 남아 매 프레임 타겟을 찾음)
    public override void Fire(Vector2 dir)
    {
        attackTimer = 0;
    }

    public override AllyBulletObject GetBullet()
    {
        return null;
    }
}