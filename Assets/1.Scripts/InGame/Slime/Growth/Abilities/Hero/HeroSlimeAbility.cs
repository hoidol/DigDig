using System.Collections.Generic;
using UnityEngine;

// (2026-11-23) 용사 = 종족 + 직업을 하나로 합친 슬라임 성장 (Lv.1에 고름, 한 판에 하나). "용사를 동경하는 슬라임"
// (2026-11-24) 개편:
// - 정예병 칸(버프 칸) = 카드를 보여줄 때 슬라임 주변 8칸 중 랜덤 2칸 (카드마다 다름, LevelUpChoiceRule.PickHeroTiles → 고르면 eliteOffsets에 넣음)
//   칸 버프(eliteBuffs)는 정예병 칸 미니언만 받음 (슬라임 X)
// - (2026-11-25) 용사 레벨 = 슬라임 레벨(레벨업 창을 다 처리한 레벨, HeroLevel). 레벨업마다 슬라임 스탯(HeroData Add*)·정예병 칸 버프(InitBuffValue + AddBuffValue × (Lv-1)) 자동 상승
//   용사 카드는 다시 고르지 않음(maxLevel 1). 용사 강화 단계 카드 = 정예 칸 추가 · 충전 가속 (SlimeGrowthSetting.heroBoostAbilities)
// - 스킬 3단계 (2026-11-26 해방 레벨 Lv.2·6·10, 스탯 변화 화면에서 자동, 2026-12-11 다시 Lv.2): Lv.2 = skills[0], Lv.6 = skills[1], Lv.10 = 공용 "용사가 될거야!" (모든 필드 미니언 버프). 해방 = UnlockNextSkill
// - 에너지: wave 중 충전 시간(30초)마다 1개, 최대 = 1단계 해방 때 2개 + 에너지 보유 증가 카드 (자동 증가 없음)
//   (2026-11-25 삭제: 정예병 칸 미니언·슬라임 처치로 충전 시간 감소) 충전 가속 카드(HeroEnergySlimeAbility) = 충전 시간 ×0.8/Lv (2026-11-26 곱하기)
//   하단 스킬 패널(HeroSkillHud)을 누르면 에너지를 쓰고 발동 (1·2단계 1개, 3단계 2개, GetSkillCost). 대상이 없으면 발동 안 함(에너지 그대로)
// - 에너지 컨셉(이름·아이콘·색)은 용사마다 (기사 = 투지, 레인저 = 집중, 네크로멘서 = 어둠)
// - (2026-11-25) 기본 공격을 탄 대신 바꿀 수 있음 (TryAttack: 기사 = 근거리 휘두르기, 네크로멘서 = 원거리 슬래쉬)
//   위치 지정 스킬 (NeedsTargetPosition): 버튼 → "원하는 위치를 누르세요" → 필드를 누른 곳에 발동 (TryUseSkillAt)
//   용사가 될거야! = 10초 모든 미니언·슬라임 공격력·공속 ×1.5
// 새 용사 = 하위 클래스 하나(CastSkill·GetSkillText) + 프리팹 + AbilityData(category Hero) → SlimeGrowthSetting.heroAbilities에 추가
public abstract class HeroSlimeAbility : SlimeAbility
{
    public const int SKILL_COUNT = 3;
    public const int COMMON_SKILL_INDEX = 2;
    public const string COMMON_SKILL_NAME_KR = "용사가 될거야!"; // 시트 글씨에서 이름을 떼는 용도
    public static string COMMON_SKILL_NAME => TranslateManager.GetText("Hero_CommonSkillName");

    public SlimeHeroType heroType;
    [Tooltip("HeroData.csv key. 비우면 클래스 이름에서 Hero를 뺀 것 (KnightHero → Knight)")]
    [SerializeField] string heroDataKey;
    public string HeroDataKey => !string.IsNullOrEmpty(heroDataKey) ? heroDataKey : GetType().Name.Replace("Hero", "");
    [Tooltip("정예병 칸 (Tile.index 기준: x 오른쪽 +, y 아래쪽 +). 레벨업 카드에서 랜덤 2칸으로 덮어씀, 여기 값은 테스트·기본값")]
    [UnityEngine.Serialization.FormerlySerializedAs("tileOffsets")]
    public Vector2Int[] eliteOffsets = { new Vector2Int(-1, 0), new Vector2Int(1, 0) };
    [Tooltip("정예병 칸 미니언만 받음 (슬라임 X). 스탯·곱/더하기는 첫 칸 기준, 값은 HeroData.csv InitBuffValue·AddBuffValue (표에 없으면 여기 값 그대로)")]
    [UnityEngine.Serialization.FormerlySerializedAs("tileBuffs")]
    public Buff[] eliteBuffs = { new Buff(StatType.AttackPower, 1.1f, StatOpType.Multiply) };
    public Color tileColor = new Color(1f, 0.85f, 0.3f, 0.35f);
    public AttackType slimeAttackType = AttackType.Physic;
    // (2026-12-08) 기본 공격 타입 = HeroData.csv AttackType 열 (없으면 프리팹 slimeAttackType)
    public AttackType SlimeAttackType => HeroData != null && HeroData.hasAttackType ? HeroData.attackType : slimeAttackType;
    // (2026-12-14) 기본 공격 형태 = HeroData.csv AttackForm 열 (없으면 Projectile)
    public bool HasAttackForm => HeroData != null && HeroData.hasAttackForm;
    public HeroAttackForm AttackForm => HasAttackForm ? HeroData.attackForm : HeroAttackForm.Projectile;
    // (2026-12-15 사용자) 용사 태그 = HeroData.csv Tags (+ AttackForm 형태). 없으면 공격 형태 태그만
    public MinionTag Tags => HeroData != null && HeroData.tags != MinionTag.None ? HeroData.tags : MinionTags.FromHeroForm(AttackForm);

    [Header("에너지 (용사마다 컨셉)")]
    [Tooltip("(2026-11-29) 에너지 종류 4개 = HeroData.csv Energy 열. 임포트할 때 이름·색·그림(Resources/Icons/Energe)을 아래 칸에 채움")]
    public HeroEnergyType energyType;
    public string energyName = "에너지"; // 프리팹 값 (화면 글씨 = EnergyDisplayName)
    // (2026-11-30) 화면에 보이는 에너지 이름 = 번역 Energy.{energyType} (En Spirit·Mana·Focus·Dark). 프리팹 energyName이 종류 이름과 다르면(종류 미지정) energyName 그대로
    public string EnergyDisplayName => energyName == HeroEnergyInfo.GetName(energyType) ? HeroEnergyInfo.GetDisplayName(energyType) : energyName;
    public Sprite energyIcon;
    public Color energyColor = new Color(0.55f, 0.85f, 1f, 1f);
    [Tooltip("(2026-11-28) 용사 그림이 없는 동안 슬라임 몸에 에너지 색을 입힘 (임시, heroSprite가 있으면 안 씀)")]
    public bool tintBodyWithEnergy;
    [Tooltip("(2026-11-29) 용사 그림 = 2.Sprites/Hero/{key}.png (HeroData 임포트 때 채움). 고르면 칸 위 슬라임 몸(BodyRoot/Body) 그림이 이걸로 바뀜. 위치는 그림의 피봇으로 맞춤")]
    public Sprite heroSprite;
    [Tooltip("(2026-12-28) [마계로 가는 길] 각성 그림 = 2.Sprites/Hero/{key}_Awaken.png (HeroData 임포트 때 채움). 비우면 각성해도 heroSprite 그대로")]
    public Sprite awakenSprite;
    // (2026-12-12 사용자) 용사 탄·사격선이 나가는 위치. 켜면 용사 모습일 때 슬라임 BodyRoot 아래에 HeroFirePoint를 만들어 무기 AttackPoint로 씀
    //   좌표 = BodyRoot 기준(그림이 왼쪽을 볼 때, x 음수 = 앞, y 양수 = 위), 오른쪽을 볼 땐 BodyRoot가 뒤집혀 같이 뒤집힘. 끄면 씬의 AttackPoint 그대로
    [Tooltip("(2026-12-12) 켜면 용사 모습일 때 탄 발사 위치를 아래 좌표로")]
    public bool useFirePoint;
    [Tooltip("(2026-12-12) 탄 발사 위치 = 슬라임 몸(BodyRoot) 기준 좌표 (그림이 왼쪽을 볼 때, x 음수 = 앞쪽, y 양수 = 위). 바라보는 방향에 따라 자동으로 뒤집힘")]
    public Vector2 firePoint;
    // (2026-12-11 사용자) 용사별 기본 공격 탄 프리팹 = 3.Prefabs/Hero/Projectile/{용사}_Bullet (Tools/Hero/Create Hero Projectile Prefabs).
    //   비우면 슬라임 기본 탄(AddressableResources/BulletObject/Slime). 탄은 진행 방향 = 그림 오른쪽. key는 용사마다 달라야 함(풀 구분)
    [Tooltip("(2026-12-11) 기본 공격 탄 프리팹 (3.Prefabs/Hero/Projectile). 비우면 슬라임 기본 탄. 탄을 안 쓰는 용사(근접·즉시 적중)는 비워 둠")]
    public SlimeBulletObject bulletPrefab;

    [Header("스킬 (1단계 = Lv.2, 2단계 = Lv.5)")]
    public HeroSkillInfo[] skills = { new HeroSkillInfo { name = "스킬 1" }, new HeroSkillInfo { name = "스킬 2" } };

