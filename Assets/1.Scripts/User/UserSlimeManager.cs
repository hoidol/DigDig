using System.Collections.Generic;
using UnityEngine;
using System.Linq;

// (2026-11-24) 용사 강화 포인트 (코드 이름 SlimeLevelStat): 유저 레벨 1당 1포인트 → 묶음(SlimeLevelStatSetting.Tier)의 스탯에 찍음, 언제든 무료 초기화
// (이전: 재화로 StatType별 영구 업그레이드 KSUpgradeData → 삭제. 저장 데이터 마이그레이션 안 함)
[System.Serializable]
public class UserSlimeManager : UserBaseManager
{
    public const string UserDataFileName = "UserSlimeData";

    [field: SerializeField]
    public UserKSData userKSData
    {
        get; private set;
    }

    public override void LoadData()
    {
        userKSData = SaveManager.LoadData<UserKSData>(UserDataFileName);
        if (userKSData == null)
            userKSData = new UserKSData();
        if (userKSData.statPoints == null)
            userKSData.statPoints = new List<UserKSStatPoint>();
        // (2026-12-23) 칸 구성이 바뀌었으면 찍은 포인트 초기화 (포인트는 레벨에서 다시 계산되므로 전부 돌려받는 셈)
        if (userKSData.layoutVersion != SlimeLevelStatSetting.LAYOUT_VERSION)
        {
            userKSData.statPoints.Clear();
            userKSData.layoutVersion = SlimeLevelStatSetting.LAYOUT_VERSION;
        }

        RequestSave();
    }

    static int UserLv => UserDataManager.Instance.userMyInfoManager.userMyInfoData.lv;

    #region 포인트 (씬 없이 계산하는 규칙은 static)
    // (2026-12-23 사용자) 포인트 = 유저 레벨 1당 1, 묶음 구분 없이 아무 칸에나. 칸마다 최대 StatOption.maxPoints(5)
    // (이전 2026-11-26: 묶음 = 레벨 구간, 그 구간 포인트는 그 묶음에만 → 삭제)
    public static int GetTotalPoints(int userLv) => Mathf.Max(0, userLv) * SlimeLevelStatSetting.POINTS_PER_LEVEL;

    public int TotalPoints => GetTotalPoints(UserLv);
    public int UsedPoints => userKSData.statPoints.Sum(p => p.points);
    public int RemainPoints => Mathf.Max(0, TotalPoints - UsedPoints);

    public int GetPoints(int tierIdx, int optionIdx) =>
        userKSData.statPoints.FirstOrDefault(p => p.tierIdx == tierIdx && p.optionIdx == optionIdx)?.points ?? 0;

    public int GetTierPoints(int tierIdx) =>
        userKSData.statPoints.Where(p => p.tierIdx == tierIdx).Sum(p => p.points);

    public static bool IsTierUnlocked(int userLv, SlimeLevelStatSetting.Tier tier) => tier != null && userLv >= tier.unlockLevel;
    public bool IsTierUnlocked(int tierIdx) => IsTierUnlocked(UserLv, GetTier(tierIdx));

    static SlimeLevelStatSetting.Tier GetTier(int tierIdx)
    {
        var tiers = SlimeLevelStatSetting.Tiers;
        return tierIdx >= 0 && tierIdx < tiers.Length ? tiers[tierIdx] : null;
    }

    // 1포인트를 찍을 수 있는지 (잠김 → 칸 최대 → 남은 포인트 없음 순으로 판정)
    public static SlimeStatPointResult CanAddPoint(int userLv, int unlockLevel, int optionPoints, int optionMax, int usedPoints)
    {
        if (userLv < unlockLevel)
            return SlimeStatPointResult.Locked;
        if (optionPoints >= optionMax)
            return SlimeStatPointResult.OptionFull;
        if (usedPoints >= GetTotalPoints(userLv))
            return SlimeStatPointResult.NoPoint;
        return SlimeStatPointResult.Success;
    }

    public SlimeStatPointResult TryAddPoint(int tierIdx, int optionIdx)
    {
        var tier = GetTier(tierIdx);
        if (tier == null || optionIdx < 0 || optionIdx >= tier.options.Length)
            return SlimeStatPointResult.Locked;
        SlimeStatPointResult result = CanAddPoint(UserLv, tier.unlockLevel, GetPoints(tierIdx, optionIdx), tier.options[optionIdx].maxPoints, UsedPoints);
        if (result != SlimeStatPointResult.Success)
            return result;

        UserKSStatPoint point = userKSData.statPoints.FirstOrDefault(p => p.tierIdx == tierIdx && p.optionIdx == optionIdx);
        if (point == null)
        {
            point = new UserKSStatPoint { tierIdx = tierIdx, optionIdx = optionIdx };
            userKSData.statPoints.Add(point);
        }
        point.points++;
        RequestSave();
        GameEventBus.Publish(new SlimeStatPointChangedEvent());
        return result;
    }

