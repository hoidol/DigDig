using System.Collections.Generic;
using UnityEngine;

// [B] 지뢰: (2026-12-03 사용자) 공격 범위 안에 들어온 적 이동 경로(모든 경로) 위 랜덤 지점에 지뢰(Mine)를 던져 설치 (탄을 쏘지 않음)
//   범위 안에 경로가 없으면 안 던짐 · 브레이크타임엔 안 던짐 (이전: 자기 TileGroup의 enemyRoots 위, 브레이크타임에도 던짐)
// 적이 사거리에 없어도 미리 깔아 둔다. 동시에 깔린 지뢰 수는 머지 레벨로 증가(MineMinionData.maxMineCounts)
// (2026-12-05 사용자) 지뢰는 밟힐 때까지 남음(유지 시간 0) → 적이 없으면 상한까지 깔고 기다림
//   상한 = 내가 던진 지뢰 + 내 칸에서 사라진 미니언(합성·교체 전)이 던진 지뢰 (합성해도 상한을 넘지 않게)
// 최대치면 던지지 않고 공격 타이머를 유지 → 지뢰가 터지면 바로 다음 지뢰를 던짐
// [각성] (진화) 한 번에 지뢰 EVOLVE_MINES_PER_THROW개씩 설치
public class MineMinion : Minion
{
    public const int EVOLVE_MINES_PER_THROW = 2;
    public Mine minePrefab;

    MineMinionData mineMinionData;
    public int maxMineCount;
    public float explodeRadius;
    public int maxHitCount;
    public float mineLifetime;
    // 한 번 공격에 던지는 지뢰 수 (Fire에서 사용)
    public override int ShootCount => isEvolved ? EVOLVE_MINES_PER_THROW : 1;

    // 내 지뢰 수: 내가 던진 것 + 내 칸에서 던졌는데 던진 미니언이 이제 없는 것(합성·교체로 사라짐)
    public int CountMyMines()
    {
        Tile myTile = TileManager.Instance != null ? TileManager.Instance.GetTile(this) : null;
        int n = 0;
        foreach (Mine m in Mine.Active)
        {
            if (m == null || !m.gameObject.activeSelf)
                continue;
            if (ReferenceEquals(m.Owner, this))
                n++;
            else if (myTile != null && m.OwnerTile == myTile && m.Owner is Minion other && (other == null || !other.gameObject.activeInHierarchy || TileManager.Instance.GetTile(other) != myTile))
                n++;
        }
        return n;
    }
    public int ThrowCount { get; private set; } // 테스트용 (던진 지뢰 수)
    public float PathInRangeLength { get { BuildPathInRange(); return pathTotal; } } // 테스트용

    public override void Spawn(Vector2 pos, int lv)
    {
        mineMinionData = MinionManager.Instance.GetMinionData(key) as MineMinionData;
        base.Spawn(pos, lv);
    }

    public override void InitMinion()
    {
        maxMineCount = mineMinionData.maxMineCounts.GetByMergeLevel(mergeLevel);
        explodeRadius = mineMinionData.explodeRadiuses.GetByMergeLevel(mergeLevel);
        maxHitCount = mineMinionData.maxHitCount;
        mineLifetime = mineMinionData.mineLifetime;
        isDragging = false;
        // 합성 등으로 사라져도 이미 깔린 지뢰는 그대로 남아서 터짐 (그 칸의 새 미니언 상한에 셈, CountMyMines)
        base.InitMinion();
    }

    TileGroup GetTileGroup()
    {
        Tile tile = TileManager.Instance.GetTile(this);
        return tile != null ? tile.GetComponentInParent<TileGroup>() : null;
    }

    // 드래그 중에는 던지지 않음 (공격 타이머는 유지 → 내려놓으면 바로 던짐)
    // Minion.isDraging은 타일 선택(StartTarget)에서도 켜지고 안 꺼져서 따로 둠
    bool isDragging;
    public override void StartDrag()
    {
        base.StartDrag();
        isDragging = true;
    }

