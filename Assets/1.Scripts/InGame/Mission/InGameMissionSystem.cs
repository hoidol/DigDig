using System;
using System.Collections.Generic;
using UnityEngine;

// (2026-11-23) 인게임 미션 진행. 한 판 동안 InGameMissionSetting의 미션을 모두 동시에 진행, 미션마다 한 번만 완료
// 보상 = 완료 후 처음 오는 브레이크타임 주사위 코인 (Slime.bonusDiceCoinNextBreak → MinionOfferSystem이 브레이크타임에 지급)
//  - wave 클리어 순간 완료(WaveEndEvent가 BreakTimeStartEvent보다 먼저) → 바로 그 브레이크타임
//  - 브레이크타임 중 배치로 완료 → 다음 브레이크타임
// 판정 시점: wave 시작 / wave 클리어 / 필드 상황은 0.2초(실제 시간)마다
public class InGameMissionSystem : MonoBehaviour
{
    public enum State { Progress, Complete, Failed }

    public class Entry
    {
        public Mission mission;
        public State state;
    }

    public static InGameMissionSystem Instance { get; private set; }
    public static event Action Changed; // 미션 상태가 바뀜 (UI 갱신)

    public readonly List<Entry> entries = new();
    public MissionContext Context => ctx;

    readonly MissionContext ctx = new();
    float pollTimer;
    const float POLL_INTERVAL = 0.2f;

    public static void Begin()
    {
        if (Instance != null)
            return;
        new GameObject(nameof(InGameMissionSystem)).AddComponent<InGameMissionSystem>();
    }

    void Awake()
    {
        Instance = this;
        foreach (Mission m in InGameMissionSetting.GetMissions())
            entries.Add(new Entry { mission = m, state = State.Progress });
        if (MultiGame.IsRuleActive) // (2026-12-13 사용자) 멀티 전용: 방에서 가장 먼저 엘리트·보스 처치 +1
        {
            entries.Add(new Entry { mission = new MultiFirstEliteKillMission { rewardDiceCoin = 1 }, state = State.Progress });
            GameEventBus.Subscribe<EnemyDeadEvent>(OnEnemyDead);
        }
        GameEventBus.Subscribe<WaveStartEvent>(OnWaveStart);
        GameEventBus.Subscribe<WaveEndEvent>(OnWaveEnd);
        GameEventBus.Subscribe<BreakTimeStartEvent>(OnBreakTimeStart);
        GameEventBus.Subscribe<MergedMinionEvent>(OnMerged);
        Changed?.Invoke();
    }

    void OnDestroy()
    {
        GameEventBus.Unsubscribe<WaveStartEvent>(OnWaveStart);
        GameEventBus.Unsubscribe<WaveEndEvent>(OnWaveEnd);
        GameEventBus.Unsubscribe<BreakTimeStartEvent>(OnBreakTimeStart);
        GameEventBus.Unsubscribe<MergedMinionEvent>(OnMerged);
        GameEventBus.Unsubscribe<EnemyDeadEvent>(OnEnemyDead);
        if (Instance == this)
            Instance = null;
    }

    void OnWaveStart(WaveStartEvent e)
    {
        CollectField();
        ctx.waveIdx = e.waveIdx;
        ctx.minionCountAtWaveStart = ctx.fieldMinions.Count;
        if (WaveFlow.IsContinuous)
            ctx.mergeCountThisBreak = 0; // (2026-12-13) 멀티: 브레이크타임 대신 wave마다 (2026-12-24 싱글 연속 진행도)
        Check();
        if (WaveFlow.IsContinuous)
            Changed?.Invoke();
    }

    // (2026-12-03) 한 브레이크타임 머지 수: 브레이크타임 시작마다 0, 브레이크타임 중 머지만 셈
    void OnBreakTimeStart(BreakTimeStartEvent e)
    {
        ctx.mergeCountThisBreak = 0;
        Changed?.Invoke();
    }