    [Header("3단계 공용 스킬: 용사가 될거야!")]
    public Sprite commonSkillIcon;
    [Tooltip("용사가 될거야! 소모 에너지")]
    [Min(1)] public int commonSkillCost = 1;
    [Tooltip("HeroData.csv Skill3Value가 있으면 그 값 (0 = 지속 시간, 1 = 공격력·공속 증가 비율: 2.5 = +250% = ×3.5)")]
    public float commonDuration = 10f;
    public float commonAttackPowerMul = 1.5f;
    public float commonAttackSpeedMul = 1.5f;
    public float CommonDuration => SkillValue(COMMON_SKILL_INDEX, 0, commonDuration);
    public float CommonAttackPowerMul => 1f + SkillValue(COMMON_SKILL_INDEX, 1, commonAttackPowerMul - 1f);
    public float CommonAttackSpeedMul => 1f + SkillValue(COMMON_SKILL_INDEX, 1, commonAttackSpeedMul - 1f);

    // (2026-11-25) 용사 강화 카드 "1·2단계 스킬 강화"를 골랐는지 (HeroSkillEnhanceSlimeAbility)
    public bool IsSkillEnhanced(int idx)
    {
        if (slime == null || slime.abilityInventory == null)
            return false;
        foreach (var a in slime.abilityInventory.Abilities)
            if (a is HeroSkillEnhanceSlimeAbility s && s.skillIndex == idx && s.level > 0)
                return true;
        return false;
    }

    // (2026-11-25) 스킬 수치 = HeroData.csv SkillNValue의 param번째 (스킬 강화 카드를 골랐으면 강화 값). 표에 없으면 fallback(프리팹 값)
    protected float SkillValue(int skillIdx, int param, float fallback) => SkillValue(skillIdx, param, fallback, IsSkillEnhanced(skillIdx));
    public float SkillValueForTest(int skillIdx, int param, float fallback) => SkillValue(skillIdx, param, fallback); // (2026-12-19) HeroCorePlayTest
    public HeroDataTable.HeroSkill GetSkillDataForTest(int skillIdx) => GetSkillData(skillIdx);

    float SkillValue(int skillIdx, int param, float fallback, bool enhanced)
    {
        HeroDataTable.HeroSkill s = GetSkillData(skillIdx);
        if (s == null || param < 0 || param >= s.values.Count)
            return fallback;
        float v = enhanced && param < s.enhancedValues.Count ? s.enhancedValues[param] : s.values[param];
        return ApplyHeroCore(skillIdx, s.GetValueKind(param), v);
    }

    // (2026-12-19 사용자) 각인 A(스킬 1·2 강화): HeroData.csv SkillNValueKinds 자리 종류마다 배율·더하기 (ItemSupply → Item.SkillValueMul/Add)
    //   피해는 여기서 안 곱함 (DamageEnemy에서 스킬 1·2 피해 전체에 곱함 = 자리가 여러 개여도 한 번만). 3단계(공용)는 각인 A 대상 아님
    //   확률 = 0~1 비율이라 최대 1
    public const string KIND_DAMAGE = "피해", KIND_CHANCE = "확률", KIND_RANGE = "범위";
    float ApplyHeroCore(int skillIdx, string kind, float v)
    {
        if (skillIdx == COMMON_SKILL_INDEX || string.IsNullOrEmpty(kind) || kind == "-" || kind == KIND_DAMAGE || slime == null || slime.itemSupply == null)
            return v;
        v = v * slime.itemSupply.SkillValueMul(kind) + slime.itemSupply.SkillValueAdd(kind);
        return kind == KIND_CHANCE ? Mathf.Min(v, 1f) : v;
    }

    // (2026-12-19 사용자) 각인 A 범위 배율 (스킬 1·2의 범위 getter가 곱함: 기사 대검·회오리, 레인저 화살비·매의 눈, 네크로멘서 저주, 가디언 내려찍기, 화염술사 폭발, 드래곤 슬래시)
    protected float SkillRangeMul => slime != null && slime.itemSupply != null ? slime.itemSupply.SkillValueMul(KIND_RANGE) : 1f;

    // (2026-12-19 사용자) 각인 A 피해 배율 (스킬 1·2 피해 = DamageEnemy tag Skill1·Skill2)
    float SkillDamageMul => slime != null && slime.itemSupply != null ? slime.itemSupply.SkillValueMul(KIND_DAMAGE) : 1f;

    // (2026-12-19 사용자) 각인 조건용: 스킬 1·2 태그 (HeroData.csv SkillNTags)
    public bool SkillHasTag(int skillIdx, string tag) => GetSkillData(skillIdx)?.HasTag(tag) ?? false;
    public bool AnySkillHasTag(string tag) => SkillHasTag(0, tag) || SkillHasTag(1, tag);
    public bool AnySkillHasValueKind(string kind)
    {
        for (int i = 0; i < 2; i++)
        {
            HeroDataTable.HeroSkill sk = GetSkillData(i);
            if (sk != null && sk.valueKinds.Contains(kind))
                return true;
        }
        return false;
    }

    HeroDataTable.HeroSkill GetSkillData(int skillIdx)
    {
        HeroDataTable.HeroData d = HeroData;
        return d != null && skillIdx >= 0 && skillIdx < d.skills.Count ? d.skills[skillIdx] : null;
    }

    // (2026-11-30) "1단계 스킬" / "3단계 공용 스킬"
    public static string GetSkillStageName(int idx)
        => idx == COMMON_SKILL_INDEX ? TranslateManager.GetText("Hero_SkillStageCommon") : string.Format(TranslateManager.GetText("Hero_SkillStage"), idx + 1);

    // (2026-11-30) 스킬 글씨 = 번역 Hero.{key}.Skill{n} 우선, 없으면 시트 SkillN
    string SkillText(int idx)
    {
        HeroDataTable.HeroData d = HeroData;
        return d != null && GetSkillData(idx) != null ? d.GetSkillText(idx) : null;
    }

    // HeroData 스킬 설명 ({n} = 값, 뒤에 %가 붙으면 ×100). 없으면 null
    string FormatSkillDesc(int idx, System.Func<int, string> valueText)
    {
        HeroDataTable.HeroSkill s = GetSkillData(idx);
        string text = SkillText(idx);
        if (string.IsNullOrEmpty(text))
            return null;
        SplitSkillText(text, out _, out string desc);
        if (idx == COMMON_SKILL_INDEX && desc.StartsWith(COMMON_SKILL_NAME))
            desc = desc.Substring(COMMON_SKILL_NAME.Length).TrimStart();
        else if (idx == COMMON_SKILL_INDEX && desc.StartsWith(COMMON_SKILL_NAME_KR))
            desc = desc.Substring(COMMON_SKILL_NAME_KR.Length).TrimStart();
        var sb = new System.Text.StringBuilder();
        for (int i = 0; i < desc.Length; i++)
        {
            int close = desc[i] == '{' ? desc.IndexOf('}', i) : -1;
            if (close > i && int.TryParse(desc.Substring(i + 1, close - i - 1), out int n))
            {
                sb.Append(valueText(n));
                i = close;
                continue;
            }
            sb.Append(desc[i]);
        }
        return sb.ToString();
    }

    // (2026-11-29) HeroData.csv SkillN = "이름 - 설명" → 이름은 스킬 이름(GetSkillName), 설명엔 이름을 빼고 보여줌. " - "가 없으면 전부 설명
    public static void SplitSkillText(string text, out string name, out string desc)
    {
        name = null;
        desc = text ?? "";
        int at = desc.IndexOf(" - ", System.StringComparison.Ordinal);
        if (at <= 0)
            return;
        name = desc.Substring(0, at).Trim();
        desc = desc.Substring(at + 3).Trim();
    }

    // (2026-11-29) 스킬 설명 아래 한 줄: "투지 1개 소모" (에너지 이름 = 에너지 색)
    public string GetSkillCostText(int idx)
        => $"<size=85%>{string.Format(TranslateManager.GetText("Hero_SkillCost"), $"<color=#{ColorUtility.ToHtmlStringRGB(energyColor)}>{EnergyDisplayName}</color>", GetSkillCost(idx))}</size>";

    bool IsPercentParam(int idx, int n)
    {
        string text = SkillText(idx);
        string key = "{" + n + "}";
        int at = text != null ? text.IndexOf(key, System.StringComparison.Ordinal) : -1;
        return at >= 0 && at + key.Length < text.Length && text[at + key.Length] == '%';
    }

    string ParamText(int idx, int n, bool enhanced)
    {
        float v = SkillValue(idx, n, ParamFallback(idx, n, enhanced), enhanced);
        if (IsRangeParam(idx, n))
            v = StatData.ToDisplay(StatType.AttackRange, v);
        return Num(IsPercentParam(idx, n) ? v * 100f : v);
    }

    // (2026-12-17) 시트(또는 서버 값)에 {n}이 없을 때 설명에 보일 값 (기본 0). 새 값을 시트에 더했는데 서버 값이 예전이면 이 값으로 보임
    protected virtual float ParamFallback(int idx, int n, bool enhanced) => 0f;

    // (2026-12-01) 스킬 설명 {n}이 사정거리 증가량이면 true → 화면 표시 배율(× 100)
    // (2026-12-21 사용자) 자리 목록 = HeroDataTable.RANGE_SKILL_PARAMS (시트도 화면 값으로 입력, 임포트 때 실제 값으로)
    bool IsRangeParam(int idx, int n) => HeroDataTable.IsRangeSkillParam(HeroDataKey, idx, n);

    // 카드 설명: 바뀌는 값만 "5 → 7" (강화 값 초록)
    public string GetSkillEnhanceText(int idx)
    {
        string text = FormatSkillDesc(idx, n =>
        {
            string from = ParamText(idx, n, false), to = ParamText(idx, n, true);
            return from == to ? from : $"{from} → <color=#7CFF6B>{to}</color>";
        });
        return text ?? TranslateManager.GetText("Hero_SkillEnhance");
    }

