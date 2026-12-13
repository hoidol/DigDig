using System.Collections.Generic;
using UnityEngine;

// 드래그 가능한 깃발로 높은 공격력의 폭탄을 발사함, 공속 느림 + 25% 확률로 슬로우 (고정)
// [A] 폭격
// - 깃발(MortarFlag)은 슬라임 사거리 안에서만 옮길 수 있음. 처음엔 내 TileGroup 적 경로(enemyRoots)에서 가장 가까운 지점
// - 깃발 기준 폭발 범위(boomRange) 안에 적이 있을 때만 발사 → 폭탄은 적이 아니라 깃발 자리에 떨어짐
// - 깃발을 어디 꽂느냐(경로 꺾이는 곳, 철벽이 막는 곳 등)가 배치 포인트
// 프리팹: flagPrefab에 MortarFlag 프리팹 연결
// (2026-11-26) 진화 = MinionEvolutionSetting + EvolutionMinion/Behaviours (예전 [각성] 효과 삭제)
public class MortarMinion : Minion
{
    public MortarFlag flagPrefab;

    MortarBulletSpec mortarBulletSpec;
    MortarMinionData mortarMinionData;
    public float boomRange;
    public int maxHitCount;
    public float slowChance; // 0~1. 데이터(고정)

    MortarFlag flag;
    SlowOnHitBehavior slowBehavior;
    bool needsFlagPlacement; // 소환 직후엔 아직 타일이 없어서, 타일에 올라간 뒤 깃발 위치를 정함
    // 꽂은 자리·사거리 제한·브레이크타임 드래그는 깃발(MinionDragHandle)이 맡음

    public Vector2 FlagPos => flag != null ? (Vector2)flag.transform.position : (Vector2)transform.position;
    bool IsFlagReady => flag != null && flag.gameObject.activeSelf && !needsFlagPlacement;

    public override void Spawn(Vector2 pos, int lv)
    {
        mortarMinionData = MinionManager.Instance.GetMinionData(key) as MortarMinionData;
        needsFlagPlacement = true;
        base.Spawn(pos, lv);
    }

    public override void InitMinion()
    {
        mortarBulletSpec = new MortarBulletSpec();
        boomRange = mortarMinionData.ranges.GetByMergeLevel(mergeLevel);
        maxHitCount = mortarMinionData.maxHitCounts.GetByMergeLevel(mergeLevel);
        slowChance = mortarMinionData.slowChances.GetByMergeLevel(mergeLevel);

        base.InitMinion();

        slowBehavior = new SlowOnHitBehavior(slowChance, mortarMinionData.slowDuration, mortarMinionData.slowAmount); // (2026-12-08 시트) 50% 고정 둔화

        if (flag == null)
            flag = Instantiate(flagPrefab);
        flag.Init(this);
        flag.gameObject.SetActive(false); // 타일에 올라간 뒤 UpdateFlag에서 위치를 정하고 켬
    }

    // 슬라임·깃발 드래그(MinionFieldController.Update)가 끝난 뒤 깃발 위치를 맞춤 → 한 프레임도 사거리 밖으로 안 나감
    void LateUpdate()
    {
        UpdateFlag();
        FaceFlag();
    }

    // (2026-12-12 사용자) 로브는 항상 깃발 쪽을 바라봄 (적을 노릴 때 적 쪽으로 돌던 것을 덮어씀, 깃발이 거의 바로 위·아래면 그대로)
    void FaceFlag()
    {
        if (!IsFlagReady || rootTr == null)
            return;
        float dx = FlagPos.x - transform.position.x;
        if (Mathf.Abs(dx) > 0.05f)
            rootTr.localScale = new Vector3(dx >= 0f ? 1f : -1f, 1f, 1f);
    }

    void UpdateFlag()
    {
        if (flag == null)
            return;

        if (needsFlagPlacement)
        {
            Tile tile = TileManager.Instance != null ? TileManager.Instance.GetTile(this) : null;
            if (tile == null)
                return;
            // (2026-12-04) 머지·카드 합성 결과면 놓인 칸 미니언의 깃발 자리를 이어받음
            flag.Place(TakeInheritedAnchor(flag.Index, out Vector2 inherited) ? inherited : GetDefaultFlagPos(tile));
            flag.gameObject.SetActive(true);
            needsFlagPlacement = false;
        }

        // 깃발은 항상 사거리 안: 꽂은 자리(flag.Anchor)를 기억하고, 보이는 위치는 매 프레임 사거리 안으로 제한
        // → 슬라임을 옮기는 중엔 깃발이 사거리 끝을 따라오고, 원위치로 돌아오거나 사거리가 다시 늘면 꽂은 자리로 복귀
        flag.UpdatePosition();
        flag.SetRangeRadius(boomRange);
    }