    void OnMerged(MergedMinionEvent e)
    {
        if (!MinionOfferSystem.CanUseOffersNow) // (2026-12-13) 멀티 = 한 wave 동안 머지 수 (wave 시작마다 0)
            return;
        ctx.mergeCountThisBreak++;
        Check();
        Changed?.Invoke(); // 진행도 글씨 갱신
    }

    #region (2026-12-13 사용자) 멀티: 방에서 가장 먼저 엘리트·보스 처치
    bool claiming;

    void OnEnemyDead(EnemyDeadEvent e)
    {
        Enemy enemy = e.enemy;
        if (enemy == null || enemy.CurHp > 0 || !(enemy is EliteEnemy || enemy is Boss)) // 처치만 (경로 끝 도착 제외)
            return;
        if (ctx.multiFirstElite != MissionContext.ClaimState.None || claiming || !MultiMatchManager.Exists || MultiMatchManager.Instance.Backend == null)
            return;
        ClaimFirstElite().Forget();
    }

    async Cysharp.Threading.Tasks.UniTaskVoid ClaimFirstElite()
    {
        claiming = true;
        bool mine = await MultiMatchManager.Instance.Backend.ClaimAsync(MultiGame.RoomId, MultiFirstEliteKillMission.CLAIM_KEY);
        claiming = false;
        if (this == null)
            return;
        if (ctx.multiFirstElite == MissionContext.ClaimState.None)
            ctx.multiFirstElite = mine ? MissionContext.ClaimState.Mine : MissionContext.ClaimState.Other;
        Check();
    }

    // 다른 유저가 먼저 차지했는지 (방 상태 claims)
    void SyncFirstEliteClaim()
    {
        if (!MultiGame.IsRuleActive || ctx.multiFirstElite != MissionContext.ClaimState.None || claiming)
            return;
        string owner = MultiGame.Room?.GetClaim(MultiFirstEliteKillMission.CLAIM_KEY);
        if (string.IsNullOrEmpty(owner))
            return;
        ctx.multiFirstElite = MultiMatchManager.Exists && owner == MultiMatchManager.Instance.MyUid
            ? MissionContext.ClaimState.Mine : MissionContext.ClaimState.Other;
    }
    #endregion

    void OnWaveEnd(WaveEndEvent e)
    {
        CollectField();
        ctx.isWaveCleared = e.waveIdx == ctx.waveIdx;
        Check();
        ctx.isWaveCleared = false;
    }

    void Update()
    {
        pollTimer += Time.unscaledDeltaTime;
        if (pollTimer < POLL_INTERVAL)
            return;
        pollTimer = 0;
        CollectField();
        SyncFirstEliteClaim();
        Check();
    }

    // 타일 위 미니언 (슬라임 제외)
    void CollectField()
    {
        ctx.fieldMinions.Clear();
        TileManager tileManager = TileManager.Instance;
        if (tileManager == null || tileManager.tiles == null)
            return;
        foreach (Tile tile in tileManager.tiles)
        {
            if (tile != null && tile.tileObject is Minion minion && minion != null && minion.gameObject.activeInHierarchy)
                ctx.fieldMinions.Add(new MissionContext.FieldMinion(minion.key, minion.mergeLevel));
        }
    }

    void Check()
    {
        bool changed = false;
        foreach (Entry entry in entries)
        {
            if (entry.state != State.Progress)
                continue;
            if (entry.mission.IsComplete(ctx))
            {
                entry.state = State.Complete;
                GiveReward(entry.mission);
                changed = true;
            }
            else if (entry.mission.IsFailed(ctx))
            {
                entry.state = State.Failed;
                changed = true;
            }
        }
        if (changed)
            Changed?.Invoke();
    }

    void GiveReward(Mission mission)
    {
        if (mission.rewardDiceCoin > 0 && Slime.Instance != null)
            Slime.Instance.AddRewardDiceCoin(mission.rewardDiceCoin); // (2026-11-25) 브레이크타임 중 완료면 즉시
        ToastCanvas.Toast(string.Format(TranslateManager.GetText("Mission_Complete"), mission.GetTitle(), mission.rewardDiceCoin));
        SoundManager.Play(SFXType.RewardGet);
    }
}
