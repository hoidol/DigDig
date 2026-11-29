using UnityEngine;

// (2026-11-29) 용사 에너지 종류 = Resources/Icons/Energe 그림 4개만 씀. HeroData.csv Energy 열에 이름 그대로 (Fighting/Mana/Nature/DeathAura)
// 화면 이름·색·그림은 여기 한 곳 (에셋·저장에 번호로 → 뒤에만 추가)
public enum HeroEnergyType
{
    Fighting,   // 투지 (불꽃)
    Mana,       // 마나 (물방울)
    Nature,     // 자연 (나뭇잎)
    DeathAura,  // 어둠 (보라 혼불)
}

public static class HeroEnergyInfo
{
    public const string ICON_FOLDER = "Icons/Energe"; // Resources 기준

    public static string GetName(HeroEnergyType type)
    {
        switch (type)
        {
            case HeroEnergyType.Fighting: return "투지";
            case HeroEnergyType.Mana: return "마나";
            case HeroEnergyType.Nature: return "자연";
            case HeroEnergyType.DeathAura: return "어둠";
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
            case HeroEnergyType.Nature: return new Color32(0x5C, 0xD9, 0x4D, 0xFF);
            case HeroEnergyType.DeathAura: return new Color32(0xB3, 0x73, 0xFF, 0xFF);
        }
        return Color.white;
    }

    public static Sprite LoadIcon(HeroEnergyType type) => Resources.Load<Sprite>($"{ICON_FOLDER}/{type}");

    public static bool TryParse(string text, out HeroEnergyType type)
    {
        type = HeroEnergyType.Fighting;
        return !string.IsNullOrWhiteSpace(text) && System.Enum.TryParse(text.Trim(), true, out type)
            && System.Enum.IsDefined(typeof(HeroEnergyType), type);
    }
}
