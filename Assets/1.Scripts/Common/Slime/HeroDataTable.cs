using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// (2026-11-24) 용사 데이터. Json/HeroData.csv (시트 gid 754105383) 한 행 = 용사 하나
// 슬라임 기본 스탯: 용사를 고르기 전 = SlimeData.csv, 용사를 고르면 = 이 표의 그 용사 행 (HeroSlimeAbility.OnEquip → Slime.ApplyHeroBaseStats)
// key = 용사 클래스 이름에서 Hero를 뺀 것 (KnightHero → Knight, HeroSlimeAbility.HeroDataKey)
// (2026-11-25) 레벨업마다 스탯 증가: 열 "Add{StatType}" (AddAttackPower 등) = 레벨당 더하는 값 → 용사 레벨 L의 스탯 = 기본 + Add × (L - 1)
//   정예병 칸 버프: EliteBuffDesc(설명, {0} = 값. 시트 이전 이름 "정예병 칸 버프"도 읽음) · InitBuffValue(Lv.1 값) · AddBuffValue(레벨당)
//   버프 종류(스탯·곱/더하기)는 용사 프리팹 eliteBuffs[0], 값만 이 표 (곱이면 % → 1 + 값/100)
// (2026-11-25) 스킬: Skill1·2·3 = 설명({0}{1}… 자리, 뒤에 %가 붙은 자리는 ×100으로 표시) · Skill1Value… = 자리마다 "기본/강화" 쉼표로 (예 "5/7,3/5")
//   강화 값 = 용사 강화 카드 "N단계 스킬 강화"를 골랐을 때 (/가 없으면 강화해도 같음). 3단계(공용)는 강화 없음
// hidden·Desc·BuyCurrency·BuyPrice·unnlockLv(시트 철자 그대로)는 나중에 로비 용사 기능용으로 읽어만 둠
// DataTableImporter가 CSV → Resources/HeroData.asset
public class HeroDataTable : ScriptableObject
{
    public const string RESOURCE_PATH = "HeroData";
    public const string CSV_PATH = "HeroData.csv";

    // 슬라임 스탯으로 쓰는 열 (열 이름 = StatType 이름)
    public static readonly StatType[] STAT_COLUMNS =
    {
        StatType.AttackPower, StatType.MaxHp, StatType.AttackSpeed, StatType.CritChance, StatType.CritPower, StatType.AttackRange,
    };

    // (2026-12-21 사용자) 스킬 값 중 사거리 증가량 자리 (시트 = 화면 값 ×100, 임포트 때 실제 값으로, 설명은 다시 ×100으로 보임)
    //   (용사 key, 스킬 번호 0부터, 값 자리 {n}). 새 스킬에 사거리 증가 값이 생기면 여기에 추가
    static readonly (string hero, int skill, int param)[] RANGE_SKILL_PARAMS =
    {
        ("Swordmaster", 1, 1), // 검성의 자세: 공격 범위 +{1}
        ("Gunslinger", 1, 0),  // 난사: 공격 범위 +{0}
    };

    public static bool IsRangeSkillParam(string heroKey, int skillIdx, int param)
    {
        foreach (var p in RANGE_SKILL_PARAMS)
            if (p.hero == heroKey && p.skill == skillIdx && p.param == param)
                return true;
        return false;
    }

    [System.Serializable]
    public class HeroStat
    {
        public StatType statType;
        public float value;
    }

    [System.Serializable]
    public class HeroSkill
    {
        public string desc;
        public List<float> values = new List<float>();
        public List<float> enhancedValues = new List<float>();
        // (2026-12-19 사용자) 각인용: SkillNTags = 각인이 손댈 수 있는 것(한글 "피해,지속,…,지점,이동,연타,마무리") · SkillNValueKinds = SkillNValue 자리마다 종류("지속,피해", 모르면 "-")
        public List<string> tags = new List<string>();
        public List<string> valueKinds = new List<string>();
        public bool HasTag(string tag) => tags.Contains(tag);
        public string GetValueKind(int param) => param >= 0 && param < valueKinds.Count ? valueKinds[param] : "";

