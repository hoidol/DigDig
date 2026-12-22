using UnityEngine;
using System.Collections.Generic;
using System.Linq;
using System.Collections;

public class LightningBulletObject : AllyBulletObject
{
    LightningBulletSpec lightningBulletSpec;
    public LineRenderer lineRenderer;
    [Tooltip("전기 이펙트(LightningLine_Yellow 프리팹). 있으면 lineRenderer 대신 사용")]
    public LightningLine lightningLine;
    [Tooltip("(2026-12-01) 찌릿이 진화 선과 같은 지글지글한 노란 번개 선을 씀 (lightningLine·lineRenderer 대신)")]
    public bool useBoltLine = true;
    [Tooltip("번개 선 두께 (진화 선 0.14보다 조금 얇게)")]
    public float boltWidth = 0.09f;
    [Tooltip("번개 선 색 (진화 선과 같은 노란색)")]
    public Color boltColor = new Color(1f, 0.95f, 0.35f, 0.9f);
    LineRenderer boltLine;
    LineRenderer boltCore; // (2026-12-22 사용자) 흰 심 (용사 전기 코어 번개 PlayBolt와 같은 모양, 색은 노란 boltColor 그대로)
    readonly List<Vector3> boltPoints = new List<Vector3>();
    int boltId;
    const float BOLT_SEGMENT_LENGTH = 0.3f; // 이 길이마다 꺾이는 점 하나
    const float BOLT_JITTER = 0.12f;        // 꺾임 폭 (진화 선과 같음)

    const float LASER_SPEED = 40f; // 레이저가 다음 지점까지 뻗어나가는 속도
    const float LINE_DURATION = 0.05f; // 다 뻗은 뒤 사라지기 전 유지 시간
    const float LIGHTNING_LINE_DURATION = 0.15f; // 전기 이펙트는 지지직이 보이도록 조금 더 유지

    readonly List<Vector3> linePoints = new List<Vector3>();

    // LightningChainOnHitBehavior lightningChainOnHitBehavior;
    public override void SetBullet(BulletSpec bullet, IAllyUnit allyUnit)
    {
        if (bullet == null)
        {
            Debug.Log("LightningBulletObject SetBullet() if(bullet == null)");
        }
        base.SetBullet(bullet, allyUnit);
        lightningBulletSpec = bullet as LightningBulletSpec;
    }

    public override void Shoot(Vector2 dir, float damage)
    {
        base.Shoot(dir, damage); // 발사 정보 저장 (연발 타일이 같은 탄을 다시 쏠 때 사용)
        allyUnitDamageData.damage = damage;
        if (lineRenderer != null)
            lineRenderer.positionCount = 0;
        OnHit(allyUnit.Transform.position);
        // lightningChainOnHitBehavior.OnHit(this, transform.position);
    }

    public override void Update()
    {

    }

    public bool OnHit(Vector2 startPos)
    {
        List<Vector3> points = new List<Vector3> { startPos };
        List<IHittable> hitTargets = new List<IHittable>();

        Vector2 originPos = startPos;
        float radius = lightningBulletSpec.initSearchRadius;

        for (int i = 0; i < lightningBulletSpec.lightningCount; i++)
        {
            // 첫 타겟 = 발사 방향의 적 (다중 타겟 타일이면 탄마다 다른 타겟을 향해 쏘므로 연쇄도 그 적부터 따로 시작)
            // 이전엔 항상 가장 가까운 적부터라 탄을 여러 발 쏘면 똑같은 연쇄가 겹쳐 나왔음
            IHittable next = i == 0 ? FindFirstTarget(originPos, radius, direction) : FindNearestTarget(originPos, radius, hitTargets);
            if (next == null)
                break;

            points.Add(Enemy.GetHitPosition(next)); // 선은 몸통(HitPoint)으로
            hitTargets.Add(next);

            originPos = next.Transform.position;
            radius = lightningBulletSpec.searchRadius;
        }

        if ((useBoltLine || lightningLine != null || lineRenderer != null) && points.Count > 1)
        {
            direction = Vector2.zero;
            StartCoroutine(ShowLine(points, hitTargets));
            return false;
        }

        return true;
    }