    // 내 TileGroup 적 경로에서 가장 가까운 지점 (경로가 없으면 슬라임 위쪽)
    Vector2 GetDefaultFlagPos(Tile tile)
    {
        Vector2 pos = transform.position;
        TileGroup group = tile.tileGroup;
        Vector2 target = group != null && group.enemyRoots != null && group.enemyRoots.Length > 0
            ? PathLoop.GetNearestPoint(group.enemyRoots, pos)
            : pos + Vector2.up * AttackRange * 0.5f;
        return ClampFlagPosition(target);
    }

    // 깃발은 슬라임 사거리 안으로
    public Vector2 ClampFlagPosition(Vector2 pos)
    {
        Vector2 center = transform.position;
        Vector2 offset = pos - center;
        float range = AttackRange;
        if (offset.magnitude > range)
            offset = offset.normalized * range;
        return center + offset; // MinionDragHandle.ClampPosition과 같은 규칙
    }

    // (2026-12-05 사용자) 깃발 범위에 적이 없어도 wave 중이면 그냥 깃발 자리에 쏨 (브레이크타임엔 안 쏨)
    public override Vector2 AttackDirecton()
    {
        Vector2 dir = base.AttackDirecton();
        if (dir != Vector2.zero || !IsFlagReady)
            return dir;
        if (GameManager.Instance != null && GameManager.Instance.isBreakTime)
            return Vector2.zero;
        Vector2 toFlag = FlagPos - (Vector2)transform.position;
        return toFlag.sqrMagnitude > 0.0001f ? toFlag.normalized : Vector2.up;
    }

    // (2026-12-05 사용자) 타겟 버튼 = "깃발 위치" 표시만 (눌러도 바뀌지 않음)
    public override string FixedTargetTextKey => "FindTarget.Flag";

    // 타겟 = 깃발 폭발 범위 안의 적 (없으면 그냥 깃발 자리에 쏨, AttackDirecton)
    public override Transform FindTarget()
    {
        if (!IsFlagReady)
            return null;
        return InGameUtil.FindTarget(FlagPos, boomRange, targetLayerMask, findTargetType);
    }

    public override List<Transform> FindTargets(int count)
    {
        if (!IsFlagReady)
            return new List<Transform>();
        return InGameUtil.FindTargets(FlagPos, boomRange, targetLayerMask, findTargetType, count);
    }

    public override AllyBulletObject GetBullet() => BuildBullet(FlagPos);

    // (2026-11-26) 진화(MortarEvolution): pos 자리에 폭탄 1발 (깃발 범위·타일 룬 효과는 일반 발사와 같음, extra = 추가 적중 효과)
    // damageMul = 공격력 배율 (2026-12-03 달그락 진화 폭탄)
    public bool FireBombAt(Vector2 pos, IBulletBehavior extra = null, float damageMul = 1f)
    {
        AllyBulletObject bullet = BuildBullet(pos, AttackPower * damageMul);
        if (bullet == null)
            return false;
        if (extra != null)
            bullet.AddBehavior(extra);
        bullet.transform.position = FirePosition;
        Vector2 dir = pos - (Vector2)FirePosition;
        bullet.Shoot(dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector2.up, AttackPower * damageMul);
        if (shotModifier.tileRune != null)
            shotModifier.tileRune.OnFired(bullet);
        return true;
    }

    AllyBulletObject BuildBullet(Vector2 targetPos, float damage = -1f)
    {
        mortarBulletSpec.boomRange = boomRange;
        mortarBulletSpec.damage = damage >= 0f ? damage : AttackPower;
        mortarBulletSpec.maxHitCount = maxHitCount;
        mortarBulletSpec.targetPos = targetPos;
        mortarBulletSpec.flightTime = mortarMinionData.flightTime;
        mortarBulletSpec.arcHeight = mortarMinionData.arcHeight;
        mortarBulletSpec.hitLayerMask = targetLayerMask;
        mortarBulletSpec.StartBulletSpec();
        mortarBulletSpec.AddBulletBehaviour(slowBehavior);
        return mortarBulletSpec.Instantiate(this);
    }

    public override void StartTarget()
    {
        base.StartTarget();
        if (flag != null)
            flag.ShowRange(true);
    }

    public override void EndTarget()
    {
        base.EndTarget();
        if (flag != null)
            flag.ShowRange(false);
    }

    public override void OnDisable()
    {
        base.OnDisable();
        if (flag != null)
            flag.gameObject.SetActive(false);
    }

    void OnDestroy()
    {
        if (flag != null)
            Destroy(flag.gameObject);
    }
}