        public static List<string> ParseWords(string text)
        {
            var list = new List<string>();
            if (string.IsNullOrWhiteSpace(text))
                return list;
            foreach (string w in text.Split(','))
                list.Add(w.Trim());
            return list;
        }

        // "5/7,3/5" → values 5,3 / enhanced 7,5
        public static HeroSkill Parse(string desc, string valueText)
        {
            var s = new HeroSkill { desc = desc?.Trim() ?? "" };
            if (string.IsNullOrWhiteSpace(valueText))
                return s;
            foreach (string part in valueText.Split(','))
            {
                string[] pair = part.Split('/');
                float.TryParse(pair[0].Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float v);
                float e = v;
                if (pair.Length > 1)
                    float.TryParse(pair[1].Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out e);
                s.values.Add(v);
                s.enhancedValues.Add(e);
            }
            return s;
        }
    }

    [System.Serializable]
    public class HeroData
    {
        public List<HeroSkill> skills = new List<HeroSkill>(); // index 0~2 = Skill1~3
        public string key;
        public List<HeroStat> stats = new List<HeroStat>();
        public List<HeroStat> addStats = new List<HeroStat>(); // 레벨당 증가
        public string eliteBuffDesc;
        public float eliteBuffInit;
        public float eliteBuffAdd;
        public bool HasEliteBuff => eliteBuffInit != 0f || eliteBuffAdd != 0f;
        public bool hidden;
        public string desc;
        // (2026-12-08) 기본 공격 타입 (시트 AttackType 열 = Physic/Magic/Vibration/Chaos). 임포트할 때 용사 프리팹 slimeAttackType에 넣고, 장착할 때도 이 값이 우선
        public bool hasAttackType;
        public AttackType attackType;
        // (2026-12-14) 기본 공격 형태 (시트 AttackForm 열 = Projectile/Hitscan/Melee/Orbit, HeroAttackForm 참고)
        public bool hasAttackForm;
        public HeroAttackForm attackForm;
        // (2026-12-15 사용자) 용사 태그 (시트 Tags 열, MinionTag 이름 "Burn|Stun"). 형태 태그는 AttackForm에서 자동으로 붙음. 아이템·Ability 조건이 미니언과 같은 태그로 봄
        public MinionTag tags;
        public string attackDesc; // 시트 Attack 열 (기본 공격 설명 원본, 화면 글씨는 번역 HeroForm.{key})
        public bool isFree; // (2026-11-27) HeroData.csv isFree TRUE = 레벨이 되면 무료 보유, 아니면 용사 패스 필요
        public int unlockLv;
        // (2026-11-28) 화면 이름·에너지 이름·에너지 색 (시트 Name·EnergyName·EnergyColor 열). 임포트할 때 카드 에셋 title·용사 프리팹 energyName/energyColor에 넣음 (빈 칸 = 에셋 값 그대로)
        public string name;
        public string energyName;
        public bool hasEnergyColor;
        public Color energyColor = Color.white;
        // (2026-11-29) 에너지 종류 (Energy 열 = Fighting/Mana/Focus/Dark). 있으면 이름·색·그림은 HeroEnergyInfo 기준
        public bool hasEnergyType;
        public HeroEnergyType energyType;

        public bool TryGetStat(StatType statType, out float value)
        {
            HeroStat s = stats.FirstOrDefault(e => e.statType == statType);
            value = s != null ? s.value : 0f;
            return s != null;
        }

        public float GetAdd(StatType statType)
        {
            HeroStat s = addStats.FirstOrDefault(e => e.statType == statType);
            return s != null ? s.value : 0f;
        }

        // 용사 레벨(1부터)의 스탯. 표에 없으면 false
        public bool TryGetStat(StatType statType, int heroLevel, out float value)
        {
            bool has = TryGetStat(statType, out value);
            value += GetAdd(statType) * Mathf.Max(0, heroLevel - 1);
            return has;
        }