    // ---- 에너지
    public int UnlockedSkillCount { get; private set; }
    // (2026-11-25) 최대 개수 = 2 + 에너지 보유 증가 카드, 슬라임 레벨로 자동 증가 없음
    // (2026-12-27 사용자) 용사가 되자마자(Lv.1, 스킬 해방 전) 충전 시작 → Lv.2 첫 스킬을 바로 쓸 수 있음 (이전: 스킬을 하나도 해방하지 않았으면 0)
    // (2026-11-30) 실패 후 광고 버프(RetryEnergyBuff)를 받은 판은 최대 6개
    public int MaxCharges => slime != null
        ? RetryEnergyBuff.ApplyMax(GameSetting.HERO_ENERGY_BASE_MAX + Mathf.RoundToInt(SumEnergyBonus(HeroEnergyBoostType.MaxCharges))) : 0;
    public int Charges { get; private set; }
    public float ChargeProgress { get; private set; } // 지금 충전 중인 1개에 쌓인 시간(초)
    public float ChargeRatio => ChargeTime > 0 ? Mathf.Clamp01(ChargeProgress / ChargeTime) : 0f;
    public bool IsFull => Charges >= MaxCharges;
    public int UseCount { get; private set; } // 스킬 사용 횟수 (테스트·표시용)

    EliteArea area;
    protected EliteArea Area => area != null ? area : (area = EliteArea.GetOrCreate(slime));
    AttackType prevAttackType;

    readonly UnitBuffGroup commonBuff = new UnitBuffGroup();
    public bool IsCommonSkillActive => commonBuff.IsActive;

    // (2026-11-25) 아군 전체(미니언·슬라임)의 타겟 방식을 잠깐 바꿈 (레인저 매의 눈 = 높은 체력). null = 각자 설정
    public static FindTargetType? ForcedAllyFindTarget { get; protected set; }
    // (2026-12-08) 슬라임(용사) 기본 공격만 타겟 방식 강제 (레인저 매의 눈 = 랜덤). ForcedAllyFindTarget보다 우선
    public static FindTargetType? ForcedSlimeFindTarget { get; private set; }
    static HeroSlimeAbility forcedSlimeTargetOwner;
    protected void SetForcedSlimeFindTarget(FindTargetType? type)
    {
        ForcedSlimeFindTarget = type;
        forcedSlimeTargetOwner = type.HasValue ? this : null;
    }

    // ---- (2026-11-25) 용사 레벨 = 슬라임 레벨 (레벨업 창까지 다 처리한 레벨, 최소 1)
    public static int GetHeroLevel(Slime slime) => slime != null ? Mathf.Max(1, slime.lv - slime.pendingLevelUps) : 1;
    public int HeroLevel => GetHeroLevel(slime);
    int appliedHeroLevel;
    public HeroDataTable.HeroData HeroData => HeroDataTable.Get(HeroDataKey);

    public override void OnEquip()
    {
        // (2026-11-24) 슬라임 기본 스탯 = HeroData.csv의 이 용사 행 (없으면 SlimeData 그대로)
        if (HeroData == null)
            Debug.LogWarning($"[HeroSlimeAbility] HeroData.csv에 '{HeroDataKey}' 없음 → 슬라임 기본 스탯(SlimeData) 유지");
        if (energyIcon == null)
            energyIcon = HeroEnergyInfo.LoadIcon(energyType);
        Area.SetShape(this, eliteOffsets, tileColor);
        appliedHeroLevel = 0;
        RefreshHeroLevel();
        if (slime.weapon != null)
        {
            prevAttackType = slime.weapon.attackType;
            slime.weapon.attackType = SlimeAttackType;
        }
        // (2026-12-11 사용자) 레벨업 창에서 골랐으면 용사 모습은 창이 다 닫힐 때 이펙트·소리와 함께 (RevealPendingTransform)
        revealPending = InGame.LevelUpCanvas.Instance != null && InGame.LevelUpCanvas.Instance.gameObject.activeSelf;
        if (!revealPending)
        {
            SetBodySprite(true);
            TintBody(true);
        }
        OnHeroEquip();
        HeroFxWarmup.Run(this); // (2026-12-22 사용자) 스킬 첫 사용 버벅임 → 고른 순간 이 용사 이펙트 미리 준비
    }

    // ---- (2026-12-11 사용자) 용사 변신 연출: 레벨업 창(LevelUpCanvas)이 다 닫히면 용사 그림으로 바꾸며 반짝임(HeroCast, 에너지 색) + HeroTransform 소리
    const float TRANSFORM_FX_HOLD = 1.2f;
    bool revealPending;

    public static void RevealPendingTransform()
    {
        var inv = Slime.Instance != null ? Slime.Instance.abilityInventory : null;
        var hero = inv != null ? inv.Get<HeroSlimeAbility>() : null;
        if (hero != null)
            hero.RevealTransform();
    }

    // (2026-12-12 사용자) 창이 닫히고 0.5초 뒤 변신 (실제 시간)
    const float TRANSFORM_DELAY = 0.5f;
    Coroutine revealRoutine;

    void RevealTransform()
    {
        if (!revealPending || slime == null || revealRoutine != null)
            return;
        if (isActiveAndEnabled)
            revealRoutine = StartCoroutine(RevealAfterDelay());
        else
            DoReveal(); // 꺼진 오브젝트면 코루틴을 못 돌림 → 바로
    }

    System.Collections.IEnumerator RevealAfterDelay()
    {
        yield return new WaitForSecondsRealtime(TRANSFORM_DELAY);
        revealRoutine = null;
        DoReveal();
    }

    void DoReveal()
    {
        if (!revealPending || slime == null)
            return;
        revealPending = false;
        SetBodySprite(true);
        TintBody(true);
        SoundManager.Play(SFXType.HeroTransform);
        if (EffectManager.Instance != null && EffectManager.Instance.GetEffect(EffectType.HeroCast) is FxEffect fx)
        {
            fx.SetColor(energyType == HeroEnergyType.Dark ? CAST_FX_DARK_COLOR : energyColor);
            fx.PlayFollow(slime.bodyCenterTr != null ? slime.bodyCenterTr : slime.transform, TRANSFORM_FX_HOLD);
        }
    }

    // (2026-12-28 사용자) [마계로 가는 길] 용사 각성 연출 = 변신 반짝임(에너지 색)을 길게 + 변신 소리 (DemonRoadController)
    public void PlayAwakenFx(float hold)
    {
        if (slime == null)
            return;
        SoundManager.Play(SFXType.HeroTransform);
        if (EffectManager.Instance != null && EffectManager.Instance.GetEffect(EffectType.HeroCast) is FxEffect fx)
        {
            fx.SetColor(energyType == HeroEnergyType.Dark ? CAST_FX_DARK_COLOR : energyColor);
            fx.PlayFollow(slime.bodyCenterTr != null ? slime.bodyCenterTr : slime.transform, hold);
        }
    }

    // (2026-11-29) 용사 그림으로 슬라임 몸 교체 (Body = bodyRootTr 아래 그림 있는 첫 SpriteRenderer, 그림자 제외). 해제하면 원래 그림
    SpriteRenderer swappedBody;
    Sprite originalBodySprite;
    // (2026-12-02) 용사 그림으로 바꾸기 전 슬라임 몸 그림 (바꾸지 않았으면 null) — 멀티 보기 화면이 기본 슬라임 그림으로 씀
    public Sprite OriginalBodySprite => swappedBody != null ? originalBodySprite : null;

    Transform heroFirePoint, originalAttackPoint;

    // (2026-12-12) 용사 탄 발사 위치 (용사 그림을 바꿀 때 같이). 끌 때 원래 AttackPoint로 되돌림
    void SetFirePoint(bool on)
    {
        if (heroFirePoint != null)
        {
            if (slime != null && slime.weapon != null && slime.weapon.attackPoint == heroFirePoint)
                slime.weapon.attackPoint = originalAttackPoint;
            Destroy(heroFirePoint.gameObject);
            heroFirePoint = null;
        }
        if (!on || !useFirePoint || slime == null || slime.weapon == null || slime.bodyRootTr == null)
            return;
        heroFirePoint = new GameObject("HeroFirePoint").transform;
        heroFirePoint.SetParent(slime.bodyRootTr, false);
        heroFirePoint.localPosition = new Vector3(firePoint.x, firePoint.y, 0f);
        originalAttackPoint = slime.weapon.attackPoint;
        slime.weapon.attackPoint = heroFirePoint;
    }

    void SetBodySprite(bool on)
    {
        SetFirePoint(on);
        if (swappedBody != null)
        {
            swappedBody.sprite = originalBodySprite;
            swappedBody = null;
        }
        Sprite sprite = IsAwakened && awakenSprite != null ? awakenSprite : heroSprite;
        if (!on || sprite == null)
            return;
        SpriteRenderer body = FindBodyRenderer();
        if (body == null)
            return;
        swappedBody = body;
        originalBodySprite = body.sprite;
        body.sprite = sprite;
    }

    // ---- (2026-12-28 사용자) [마계로 가는 길] 용사 각성: 칸 위 그대로, 그림 변경(awakenSprite) + 스킬 각성(용사마다 OnHeroAwaken에서)
    //   한 판 동안 유지 (DemonRoadController가 부름). 스킬 쪽은 IsAwakened를 보고 강화된 모습으로
    public bool IsAwakened { get; private set; }

    public void Awaken()
    {
        if (IsAwakened)
            return;
        IsAwakened = true;
        if (!revealPending)
            SetBodySprite(true);
        OnHeroAwaken();
    }


    // (2026-11-28) 임시 용사 그림 = 슬라임 몸(bodyRootTr 아래 SpriteRenderer)에 에너지 색
    readonly List<(SpriteRenderer sr, Color color)> tintedBodies = new List<(SpriteRenderer, Color)>();

