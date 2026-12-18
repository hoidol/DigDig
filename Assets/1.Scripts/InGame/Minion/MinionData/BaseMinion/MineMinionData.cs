using UnityEngine;


// [B] 지뢰: 자기 TileGroup의 적 경로(enemyRoots)에 지뢰 설치
[CreateAssetMenu(fileName = "Mine", menuName = "MinionData/B/Mine")]
public class MineMinionData : MinionData
{
    // 머지 레벨별 동시에 깔아 둘 수 있는 지뢰 수 (머지할수록 증가)
    public int[] maxMineCounts = { 4, 4, 5, 5, 6 };
    // 머지 레벨별 폭발 범위(반지름)
    public float[] explodeRadiuses = { 1f, 1.1f, 1.2f, 1.3f, 1.4f };
    public int maxHitCount = 4; // (2026-12-18 사용자) 폭발 한 번 최대 4기 = 밟은 적 + 가까운 적 3기 (이전 5)
    public float triggerRadius = 0.4f; // 적이 이 거리 안에 들어오면 폭발
    public float mineLifetime = 0f;    // 착지 후 유지 시간 (2026-12-05 0 = 밟힐 때까지 남음, 이전 20초)
    // (2026-12-02) 폭발에 맞은 적 둔화 (FixedSlowEffect, 중첩 없음)
    // (2026-12-07) 머지 레벨별, 시트 Values {0} 둔화 시간 · {1} 느려지는 양(0.4 = 40% 느려짐)
    public float[] slowTimes = { 3f, 3f, 4f, 4f, 5f };        // 초
    public float[] slowRates = { 0.6f, 0.6f, 0.5f, 0.5f, 0.4f }; // 이동속도 배율 (0.6 = 40% 감소)

    public override void ApplyValuesSheet(float[][] v)
    {
        slowTimes = SkillLevels(v, 0, slowTimes);
        slowRates = SlowAmountToRate(SkillLevels(v, 1, null)) ?? slowRates;
    }
}