    // 발사 방향과 각도가 가장 가까운 적 (같으면 가까운 적). 방향이 없으면 가장 가까운 적
    IHittable FindFirstTarget(Vector2 pos, float radius, Vector2 dir)
    {
        if (dir == Vector2.zero)
            return FindNearestTarget(pos, radius, new List<IHittable>());
        Collider2D[] cols = Physics2D.OverlapCircleAll(pos, radius, hitLayerMask);
        return cols
            .Select(c => c.GetComponent<IHittable>())
            .Where(h => h != null)
            .OrderBy(h => Vector2.Angle(dir, (Vector2)h.Transform.position - pos))
            .ThenBy(h => Vector2.Distance(pos, h.Transform.position))
            .FirstOrDefault();
    }

    IHittable FindNearestTarget(Vector2 pos, float radius, List<IHittable> exclude)
    {
        Collider2D[] cols = Physics2D.OverlapCircleAll(pos, radius, hitLayerMask);
        return cols
            .Select(c => c.GetComponent<IHittable>())
            .Where(h => h != null && !exclude.Contains(h))
            .OrderBy(h => Vector2.Distance(pos, h.Transform.position))
            .FirstOrDefault();
    }

    IEnumerator ShowLine(List<Vector3> points, List<IHittable> hitTargets)
    {
        if (useBoltLine)
        {
            yield return ShowBolt(points, hitTargets);
            yield break;
        }
        bool useLightningLine = lightningLine != null;
        if (useLightningLine)
        {
            if (lineRenderer != null)
                lineRenderer.enabled = false;
            linePoints.Clear();
            linePoints.Add(points[0]);
            linePoints.Add(points[0]);
            lightningLine.SetPoints(linePoints);
            lightningLine.Play();
        }
        else
        {
            lineRenderer.enabled = true;
            lineRenderer.positionCount = 1;
            lineRenderer.SetPosition(0, points[0]);
        }

        for (int i = 1; i < points.Count; i++)
        {
            Vector3 from = points[i - 1];
            Vector3 to = points[i];
            float duration = Mathf.Max(Vector3.Distance(from, to) / LASER_SPEED, 0.01f);

            if (useLightningLine)
            {
                // 마지막 점 = 뻗어 나가는 끝(EndFx가 따라감)
                if (i > 1)
                    linePoints.Add(from);
            }
            else
                lineRenderer.positionCount = i + 1;

            float t = 0f;
            while (t < duration)
            {
                t += Time.deltaTime;
                SetLineTip(useLightningLine, i, Vector3.Lerp(from, to, t / duration));
                yield return null;
            }
            SetLineTip(useLightningLine, i, to);

            // 레이저가 도달한 순간 데미지 적용
            HitTarget(hitTargets[i - 1], to, i - 1);
        }

        yield return new WaitForSeconds(useLightningLine ? LIGHTNING_LINE_DURATION : LINE_DURATION);

        if (useLightningLine)
            lightningLine.Stop();
        else
            lineRenderer.enabled = false;
        Release();
    }

    void HitTarget(IHittable target, Vector3 pos, int chainIdx)
    {
        // (2026-12-05 사용자) 맞은 적에게 떨어지는 번개(Thunder) 이펙트 삭제 → 노란 연쇄 선만

        float finalDamage = damage * damageMultiplier * Mathf.Pow(1f - lightningBulletSpec.damageDecayPerHit, chainIdx); // (2026-12-10) 연쇄마다 감소
        for (int j = 0; j < forces.Count; j++)
            finalDamage += forces[j].GetMultiDamage(this, target, default, direction);
        if (finalDamage < 1f)
            finalDamage = 1f;

        // Init은 하지 않음: OnFired에서 넣은 타일 효과(치명타, 만능 등)가 지워짐
        allyUnit.AccumulateDamage(finalDamage);
        allyUnitDamageData.damage = finalDamage;
        target.TakeDamage(allyUnitDamageData); // 데미지 표시(ApplyDamage)는 TakeDamage 안에서 처리

        // 적중 후 효과 (타일의 둔화, 스턴, 처치 코인 등). 연쇄 탄이라 Release 여부는 무시
        foreach (var b in behaviors)
            b.OnHit(this, target, default, direction);
    }

