using UnityEngine;

// (2026-12-02) 잎새 (Vine, 풀·나무 속성 마법 속박형): 공속 느림, 한 번 공격에 서로 다른 적 shootCount기에게 씨앗탄
// 맞은 적은 머지 레벨별 확률(rootChances %)로 속박 = rootDuration초 동안 이동속도 rootSlowRate배 + 초당 공격력 × rootDpsRatio 피해 (RootEffect)
// 수치는 코드가 기준 (임포트 때 ApplyCodeDefaults가 에셋에 덮어씀)
[CreateAssetMenu(fileName = "Tory", menuName = "MinionData/Tory")]
public class ToryMinionData : MinionData
{
    [Tooltip("한 번 공격에 씨앗탄 수 (서로 다른 적)")] public int shootCount = 3;
    [Tooltip("속박 확률 % (머지 레벨별)")] public float[] rootChances = { 7f, 12f, 17f, 22f, 27f };
    [Tooltip("속박 시간(초)")] public float rootDuration = 3f;
    [Tooltip("속박 이동속도 배율 (0.5 = 50% 감소)")] public float rootSlowRate = 0.5f;
    [Tooltip("속박 초당 피해 = 공격력 × 이 비율")] public float rootDpsRatio = 0.4f;

    public override string GetBaseDescription(int mergeLv = 0)
    {
        return string.Format(TranslateManager.GetTextOr("Minion.Tory.Desc", desc),
            shootCount,
            rootChances.GetByMergeLevel(mergeLv),
            rootDuration,
            Mathf.RoundToInt((1f - rootSlowRate) * 100f),
            Mathf.RoundToInt(rootDpsRatio * 100f));
    }
}
