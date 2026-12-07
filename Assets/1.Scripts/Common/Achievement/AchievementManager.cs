using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// (2026-12-07) 업적 = 타이틀 업적. 탭 3개 [스테이지][용사][미니언], 대상(스테이지·용사·미니언)마다 업적 칸 하나 (3열 그리드)
//   Stage : 스테이지(스테이지 × 난이도)마다 클리어 = "클리어" / 체력 감소 없이 클리어 = "퍼펙트"
//   Hero  : 용사마다 Lv.12 달성 = "참용사" / 슬라임(용사로 변신 안 함)으로 클리어 = "신화" (하나)
//   Minion: 미니언마다 Lv.5 달성 = "진화" / 같은 미니언 Lv.5 2기를 동시에 필드에 = "편애"
// 달성 여부는 따로 세지 않고 유저 기록에서 계산 (UserStage.isClear·isPerfectClear, UserHero.maxLevelCount·UserHeroData.slimeClearCount,
//   UserMinion.maxMergeCount·doubleMaxMergeCount) → 이 매니저가 저장하는 건 "확인한 업적"뿐 (달성 + 미확인 = 레드닷, 칸을 누르면 확인)
// 보상 = 타이틀(이름)만. 썸네일은 아직 없어서 칸에 타이틀 글씨
public class AchievementManager : MonoSingleton<AchievementManager>
{
    public const string USER_DATA_FILE = "UserAchievement";

    UserAchievementData userData;

    void Awake()
    {
        Instance = this;
        Load();
    }

    void Load()
    {
        userData = SaveManager.LoadData<UserAchievementData>(USER_DATA_FILE) ?? new UserAchievementData();
        if (userData.checkedIds == null)
            userData.checkedIds = new List<string>();
    }

    public bool IsChecked(AchievementEntry entry) => userData != null && userData.checkedIds.Contains(entry.Id);

    // 달성했고 아직 확인 안 함 = 레드닷
    public bool IsNew(AchievementEntry entry) => entry.IsAchieved() && !IsChecked(entry);

    public int GetNewCount(AchievementTab tab) => GetEntries(tab).Count(IsNew);

    public int GetNewCount()
    {
        int count = 0;
        foreach (AchievementTab tab in System.Enum.GetValues(typeof(AchievementTab)))
            count += GetNewCount(tab);
        return count;
    }

    // 칸을 누르면: 달성한 업적이면 확인 처리 (레드닷 끔). 처음 확인이면 true
    public bool Check(AchievementEntry entry)
    {
        if (!entry.IsAchieved() || IsChecked(entry))
            return false;
        userData.checkedIds.Add(entry.Id);
        SaveManager.SaveData(USER_DATA_FILE, userData);
        GameEventBus.Publish(new UpdateAchievementEvent());
        return true;
    }

    // 탭의 업적 목록 (표시 순서 = 대상 순서, 같은 대상이면 종류 순서)
    public static List<AchievementEntry> GetEntries(AchievementTab tab)
    {
        switch (tab)
        {
            case AchievementTab.Stage: return BuildStageEntries(StageKeys());
            case AchievementTab.Hero: return BuildHeroEntries(HeroDataTable.Instance != null ? HeroCollectionContainer.ShownHeroes().Select(h => h.key) : null);
            case AchievementTab.Minion: return BuildMinionEntries(MinionKeys());
        }
        return new List<AchievementEntry>();
    }

    // ── 목록 규칙 (씬 없이 테스트) ──
    public static List<AchievementEntry> BuildStageEntries(IEnumerable<string> stageKeys)
    {
        List<AchievementEntry> list = new List<AchievementEntry>();
        if (stageKeys == null)
            return list;
        foreach (string key in stageKeys)
        {
            list.Add(new AchievementEntry(AchievementKind.StageClear, key));
            list.Add(new AchievementEntry(AchievementKind.StagePerfect, key));
        }
        return list;
    }

    public static List<AchievementEntry> BuildHeroEntries(IEnumerable<string> heroKeys)
    {
        List<AchievementEntry> list = new List<AchievementEntry>();
        if (heroKeys != null)
            foreach (string key in heroKeys)
                list.Add(new AchievementEntry(AchievementKind.HeroMaxLevel, key));
        list.Add(new AchievementEntry(AchievementKind.SlimeClear, AchievementEntry.SLIME_KEY));
        return list;
    }

    public static List<AchievementEntry> BuildMinionEntries(IEnumerable<string> minionKeys)
    {
        List<AchievementEntry> list = new List<AchievementEntry>();
        if (minionKeys == null)
            return list;
        foreach (string key in minionKeys)
        {
            list.Add(new AchievementEntry(AchievementKind.MinionMaxMerge, key));
            list.Add(new AchievementEntry(AchievementKind.MinionDoubleMaxMerge, key));
        }
        return list;
    }

    // 스테이지 key = 스테이지 번호 → 난이도 순 ("Normal_0", "Hard_0", "Hell_0", "Normal_1" …)
    static IEnumerable<string> StageKeys()
    {
        StageManager stage = StageManager.Instance;
        if (stage == null || stage.allStageDatas == null)
            return null;
        return stage.allStageDatas.Where(s => s != null).OrderBy(s => s.order).ThenBy(s => s.difficulty).Select(s => s.key);
    }