    void TintBody(bool on)
    {
        foreach (var (sr, color) in tintedBodies)
            if (sr != null)
                sr.color = color;
        tintedBodies.Clear();
        if (!on || !tintBodyWithEnergy || heroSprite != null || slime == null || slime.bodyRootTr == null)
            return;
        Color c = energyColor;
        c.a = 1f;
        foreach (SpriteRenderer sr in slime.bodyRootTr.GetComponentsInChildren<SpriteRenderer>(true))
        {
            tintedBodies.Add((sr, sr.color));
            sr.color = new Color(c.r, c.g, c.b, sr.color.a);
        }
    }

    // ---- (2026-11-28) 용사가 스킬 동안 경로에 나가 있음 (사용자 확정: 스킬용 오브젝트에 용사 그림, 칸의 슬라임은 그대로 = 정예 버프·칸 판정 유지)
    //   그동안 칸 위 슬라임 몸은 숨기고 기본 공격 안 함 (Weapon.UpdateWeapon). 여러 스킬이 겹치면 다 끝날 때 돌아옴
    static int awayCount;
    public static bool IsSlimeAway => awayCount > 0;
    int myAwayCount;
    readonly List<SpriteRenderer> hiddenBodies = new List<SpriteRenderer>();

    public void BeginAway()
    {
        if (myAwayCount++ == 0 && slime != null)
        {
            Transform root = slime.bodyRootTr != null ? slime.bodyRootTr : slime.transform;
            foreach (SpriteRenderer r in root.GetComponentsInChildren<SpriteRenderer>())
                if (r.enabled)
                {
                    r.enabled = false;
                    hiddenBodies.Add(r);
                }
        }
        awayCount++;
    }

    public void EndAway()
    {
        if (myAwayCount <= 0)
            return;
        awayCount = Mathf.Max(0, awayCount - 1);
        if (--myAwayCount > 0)
            return;
        foreach (SpriteRenderer r in hiddenBodies)
            if (r != null)
                r.enabled = true;
        hiddenBodies.Clear();
    }

    // 용사 그림 (스킬용 오브젝트에 복사: 슬라임 몸 스프라이트 + 지금 몸 색)
    public SpriteRenderer FindBodyRenderer()
    {
        if (slime == null)
            return null;
        Transform root = slime.bodyRootTr != null ? slime.bodyRootTr : slime.transform;
        foreach (SpriteRenderer r in root.GetComponentsInChildren<SpriteRenderer>(true))
            if (r.sprite != null)
                return r;
        return null;
    }

    // 레벨업 처리마다 (Slime.ConsumeLevelUp): 슬라임 스탯·정예병 칸 버프를 그 레벨 값으로
    public void RefreshHeroLevel()
    {
        int lv = HeroLevel;
        if (lv == appliedHeroLevel)
            return;
        appliedHeroLevel = lv;
        HeroDataTable.HeroData heroData = HeroData;
        if (heroData != null)
            slime.ApplyHeroBaseStats(heroData, lv);
        ApplyTileBuffs();
        RefreshMinionCountBonus();
        OnHeroLevelChanged();
    }

    public override void OnUnequip()
    {
        if (slime.statMgr.heroData != null)
            slime.ApplyHeroBaseStats(null);
        EndCommonSkill();
        if (area != null)
        {
            area.RemoveEliteBuffs(this);
            area.RemoveShape(this);
        }
        if (slime.weapon != null)
            slime.weapon.attackType = prevAttackType;
        if (addedMinionCount != 0 && MinionFieldController.Instance != null)
            MinionFieldController.Instance.minionMaxCount -= addedMinionCount;
        addedMinionCount = 0;
        EndAway();
        revealPending = false;
        if (revealRoutine != null) { StopCoroutine(revealRoutine); revealRoutine = null; }
        TintBody(false);
        SetBodySprite(false);
        OnHeroUnequip();
    }

    // (2026-11-28) 장착 해제(OnUnequip)는 인벤토리가 먼저 처리 → 여기 오는 건 씬을 닫을 때뿐.
    //   이때 버프를 떼면 남은 버프 이펙트를 새로 만들어 "씬을 닫을 때 정리 안 된 오브젝트" 에러가 나므로 버프는 건드리지 않음
    //   타겟 고정은 이 용사가 건 경우만 풂 (다른 용사 오브젝트가 늦게 지워지며 지금 용사의 매의 눈을 풀던 문제)
    protected virtual void OnDestroy()
    {
        awayCount = Mathf.Max(0, awayCount - myAwayCount); // 씬을 닫을 때 남은 수만 정리 (static)
        myAwayCount = 0;
        if (forcedTargetOwner == this)
        {
            ForcedAllyFindTarget = null;
            forcedTargetOwner = null;
        }
        if (forcedSlimeTargetOwner == this)
            SetForcedSlimeFindTarget(null);
    }

    static HeroSlimeAbility forcedTargetOwner;
    protected void SetForcedAllyFindTarget(FindTargetType? type)
    {
        ForcedAllyFindTarget = type;
        forcedTargetOwner = type.HasValue ? this : null;
    }

    void ApplyTileBuffs() => Area.SetEliteBuffs(this, GetEliteBuffs(HeroLevel));

    // 용사 레벨 lv의 정예병 칸 버프 (HeroData.csv 값, 없으면 프리팹 값)
    public List<Buff> GetEliteBuffs(int lv)
    {
        HeroDataTable.HeroData heroData = HeroData;
        if (heroData == null || !heroData.HasEliteBuff || eliteBuffs == null || eliteBuffs.Length == 0)
        {
            var list = new List<Buff>();
            if (eliteBuffs != null)
                foreach (Buff t in eliteBuffs)
                    list.Add(new Buff(t.statType, t.value, t.opType) { effectType = t.effectType });
            return list;
        }
        Buff b = eliteBuffs[0];
        float v = heroData.GetEliteBuffValue(lv);
        return new List<Buff> { new Buff(b.statType, b.opType == StatOpType.Multiply ? 1f + v / 100f : v, b.opType) { effectType = b.effectType } };
    }

    // "공격력 +20%" (HeroData EliteBuffDesc의 {0} = 값, 없으면 버프 글씨)
    // (2026-12-01) 레벨업 비교 칸용 짧은 글씨 = 수치만 ("10%"). 시트 설명이 없으면 전체 글씨(GetEliteBuffText)
    public string GetEliteBuffValueText(int lv)
    {
        HeroDataTable.HeroData heroData = HeroData;
        if (heroData != null && heroData.HasEliteBuff && !string.IsNullOrEmpty(heroData.eliteBuffDesc))
        {
            string desc = heroData.EliteBuffDesc;
            if (desc.Contains("{0}"))
                return Num(heroData.GetEliteBuffValue(lv)) + (desc.Contains("{0}%") ? "%" : "");
        }
        return GetEliteBuffText(lv);
    }

    // (2026-12-06 사용자) 레벨업 화면 EliteBuffDesc: 설명 안 수치 자리에 "이전 → 지금" ("공격 시 10% → 13% 확률로 출혈"), 지금 값은 초록
    public string GetEliteBuffChangeText(int fromLv, int toLv)
    {
        HeroDataTable.HeroData heroData = HeroData;
        if (heroData != null && heroData.HasEliteBuff && !string.IsNullOrEmpty(heroData.eliteBuffDesc) && heroData.EliteBuffDesc.Contains("{0}"))
        {
            string desc = heroData.EliteBuffDesc;
            string from = Num(heroData.GetEliteBuffValue(fromLv));
            string to = Num(heroData.GetEliteBuffValue(toLv));
            if (from == to)
                return GetEliteBuffText(toLv);
            desc = desc.Replace("{0}%", $"{from}% → <color=#7CFF6B>{to}%</color>");
            return desc.Replace("{0}", $"{from} → <color=#7CFF6B>{to}</color>");
        }
        string a = GetEliteBuffText(fromLv), b = GetEliteBuffText(toLv);
        return a == b ? b : $"{a} → <color=#7CFF6B>{b}</color>";
    }

    public string GetEliteBuffText(int lv)
    {
        HeroDataTable.HeroData heroData = HeroData;
        if (heroData != null && heroData.HasEliteBuff && !string.IsNullOrEmpty(heroData.eliteBuffDesc))
        {
            try { return string.Format(heroData.EliteBuffDesc, Num(heroData.GetEliteBuffValue(lv))); }
            catch (System.FormatException) { }
        }
        return EliteArea.GetBuffText(GetEliteBuffs(lv));
    }

    protected virtual void OnHeroEquip() { }
    protected virtual void OnHeroLevelChanged() { }
    protected virtual void OnHeroUnequip() { }
    protected virtual void OnHeroAwaken() { } // (2026-12-28) 각성한 순간 (스킬 각성은 용사마다)

    // (2026-12-11 사용자) 지속형 스킬 소리: Sound Picker에서 루프로 저장한 소리면 스킬이 도는 동안 계속(게임 멈추면 같이 멈춤), 아니면 시작할 때 1번
    //   시작할 때 PlaySkillStartSfx, 매 프레임 UpdateSkillLoopSfx(도는 중인지), 장착 해제 때 StopSkillLoopSfx
    readonly HashSet<SFXType> skillLoopOn = new HashSet<SFXType>();

    protected void PlaySkillStartSfx(SFXType type)
    {
        if (!SoundManager.IsLoop(type))
            SoundManager.Play(type);
    }

    protected void UpdateSkillLoopSfx(SFXType type, bool running)
    {
        bool on = running && SoundManager.IsLoop(type) && GameManager.Instance != null && GameManager.Instance.isPlaying;
        if (on == skillLoopOn.Contains(type))
            return;
        if (on) skillLoopOn.Add(type);
        else skillLoopOn.Remove(type);
        SoundManager.SetLoop(type, this, on);
    }

    protected void StopSkillLoopSfx()
    {
        foreach (SFXType type in skillLoopOn)
            SoundManager.SetLoop(type, this, false);
        skillLoopOn.Clear();
    }

