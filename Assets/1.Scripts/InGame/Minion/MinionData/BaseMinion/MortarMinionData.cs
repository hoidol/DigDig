using UnityEngine;


// [A] 폭격: 드래그로 옮기는 깃발 자리에 높은 공격력의 폭탄을 떨어뜨림 (공속 느림)
// 깃발 근처(폭발 범위 안)에 적이 있을 때만 발사. 폭발에 맞은 적은 50% 확률로 슬로우 (고정)
[CreateAssetMenu(fileName ="Mortar",menuName = "MinionData/A/Mortar")]
public class MortarMinionData : MinionData
{
    public float[] ranges = {1.5f,1.9f,2.3f,2.6f,2.9f,3.2f}; // mergeLv별 폭발 범위
    // (2026-12-07) 머지 레벨별, 시트 Values {0} 최대 피해 적 수 · {1} 슬로우 확률(0.3 = 30%)
    public int[] maxHitCounts = { 4, 4, 5, 5, 6 };
    public float[] slowChances = { 0.3f, 0.3f, 0.4f, 0.4f, 0.5f };
    public float slowDuration = 1f;
    [Tooltip("(2026-12-08 시트 설명) 느려지는 양 (0.5 = 50%, 고정 둔화·중첩 없음)")] public float slowAmount = 0.5f;
    public float flightTime = 0.6f;   // 발사 → 착탄 시간
    public float arcHeight = 1.5f;    // 포물선 최고 높이

    public override void ApplyValuesSheet(float[][] v)
    {
        maxHitCounts = SkillLevelsInt(v, 0, maxHitCounts);
        slowChances = SkillLevels(v, 1, slowChances);
    }

}
