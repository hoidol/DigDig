using System.Collections.Generic;
using UnityEngine;

// (2026-11-20) 슬라임 성장(레벨업 카드) 설정. Resources/SlimeGrowthSetting
// 카드 풀은 AbilityData 참조 목록 → 넣고 빼는 것만으로 카드 구성을 바꿈
// (2026-11-25) 안 쓰는 능력치·종족·직업·패시브·버프 칸 확장 목록 삭제
[CreateAssetMenu(fileName = "SlimeGrowthSetting", menuName = "Slime/SlimeGrowthSetting")]
public class SlimeGrowthSetting : ScriptableObject
{
    public const string RESOURCE_PATH = "SlimeGrowthSetting";

    [Tooltip("(2026-11-23) 용사 (Lv.1에 랜덤 3장 제시). 넣고 빼면 바로 반영")]
    public AbilityData[] heroAbilities;
    [Tooltip("(2026-11-25) 용사 강화 단계(Lv.3·4·6·7) 카드: 정예 칸 추가·충전 가속·에너지 보유 증가·1·2단계 스킬 강화 (LevelUpChoiceRule.PickHeroBoostChoices)")]
    public AbilityData[] heroBoostAbilities;
    // (2026-11-30) 룬 후보 목록(runeKeys) 삭제 → RuneData.csv에 행이 있는 룬만 등장 (RuneManager.GetSheetRunes)

    static SlimeGrowthSetting instance;
    public static SlimeGrowthSetting Instance
    {
        get
        {
            if (instance == null)
                instance = Resources.Load<SlimeGrowthSetting>(RESOURCE_PATH);
            return instance;
        }
    }
}