    #region 에너지
    // (2026-11-26) 충전 시간 = 30초 × 충전 가속 카드 배율 (×0.8^레벨, 곱하기, 최소 HERO_MIN_CHARGE_TIME). 이전: 30초 × (1 - %합)
    public float ChargeTime
    {
        get
        {
            float mul = 1f;
            if (slime != null && slime.abilityInventory != null)
                foreach (var a in slime.abilityInventory.Abilities)
                    if (a is HeroEnergySlimeAbility e && e.boostType == HeroEnergyBoostType.ChargeTime)
                        mul *= e.GetChargeTimeMul(e.level);
            if (slime != null)
                mul *= slime.itemSupply.ChargeTimeMul; // (2026-12-14) 상점 아이템 (엘리트 처치마다 충전 시간 감소)
            mul /= 1f + HeroUpgradeSystem.Get(HeroUpgradeAbility.HeroSkillCharge) / 100f; // (2026-12-23) 로비 성장 용사 스킬 충전 +N%
            return Mathf.Max(GameSetting.HERO_MIN_CHARGE_TIME, GameSetting.HERO_ENERGY_CHARGE_TIME * mul);
        }
    }

    float SumEnergyBonus(HeroEnergyBoostType type)
    {
        float sum = 0f;
        if (slime == null || slime.abilityInventory == null)
            return sum;
        foreach (var a in slime.abilityInventory.Abilities)
            if (a is HeroEnergySlimeAbility e && e.boostType == type)
                sum += e.GetValue(e.level);
        return sum;
    }

    // 충전은 wave 중에만 (브레이크타임엔 멈춤)
    public static bool IsCharging => GameManager.Instance != null && GameManager.Instance.isPlaying && !GameManager.Instance.isBreakTime;

    protected virtual void Update()
    {
        if (IsCharging)
            AddChargeTime(Time.deltaTime);
        if (commonBuff.Tick(Time.deltaTime))
            commonBuff.Remove();
        TryBeginSkillTutorial();
    }

    // (2026-12-26 사용자) 스킬 튜토리얼: 첫 스킬을 얻은 뒤(용사 Lv.2) wave가 시작되면 바로 시작, 에너지는 안 봄 (다른 튜토리얼 중이면 1초마다 다시 시도, 멀티·게임 멈춤 중엔 안 함)
    static float nextSkillTutorialCheck;
    void TryBeginSkillTutorial()
    {
        if (!IsCharging || UnlockedSkillCount <= 0 || Time.unscaledTime < nextSkillTutorialCheck)
            return;
        nextSkillTutorialCheck = Time.unscaledTime + 1f;
        if (Time.timeScale <= 0f || MultiGame.IsActive)
            return;
        TutorialManager tm = TutorialManager.Instance;
        if (tm == null || tm.IsPlaying || !TutorialManager.ShouldPlay(TutorialType.Skill))
            return;
        // 타일을 선택해 둔 채 시작하면 스킬 바가 숨겨져 있음 → 선택을 풀고, 보일 때 시작
        HeroSkillHud hud = GameBottomUI.Instance != null ? GameBottomUI.Instance.heroSkillHud : null;
        if (hud != null && !hud.gameObject.activeInHierarchy)
        {
            if (MinionFieldController.Instance != null)
                MinionFieldController.Instance.DeselectTile();
            if (!hud.gameObject.activeInHierarchy)
                return;
        }
        tm.TryBegin(TutorialType.Skill);
    }

    // 충전 시간 추가 (넘치면 다음 칸으로 이월, 가득 차면 멈춤)
    public void AddChargeTime(float seconds)
    {
        if (seconds <= 0f || MaxCharges <= 0 || IsFull)
            return;
        ChargeProgress += seconds;
        while (!IsFull && ChargeProgress >= ChargeTime)
        {
            ChargeProgress -= ChargeTime;
            Charges++;
        }
        if (IsFull)
            ChargeProgress = 0f;
    }

    // 에너지 바로 가득 (2026-12-19 사용자: 광고 부활 보상, FailCanvas)
    public void FillCharges()
    {
        Charges = MaxCharges;
        ChargeProgress = 0f;
    }

    // 테스트·도구용: 에너지 바로 채움
    public void FillChargesForTest() => FillCharges();

    // 테스트 복구(WaveSnapshotSystem)용
    public void SetChargesForTest(int charges)
    {
        Charges = Mathf.Clamp(charges, 0, MaxCharges);
        ChargeProgress = 0f;
    }
    #endregion

    #region 스킬
    // 필드 최대 미니언 수 +1 = 용사 레벨 3·5·7·9·11 도달 (LevelUpChoiceRule.MINION_COUNT_UP_LEVELS, 2026-12-04)
    //   용사 레벨이 바뀔 때마다(RefreshHeroLevel) 그 레벨까지 받을 수만큼 맞춤 → 테스트 도구로 레벨을 바로 올려도 맞음
    int addedMinionCount;
    public int AddedMinionCount => addedMinionCount; // 지금 필드 최대 미니언 수에 더해 둔 값 (스탯 변화 화면 표시용)

    void RefreshMinionCountBonus()
    {
        int want = LevelUpChoiceRule.GetMinionCountAdd(HeroLevel);
        if (want == addedMinionCount || MinionFieldController.Instance == null)
            return;
        MinionFieldController.Instance.minionMaxCount += want - addedMinionCount;
        addedMinionCount = want;
    }

    // 다음 단계 스킬 해방 (Lv.2·6·10, 2026-11-26부터 레벨업 스탯 변화 화면에서 자동). 1단계 해방 = 에너지 최대 2개
    public void UnlockNextSkill()
    {
        if (UnlockedSkillCount >= SKILL_COUNT)
            return;
        UnlockedSkillCount++;
    }

    // 다음에 해방할 스킬 (없으면 -1)
    public int NextSkillIndex => UnlockedSkillCount < SKILL_COUNT ? UnlockedSkillCount : -1;

    public string GetSkillName(int idx)
    {
        string skillText = SkillText(idx);
        if (skillText != null)
        {
            SplitSkillText(skillText, out string csvName, out _);
            if (!string.IsNullOrEmpty(csvName))
                return csvName; // (2026-11-29) 시트 이름 우선 (예 "짜릿한 속사")
        }
        if (idx == COMMON_SKILL_INDEX)
            return COMMON_SKILL_NAME;
        return skills != null && idx >= 0 && idx < skills.Length ? skills[idx].name : "";
    }

    public Sprite GetSkillIcon(int idx)
    {
        if (idx == COMMON_SKILL_INDEX)
            return commonSkillIcon != null ? commonSkillIcon : data != null ? data.thum : null;
        Sprite s = skills != null && idx >= 0 && idx < skills.Length ? skills[idx].icon : null;
        return s != null ? s : data != null ? data.thum : null;
    }

    // (2026-11-25) 설명 = HeroData.csv SkillN (지금 값, 강화했으면 강화 값). 없으면 코드 글씨
    public string GetSkillDesc(int idx) => FormatSkillDesc(idx, n => ParamText(idx, n, IsSkillEnhanced(idx)))
        ?? (idx == COMMON_SKILL_INDEX
            ? $"{Num(CommonDuration)}초간 모든 미니언·슬라임 공격력 ×{Num(CommonAttackPowerMul)}, 공속 ×{Num(CommonAttackSpeedMul)}"
            : GetSkillText(idx));

    public bool IsSkillUnlocked(int idx) => idx >= 0 && idx < UnlockedSkillCount;

    // (2026-12-26 사용자) 스킬 레벨 = 해방 1, 스킬 강화 카드를 고르면 2 (잠김 0). 인게임 스킬 확인 때 이름 옆 로마 숫자 (용사가 되어라 = 공용 스킬은 표시 안 함)
    public int GetSkillLevel(int idx) => !IsSkillUnlocked(idx) ? 0 : IsSkillEnhanced(idx) ? 2 : 1;

    public string GetSkillNameWithLevel(int idx)
    {
        string name = GetSkillName(idx);
        int lv = GetSkillLevel(idx);
        return idx == COMMON_SKILL_INDEX || lv <= 0 ? name : $"{name} {ToRoman(lv)}";
    }

    static readonly string[] ROMAN = { "", "I", "II", "III", "IV", "V", "VI", "VII", "VIII", "IX", "X" };
    public static string ToRoman(int n) => n >= 0 && n < ROMAN.Length ? ROMAN[n] : n.ToString();

    // (2026-11-24) 스킬마다 소모 에너지 (하단 스킬 버튼에 아이콘 개수로 표시). 최대 개수보다 크면 못 씀
    // (2026-11-26 최신) 소모량은 모든 용사 공통 = GameSetting.HERO_SKILL_COSTS (1단계 1, 2단계 1, 3단계 2). 프리팹 commonSkillCost는 안 씀
    public int GetSkillCost(int idx)
    {
        if (idx != COMMON_SKILL_INDEX && slime != null && slime.itemSupply != null && slime.itemSupply.FreeSkillCast)
            return 0; // (2026-12-19 사용자) 전설 각인 "무한 시전": 용사가 될거야! 동안 스킬 1·2 에너지 소모 0
        int[] costs = GameSetting.HERO_SKILL_COSTS;
        return idx >= 0 && idx < costs.Length ? Mathf.Max(1, costs[idx]) : 1;
    }

    public enum UseResult { Used, Locked, NoEnergy, NotNow, NoTarget, NeedPosition, Running, Cooldown, Blocked } // Blocked = 다른 스킬 발동 중이라 못 씀 (BlockingSkillIndex)