    // 전체 초기화 (광고는 부르는 쪽 LevelStatContainer에서)
    public void ResetPoints()
    {
        if (userKSData.statPoints.Count == 0)
            return;
        userKSData.statPoints.Clear();
        RequestSave();
        GameEventBus.Publish(new SlimeStatPointChangedEvent());
    }
    #endregion

    // 기본값에 찍은 포인트를 반영한 값: 기본 × (1 + 곱연산 %합 / 100) + 더하기 합
    // 잠긴 묶음(설정이 바뀌어 레벨이 모자라게 된 경우)의 포인트는 반영하지 않음
    public float ApplyStatPoints(StatType statType, float baseValue)
    {
        float add = 0f, mulPercent = 0f;
        var tiers = SlimeLevelStatSetting.Tiers;
        foreach (UserKSStatPoint p in userKSData.statPoints)
        {
            if (p.points <= 0 || p.tierIdx < 0 || p.tierIdx >= tiers.Length)
                continue;
            var tier = tiers[p.tierIdx];
            if (!IsTierUnlocked(UserLv, tier) || p.optionIdx < 0 || p.optionIdx >= tier.options.Length)
                continue;
            var option = tier.options[p.optionIdx];
            if (option.kind != SlimeLevelStatSetting.OptionKind.Stat || option.statType != statType)
                continue;
            if (option.multiply)
                mulPercent += option.RealValueAt(Mathf.Min(p.points, option.maxPoints));
            else
                add += option.RealValueAt(Mathf.Min(p.points, option.maxPoints));
        }
        return CalcStat(baseValue, add, mulPercent);
    }

    // 용사 강화 능력 값 (찍은 포인트의 값, 여러 칸에 같은 능력이 있으면 합). 안 찍었거나 잠긴 묶음이면 0
    public float GetAbilityValue(HeroUpgradeAbility ability)
    {
        float sum = 0f;
        var tiers = SlimeLevelStatSetting.Tiers;
        foreach (UserKSStatPoint p in userKSData.statPoints)
        {
            if (p.points <= 0 || p.tierIdx < 0 || p.tierIdx >= tiers.Length)
                continue;
            var tier = tiers[p.tierIdx];
            if (!IsTierUnlocked(UserLv, tier) || p.optionIdx < 0 || p.optionIdx >= tier.options.Length)
                continue;
            var option = tier.options[p.optionIdx];
            if (option.kind == SlimeLevelStatSetting.OptionKind.Ability && option.ability == ability)
                sum += option.ValueAt(Mathf.Min(p.points, option.maxPoints));
        }
        return sum;
    }

    // 공격 타입 → 방어 타입 상대 피해 % (AttackVsDefence 칸들의 합)
    public float GetVersusValue(AttackType attackType, DefenceType defenceType)
    {
        float sum = 0f;
        var tiers = SlimeLevelStatSetting.Tiers;
        foreach (UserKSStatPoint p in userKSData.statPoints)
        {
            if (p.points <= 0 || p.tierIdx < 0 || p.tierIdx >= tiers.Length)
                continue;
            var tier = tiers[p.tierIdx];
            if (!IsTierUnlocked(UserLv, tier) || p.optionIdx < 0 || p.optionIdx >= tier.options.Length)
                continue;
            var o = tier.options[p.optionIdx];
            if (o.kind == SlimeLevelStatSetting.OptionKind.Ability && o.ability == HeroUpgradeAbility.AttackVsDefence
                && o.attackType == attackType && o.defenceType == defenceType)
                sum += o.ValueAt(p.points);
        }
        return sum;
    }

    public static float CalcStat(float baseValue, float add, float mulPercent) => baseValue * (1f + mulPercent / 100f) + add;

    public override void SaveData()
    {
        SaveManager.SaveData(UserDataFileName, userKSData);
    }
}

public enum SlimeStatPointResult
{
    Success,
    Locked,     // 묶음 해금 레벨 미달
    OptionFull, // (2026-12-23) 이 칸 최대 포인트 (이전 TierFull = 묶음 합계 상한)
    NoPoint,    // 남은 포인트 없음 (다음 포인트는 다음 레벨)
}

[System.Serializable]
public class UserKSData
{
    public List<UserKSStatPoint> statPoints = new List<UserKSStatPoint>();
    public int layoutVersion; // (2026-12-23) SlimeLevelStatSetting.LAYOUT_VERSION과 다르면 statPoints 초기화
}

// 묶음 index(SlimeLevelStatSetting.tiers) + 그 안의 스탯 index에 찍은 포인트
[System.Serializable]
public class UserKSStatPoint
{
    public int tierIdx;
    public int optionIdx;
    public int points;
}

public class SlimeStatPointChangedEvent { }
