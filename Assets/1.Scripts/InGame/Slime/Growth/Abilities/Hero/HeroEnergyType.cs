using UnityEngine;

// (2026-11-29) 용사 에너지 종류 = Resources/Icons/Energe/{종류}.png 그림 4개만 씀. HeroData.csv Energy 열(Fighting/Mana/Focus/Dark) 또는 EnergyName 열(투지/마나/집중/어둠)
// (2026-11-30) Nature(자연) → Focus(집중), DeathAura → Dark. 화면 이름 = 번역 Energy.{종류} (En Spirit·Mana·Focus·Dark)
// 화면 이름·색·그림은 여기 한 곳 (에셋·저장에 번호로 → 뒤에만 추가)
public enum HeroEnergyType
{
    Fighting,   // 투지 (불꽃)
    Mana,       // 마나 (물방울)
    Focus,      // 집중 (과녁)
    Dark,       // 어둠 (보라 달)
}

public static class HeroEnergyInfo
{
    public const string ICON_FOLDER = "Icons/Energe"; // Resources 기준

    // 화면 이름 (언어별, 번역 Energy.{종류})
    public static string GetDisplayName(HeroEnergyType type) => TranslateManager.GetText($"Energy.{type}");

    // 시트·코드용 한글 이름 (EnergyName 열 값)
    public static string GetName(HeroEnergyType type)
    {
        switch (type)
        {
            case HeroEnergyType.Fighting: return "투지";
            case HeroEnergyType.Mana: return "마나";
            case HeroEnergyType.Focus: return "집중";
            case HeroEnergyType.Dark: return "어둠";
        }
        return "에너지";
    }

    // 그림 색에 맞춤
    public static Color GetColor(HeroEnergyType type)
    {
        switch (type)
        {
            case HeroEnergyType.Fighting: return new Color32(0xFF, 0x8A, 0x33, 0xFF);
            case HeroEnergyType.Mana: return new Color32(0x4D, 0xB8, 0xFF, 0xFF);
            case HeroEnergyType.Focus: return new Color32(0xF0, 0x4E, 0x4E, 0xFF);
            case HeroEnergyType.Dark: return new Color32(0xB3, 0x73, 0xFF, 0xFF);
        }
        return Color.white;
    }

    public static Sprite LoadIcon(HeroEnergyType type) => Resources.Load<Sprite>($"{ICON_FOLDER}/{type}");

    public static bool TryParse(string text, out HeroEnergyType type)
    {
        type = HeroEnergyType.Fighting;
        // (2026-11-30) 한글 이름(투지·마나·집중·어둠)도 받음 (시트 EnergyName 열) + 옛 이름(자연·Nature·DeathAura)
        if (!string.IsNullOrWhiteSpace(text))
        {
            switch (text.Trim())
            {
                case "자연": case "Nature": type = HeroEnergyType.Focus; return true;
                case "DeathAura": type = HeroEnergyType.Dark; return true;
            }
        }
        if (!string.IsNullOrWhiteSpace(text))
            foreach (HeroEnergyType t in System.Enum.GetValues(typeof(HeroEnergyType)))
                if (GetName(t) == text.Trim())
                {
                    type = t;
                    return true;
                }
        return !string.IsNullOrWhiteSpace(text) && System.Enum.TryParse(text.Trim(), true, out type)
            && System.Enum.IsDefined(typeof(HeroEnergyType), type);
    }
}