    // (2026-12-06 사용자) 모든 스킬: 쓴 뒤 GameSetting.HERO_SKILL_COOLDOWN(3초, 게임 시간) 동안 다시 못 씀 + 발동 중(효과가 이어지는 동안)엔 같은 스킬 다시 못 씀
    //   발동 중 판정 = IsSkillRunning (용사마다 상태로 재정의, 시간만 있는 스킬은 GetSkillRunTime으로 쓴 순간부터 그 시간). 다른 스킬은 쓸 수 있음
    readonly float[] skillReadyTime = new float[3];
    readonly float[] skillRunEndTime = new float[3];
    public virtual bool IsSkillRunning(int idx)
    {
        if (idx == COMMON_SKILL_INDEX && IsCommonSkillActive)
            return true;
        return idx >= 0 && idx < skillRunEndTime.Length && Time.time < skillRunEndTime[idx];
    }
    // 상태 없이 시간으로 끝나는 스킬(화살비·망령·불길 등)의 발동 시간. 0 = 즉시 끝나는 스킬 또는 IsSkillRunning으로 판정
    protected virtual float GetSkillRunTime(int idx) => 0f;
    public float GetSkillCooldownRemain(int idx) => idx >= 0 && idx < skillReadyTime.Length ? Mathf.Max(0f, skillReadyTime[idx] - Time.time) : 0f;
    public float GetSkillCooldownRatio(int idx) => GameSetting.HERO_SKILL_COOLDOWN > 0f ? Mathf.Clamp01(GetSkillCooldownRemain(idx) / GameSetting.HERO_SKILL_COOLDOWN) : 0f;

    // (2026-12-08 사용자) idx 스킬을 막고 있는 다른 발동 중 스킬 번호 (-1 = 없음). 예: 제일검 검기 질주 중엔 다른 스킬 못 씀
    public virtual int BlockingSkillIndex(int idx) => -1;

    // (2026-11-25) 위치 지정 스킬 (버튼을 누른 뒤 필드를 눌러 발동)
    public virtual bool NeedsTargetPosition(int idx) => false;
    // (2026-12-01) 위치 지정 스킬 버튼을 누를 때 안내 글씨 번역 key (적을 고르는 스킬은 재정의, 제일검 검기 질주 = HeroHud_TapEnemy)
    public virtual string GetTargetPickTextKey(int idx) => "HeroHud_TapPosition";
    // 위치 지정 스킬의 범위 (조준 표시용, 0 = 표시 없음)
    public virtual float GetTargetRadius(int idx) => 0f;

    // (2026-12-15 사용자) 여러 번 눌러 쓰는 위치 지정 스킬 (레인저 매의 눈 = 누른 방향으로 횟수만큼)
    //   첫 누름 = TryUseSkillAt (에너지·쿨타임 사용), 남은 횟수(GetPendingPicks)만큼 HUD가 다시 위치를 받아 ContinueSkillAt (에너지 없음)
    //   조준을 취소하면 EndPendingPicks(fireRemaining: wave 중 = 남은 횟수를 마지막 방향으로 쏨, wave 끝 = 버림)
    public virtual int GetTargetPickTotal(int idx) => 1;
    public virtual int GetPendingPicks(int idx) => 0;
    public virtual void ContinueSkillAt(int idx, Vector2 pos) { }
    public virtual void EndPendingPicks(int idx, bool fireRemaining) { }
    // 조준 중 용사 → 마우스 방향 선을 그릴지 (방향 지정 스킬)
    public virtual bool AimsDirection(int idx) => false;
    // 테스트·측정용: 남은 횟수를 모두 같은 곳에
    public void UseAllPendingPicksAt(int idx, Vector2 pos)
    {
        for (int guard = 0; guard < 32 && GetPendingPicks(idx) > 0; guard++)
            ContinueSkillAt(idx, pos);
    }

    // 하단 스킬 패널을 누르면. 에너지 GetSkillCost개 소비. 위치 지정 스킬이면 NeedPosition (에너지 그대로) → TryUseSkillAt
    public UseResult TryUseSkill(int idx)
    {
        UseResult check = CheckUsable(idx);
        if (check != UseResult.Used)
            return check;
        if (idx != COMMON_SKILL_INDEX && NeedsTargetPosition(idx))
            return UseResult.NeedPosition;
        bool cast = idx == COMMON_SKILL_INDEX ? CastCommonSkill() : CastSkill(idx);
        return FinishUse(idx, cast, null);
    }

    // 위치 지정 스킬 발동 (pos = 월드 위치)
    public UseResult TryUseSkillAt(int idx, Vector2 pos)
    {
        UseResult check = CheckUsable(idx);
        if (check != UseResult.Used)
            return check;
        bool targeted = idx != COMMON_SKILL_INDEX && NeedsTargetPosition(idx);
        bool cast = targeted ? CastSkillAt(idx, pos) : (idx == COMMON_SKILL_INDEX ? CastCommonSkill() : CastSkill(idx));
        return FinishUse(idx, cast, targeted ? pos : (Vector2?)null);
    }

    UseResult CheckUsable(int idx)
    {
        if (!IsSkillUnlocked(idx))
            return UseResult.Locked;
        if (!IsCharging)
            return UseResult.NotNow;
        if (IsSkillRunning(idx))
            return UseResult.Running;
        int blocking = BlockingSkillIndex(idx);
        if (blocking >= 0 && blocking != idx)
            return UseResult.Blocked;
        if (GetSkillCooldownRemain(idx) > 0f)
            return UseResult.Cooldown;
        if (Charges < GetSkillCost(idx))
            return UseResult.NoEnergy;
        return UseResult.Used;
    }

    // targetPos = 위치 지정 스킬이면 누른 곳 (아니면 null)
    UseResult FinishUse(int idx, bool cast, Vector2? targetPos)
    {
        if (!cast)
            return UseResult.NoTarget;
        int cost = GetSkillCost(idx);
        Charges -= cost;
        UseCount++;
        if (idx >= 0 && idx < skillReadyTime.Length)
        {
            skillReadyTime[idx] = Time.time + GameSetting.HERO_SKILL_COOLDOWN;
            float run = GetSkillRunTime(idx);
            skillRunEndTime[idx] = run > 0f ? Time.time + run : 0f;
        }
        Color c = energyColor;
        c.a = 1f;
        // (2026-12-08 사용자) 3단계 "용사가 될거야!"는 글씨가 2배 오래 떠 있음
        EffectManager.PlayPopText((Vector2)slime.transform.position + Vector2.up * 1.2f, $"{GetSkillName(idx)}!", c, 2f); // (2026-12-08) 모든 스킬 이름 글씨 2배 오래
        PlayCastFx(c, idx);
        // (2026-12-02) 플레이 기록·멀티 보기용 (PlayRecorder · MultiInGameSession)
        var usedEvent = new HeroSkillUsedEvent
        {
            hero = this, skill = idx, hasPos = targetPos.HasValue, pos = targetPos ?? (Vector2)slime.transform.position,
            radius = targetPos.HasValue ? GetTargetRadius(idx) : 0f,
        };
        GameEventBus.Publish(usedEvent);
        return UseResult.Used;
    }

    // (2026-12-10 사용자) 스킬을 쓸 때마다 용사를 강조하는 반짝임 (Resources/Effect/HeroCastEffect = HeroCastFxBuilder 후보 중 고른 것)
    // 용사 몸을 따라다님, 색 = 에너지 색 (가운데 빛은 FxTint lightParts라 흰빛 유지). 시간은 프리팹 FxEffect hold
    // (2026-12-10 사용자) 어둠 에너지 용사만 검은 보랏빛 (나머지는 에너지 색)
    static readonly Color CAST_FX_DARK_COLOR = new Color(0.32f, 0.08f, 0.5f, 1f);

    // (2026-12-11 사용자) 스킬마다 발동 소리: 3단계 = HeroSkill3(공통), 1·2단계 = 용사 전용(GetCastSfx), 비어 있으면 공용 HeroSkillCast
    //   지금 1·2단계 = 모두 HeroSkillCast(볼륨 0.5 · 피치 1), 스킬 특징 소리는 각 스킬의 타이밍에 따로 (예: 기사 대검 착탄 "쿵")
    const float COMMON_CAST_FX_HOLD = 2f; // (2026-12-11 사용자) 3단계 "용사가 될거야!" 발동 반짝임은 2초 유지 (1·2단계 = 프리팹 hold)
    protected virtual SFXType? GetCastSfx(int idx) => null;

    void PlayCastFx(Color color, int idx)
    {
        SFXType? sfx = idx == COMMON_SKILL_INDEX ? SFXType.HeroSkill3 : GetCastSfx(idx);
        SoundManager.Play(sfx.HasValue && SoundManager.HasClip(sfx.Value) ? sfx.Value : SFXType.HeroSkillCast); // (2026-12-10 사용자) 발동 소리
        if (EffectManager.Instance == null || slime == null)
            return;
        var fx = EffectManager.Instance.GetEffect(EffectType.HeroCast) as FxEffect;
        if (fx == null)
            return;
        fx.SetColor(energyType == HeroEnergyType.Dark ? CAST_FX_DARK_COLOR : color);
        Transform target = slime.bodyCenterTr != null ? slime.bodyCenterTr : slime.transform;
        fx.PlayFollow(target, idx == COMMON_SKILL_INDEX ? COMMON_CAST_FX_HOLD : fx.hold);
    }

    // idx 0 = 1단계, 1 = 2단계. 대상이 없어 못 썼으면 false (에너지 안 씀)
    protected abstract bool CastSkill(int idx);
    protected virtual bool CastSkillAt(int idx, Vector2 pos) => CastSkill(idx);

