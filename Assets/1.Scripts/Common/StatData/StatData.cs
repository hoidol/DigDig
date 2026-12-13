using UnityEngine;

public class StatData
{
    public const string ICON_PATH = "Icons/Stat"; // Resources/Icons/Stat/{StatType}

    // StatType과 이름이 같은 스탯 아이콘 (없으면 null)
    public static Sprite GetThum(StatType statType)
    {
        return Resources.Load<Sprite>($"{ICON_PATH}/{statType}");
    }

    // 스탯 이름. 번역 key = {StatType}_title
    public static string GetTitle(StatType statType)
    {
        return TranslateManager.GetText($"{statType}_title");
    }

    // (2026-12-01) 사정거리(AttackRange)는 화면에 실제 값 × 100으로 보여 줌 (게임 계산은 실제 값 그대로)
    public const float RANGE_DISPLAY_MUL = 100f;

    // 화면 표시용 값. 사정거리 × RANGE_DISPLAY_MUL, (2026-12-13 사용자) 공속 = 분당 발사 수(공속 50 = 초당 1발 = 분당 60발), 나머지는 그대로
    public static float ToDisplay(StatType statType, float value) => statType switch
    {
        StatType.AttackRange => value * RANGE_DISPLAY_MUL,
        StatType.AttackSpeed => value * 60f / GameSetting.ATTACK_SPEED_PER_SECOND,
        _ => value,
    };

    public static string GetValueToString(StatType statType, float value)
    {
        switch (statType)
        {
            case StatType.AttackRange:
                return $"{ToDisplay(statType, value):0.##}";
            case StatType.AttackPower:
            case StatType.MaxHp:
                return $"{value}";
            case StatType.AttackSpeed:
                // (2026-12-13 사용자) "분당 N발". AttackSpeed가 ATTACK_SPEED_PER_SECOND면 초당 1발 (Weapon 공격 타이머와 같은 기준). 이전: 10초당
                return string.Format(TranslateManager.GetText("Stat_AttackSpeedValue"), ToDisplay(statType, value));
            // case StatType.RecoveryHp:
            //     return $"초당 +{value}";
            // case StatType.MoveSpeed:
            //     return $"초당 {value}m";
            case StatType.CritChance:
                return $"{value:0.0}%"; // 인게임 치명타 확률은 % 단위 (AllyUnitDamageData.critChance)
            case StatType.CritPower:
                return $"{value*100:0.0}%";
            // case StatType.Dodge:
            //     return $"{value*100:0.0}%";
        }
        return $"{value}";
    } 

}