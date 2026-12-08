using UnityEngine;

// (2026-12-02) 잎새 (Vine, 풀·나무 속성 마법 속박형): 공속 느림, 한 번 공격에 서로 다른 적 shootCount기에게 씨앗탄
// 맞은 적은 머지 레벨별 확률(rootChances %)로 속박 = rootDuration초 동안 이동속도 rootSlowRate배 + 초당 공격력 × rootDpsRatio 피해 (RootEffect)
// 수치는 코드가 기준 (임포트 때 ApplyCodeDefaults가 에셋에 덮어씀)
[CreateAssetMenu(fileName = "Tory", menuName = "MinionData/Tory")]
public class ToryMinionData : MinionData
{
    [Tooltip("한 번 공격에 씨앗탄 수 (서로 다른 적)")] public int shootCount = 3;
    // (2026-12-07) 머지 레벨별, 시트 Values {0} 속박 확률(0.3 = 30%) · {1} 속박 시간 · {2} 느려지는 양(0.5 = 50% 느려짐)
    [Tooltip("속박 확률 (0.3 = 30%, 머지 레벨별)")] public float[] rootChances = { 0.3f, 0.3f, 0.4f, 0.4f, 0.5f };
    [Tooltip("속박 시간(초, 머지 레벨별)")] public float[] rootDurations = { 3f, 3f, 4f, 4f, 5f };
    [Tooltip("속박 이동속도 배율 (0.5 = 50% 감소, 머지 레벨별)")] public float[] rootSlowRates = { 0.5f, 0.5f, 0.4f, 0.4f, 0.3f };
    [Tooltip("속박 초당 피해 = 공격력 × 이 비율 (2026-12-08 시트 설명 글씨 40%)")] public float rootDpsRatio = 0.4f;

    public override void ApplyValuesSheet(float[][] v)
    {
        rootChances = SkillLevels(v, 0, rootChances);
        rootDurations = SkillLevels(v, 1, rootDurations);
        rootSlowRates = SlowAmountToRate(SkillLevels(v, 2, null)) ?? rootSlowRates;
    }
}