    public override void EndDrag(Tile t)
    {
        base.EndDrag(t);
        isDragging = false;
    }

    // 타겟 방향은 쓰지 않음 (경로에 설치)
    public override void Fire(Vector2 dir)
    {
        if (isDragging)
            return;
        if (GameManager.Instance != null && GameManager.Instance.isBreakTime) // (2026-12-03) 브레이크타임엔 설치 안 함
            return;

        BuildPathInRange();
        if (pathTotal <= 0f) // 공격 범위 안에 적 경로가 없음
            return;

        int count = Mathf.Min(ShootCount, maxMineCount - CountMyMines());
        if (count <= 0)
            return;

        for (int i = 0; i < count; i++)
        {
            Mine mine = Mine.Spawn(minePrefab);
            mine.Throw(this, transform.position, PickPathPos(), AttackPower, explodeRadius, maxHitCount, mineLifetime, targetLayerMask);
            mine.SetSlow(mineMinionData.slowTimes.GetByMergeLevel(mergeLevel), mineMinionData.slowRates.GetByMergeLevel(mergeLevel));
            mine.OwnerTile = TileManager.Instance.GetTile(this);
            ThrowCount++;
        }
        attackTimer = 0;
    }

    // 탄을 쏘지 않음 (Fire 재정의)
    public override AllyBulletObject GetBullet() => null;

    // (2026-12-03) 공격 범위(원) 안에 들어오는 적 경로 구간들 (모든 경로, 구간을 원으로 잘라 냄)
    readonly List<(Vector2 a, Vector2 b)> pathInRange = new List<(Vector2, Vector2)>();
    float pathTotal;

    void BuildPathInRange()
    {
        pathInRange.Clear();
        pathTotal = 0f;
        EnemyFieldController field = EnemyFieldController.Instance;
        if (field == null)
            return;
        Vector2 c = transform.position;
        float r = AttackRange;
        foreach (Transform[] route in field.Routes)
        {
            if (route == null)
                continue;
            for (int i = 0; i < route.Length - 1; i++)
            {
                if (route[i] == null || route[i + 1] == null)
                    continue;
                if (ClipSegmentToCircle(route[i].position, route[i + 1].position, c, r, out Vector2 a, out Vector2 b))
                {
                    float len = Vector2.Distance(a, b);
                    if (len <= 0.01f)
                        continue;
                    pathInRange.Add((a, b));
                    pathTotal += len;
                }
            }
        }
    }

    // 선분 p0→p1 중 원(c, r) 안에 있는 부분
    static bool ClipSegmentToCircle(Vector2 p0, Vector2 p1, Vector2 c, float r, out Vector2 a, out Vector2 b)
    {
        a = b = default;
        Vector2 d = p1 - p0, f = p0 - c;
        float A = Vector2.Dot(d, d);
        if (A < 1e-6f)
            return false;
        float B = 2f * Vector2.Dot(f, d), C = Vector2.Dot(f, f) - r * r;
        float disc = B * B - 4f * A * C;
        if (disc <= 0f)
            return false;
        float sq = Mathf.Sqrt(disc);
        float t0 = Mathf.Max(0f, (-B - sq) / (2f * A)), t1 = Mathf.Min(1f, (-B + sq) / (2f * A));
        if (t0 >= t1)
            return false;
        a = p0 + d * t0;
        b = p0 + d * t1;
        return true;
    }

    // 범위 안 경로 위 랜덤 지점 (구간 길이 비례로 골고루)
    Vector2 PickPathPos()
    {
        float r = Random.Range(0f, pathTotal);
        foreach (var (a, b) in pathInRange)
        {
            float len = Vector2.Distance(a, b);
            if (r <= len)
                return Vector2.Lerp(a, b, len > 0f ? r / len : 0f);
            r -= len;
        }
        return pathInRange[pathInRange.Count - 1].b;
    }
}
