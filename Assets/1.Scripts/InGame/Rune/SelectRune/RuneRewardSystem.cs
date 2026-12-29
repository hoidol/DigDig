using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// (2026-12-19 사용자, 최신) 룬 = 보급품 개념: wave 5·15·25·35(멀티 +45·55)가 끝나면 1개 (RUNE_WAVES, ItemSupplySystem.OnWavesCleared → AddWaveReward)
//   엘리트·보스를 잡아도 룬 없음 (용사 강화 "강적 보급품" 주사위 확률은 처치 때 그대로 = HeroUpgradeSystem.OnEliteBossKilled)
// (이전 2026-11-23) 룬 = 엘리트·보스 처치 보상
// 처치 → Slime.pendingRuneRewards +1 (처치 자리에 "다음 웨이브 룬!") → 다음 브레이크타임 시작에 룬 선택 창
// 창 = 룬 3장(RuneData.csv에 있는 룬 중 랜덤) → 하나 고르고 칸 선택 (빈 칸 = 새김 / 같은 룬 칸 = 레벨 +1). 반드시 골라야 닫힘
// 보상이 여러 개면 연속으로 열림. 고르는 동안 Next·레벨업 창은 기다림
public static class RuneRewardSystem
{
    public const int CHOICE_COUNT = 3;
    // 이 wave가 끝나면 룬 1개. (2026-12-29 사용자, 최신) 싱글 = 난이도 상관없이 5·15·25·35, wave 10·20·30·40은 미니언 장비 뽑기(MinionGearRewardSystem)
    //   / 멀티 = 5·15·25·35·45·55 (최대 6개)
    //   (이전 2026-12-28: 싱글 난이도별 보통 4개 · 어려움 5·10·15·25·30·35 · 헬 5·10·15·20·25·30·35·40)
    public static readonly int[] SINGLE_RUNE_WAVES = { 5, 15, 25, 35 };
    public static readonly int[] HARD_RUNE_WAVES = SINGLE_RUNE_WAVES;
    public static readonly int[] HELL_RUNE_WAVES = SINGLE_RUNE_WAVES;
    public static readonly int[] MULTI_RUNE_WAVES = { 5, 15, 25, 35, 45, 55 };
    public static int[] RUNE_WAVES => MultiGame.IsRuleActive ? MULTI_RUNE_WAVES : GetSingleRuneWaves(CurrentDifficulty);

    static DifficultyType CurrentDifficulty => GameManager.Instance != null && GameManager.Instance.stageData != null
        ? GameManager.Instance.stageData.difficulty
        : UserDataManager.difficultyType;

    public static int[] GetSingleRuneWaves(DifficultyType difficulty) => difficulty switch
    {
        DifficultyType.Hard => HARD_RUNE_WAVES,
        DifficultyType.Hell => HELL_RUNE_WAVES,
        _ => SINGLE_RUNE_WAVES,
    };

    // (2026-12-19 사용자) wave 끝 룬 보급 (싱글 = 브레이크 시작, 멀티 = 다음 wave 시작 → 바로 선택 창, 게임은 안 멈춤)
    public static void AddWaveReward()
    {
        Slime slime = Slime.Instance;
        if (slime == null)
            return;
        slime.pendingRuneRewards++;
        EffectManager.PlayPopText(slime.transform.position + Vector3.up * 1.2f, TranslateManager.GetText("PopText_RuneNow"), new Color(0.75f, 0.55f, 1f));
        TryOpen();
    }

    // (2026-12-29 사용자) 멀티 공용 시장에서 산 룬 = 정해진 1개 (고르기 없이 칸만 고름). 밀린 룬 보상 중 먼저 열림
    static readonly Queue<RuneData> fixedRunes = new Queue<RuneData>();
    public static bool IsFixedOpen { get; private set; }

    public static void AddFixedReward(RuneData rune)
    {
        Slime slime = Slime.Instance;
        if (slime == null || rune == null)
            return;
        fixedRunes.Enqueue(rune);
        slime.pendingRuneRewards++;
        TryOpen();
    }

    public static void ClearFixed()
    {
        fixedRunes.Clear();
        IsFixedOpen = false;
    }

    // (2026-12-20 사용자) 상자 연출(RewardIntroCanvas) 중도 "열림"으로 봄 → 보급품·레벨업 창·Next가 기다림
    public static bool IsOpen => RewardIntroCanvas.IsPlayingKind(RewardIntroCanvas.Kind.Rune)
        || (SelectRuneCanvas.Instance != null && SelectRuneCanvas.Instance.IsRuneRewardOpen);