        // (2026-11-30) 화면 글씨 = 번역 Hero.{key}.Desc / .EliteBuff / .Skill{1~3} ("이름 - 설명") 가 있으면 번역, 없으면 시트 문구
        public string Desc => TranslateManager.GetTextOr($"Hero.{key}.Desc", desc);
        public string EliteBuffDesc => TranslateManager.GetTextOr($"Hero.{key}.EliteBuff", eliteBuffDesc);
        public string GetSkillText(int idx)
            => idx >= 0 && idx < skills.Count ? TranslateManager.GetTextOr($"Hero.{key}.Skill{idx + 1}", skills[idx].desc) : null;

        public float GetEliteBuffValue(int heroLevel) => eliteBuffInit + eliteBuffAdd * Mathf.Max(0, heroLevel - 1);
    }

    static HeroDataTable instance;
    public static HeroDataTable Instance
    {
        get
        {
            if (instance == null)
            {
                instance = Resources.Load<HeroDataTable>(RESOURCE_PATH);
                // (2026-12-17) 서버 게임 수치 (처음 로드할 때 용사 행마다 등록)
                if (instance != null && Application.isPlaying)
                    foreach (HeroData h in instance.heroDatas)
                        if (!string.IsNullOrEmpty(h?.key))
                            RemoteGameData.Register(new HeroDataEntry(h));
            }
            return instance;
        }
    }

    public List<HeroData> heroDatas = new List<HeroData>();

    public static HeroData Get(string key)
    {
        var table = Instance;
        return table != null && !string.IsNullOrEmpty(key) ? table.heroDatas.FirstOrDefault(h => h.key == key) : null;
    }

#if UNITY_EDITOR
    const string ELITE_BUFF_DESC_COLUMN = "EliteBuffDesc";
    const string ELITE_BUFF_DESC_COLUMN_OLD = "정예병 칸 버프";
    const string ASSET_PATH = "Assets/Resources/" + RESOURCE_PATH + ".asset";

    // 에셋이 없으면 만든 뒤 CSV 반영 (DataTableImporter에서 호출)
    public static int ImportAsset()
    {
        var data = UnityEditor.AssetDatabase.LoadAssetAtPath<HeroDataTable>(ASSET_PATH);
        if (data == null)
        {
            data = CreateInstance<HeroDataTable>();
            UnityEditor.AssetDatabase.CreateAsset(data, ASSET_PATH);
        }
        data.LoadData();
        return 1;
    }

