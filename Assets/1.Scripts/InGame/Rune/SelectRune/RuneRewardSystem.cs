using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// (2026-11-23) 룬 = 엘리트·보스 처치 보상
// 처치 → Slime.pendingRuneRewards +1 (처치 자리에 "다음 웨이브 룬!") → 다음 브레이크타임 시작에 룬 선택 창
// 창 = 룬 3장(RuneData.csv에 있는 룬 중 랜덤) → 하나 고르고 칸 선택 (빈 칸 = 새김 / 같은 룬 칸 = 레벨 +1). 반드시 골라야 닫힘
// 보상이 여러 개면 연속으로 열림. 고르는 동안 Next·레벨업 창은 기다림
public static class RuneRewardSystem
{
    public const int CHOICE_COUNT = 3;

    public static void AddReward(Vector3 pos)
    {
        Slime slime = Slime.Instance;
        if (slime == null)
            return;
        slime.pendingRuneRewards++;
        RuneRewardChest.Spawn(pos); // 처치 자리에 보상 상자 (창에도 같은 상자가 보임)
        HeroUpgradeSystem.OnEliteBossKilled(pos); // (2026-11-24) 용사 강화: 확률로 다음 브레이크타임 주사위 코인 +1
        // (2026-12-13 사용자) 멀티 = 브레이크타임이 없어서 바로 룬 선택 (게임은 멈추지 않음)
        bool now = MultiGame.IsRuleActive;
        EffectManager.PlayPopText(pos, TranslateManager.GetText(now ? "PopText_RuneNow" : "PopText_NextWaveRune"), new Color(0.75f, 0.55f, 1f));
        if (now)
            TryOpen();
    }

    public static bool IsOpen => SelectRuneCanvas.Instance != null && SelectRuneCanvas.Instance.IsRuneRewardOpen;

    // 브레이크타임에 밀린 룬 보상이 있으면 창 열기 (MinionOfferSystem.OnBreakTimeStart, 보상 하나 끝날 때마다)
    public static void TryOpen()
    {
        Slime slime = Slime.Instance;
        SelectRuneCanvas canvas = SelectRuneCanvas.Instance;
        if (slime == null || canvas == null || slime.pendingRuneRewards <= 0 || IsOpen)
            return;
        if (!MinionOfferSystem.CanUseOffersNow) // 싱글 = 브레이크타임, 멀티 = 게임 중 언제나
            return;
        if (InGame.LevelUpCanvas.IsBusy)
            return; // 레벨업 창이 끝나면 다시 시도 (LevelUpCanvas 닫힐 때)

        List<RuneData> runes = PickChoices();
        if (runes.Count == 0)
        {
            slime.pendingRuneRewards = 0; // 고를 룬이 없음 (설정 비어 있음)
            RuneRewardChest.ClearAll();
            return;
        }
        RuneRewardChest.ConsumeOne(); // 필드의 상자 하나가 사라지고 창에 같은 상자
        canvas.OpenRuneReward(runes, OnRewardDone);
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
        Slime slime = Slime.Instance;
        if (slime != null && slime.pendingRuneRewards > 0)
            slime.pendingRuneRewards--;
        if (slime != null && slime.pendingRuneRewards > 0)
        {
            TryOpen();
            return;
        }
        InGame.LevelUpCanvas.OpenPending(); // 룬을 고르는 동안 밀린 레벨업
        ItemSupplySystem.TryOpen(); // (2026-12-16) 아이템 보급 (레벨업 창이 열렸으면 그게 닫힐 때)
    }
}
