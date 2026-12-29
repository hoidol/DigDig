using UnityEngine;

// (2026-12-22 사용자, 최신) 코어(보급품) = 슬라임 레벨업 Lv.3·5·8·11을 마치면 1개 (ItemManager.CORE_LEVELS, Slime.ConsumeLevelUp) → 레벨업 창이 닫히면 연출 + 코어 창
// (2026-12-19 사용자) 보급품: 보급 적 없이 wave 10·20·30·40이 끝나면 보급품 1개 (ItemManager.SUPPLY_WAVES)
//   + 룬도 보급 개념: wave 5·15·25·35·45가 끝나면 룬 1개 (RuneRewardSystem.RUNE_WAVES, 엘리트·보스 처치 보상 없음)
//   - 싱글 = 브레이크타임 시작(MinionOfferSystem.OnBreakTimeStart) · 멀티 = 다음 wave 시작(OnMultiWaveStart, 브레이크 없음)에 OnWavesCleared
//   - 창이 열리는 순서: 룬 보상 → 보급품 (레벨업 창이 열려 있으면 닫힌 뒤, 각 창이 닫힐 때 TryOpen)
//   - 보급품 창(CoreCanvas) = 3개 중 1개 무료 선택 → 고른 아이템 능력은 계속 쌓임 (칸·합성 없음, 같은 아이템이면 한 번 더)
//   - 멀티 = wave 중에 창이 뜸 (게임은 안 멈춤). 닫아도 포기 아님 → 다음 레벨업 창이 닫힐 때 다시 뜸 (2026-12-22 사용자, 다시 열기 버튼 삭제)
//   (이전 2026-12-16: wave 3·6·9… 마지막에 보급 적(EnemyType.Supply) 1기 → 처치 자리에 상자(LootDrop) → 보급. 보급 적·상자는 삭제, enum 값은 남김)
public static class ItemSupplySystem
{
    public static bool IsActive => Slime.Instance != null && Slime.Instance.itemSupply != null;

    static bool Contains(int[] waves, int wave) => System.Array.IndexOf(waves, wave) >= 0;

    // clearedFrom < 끝난 wave 번호(1부터) <= clearedTo 인 wave마다 보급품·룬 지급
    public static void OnWavesCleared(int clearedFrom, int clearedTo)
    {
        if (!IsActive)
            return;
        for (int w = Mathf.Max(1, clearedFrom + 1); w <= clearedTo; w++)
        {
            // (2026-12-22 사용자) 코어는 wave 끝이 아니라 레벨업 Lv.3·5·8·11 (Slime.ConsumeLevelUp)
            if (Contains(RuneRewardSystem.RUNE_WAVES, w))
                RuneRewardSystem.AddWaveReward();
            if (Contains(MinionGearRewardSystem.GEAR_WAVES, w)) // (2026-12-29 사용자) wave 10·20·30·40 = 미니언 장비 뽑기
                MinionGearRewardSystem.AddWaveReward();
        }
        MinionGearRewardSystem.TryOpen();
        TryOpen();
    }

    // 보급품 창을 지금 열 수 있는 때 (싱글 = 브레이크타임, 멀티 = 게임 중 언제나)
    public static bool CanUseNow => MinionOfferSystem.CanUseOffersNow;

    // 보급품 창을 지금 열 수 있는지 (CanUseNow + 룬 보상·레벨업 창 없음 + 보급품 창이 아직 안 열림)
    public static bool CanOpenWindow()
    {
        if (!CanUseNow)
            return false;
        if (RuneRewardSystem.IsOpen || MinionGearRewardSystem.IsOpen || InGame.LevelUpCanvas.IsBusy || RewardIntroCanvas.IsPlaying)
            return false;
        if (Slime.Instance == null || Slime.Instance.pendingRuneRewards > 0)
            return false;
        return CoreCanvas.Instance == null || !CoreCanvas.Instance.gameObject.activeSelf;
    }

    // 고를 보급품이 있고 다른 창(룬 보상·레벨업)이 없을 때 보급품 창 열기
    public static void TryOpen()
    {
        ItemSupply supply = Slime.Instance != null ? Slime.Instance.itemSupply : null;
        CoreCanvas canvas = CoreCanvas.Instance;
        if (supply == null || !supply.HasSupply || canvas == null)
            return;
        if (!CanOpenWindow())
            return;
        OpenWithIntro();
    }

    // (2026-12-20 사용자) 코어 창이 열릴 때마다 코어 연출(RewardIntroCanvas) → 창. 고를 보급이 없거나 연출이 없으면(씬에 없음·테스트) 바로 창
    //   부르는 곳 = TryOpen · 하단 코어 버튼(CoreOpenButton) · (멀티 다시 열기 버튼 CoreReopenButton은 2026-12-22 씬에서 삭제)
    public static void OpenWithIntro()
    {
        CoreCanvas canvas = CoreCanvas.Instance;
        if (canvas == null || canvas.gameObject.activeSelf || RewardIntroCanvas.IsPlaying)
            return;
        ItemSupply supply = Slime.Instance != null ? Slime.Instance.itemSupply : null;
        int wave = supply != null && supply.HasSupply ? supply.CurrentSupplyWave : 0;
        if (wave > 0 && !MultiGame.IsRuleActive) // (2026-12-22 사용자) 멀티 = 연출 없이 바로 코어 창
        {
            string label = string.Format(TranslateManager.GetText(HeroCoreManager.StageTitleKey(wave)), wave);
            if (RewardIntroCanvas.TryPlay(RewardIntroCanvas.Kind.Core, label, () =>
                {
                    if (CoreCanvas.Instance != null && CanUseNow)
                        CoreCanvas.Instance.OpenCanvas();
                }))
                return;
        }
        canvas.OpenCanvas();
    }
}