    public void LoadData()
    {
        TableReader table = TableReader.Load(CSV_PATH);
        if (table == null) return;

        string keyColumn = table.HasColumn("key") ? "key" : "Key";
        var datas = new List<HeroData>();
        foreach (TableReader.Row row in table.rows)
        {
            string key = row.Get(keyColumn)?.Trim();
            if (string.IsNullOrEmpty(key))
                continue;
            var data = new HeroData { key = key };
            foreach (StatType statType in STAT_COLUMNS)
            {
                bool isRange = statType == StatType.AttackRange; // (2026-12-21 사용자) 시트 사거리 = 화면 값(×100) → 에셋은 실제 값
                if (row.TryGetFloat(statType.ToString(), out float v))
                    data.stats.Add(new HeroStat { statType = statType, value = isRange ? StatData.BaseRangeFromDisplay(v, $"HeroData {key}") : v });
                if (row.TryGetFloat("Add" + statType, out float add) && add != 0f)
                    data.addStats.Add(new HeroStat { statType = statType, value = isRange ? StatData.RangeFromDisplay(add) : add });
            }
            string descColumn = table.HasColumn(ELITE_BUFF_DESC_COLUMN) ? ELITE_BUFF_DESC_COLUMN : ELITE_BUFF_DESC_COLUMN_OLD;
            data.eliteBuffDesc = table.HasColumn(descColumn) ? row.Get(descColumn)?.Trim() : "";
            data.eliteBuffInit = row.TryGetFloat("InitBuffValue", out float init) ? init : 0f;
            data.eliteBuffAdd = row.TryGetFloat("AddBuffValue", out float addBuff) ? addBuff : 0f;
            for (int i = 1; i <= 3; i++)
            {
                string skillDesc = table.HasColumn($"Skill{i}") ? row.Get($"Skill{i}") : "";
                // (2026-11-30) 시트에 Skill{i}Name 열이 따로 있으면 "이름 - 설명"으로 합침 (이름·설명 나누는 규칙은 그대로)
                string skillName = table.HasColumn($"Skill{i}Name") ? row.Get($"Skill{i}Name")?.Trim() : "";
                if (!string.IsNullOrEmpty(skillName) && !string.IsNullOrWhiteSpace(skillDesc))
                    skillDesc = $"{skillName} - {skillDesc.Trim()}";
                HeroSkill skill = HeroSkill.Parse(skillDesc, table.HasColumn($"Skill{i}Value") ? row.Get($"Skill{i}Value") : "");
                skill.tags = HeroSkill.ParseWords(table.HasColumn($"Skill{i}Tags") ? row.Get($"Skill{i}Tags") : "");
                skill.tags.RemoveAll(t => t.Length == 0);
                skill.valueKinds = HeroSkill.ParseWords(table.HasColumn($"Skill{i}ValueKinds") ? row.Get($"Skill{i}ValueKinds") : "");
                for (int n = 0; n < skill.values.Count; n++)
                {
                    if (!IsRangeSkillParam(key, i - 1, n))
                        continue;
                    skill.values[n] = StatData.RangeFromDisplay(skill.values[n]);
                    skill.enhancedValues[n] = StatData.RangeFromDisplay(skill.enhancedValues[n]);
                }
                data.skills.Add(skill);
            }
            data.hidden = string.Equals(row.Get("hidden")?.Trim(), "TRUE", System.StringComparison.OrdinalIgnoreCase);
            data.desc = table.HasColumn("Desc") ? row.Get("Desc") : "";
            data.attackDesc = table.HasColumn("Attack") ? row.Get("Attack")?.Trim() : "";
            string attackTypeText = table.HasColumn("AttackType") ? row.Get("AttackType")?.Trim() : "";
            if (TryParseAttackType(attackTypeText, out AttackType attackType))
            {
                data.hasAttackType = true;
                data.attackType = attackType;
            }
            else if (!string.IsNullOrEmpty(attackTypeText))
                Debug.LogWarning($"[HeroDataTable] {key} AttackType '{attackTypeText}' 읽기 실패 (Physic/Magic/Vibration/Chaos)");
            string attackFormText = table.HasColumn("AttackForm") ? row.Get("AttackForm")?.Trim() : "";
            if (System.Enum.TryParse(attackFormText, true, out HeroAttackForm attackForm) && System.Enum.IsDefined(typeof(HeroAttackForm), attackForm))
            {
                data.hasAttackForm = true;
                data.attackForm = attackForm;
            }
            else if (!string.IsNullOrEmpty(attackFormText))
                Debug.LogWarning($"[HeroDataTable] {key} AttackForm '{attackFormText}' 읽기 실패 (Projectile/Hitscan/Melee/Orbit)");
            data.tags = MinionTags.ParseAny(table.HasColumn("Tags") ? row.Get("Tags") : null, out string tagError);
            if (tagError != null)
                Debug.LogWarning($"[HeroDataTable] {key} Tags 모르는 이름: {tagError}");
            if (data.hasAttackForm && MinionTags.GetForm(data.tags) == MinionTag.None)
                data.tags |= MinionTags.FromHeroForm(data.attackForm);
            data.isFree = string.Equals(row.Get("isFree")?.Trim(), "TRUE", System.StringComparison.OrdinalIgnoreCase);
            data.unlockLv = row.TryGetInt("unnlockLv", out int lv) || row.TryGetInt("unlockLv", out lv) ? lv : 0;
            data.name = table.HasColumn("Name") ? row.Get("Name")?.Trim() : "";
            string energyText = table.HasColumn("Energy") ? row.Get("Energy")?.Trim() : "";
            // (2026-11-30) Energy 열이 없으면 EnergyName이 4종(투지·마나·집중·어둠) 중 하나일 때 그 종류로
            if (string.IsNullOrEmpty(energyText) && table.HasColumn("EnergyName")
                && HeroEnergyInfo.TryParse(row.Get("EnergyName")?.Trim(), out _))
                energyText = row.Get("EnergyName").Trim();
            if (HeroEnergyInfo.TryParse(energyText, out HeroEnergyType energyType))
            {
                data.hasEnergyType = true;
                data.energyType = energyType;
            }
            else if (!string.IsNullOrEmpty(energyText))
                Debug.LogWarning($"[HeroDataTable] {key} Energy '{energyText}' 읽기 실패 (Fighting/Mana/Focus/Dark 또는 투지/마나/집중/어둠)");
            data.energyName = table.HasColumn("EnergyName") ? row.Get("EnergyName")?.Trim() : "";
            string colorText = table.HasColumn("EnergyColor") ? row.Get("EnergyColor")?.Trim() : "";
            if (!string.IsNullOrEmpty(colorText))
            {
                if (ColorUtility.TryParseHtmlString(colorText.StartsWith("#") ? colorText : "#" + colorText, out Color c))
                {
                    data.hasEnergyColor = true;
                    data.energyColor = c;
                }
                else
                    Debug.LogWarning($"[HeroDataTable] {key} EnergyColor '{colorText}' 읽기 실패 (#RRGGBB)");
            }
            datas.Add(data);
        }
        heroDatas = datas;
        UnityEditor.EditorUtility.SetDirty(this);
        SyncHeroAssets(datas);
        Debug.Log($"[HeroDataTable] LoadData 완료 ({datas.Count}개: {string.Join(", ", datas.Select(d => d.key))})");
    }

