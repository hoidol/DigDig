using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// (2026-12-29 사용자) 미니언 장비 뽑기: wave 10·20·30·40(멀티 +50)이 끝나면 1개 (룬 = 5·15·25·35)
//   창 = 장비 3장 중 1장 → 필드 미니언을 눌러 장착 (반드시 골라야 닫힘, 게임은 안 멈춤)
//   창 순서 = 룬 보상 → 장비 → 레벨업 → 보급품 (앞 창이 닫힐 때 다음 창 TryOpen)
//   카드 뽑기 = 필드 미니언과 잘 맞는(공명) 장비가 더 잘 나옴 (MATCH_WEIGHT배), 탄 쏘는 미니언이 없으면 갈래탄은 덜 나옴
//   필드에 미니언이 없으면 창을 안 열고 다음 브레이크타임에 다시
public static class MinionGearRewardSystem
{
    public const int CHOICE_COUNT = 3;
    public static readonly int[] SINGLE_GEAR_WAVES = { 10, 20, 30, 40 };
    public static readonly int[] MULTI_GEAR_WAVES = { 10, 20, 30, 40, 50 };
    public static int[] GEAR_WAVES => MultiGame.IsRuleActive ? MULTI_GEAR_WAVES : SINGLE_GEAR_WAVES;

    public const float MATCH_WEIGHT = 4f;   // 필드 미니언 중 잘 맞는 미니언이 있는 장비
    public const float USELESS_WEIGHT = 0.2f; // 효과가 거의 없는 장비 (탄 쏘는 미니언이 없는데 갈래탄)

    public static bool IsOpen => MinionGearCanvas.Instance != null && MinionGearCanvas.Instance.IsRewardOpen;

    // (2026-12-29 사용자) 멀티 공용 시장에서 산 장비 = 정해진 1개 (카드 1장 → 미니언 고르기, 다시 뽑기 없음). 밀린 장비 보상 중 먼저
    static readonly Queue<MinionGearData> fixedGears = new Queue<MinionGearData>();
    static bool fixedOpen;

    public static void AddFixedReward(MinionGearData gear)
    {
        Slime slime = Slime.Instance;
        if (slime == null || gear == null)
            return;
        fixedGears.Enqueue(gear);
        slime.pendingGearRewards++;
        TryOpen();
    }

    public static void ClearFixed()
    {
        fixedGears.Clear();
        fixedOpen = false;
    }

    // wave 끝 장비 보급 (싱글 = 브레이크 시작, 멀티 = 다음 wave 시작 → 바로 창)
    public static void AddWaveReward()
    {
        Slime slime = Slime.Instance;
        if (slime == null)
            return;
        slime.pendingGearRewards++;
        EffectManager.PlayPopText(slime.transform.position + Vector3.up * 1.2f, TranslateManager.GetText("PopText_GearNow"), new Color(1f, 0.7f, 0.3f));
        TryOpen();
    }

    // 지금 창을 열 수 있으면 열기 (브레이크타임 시작 · 룬 창·레벨업 창이 닫힐 때)
    public static void TryOpen()
    {
        Slime slime = Slime.Instance;
        MinionGearCanvas canvas = MinionGearCanvas.Instance;
        if (slime == null || slime.pendingGearRewards <= 0 || IsOpen)
            return;
        if (canvas == null)
        {
            Debug.LogWarning("[MinionGearRewardSystem] 씬에 MinionGearCanvas 없음 → 메뉴 Tools/InGame/Add MinionGearCanvas To Scene");
            return;
        }
        if (!MinionOfferSystem.CanUseOffersNow) // 싱글 = 브레이크타임, 멀티 = 게임 중 언제나
            return;
        if (slime.pendingRuneRewards > 0 || RuneRewardSystem.IsOpen || InGame.LevelUpCanvas.IsBusy || RewardIntroCanvas.IsPlaying)
            return; // 앞 창이 끝나면 다시 시도
        if (FieldMinions().Count == 0)
            return; // 장착할 미니언이 없음 → 다음 브레이크타임에
        fixedOpen = fixedGears.Count > 0;
        if (fixedOpen)
        {
            canvas.OpenReward(new List<MinionGearData> { fixedGears.Peek() }, OnRewardDone, 0);
            return;
        }
        List<MinionGearData> gears = PickChoices();
        if (gears.Count == 0)
        {
            slime.pendingGearRewards = 0; // 장비 데이터 없음
            return;
        }
        canvas.OpenReward(gears, OnRewardDone);
    }

    // 필드 미니언 (칸 위에 있는 것만)
    public static List<Minion> FieldMinions()
    {
        var list = new List<Minion>();
        if (Slime.Instance == null || Slime.Instance.minionInventory == null)
            return list;
        foreach (Minion m in Slime.Instance.minionInventory.curMinions)
            if (m != null && m.isActiveAndEnabled && TileManager.Instance != null && TileManager.Instance.GetTile(m) != null)
                list.Add(m);
        return list;
    }

    // 필드 미니언 중 이 장비와 잘 맞는 종 (종마다 하나)
    public static List<MinionData> ResonantMinionData(MinionGearData gear)
    {
        var list = new List<MinionData>();
        foreach (Minion m in FieldMinions())
            if (m.minionData != null && !list.Contains(m.minionData) && MinionGearSystem.IsResonant(m, gear))
                list.Add(m.minionData);
        return list;
    }

    // 장비 3장 (가중치 뽑기, 겹치지 않음). avoid = 가능하면 빼고 (다시 뽑기)
    public static List<MinionGearData> PickChoices(ICollection<MinionGearData> avoid = null)
    {
        var result = new List<MinionGearData>();
        MinionGearDataTable table = MinionGearDataTable.Instance;
        if (table == null)
            return result;
        List<Minion> field = FieldMinions();
        bool hasShooter = field.Any(m => m.minionData != null && (m.minionData.tags & MinionTag.Shooter) != 0);
        var pool = new List<(MinionGearData gear, float w)>();
        foreach (MinionGearData g in table.gears)
        {
            if (g == null || g.effect == MinionGearEffect.None)
                continue;
            float w = 1f;
            if (field.Any(m => MinionGearSystem.IsResonant(m, g)))
                w *= MATCH_WEIGHT;
            if (g.effect == MinionGearEffect.SplitShot && !hasShooter)
                w *= USELESS_WEIGHT;
            if (avoid != null && avoid.Contains(g))
                w *= 0.05f;
            pool.Add((g, w));
        }
        for (int i = 0; i < CHOICE_COUNT && pool.Count > 0; i++)
        {
            float total = pool.Sum(p => p.w);
            float r = Random.Range(0f, total);
            int pick = pool.Count - 1;
            for (int j = 0; j < pool.Count; j++)
            {
                r -= pool[j].w;
                if (r <= 0f) { pick = j; break; }
            }
            result.Add(pool[pick].gear);
            pool.RemoveAt(pick);
        }
        return result;
    }

    static void OnRewardDone()
    {
        if (fixedOpen && fixedGears.Count > 0)
            fixedGears.Dequeue();
        fixedOpen = false;
        Slime slime = Slime.Instance;
        if (slime != null && slime.pendingGearRewards > 0)
            slime.pendingGearRewards--;
        if (slime != null && slime.pendingGearRewards > 0)
        {
            TryOpen();
            if (IsOpen)
                return;
        }
        InGame.LevelUpCanvas.OpenPending(); // 장비를 고르는 동안 밀린 레벨업
        ItemSupplySystem.TryOpen();
    }
}