    // (2026-11-25) 슬라임 기본 공격을 탄 대신 직접 처리하면 true (Weapon.Attack). dir = 타겟 방향
    public virtual bool TryAttack(Vector2 dir) => false;
    // (2026-12-14) 근거리 기본 공격 최대 대상 수 + 상점 아이템 보너스 (넓은 칼날)
    protected int SwingMaxHits(int baseMax) => baseMax <= 0 ? baseMax : baseMax + (slime != null ? slime.itemSupply.SwingBonusHits : 0);
    // (2026-12-07) TryAttack으로 공격할 때 무기 쏘는 소리(Weapon.sfxPlayer = Shoot.wav)를 낼지. 실제로 쏘지 않는 용사(가디언 회전 방패)는 false
    public virtual bool PlaysWeaponSound => true;
    // (2026-11-30) 슬라임 설정 패널의 타겟 방식 버튼을 보일지 (타겟을 노리지 않는 용사 = 가디언 쉴드 회전 방패는 false)
    public virtual bool UseFindTarget => true;

    // (2026-12-02) true면 슬라임을 드래그로 옮길 수 없음 (예: 기사 칼날 회오리 중)
    public virtual bool BlocksSlimeMove => false;

    public static bool IsSlimeMoveBlocked()
    {
        var inv = Slime.Instance != null ? Slime.Instance.abilityInventory : null;
        var hero = inv != null ? inv.Get<HeroSlimeAbility>() : null;
        return hero != null && hero.BlocksSlimeMove;
    }
    protected abstract string GetSkillText(int idx);
    protected abstract string GetAttackFormText();
    // (2026-12-11 사용자) 용사 선택 카드 "공격 형태" 칸: "물리 · 2명의 적을 동시 공격" (슬라임이 없어도 됨 = 용사 데이터·프리팹 값만)
    public string GetAttackFormLine() => $"{GetAttackTypeName(SlimeAttackType)} · {GetAttackFormText()}";
    // (2026-12-22 사용자) 인게임 유닛 정보 패널(슬라임 클릭) 설명: "2명의 적을 동시 공격\n정예 버프 : 공격이 10% 확률로 2번 공격"
    public string GetAllyInfoText() =>
        $"{GetAttackFormText()}\n{TranslateManager.GetText("HeroSelect_EliteBuff")} : {GetEliteBuffText(HeroLevel)}";

    // 용사가 될거야!: 지금 필드의 모든 미니언 + 슬라임 버프 (끝나면 붙인 버프만 뗌. 다시 쓰면 시간만 처음부터)
    const float COMMON_SKILL_WAVE_RADIUS = 4f; // (2026-12-04) 용사가 될거야! 쇼크웨이브 반경
    bool CastCommonSkill()
    {
        Fx(EffectType.Flame, slime.transform.position); // 임시 이펙트
        Fx(EffectType.Explosion, slime.transform.position);
        HeroImpact.Play(HeroImpact.Kind.Burst, slime.transform.position, COMMON_SKILL_WAVE_RADIUS, energyColor); // (2026-12-04) 각성 순간 쇼크웨이브 + 흔들림
        ScreenFlash.Play(Color.Lerp(Color.white, energyColor, 0.25f)); // (2026-12-11 사용자) 화면 전체 번쩍임 (세기·시간 = 씬 ScreenFlashCanvas)
        // (2026-12-06 사용자) 대상 = 용사(슬라임) + 쓰는 순간 정예 칸(버프 칸) 위 미니언만 (이전: 필드의 모든 미니언)
        List<Minion> eliteMinions = EliteArea.Current != null ? EliteArea.Current.GetEliteMinions() : new List<Minion>();
        commonBuff.Apply(slime, CommonDuration, () => new[]
        {
            new Buff(StatType.AttackPower, CommonAttackPowerMul, StatOpType.Multiply) { effectType = EffectType.AttackPowerUp },
            new Buff(StatType.AttackSpeed, CommonAttackSpeedMul, StatOpType.Multiply) { effectType = EffectType.AttackSpeedUp },
        }, m => eliteMinions.Contains(m));
        return true;
    }

    void EndCommonSkill() => commonBuff.Remove();
    #endregion

    // ---- 카드 설명 ({0} = 전체 설명)
    public override string GetValueText(int level) =>
        $"{TranslateManager.GetText("HeroSelect_EliteBuff")}: {GetEliteBuffText(slime != null ? HeroLevel : 1)}\n"
        + $"{TranslateManager.GetText("Hero_SlimeAttack")}: {GetAttackTypeName(SlimeAttackType)} · {GetAttackFormText()}\n"
        + $"{TranslateManager.GetText("Hero_Energy")}: <color=#{ColorUtility.ToHtmlStringRGB(energyColor)}>{EnergyDisplayName}</color>\n"
        + $"Lv.2 <b>{GetSkillName(0)}</b> · Lv.5 <b>{GetSkillName(1)}</b>";

    public static string GetAttackTypeName(AttackType type)
    {
        switch (type)
        {
            case AttackType.Physic: return TranslateManager.GetText("AttackType.Physic");
            case AttackType.Magic: return TranslateManager.GetText("AttackType.Magic");
            case AttackType.Vibration: return TranslateManager.GetText("AttackType.Vibration");
            default: return TranslateManager.GetText("AttackType.Chaos");
        }
    }

    #region 스킬 공용 도우미
    protected float SlimeAttackPower => slime != null && slime.statMgr != null ? slime.statMgr.AttackPower : 0f;

    public static List<Enemy> AliveEnemies()
    {
        // (2026-11-25) 보스 포함 (보스는 activeEnemies에 없음)
        if (EnemyFieldController.Instance == null)
            return new List<Enemy>();
        return EnemyFieldController.Instance.GetTargetEnemies();
    }

    // 체력이 높은 순서로 count명
    protected static List<Enemy> HighestHpEnemies(int count)
    {
        var list = AliveEnemies();
        list.Sort((a, b) => b.CurHp.CompareTo(a.CurHp));
        if (list.Count > count)
            list.RemoveRange(count, list.Count - count);
        return list;
    }

    // 주변(radius) 적이 가장 많은 적 위치
    public static bool FindDensest(float radius, out Vector2 pos)
    {
        pos = default;
        var enemies = AliveEnemies();
        int best = 0;
        float sqr = radius * radius;
        foreach (Enemy a in enemies)
        {
            int n = 0;
            foreach (Enemy b in enemies)
                if (((Vector2)(a.transform.position - b.transform.position)).sqrMagnitude <= sqr)
                    n++;
            if (n > best)
            {
                best = n;
                pos = a.transform.position;
            }
        }
        return best > 0;
    }

    // 범위 피해 (슬라임 공격, 슬라임 공격 타입). 맞아 죽으면 activeEnemies가 바뀌므로 복사본으로
    protected List<Enemy> DamageArea(Vector2 pos, float radius, float damage, string tag = null)
    {
        var targets = new List<Enemy>();
        targets.AddRange(EnemiesInRange(pos, radius));
        foreach (Enemy e in targets)
            DamageEnemy(e, damage, false, false, default, tag);
        return targets;
    }

    // (2026-11-25) 피해 집계 구분 (DamageMeterSystem 슬라임 피해: 기본 공격 / 1·2단계 스킬)
    public const string TAG_BASIC = "Basic", TAG_SKILL1 = "Skill1", TAG_SKILL2 = "Skill2";

    // canCrit = 슬라임 치명타 확률·배율 적용 (기본 공격을 대신하는 휘두르기·슬래쉬)
    // applyRune = (2026-11-25) 슬라임 칸 룬의 적중 효과 (치명타·만능·거인 사냥 등 피해 수정 + 슬로우·스턴·처치 코인 등 적중 후 효과). 탄 없는 기본 공격용
    // extraCritChance = (2026-11-28) 이 타격만 치명타 확률 +% (드래곤 슬라이어: 화상 걸린 적 +40%)
    // (2026-12-17) 지금 피해가 속한 기본 공격 번호 (Weapon.CurrentAttackId). 늦게 터지는 투사체(네크로멘서 폭발탄)는 쏠 때 번호를 기억했다가 attackIdOverride로
    protected int attackIdOverride;
    // 무기 공격 1번 = 기본 공격 1회로 셀지 (가디언 = false, 방패가 적을 때릴 때마다 따로 셈)
    public virtual bool CountsWeaponAttack => true;
    public int CurrentAttackId => attackIdOverride != 0 ? attackIdOverride : (slime != null && slime.weapon != null ? slime.weapon.CurrentAttackId : 0);

    public void DamageEnemy(Enemy e, float damage, bool canCrit = false, bool applyRune = false, Vector2 dir = default, string tag = null, float extraCritChance = 0f)
    {
        if (e == null || e.CurHp <= 0 || slime == null)
            return;
        if (tag == TAG_SKILL1 || tag == TAG_SKILL2)
            damage *= SkillDamageMul; // (2026-12-19 사용자) 각인 A 위력·압축·확산
        var data = new AllyUnitDamageData();
        data.Init(slime);
        data.attackType = slime.AttackType;
        data.damage = damage;
        data.meterTag = tag;
        data.slimeAttackId = CurrentAttackId; // (2026-12-17) 어느 기본 공격의 피해인지 (일곱 번째 일격)
        if (canCrit && slime.statMgr != null)
        {
            data.critChance = slime.statMgr.CritChance;
            data.critPower = slime.statMgr.CritPower;
            data.critChance += extraCritChance;
        }
        TileRune rune = applyRune ? SlimeRune : null;
        if (rune != null)
            rune.ModifyDamageData(data);
        float hpBefore = e.CurHp;
        e.TakeDamage(data);
        // (2026-12-11 사용자) 스킬1·2로 실제 피해를 입은 적 = 몸 그림 펀치 (번쩍임은 TakeDamage가 이미 함)
        if ((tag == TAG_SKILL1 || tag == TAG_SKILL2) && e.CurHp < hpBefore)
            e.PlayHitPunch(HeroImpact.HIT_PUNCH, HeroImpact.HIT_PUNCH_TIME);
        if (rune != null)
        {
            IBulletBehavior hit = rune.HitBehavior; // 확률형은 읽을 때 판정하므로 한 번만
            hit?.OnHit(null, e, new RaycastHit2D(), dir);
        }
    }