    static bool TryParseAttackType(string text, out AttackType type)
    {
        type = AttackType.Chaos;
        if (string.IsNullOrEmpty(text))
            return false;
        if (string.Equals(text, "AllRounder", System.StringComparison.OrdinalIgnoreCase))
            return true;
        return System.Enum.TryParse(text, true, out type) && System.Enum.IsDefined(typeof(AttackType), type);
    }

    // (2026-11-28) 시트 Name·EnergyName·EnergyColor → 용사 카드(AbilityData category Hero, Resources/SlimeGrowth/Hero) title + 프리팹 energyName/energyColor
    const string HERO_CARD_FOLDER = "Assets/Resources/SlimeGrowth/Hero";
    const string HERO_SPRITE_FOLDER = "Assets/2.Sprites/Hero";
    const string SKILL_ICON_FOLDER = "Assets/2.Sprites/Minion/Skill";

    static void SyncHeroAssets(List<HeroData> datas)
    {
        foreach (string guid in UnityEditor.AssetDatabase.FindAssets("t:AbilityData", new[] { HERO_CARD_FOLDER }))
        {
            var card = UnityEditor.AssetDatabase.LoadAssetAtPath<AbilityData>(UnityEditor.AssetDatabase.GUIDToAssetPath(guid));
            HeroSlimeAbility hero = card != null ? card.prefab as HeroSlimeAbility : null;
            if (hero == null)
                continue;
            HeroData d = datas.FirstOrDefault(h => h.key == hero.HeroDataKey);
            if (d == null)
                continue;
            if (!string.IsNullOrEmpty(d.name) && card.title != d.name)
            {
                Debug.Log($"[HeroDataTable] {d.key} 이름: {card.title} → {d.name}");
                card.title = d.name;
                UnityEditor.EditorUtility.SetDirty(card);
            }
            bool changed = false;
            if (d.hasAttackType && hero.slimeAttackType != d.attackType)
            {
                Debug.Log($"[HeroDataTable] {d.key} 공격 타입: {hero.slimeAttackType} → {d.attackType}");
                hero.slimeAttackType = d.attackType;
                changed = true;
            }
            if (d.hasEnergyType)
            {
                // (2026-11-29) 에너지 종류 4개 → 이름·색·그림을 한 번에
                string n = HeroEnergyInfo.GetName(d.energyType);
                Color c = HeroEnergyInfo.GetColor(d.energyType);
                Sprite icon = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>($"Assets/Resources/{HeroEnergyInfo.ICON_FOLDER}/{d.energyType}.png");
                if (hero.energyType != d.energyType || hero.energyName != n || hero.energyColor != c || (icon != null && hero.energyIcon != icon))
                {
                    hero.energyType = d.energyType;
                    hero.energyName = n;
                    hero.energyColor = c;
                    if (icon != null)
                        hero.energyIcon = icon;
                    changed = true;
                }
            }
            // (2026-11-29) 용사 그림 = 2.Sprites/Hero/{key}.png → 프리팹 heroSprite(칸 위 슬라임 몸) + 카드 thum(UI: 용사 선택 카드·용사 칸·킹 관리·상점·피해 집계)
            Sprite heroSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>($"{HERO_SPRITE_FOLDER}/{d.key}.png");
            if (heroSprite != null)
            {
                if (hero.heroSprite != heroSprite || hero.tintBodyWithEnergy)
                {
                    hero.heroSprite = heroSprite;
                    hero.tintBodyWithEnergy = false;
                    changed = true;
                }
                if (card.thum != heroSprite)
                {
                    card.thum = heroSprite;
                    UnityEditor.EditorUtility.SetDirty(card);
                }
            }
            // (2026-12-28 사용자) [마계로 가는 길] 각성 그림 = 2.Sprites/Hero/{key}_Awaken.png → 프리팹 awakenSprite (없으면 각성해도 그림 그대로)
            Sprite awakenSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>($"{HERO_SPRITE_FOLDER}/{d.key}_Awaken.png");
            if (awakenSprite != null && hero.awakenSprite != awakenSprite)
            {
                hero.awakenSprite = awakenSprite;
                changed = true;
            }
            // (2026-11-29) 스킬 그림 = 2.Sprites/Minion/Skill/{key}_Skill1·2.png, 3단계 공용 = Skill3.png
            for (int i = 0; hero.skills != null && i < hero.skills.Length; i++)
            {
                Sprite s = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>($"{SKILL_ICON_FOLDER}/{d.key}_Skill{i + 1}.png");
                if (s != null && hero.skills[i].icon != s)
                {
                    hero.skills[i].icon = s;
                    changed = true;
                }
            }
            Sprite common = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>($"{SKILL_ICON_FOLDER}/Skill3.png");
            if (common != null && hero.commonSkillIcon != common)
            {
                hero.commonSkillIcon = common;
                changed = true;
            }
            if (!d.hasEnergyType && !string.IsNullOrEmpty(d.energyName) && hero.energyName != d.energyName)
            {
                hero.energyName = d.energyName;
                changed = true;
            }
            if (!d.hasEnergyType && d.hasEnergyColor && hero.energyColor != d.energyColor)
            {
                hero.energyColor = d.energyColor;
                changed = true;
            }
            if (changed)
            {
                Debug.Log($"[HeroDataTable] {d.key} 에너지: {hero.energyName} #{ColorUtility.ToHtmlStringRGB(hero.energyColor)} · 그림 {hero.energyIcon?.name} · 스킬 그림 갱신");
                UnityEditor.EditorUtility.SetDirty(hero);
                UnityEditor.PrefabUtility.SavePrefabAsset(hero.gameObject);
            }
        }
    }
#endif
}
