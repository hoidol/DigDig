using UnityEngine;


// [A] 폭격: 드래그로 옮기는 깃발 자리에 높은 공격력의 폭탄을 떨어뜨림 (공속 느림)
// 깃발 근처(폭발 범위 안)에 적이 있을 때만 발사. (2026-12-21 사용자) 슬로우 삭제 (슬로우는 예티 쪽으로 모음)
[CreateAssetMenu(fileName ="Rob",menuName = "MinionData/A/Rob")]
public class RobMinionData : MinionData
{
    public float[] ranges = {1.5f,1.9f,2.3f,2.6f,2.9f,3.2f}; // mergeLv별 폭발 범위
    // (2026-12-07) 머지 레벨별, 시트 Values {0} 최대 피해 적 수
    public int[] maxHitCounts = { 4, 4, 5, 5, 6 };
    public float flightTime = 0.6f;   // 발사 → 착탄 시간
    public float arcHeight = 1.5f;    // 포물선 최고 높이

    public override void ApplyValuesSheet(float[][] v)
    {
        maxHitCounts = SkillLevelsInt(v, 0, maxHitCounts);
    }

}