    // 브레이크타임에 밀린 룬 보상이 있으면 창 열기 (MinionOfferSystem.OnBreakTimeStart, 보상 하나 끝날 때마다)
    // (2026-12-20 사용자) intro = 창 전에 상자 연출 (연속 보상의 두 번째부터는 바로 창)
    public static void TryOpen() => TryOpen(true);

    static void TryOpen(bool intro)
    {
        Slime slime = Slime.Instance;
        SelectRuneCanvas canvas = SelectRuneCanvas.Instance;
        if (slime == null || canvas == null || slime.pendingRuneRewards <= 0 || IsOpen || MinionGearRewardSystem.IsOpen)
            return;
        if (!MinionOfferSystem.CanUseOffersNow) // 싱글 = 브레이크타임, 멀티 = 게임 중 언제나
            return;
        if (InGame.LevelUpCanvas.IsBusy || RewardIntroCanvas.IsPlaying)
            return; // 레벨업 창(·코어 연출)이 끝나면 다시 시도 (LevelUpCanvas 닫힐 때)

        IsFixedOpen = fixedRunes.Count > 0;
        if (IsFixedOpen) // 시장 룬 = 상자 연출 없이 바로 그 룬 1장
        {
            canvas.OpenRuneReward(new List<RuneData> { fixedRunes.Peek() }, OnRewardDone, true);
            return;
        }
        List<RuneData> runes = PickChoices();
        if (runes.Count == 0)
        {
            slime.pendingRuneRewards = 0; // 고를 룬이 없음 (설정 비어 있음)
            RuneRewardChest.ClearAll();
            return;
        }
        RuneRewardChest.ConsumeOne(); // 필드의 상자 하나가 사라지고 창에 같은 상자
        // (2026-12-22 사용자) 멀티 = 상자 연출 없이 바로 선택 창 (창 안 상자 그림도 안 보임)
        bool multi = MultiGame.IsRuleActive;
        if (intro && !multi && RewardIntroCanvas.TryPlay(RewardIntroCanvas.Kind.Rune, TranslateManager.GetText("RuneReward_ChestTitle"), () => OpenAfterIntro(runes)))
            return;
        canvas.OpenRuneReward(runes, OnRewardDone, multi);
    }

    // 상자 연출이 끝난 순간 (그 사이 wave가 시작됐으면 다음 브레이크타임에 다시)
    static void OpenAfterIntro(List<RuneData> runes)
    {
        SelectRuneCanvas canvas = SelectRuneCanvas.Instance;
        if (canvas == null || Slime.Instance == null || Slime.Instance.pendingRuneRewards <= 0 || !MinionOfferSystem.CanUseOffersNow)
            return;
        canvas.OpenRuneReward(runes, OnRewardDone, true);
    }

    // 룬 후보 = RuneData.csv에 있는 룬 (RuneManager.GetSheetRunes, 2026-11-30). avoid = 가능하면 빼고 뽑을 룬 (광고 갱신)
    public static List<RuneData> PickChoices(ICollection<RuneData> avoid = null)
    {
        if (RuneManager.Instance == null)
            return new List<RuneData>();
        return RuneManager.Instance.GetSheetRunes()
            .OrderBy(d => avoid != null && avoid.Contains(d)).ThenBy(_ => Random.value).Take(CHOICE_COUNT).ToList();
    }

    static void OnRewardDone()
    {
        if (IsFixedOpen && fixedRunes.Count > 0)
            fixedRunes.Dequeue();
        IsFixedOpen = false;
        Slime slime = Slime.Instance;
        if (slime != null && slime.pendingRuneRewards > 0)
            slime.pendingRuneRewards--;
        if (slime != null && slime.pendingRuneRewards > 0)
        {
            TryOpen(false);
            return;
        }
        MinionGearRewardSystem.TryOpen(); // (2026-12-29) 룬 다음 = 미니언 장비 (열리면 레벨업·보급품은 장비 창이 닫힐 때)
        if (MinionGearRewardSystem.IsOpen)
            return;
        InGame.LevelUpCanvas.OpenPending(); // 룬을 고르는 동안 밀린 레벨업
        ItemSupplySystem.TryOpen(); // (2026-12-16) 아이템 보급 (레벨업 창이 열렸으면 그게 닫힐 때)
    }
}