    // (2026-12-01) 찌릿이 진화 선(LightningEvolution.DrawBolt)과 같은 모양: 노란 선의 가운데 점들을 매 프레임 흔듦, 조금 얇게
    IEnumerator ShowBolt(List<Vector3> points, List<IHittable> hitTargets)
    {
        if (lineRenderer != null)
            lineRenderer.enabled = false;
        if (lightningLine != null)
            lightningLine.Stop();
        if (boltLine == null)
            boltLine = HeroSkillVisual.CreateLine("LightningBolt", boltColor, boltWidth, false, transform);
        if (boltCore == null)
        {
            boltCore = HeroSkillVisual.CreateLine("LightningBoltCore", Color.white, boltWidth * ElementHeroCores.BOLT_CORE_MUL, false, transform);
            boltCore.sortingOrder = boltLine.sortingOrder + 1;
        }
        boltLine.startWidth = boltLine.endWidth = boltWidth;
        boltCore.startWidth = boltCore.endWidth = boltWidth * ElementHeroCores.BOLT_CORE_MUL;
        boltLine.gameObject.SetActive(true);
        boltCore.gameObject.SetActive(true);
        boltId = Random.Range(0, 100000);

        boltPoints.Clear();
        boltPoints.Add(points[0]);
        boltPoints.Add(points[0]);
        for (int i = 1; i < points.Count; i++)
        {
            Vector3 from = points[i - 1];
            Vector3 to = points[i];
            if (i > 1)
                boltPoints.Add(from);
            float duration = Mathf.Max(Vector3.Distance(from, to) / LASER_SPEED, 0.01f);
            float t = 0f;
            while (t < duration)
            {
                t += Time.deltaTime;
                boltPoints[boltPoints.Count - 1] = Vector3.Lerp(from, to, t / duration);
                DrawBolt();
                yield return null;
            }
            boltPoints[boltPoints.Count - 1] = to;
            DrawBolt();
            HitTarget(hitTargets[i - 1], to, i - 1);
        }

        // 다 뻗은 뒤 잠깐 지지직
        float hold = 0f;
        while (hold < LIGHTNING_LINE_DURATION)
        {
            hold += Time.deltaTime;
            DrawBolt();
            yield return null;
        }
        boltLine.gameObject.SetActive(false);
        boltCore.gameObject.SetActive(false);
        Release();
    }

    // (2026-12-22 사용자) 용사 전기 코어 번개와 같은 모양: 노란 선 + 흰 심, 꺾인 모양은 ElementHeroCores.BOLT_REFRESH초마다 새로
    void DrawBolt()
    {
        int tick = ElementHeroCores.BoltTick;
        int count = 1;
        for (int i = 1; i < boltPoints.Count; i++)
            count += ElementHeroCores.BoltSteps(boltPoints[i - 1], boltPoints[i]);
        boltLine.positionCount = count;
        boltCore.positionCount = count;
        int idx = 0;
        boltLine.SetPosition(idx, boltPoints[0]);
        boltCore.SetPosition(idx++, boltPoints[0]);
        for (int i = 1; i < boltPoints.Count; i++)
        {
            Vector2 from = boltPoints[i - 1];
            Vector2 to = boltPoints[i];
            Vector2 d = to - from;
            Vector2 side = d.sqrMagnitude > 0.0001f ? new Vector2(-d.y, d.x).normalized : Vector2.zero;
            int steps = ElementHeroCores.BoltSteps(from, to);
            for (int k = 1; k <= steps; k++)
            {
                float jitter = k == steps ? 0f : ElementHeroCores.BoltJitter(boltId, i, k, tick) * ElementHeroCores.BOLT_JITTER; // 꺾이는 점(적 위치)은 고정
                Vector2 p = Vector2.Lerp(from, to, k / (float)steps) + side * jitter;
                boltLine.SetPosition(idx, p);
                boltCore.SetPosition(idx++, p);
            }
        }
        float a = ElementHeroCores.BoltFlickerAlpha;
        Color c = boltColor; // (2026-12-22 사용자) 색은 노란색 그대로
        boltLine.startColor = boltLine.endColor = new Color(c.r, c.g, c.b, a);
        boltCore.startColor = boltCore.endColor = new Color(1f, 1f, 1f, a);
    }

    static int GetBoltSteps(Vector2 from, Vector2 to)
    {
        return Mathf.Clamp(Mathf.CeilToInt(Vector2.Distance(from, to) / BOLT_SEGMENT_LENGTH), 2, 24);
    }

    void OnDisable()
    {
        if (boltLine != null)
            boltLine.gameObject.SetActive(false);
        if (boltCore != null)
            boltCore.gameObject.SetActive(false);
    }

    void SetLineTip(bool useLightningLine, int idx, Vector3 pos)
    {
        if (useLightningLine)
        {
            linePoints[linePoints.Count - 1] = pos;
            lightningLine.SetPoints(linePoints);
        }
        else
            lineRenderer.SetPosition(idx, pos);
    }

}

