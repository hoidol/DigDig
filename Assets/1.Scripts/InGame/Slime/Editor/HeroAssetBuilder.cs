#if UNITY_EDITOR
using System.Linq;
using UnityEditor;
using UnityEngine;

// (2026-11-28) 새 용사 프리팹(3.Prefabs/SlimeAbility/Hero/Hero{Key}) + 카드(Resources/SlimeGrowth/Hero/Hero{Key}) 만들고 SlimeGrowthSetting.heroAbilities에 등록
//   이미 있으면 건너뜀(직접 고친 값 유지). 이름·에너지 이름·색은 HeroData.csv Name·EnergyName·EnergyColor 열 (임포트 때 덮어씀)
public static class HeroAssetBuilder
{
    const string PREFAB_FOLDER = "Assets/3.Prefabs/SlimeAbility/Hero";
    const string CARD_FOLDER = "Assets/Resources/SlimeGrowth/Hero";
    const string SETTING_PATH = "Assets/Resources/SlimeGrowthSetting.asset";
    const string THUM_FOLDER = "Assets/Layer Lab/2D Minimal-CharacterMaker/Sprites/Character/Thumnail/Helmet/";

    [MenuItem("Tools/Hero/Create Gunslinger Hero Assets")]
    public static void CreateGunslinger()
    {
        Create<GunslingerHero>("Gunslinger", SlimeHeroType.Gunslinger, "총잡이 보안관", "FA_Helmet_001_Brown.png",
            new Buff(StatType.CritChance, 7f, StatOpType.Add) { effectType = EffectType.CritChanceUp },
            AttackType.Vibration, "탄창", new Color(1f, 0.824f, 0.302f), new[] { "속사", "난사" });
    }

    [MenuItem("Tools/Hero/Create FireMage Hero Assets")]
    public static void CreateFireMage()
    {
        Create<FireMageHero>("FireMage", SlimeHeroType.FireMage, "화염술사", "FA_Helmet_009_Red.png",
            new Buff(StatType.SkillCooldownSpeed, 25f, StatOpType.Add),
            AttackType.Magic, "마나", new Color(1f, 0.302f, 0.2f), new[] { "불길", "화염 폭발" });
    }

    [MenuItem("Tools/Hero/Create DragonSlayer Hero Assets")]
    public static void CreateDragonSlayer()
    {
        Create<DragonSlayerHero>("DragonSlayer", SlimeHeroType.DragonSlayer, "드래곤 슬라이어", "FA_Helmet_032_DarkRed.png",
            new Buff(StatType.EliteBossDamage, 20f, StatOpType.Add) { effectType = EffectType.AttackPowerUp },
            AttackType.Chaos, "용혈", new Color(0.839f, 0.2f, 0.424f), new[] { "드래곤 베기", "화염 폭발" });
    }

    [MenuItem("Tools/Hero/Create Swordmaster Hero Assets")]
    public static void CreateSwordmaster()
    {
        Create<SwordmasterHero>("Swordmaster", SlimeHeroType.Swordmaster, "제일검", "FA_Helmet_014_SilverBlue.png",
            new Buff(StatType.CritPower, 20f, StatOpType.Add) { effectType = EffectType.CritChanceUp },
            AttackType.Physic, "검기", new Color(0.4f, 0.8f, 1f), new[] { "검기 질주", "검성의 자세" });
    }

    [MenuItem("Tools/Hero/Create OrcGuardian Hero Assets")]
    public static void CreateOrcGuardian()
    {
        Create<OrcGuardianHero>("OrcGuardian", SlimeHeroType.OrcGuardian, "가디언 쉴드", "FA_Helmet_031_Green.png",
            new Buff(StatType.AttackSpeed, 1.15f, StatOpType.Multiply) { effectType = EffectType.AttackSpeedUp },
            AttackType.Vibration, "방벽", new Color(0.851f, 0.627f, 0.4f), new[] { "방패 벽", "방패 돌진" });
    }

    static void Create<T>(string key, SlimeHeroType type, string title, string thumFile, Buff eliteBuff, AttackType attackType,
        string energyName, Color energyColor, string[] skillNames) where T : HeroSlimeAbility
    {
        string prefabPath = $"{PREFAB_FOLDER}/Hero{key}.prefab";
        string cardPath = $"{CARD_FOLDER}/Hero{key}.asset";

        T hero = AssetDatabase.LoadAssetAtPath<T>(prefabPath);
        if (hero == null)
        {
            var go = new GameObject("Hero" + key);
            T h = go.AddComponent<T>();
            h.key = "Hero" + key;
            h.heroType = type;
            h.eliteBuffs = new[] { eliteBuff };
            h.slimeAttackType = attackType;
            h.energyName = energyName;
            h.energyColor = energyColor;
            h.tintBodyWithEnergy = true;
            h.tileColor = new Color(energyColor.r, energyColor.g, energyColor.b, 0.35f);
            h.skills = skillNames.Select(n => new HeroSkillInfo { name = n }).ToArray();
            hero = PrefabUtility.SaveAsPrefabAsset(go, prefabPath).GetComponent<T>();
            Object.DestroyImmediate(go);
            Debug.Log($"[HeroAssetBuilder] 프리팹 생성 {prefabPath}");
        }

        AbilityData card = AssetDatabase.LoadAssetAtPath<AbilityData>(cardPath);
        if (card == null)
        {
            card = ScriptableObject.CreateInstance<AbilityData>();
            card.key = "Hero" + key;
            card.category = AbilityCategory.Hero;
            card.title = title;
            card.desc = "{0}";
            card.maxLevel = 1;
            card.thum = AssetDatabase.LoadAssetAtPath<Sprite>(THUM_FOLDER + thumFile);
            card.prefab = hero;
            AssetDatabase.CreateAsset(card, cardPath);
            Debug.Log($"[HeroAssetBuilder] 카드 생성 {cardPath}");
        }

        var setting = AssetDatabase.LoadAssetAtPath<SlimeGrowthSetting>(SETTING_PATH);
        if (setting != null && (setting.heroAbilities == null || !setting.heroAbilities.Contains(card)))
        {
            setting.heroAbilities = (setting.heroAbilities ?? new AbilityData[0]).Concat(new[] { card }).ToArray();
            EditorUtility.SetDirty(setting);
            Debug.Log($"[HeroAssetBuilder] SlimeGrowthSetting.heroAbilities에 {card.key} 추가");
        }
        AssetDatabase.SaveAssets();
    }
}
#endif