    // ---- (2026-11-25) 슬라임 칸 룬을 탄 없는 기본 공격에 (기사 휘두르기·네크로멘서 슬래쉬)
    protected TileRune SlimeRune => slime != null && slime.shotModifier != null ? slime.shotModifier.tileRune : null;
    // 연발 룬: 같은 공격을 burstCount번 더 (간격 COMBO_ATTACK_INTERVAL_MS)
    protected void RunRuneBurst(System.Action attack)
    {
        if (SlimeRune is BurstShotTileRune burst && attack != null)
        {
            int n = burst.RollBurstCount(); // (2026-12-09) 50% 확률
            if (n > 0)
                StartCoroutine(BurstRoutine(attack, n));
        }
    }

    System.Collections.IEnumerator BurstRoutine(System.Action attack, int count)
    {
        var wait = new WaitForSeconds(Slime.COMBO_ATTACK_INTERVAL_MS / 1000f);
        for (int i = 0; i < count; i++)
        {
            yield return wait;
            if (slime == null || GameManager.Instance == null || !GameManager.Instance.isPlaying)
                yield break;
            attack();
        }
    }

    // 다중 타겟: 첫 타겟(무기가 고른 적) + 서로 다른 추가 타겟 (count개까지)
    protected List<Transform> GetMultiTargets(int count)
    {
        var list = new List<Transform>();
        if (slime.weapon == null)
            return list;
        Transform first = slime.weapon.FindTarget();
        if (first != null)
            list.Add(first);
        if (count > 1)
            foreach (Transform t in InGameUtil.FindTargets(slime.transform.position, slime.statMgr.AttackRange + 0.3f, slime.weapon.targetLayerMask, slime.EffectiveFindTargetType, count))
                if (t != null && !list.Contains(t) && list.Count < count)
                    list.Add(t);
        return list;
    }

    // (2026-11-25) 임시 이펙트 (공용 EffectManager 이펙트 재사용)
    protected static void Fx(EffectType type, Vector2 pos)
    {
        if (EffectManager.Instance != null)
            EffectManager.Instance.Play(type, pos);
    }

    // 다중 타겟 룬·레인저 등 bonusShootCount: 첫 방향 + 서로 다른 추가 타겟 방향
    protected List<Vector2> GetMultiTargetDirs(Vector2 firstDir)
    {
        var dirs = new List<Vector2> { firstDir };
        int count = 1 + (slime.shotModifier != null ? slime.shotModifier.RollBonusShootCount() : 0);
        if (count <= 1 || slime.weapon == null)
            return dirs;
        List<Transform> targets = InGameUtil.FindTargets(slime.transform.position, slime.statMgr.AttackRange + 0.3f, slime.weapon.targetLayerMask, slime.EffectiveFindTargetType, count);
        for (int i = 1; i < Mathf.Min(count, targets.Count); i++)
            dirs.Add(((Vector2)(targets[i].position - slime.transform.position)).normalized);
        return dirs;
    }

    // 범위 안 적 (보스 포함)
    // (2026-12-01) 근거리 휘두르기(기사·제일검·드래곤 슬라이어) 대상: 적 몸통(충돌 범위)이 반경 안에 닿고 부채꼴 방향 안이면 맞음
    //   무기 타겟 탐색(Weapon.FindTarget = OverlapCircle, 충돌 범위 기준)과 같은 기준 → 노린 적이 범위 끝에 걸쳐 있어도 칼이 닿음
    //   (이전: 적 중심점 거리로만 판정 → 몸통 끝만 범위에 걸친 적은 타겟으로 잡혀도 빗나감, 특히 큰 엘리트·보스)
    //   방향 = 적 중심 또는 몸통의 가장 가까운 점 중 하나라도 부채꼴 안이면 맞음, angle >= 360이면 전방향
    protected static List<Enemy> EnemiesInSwing(Vector2 center, Vector2 dir, float radius, float angle)
    {
        var list = new List<Enemy>();
        float sqr = radius * radius;
        bool full = angle >= 360f || dir.sqrMagnitude < 0.0001f;
        float cos = Mathf.Cos(Mathf.Min(360f, angle) * 0.5f * Mathf.Deg2Rad);
        dir = dir.normalized;
        foreach (Enemy e in AliveEnemies())
        {
            Vector2 near = e.ClosestBodyPoint(center) - center;
            if (near.sqrMagnitude > sqr)
                continue;
            if (!full)
            {
                Vector2 to = (Vector2)e.transform.position - center;
                bool inFan = near.sqrMagnitude < 0.0001f || to.sqrMagnitude < 0.0001f
                    || Vector2.Dot(to.normalized, dir) >= cos || Vector2.Dot(near.normalized, dir) >= cos;
                if (!inFan)
                    continue;
            }
            list.Add(e);
        }
        return list;
    }

    // (2026-12-08) 기본 공격 최대 대상 수 (HeroData.csv Attack "최대 N기"): 몸통이 중심에 가까운 적부터 max기만. max <= 0 = 제한 없음
    protected static List<Enemy> LimitClosest(List<Enemy> list, Vector2 center, int max)
    {
        if (max <= 0 || list.Count <= max)
            return list;
        list.Sort((a, b) => (a.ClosestBodyPoint(center) - center).sqrMagnitude.CompareTo((b.ClosestBodyPoint(center) - center).sqrMagnitude));
        list.RemoveRange(max, list.Count - max);
        return list;
    }

    public static List<Enemy> EnemiesInRange(Vector2 pos, float radius)
    {
        var list = new List<Enemy>();
        float sqr = radius * radius;
        foreach (Enemy e in AliveEnemies())
            if (((Vector2)e.transform.position - pos).sqrMagnitude <= sqr)
                list.Add(e);
        return list;
    }

    // (2026-12-05) 적을 고르는 스킬 공용 (제일검 검기 질주 · 가디언 방패 벽): 누른 곳에서 radius 안의 가장 가까운 적, 없으면 null
    protected static Enemy PickEnemyNear(Vector2 pos, float radius)
    {
        Enemy best = null;
        float bestD = radius * radius;
        foreach (Enemy e in EnemiesInRange(pos, radius))
        {
            float d = ((Vector2)e.transform.position - pos).sqrMagnitude;
            if (d <= bestD)
            {
                bestD = d;
                best = e;
            }
        }
        return best;
    }

    public Slime Slime => slime;
    public float CurrentSlimeAttackPower => SlimeAttackPower;

    public static void ApplyStatus(Enemy e, StatusEffect effect)
    {
        if (e != null && e.CurHp > 0)
            e.ApplyStatusEffect(effect); // 상태이상 처리 컴포넌트가 없는 적이면 붙여서 적용
    }
    #endregion

    protected static string Num(float v) => FormatNumber(v);
}

[System.Serializable]
public class HeroSkillInfo
{
    public string name;
    public Sprite icon;
}

// 용사 (에셋·저장에 번호로 → 뒤에만 추가)
public enum SlimeHeroType
{
    Knight,
    Ranger,
    Necromancer,
    // (2026-11-28) 추가 용사 (기획 순서대로 하나씩 구현)
    Gunslinger,
    FireMage,
    DragonSlayer,
    Swordmaster,
    OrcGuardian,
}

// (2026-11-25) 필드의 모든 미니언 + 슬라임에게 일정 시간 버프 (용사가 될거야!·매의 눈). 끝나면 붙인 버프만 뗌, 다시 쓰면 시간만 처음부터
public class UnitBuffGroup
{
    readonly List<(Minion minion, Buff buff)> minionBuffs = new List<(Minion, Buff)>();
    readonly List<Buff> slimeBuffs = new List<Buff>();
    Slime slime;
    float timer;
    public bool IsActive => timer > 0f;

    // minionFilter = 버프를 줄 미니언 (null = 필드의 모든 미니언)
    public void Apply(Slime slime, float duration, System.Func<Buff[]> makeBuffs, System.Predicate<Minion> minionFilter = null)
    {
        Remove();
        this.slime = slime;
        if (MinionFieldController.Instance != null)
            foreach (Minion m in MinionFieldController.Instance.activeminions)
            {
                if (m == null || !m.isActiveAndEnabled || (minionFilter != null && !minionFilter(m)))
                    continue;
                foreach (Buff b in makeBuffs())
                {
                    m.AddBuff(b);
                    minionBuffs.Add((m, b));
                }
            }
        if (slime != null)
            foreach (Buff b in makeBuffs())
            {
                slime.AddBuff(b);
                slimeBuffs.Add(b);
            }
        timer = duration;
    }

    // 시간이 다 되는 순간 true
    public bool Tick(float dt)
    {
        if (timer <= 0f)
            return false;
        timer -= dt;
        return timer <= 0f;
    }

    public void Remove()
    {
        timer = 0f;
        foreach (var (m, b) in minionBuffs)
            if (m != null && m.activeBuffs.Contains(b))
                m.RemoveBuff(b);
        minionBuffs.Clear();
        if (slime != null)
            foreach (Buff b in slimeBuffs)
                slime.RemoveBuff(b);
        slimeBuffs.Clear();
    }
}

// (2026-12-02) 용사 스킬을 썼을 때 (플레이 기록에 시간·위치, 멀티 보기 화면에 실시간)
public class HeroSkillUsedEvent
{
    public HeroSlimeAbility hero;
    public int skill;      // 0 = 1단계, 1 = 2단계, 2 = 3단계 공용
    public bool hasPos;    // 위치 지정 스킬
    public Vector2 pos;    // 월드 위치 (위치 지정이 아니면 슬라임 위치)
    public float radius;   // 위치 지정 스킬 범위 (0 = 모름)
}
