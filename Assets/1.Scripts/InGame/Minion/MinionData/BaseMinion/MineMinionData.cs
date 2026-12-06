using UnityEngine;


// [B] 지뢰: 자기 TileGroup의 적 경로(enemyRoots)에 지뢰 설치
[CreateAssetMenu(fileName = "Mine", menuName = "MinionData/B/Mine")]
public class MineMinionData : MinionData
{
    // 머지 레벨별 동시에 깔아 둘 수 있는 지뢰 수 (머지할수록 증가)
    public int[] maxMineCounts = { 3, 4, 5, 6, 7 };
    // 머지 레벨별 폭발 범위(반지름)
    public float[] explodeRadiuses = { 1f, 1.1f, 1.2f, 1.3f, 1.4f };
    public int maxHitCount = 4;
    public float triggerRadius = 0.4f; // 적이 이 거리 안에 들어오면 폭발
    public float mineLifetime = 0f;    // 착지 후 유지 시간 (2026-12-05 0 = 밟힐 때까지 남음, 이전 20초)
    // (2026-12-02) 폭발에 맞은 적 둔화 (FixedSlowEffect, 중첩 없음)
    public float slowTime = 3f;        // 초
    public float slowRate = 0.5f;      // 이동속도 × 0.5 = 50% 감소

    public override string GetBaseDescription(int mergeLv = 0)
    {
        return string.Format(TranslateManager.GetText("Minion.Mine.Desc"), maxMineCounts.GetByMergeLevel(mergeLv), explodeRadiuses.GetByMergeLevel(mergeLv), maxHitCount,
            slowTime, Mathf.RoundToInt((1f - slowRate) * 100f));
    }
}