    // 게임에서 쓰는 미니언 (미니언 관리 화면 순서 = 처음 보유 → 레벨 해금)
    static IEnumerable<string> MinionKeys()
    {
        return GameSetting.INIT_MINION_KEYS.Concat(GameSetting.MINION_LEVEL_UNLOCKS.Select(e => e.key))
            .Distinct().OrderBy(GameSetting.GetMinionOrder);
    }
}

public enum AchievementTab
{
    Stage,
    Hero,
    Minion,
}

// 저장(확인한 업적 id)에 이름으로 들어가므로 이름을 바꾸지 말 것. 타이틀 = 번역 AchievementTitle.{종류}, 설명 = AchievementDesc.{종류}
public enum AchievementKind
{
    StageClear,           // 클리어
    StagePerfect,         // 퍼펙트 (체력 감소 없이 클리어)
    HeroMaxLevel,         // 참용사 (그 용사로 Lv.12)
    SlimeClear,           // 신화 (슬라임으로 클리어)
    MinionMaxMerge,       // 진화 (그 미니언 Lv.5)
    MinionDoubleMaxMerge, // 편애 (같은 미니언 Lv.5 2기를 동시에 필드에)
}

// 업적 칸 하나 = 종류 + 대상 key (스테이지 key · 용사 key · 미니언 key, 신화는 "Slime")
public class AchievementEntry
{
    public const string SLIME_KEY = "Slime";

    public readonly AchievementKind kind;
    public readonly string targetKey;

    public AchievementEntry(AchievementKind kind, string targetKey)
    {
        this.kind = kind;
        this.targetKey = targetKey;
    }

    public string Id => $"{kind}:{targetKey}";

    public AchievementTab Tab =>
        kind == AchievementKind.StageClear || kind == AchievementKind.StagePerfect ? AchievementTab.Stage
        : kind == AchievementKind.HeroMaxLevel || kind == AchievementKind.SlimeClear ? AchievementTab.Hero
        : AchievementTab.Minion;

    public static string TitleKey(AchievementKind kind) => $"AchievementTitle.{kind}";
    public static string DescKey(AchievementKind kind) => $"AchievementDesc.{kind}";

    public string Title => TranslateManager.GetText(TitleKey(kind));

    // 설명 {0} = 대상 이름, {1} = 레벨 (용사 Lv.12 / 미니언 Lv.5)
    public string Desc
    {
        get
        {
            int lv = kind == AchievementKind.HeroMaxLevel ? GameSetting.SLIME_MAX_LEVEL : MinionData.MAX_MERGE_LEVEL + 1;
            return string.Format(TranslateManager.GetText(DescKey(kind)), TargetName, lv);
        }
    }

    // 대상 이름: "스테이지 1 보통" / 용사 이름 / "슬라임" / 미니언 이름
    public string TargetName
    {
        get
        {
            switch (Tab)
            {
                case AchievementTab.Stage:
                    if (UserStageManager.TryParseKey(targetKey, out int order, out DifficultyType difficulty))
                        return $"{string.Format(TranslateManager.GetText("Stage_Title"), order + 1)} {TranslateManager.GetText($"Difficulty.{difficulty}")}";
                    return targetKey;
                case AchievementTab.Hero:
                    if (kind == AchievementKind.SlimeClear)
                        return TranslateManager.GetText("Achievement_Slime");
                    AbilityData card = HeroCollectionContainer.GetHeroCard(targetKey);
                    return card != null ? card.title : targetKey;
                default:
                    return TranslateManager.GetText($"Minion.{targetKey}");
            }
        }
    }

    // 유저 기록으로 달성 여부 계산
    public bool IsAchieved()
    {
        UserDataManager user = UserDataManager.Instance;
        if (user == null)
            return false;
        switch (kind)
        {
            case AchievementKind.StageClear:
                return user.userStageManager.userStageData.userStages.Any(s => s.key == targetKey && s.isClear);
            case AchievementKind.StagePerfect:
                return user.userStageManager.userStageData.userStages.Any(s => s.key == targetKey && s.isPerfectClear);
            case AchievementKind.HeroMaxLevel:
                return user.userHeroManager.GetMaxLevelCount(targetKey) > 0;
            case AchievementKind.SlimeClear:
                return user.userHeroManager.SlimeClearCount > 0;
            case AchievementKind.MinionMaxMerge:
                return user.userMinionManager.GetMaxMergeCount(targetKey) > 0;
            case AchievementKind.MinionDoubleMaxMerge:
                return user.userMinionManager.GetDoubleMaxMergeCount(targetKey) > 0;
        }
        return false;
    }
}

[System.Serializable]
public class UserAchievementData
{
    public List<string> checkedIds = new List<string>(); // 확인한(칸을 누른) 업적 id = "{종류}:{대상 key}"
}

public class UpdateAchievementEvent
{
}
