using System.Collections.Generic;
using UnityEngine;

public class OrbitMachine : SubMachine
{
    public OrbitOrb orbitOrbPrefab;
    public float radius = 2f;
    public float rotationSpeed = 80f; //충분히느리게 
    public float damage;
    public AttackType attackType;
    public IAllyUnit owner; // 적중 시 타일 효과 기준 유닛 (OrbitMinion)
    public RotationDirection rotationDirection = DEFAULT_ROTATION_DIRECTION; // 화면 기준 회전 방향 (슬라임 설정 버튼으로 변경)

    public const RotationDirection DEFAULT_ROTATION_DIRECTION = RotationDirection.CounterClockwise; // 기존 동작(z 양수 회전)
    // z축 회전 부호: 양수 = 반시계
    protected float DirectionSign => rotationDirection == RotationDirection.Clockwise ? -1f : 1f;

    public readonly List<OrbitOrb> orbitOrbs = new();
    readonly Queue<OrbitOrb> pool = new();

    // ── 풀링 ──────────────────────────────────────────────
    protected OrbitOrb GetFromPool()
    {
        if (pool.Count > 0)
        {
            OrbitOrb pooled = pool.Dequeue();
            pooled.gameObject.SetActive(true);
            return pooled;
        }
        return Instantiate(orbitOrbPrefab, transform);
    }

    protected void ReturnToPool(OrbitOrb obj)
    {
        obj.gameObject.SetActive(false);
        pool.Enqueue(obj);
    }

    // ── 추가 / 제거 ────────────────────────────────────────
    public virtual OrbitOrb AddOrbit()
    {
        OrbitOrb obj = GetFromPool();
        obj.Spawn(this);
        obj.damage = damage;
        orbitOrbs.Add(obj);
        Sorting();
        return obj;
    }

    public virtual void RemoveOrbitBullet(OrbitOrb obj)
    {
        orbitOrbs.Remove(obj);
        ReturnToPool(obj);
        Sorting();
    }

    // (2026-11-30) 반경 변경 (회전 미니언 = 공격 범위 AttackRange). 바뀌면 다시 배치
    public void SetRadius(float r)
    {
        if (Mathf.Approximately(radius, r))
            return;
        radius = r;
        Sorting();
    }

    // ── Sorting ────────────────────────────────────────────
    // 첫 번째 인덱스의 현재 회전 기준으로 나머지를 localPosition 균등 배치
    protected virtual void Sorting()
    {
        int count = orbitOrbs.Count;
        if (count == 0) return;

        float angleBetween = 360f / count;
        for (int i = 0; i < count; i++)
        {
            float rad = angleBetween * i * Mathf.Deg2Rad;
            orbitOrbs[i].transform.localPosition =
                new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * radius;
        }
    }

    public void UpdateOrbitMachine()
    {
        for(int i = 0; i < orbitOrbs.Count; i++)
        {
            orbitOrbs[i].damage = damage;
        }
    }

    // ── Update ─────────────────────────────────────────────
    // 부모 오브젝트 자체를 회전 → 자식들이 자동으로 공전
    protected virtual void Update()
    {
        float delta = DirectionSign * rotationSpeed * Time.deltaTime;
        transform.Rotate(0f, 0f, delta);
        AccumulateRotation(delta);
    }

    // 누적 회전각이 360°를 넘을 때마다 한 바퀴 (권능 회오리 구슬)
    float accumulatedAngle;
    protected void AccumulateRotation(float delta)
    {
        accumulatedAngle += Mathf.Abs(delta);
        while (accumulatedAngle >= 360f)
        {
            accumulatedAngle -= 360f;
        }
    }
}
