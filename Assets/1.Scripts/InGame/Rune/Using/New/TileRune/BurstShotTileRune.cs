using Cysharp.Threading.Tasks;
using UnityEngine;

// 연발: 탄을 쏠 때마다 같은 탄을 같은 위치/방향으로 burstCount번 더 발사 (간격 COMBO_ATTACK_INTERVAL_MS)
// (2026-12-09 사용자 시트) 항상 → chancePercent(50)% 확률 (탄마다 판정, 탄 없는 용사 기본 공격은 공격마다)
public class BurstShotTileRune : TileRune //타일 위에 설치되는 아이템
{
    public int burstCount = 1;
    [Range(0f, 100f)] public float chancePercent = 50f;

    // 이번에 더 쏠 수 (확률에 안 걸리면 0)
    public int RollBurstCount() => burstCount > 0 && Random.value * 100f < chancePercent ? burstCount : 0;

    protected override void ApplyLevelValue(float v)
    {
        burstCount = Mathf.RoundToInt(v);
    }

    public override void OnFired(AllyBulletObject bullet)
    {
        base.OnFired(bullet);
        int count = RollBurstCount();
        if (count <= 0)
            return;
        // 탄 객체는 풀링되어 재사용되므로 지연 전에 발사 정보를 복사해 둠
        RunBurst(count, bullet.spec, bullet.allyUnit, bullet.shootPos, bullet.shootDir, bullet.shootDamage).Forget();
    }

    // 추가 탄은 OnFired를 거치지 않으므로 연발이 다시 연발을 만들지 않음
    async UniTaskVoid RunBurst(int burstCount, BulletSpec spec, IAllyUnit allyUnit, Vector2 pos, Vector2 dir, float damage)
    {
        var token = this.GetCancellationTokenOnDestroy();
        for (int i = 0; i < burstCount; i++)
        {
            if (await UniTask.Delay(Slime.COMBO_ATTACK_INTERVAL_MS, cancellationToken: token).SuppressCancellationThrow())
                return;
            if (allyUnit is Object unit && unit == null) // 쏜 유닛이 합성 등으로 사라짐
                return;

            AllyBulletObject burst = spec.Instantiate(allyUnit);
            burst.transform.position = pos;
            burst.Shoot(dir, damage);
        }
    }
}
