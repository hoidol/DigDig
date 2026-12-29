using System.Collections.Generic;
using System.Linq;
using Cysharp.Threading.Tasks;
using UnityEngine;

// (2026-12-29 사용자) 공용 시장 진행 (멀티 InGame, MultiInGameSession이 붙임 → 씬과 같이 사라짐). 규칙 = MultiMarket
//   - 내 wave 15·30·45가 시작되자마자 (GameManager.StartWave → OnWaveStarting): 게임 정지(timeScale 0) + 시장 창(MultiMarketPanel)
//   - 방장: 방 wave가 시장 wave가 되면 시장을 만듦 (살아 있는 인원 수만큼 물건, 체력 낮은 순 차례) → rooms/{id}/market/{wave}
//           봇(AI·가짜 서버 봇)은 차례가 오고 1~3초 뒤 랜덤, 시간이 지나도 안 고른 사람(끊김 등)은 대신 랜덤
//   - 나: 내 차례에 카드를 누르면 고름(트랜잭션, 먼저 누른 사람). 7초가 지나면 남은 것 중 랜덤 자동
//   - 모두 고르면(또는 물건이 다 떨어지면) 창을 닫고 게임 재개 → 고른 물건 받기 (MultiMarketRewards.Grant) → 밀린 룬·장비·레벨업 창
//   시장 동안 wave 보상 창은 안 열림 (MinionOfferSystem.CanUseOffersNow), 방 wave 60초는 시장이 끝난 뒤부터 (MultiMarket.WaveTimerBaseMs)
public class MultiMarketController : MonoBehaviour
{
    public static MultiMarketController Instance { get; private set; }
    public static bool IsOpen => Instance != null && Instance.activeWave > 0;

    int activeWave;            // 지금 열린 시장 wave (1부터, 0 = 없음)
    float openedRealtime;
    readonly HashSet<int> finishedWaves = new HashSet<int>();
    readonly HashSet<int> createRequested = new HashSet<int>();
    readonly Dictionary<string, float> pickCooldown = new Dictionary<string, float>(); // "wave/uid" → 다시 보낼 수 있는 실제 시각
    MultiMarketPanel panel;

    void Awake()
    {
        Instance = this;
        RuneRewardSystem.ClearFixed();
        MinionGearRewardSystem.ClearFixed();
    }

    void OnDestroy()
    {
        if (Instance != this)
            return;
        if (activeWave > 0 && Time.timeScale == 0f)
            Time.timeScale = MultiGame.IsActive ? MultiGame.MULTI_TIME_SCALE : 1f;
        Instance = null;
    }

    public static void OnWaveStarting(int waveIdx)
    {
        if (Instance != null)
            Instance.TryBegin(waveIdx + 1);
    }

    void TryBegin(int wave)
    {
        if (!MultiGame.IsRuleActive || !MultiMarket.IsMarketWave(wave) || finishedWaves.Contains(wave) || activeWave > 0)
            return;
        if (MultiInGameSession.Instance != null && MultiInGameSession.Instance.Ended)
            return;
        activeWave = wave;
        openedRealtime = Time.realtimeSinceStartup;
        Time.timeScale = 0f;
        panel = FindFirstObjectByType<MultiMarketPanel>(FindObjectsInactive.Include);
        if (panel != null)
            panel.Open(wave);
        else
            Debug.LogWarning("[MultiMarket] 시장 창(MultiMarketPanel) 없음 — 메뉴 Tools/Multi/Add Market UI · 창 없이 자동으로 고름");
        Debug.Log($"[MultiMarket] wave {wave} 시장 열림 → 게임 정지");
    }

    void Update()
    {
        if (!MultiGame.IsRuleActive || !MultiMatchManager.Exists)
            return;
        MultiMatchManager mm = MultiMatchManager.Instance;
        MultiRoomState room = mm.Room;
        long now = mm.ServerNowMs;
        if (room != null && mm.IsHost)
            HostWork(mm, room, now);
        if (activeWave <= 0)
            return;
        if (Time.timeScale != 0f)
            Time.timeScale = 0f; // 다른 창(레벨업 등)이 되돌려도 시장 동안은 정지
        MultiMarketState m = room?.GetMarket(activeWave);
        if (m == null)
        {
            if (panel != null)
                panel.ShowPreparing();
            if (Time.realtimeSinceStartup - openedRealtime > MultiMarket.CREATE_WAIT_MS / 1000f)
            {
                Debug.LogWarning($"[MultiMarket] wave {activeWave} 시장이 안 만들어짐 → 건너뜀");
                Finish(null);
            }
            return;
        }
        string me = mm.MyUid;
        int turn = m.CurrentTurn(out long turnStart);
        if (panel != null)
            panel.Show(m, room, me, turn, turnStart, now);
        if (turn < 0)
        {
            Finish(m);
            return;
        }
        if (m.CanPick(me))
        {
            // 시간이 지남 / 나 혼자 남은 1개 → 자동
            bool lastOne = m.FreeItems().Count == 1 && m.Members(turn).Count(u => !m.HasPicked(u)) == 1;
            if (now >= turnStart + MultiMarket.TURN_MS || lastOne)
                PickRandom(mm, m, me);
        }
    }

    // 내 카드 누름 (MultiMarketCard)
    public void TryPick(int itemIdx)
    {
        if (activeWave <= 0 || !MultiMatchManager.Exists)
            return;
        MultiMatchManager mm = MultiMatchManager.Instance;
        MultiMarketState m = mm.Room?.GetMarket(activeWave);
        string me = mm.MyUid;
        if (m == null || !m.CanPick(me))
            return;
        if (m.IsTaken(itemIdx))
        {
            ToastCanvas.Toast(TranslateManager.GetText("Market_Taken"));
            return;
        }
        SoundManager.Play(SFXType.Click);
        SendPick(mm, m, itemIdx, me, true);
    }

    void PickRandom(MultiMatchManager mm, MultiMarketState m, string uid)
    {
        List<int> free = m.FreeItems();
        if (free.Count == 0)
            return;
        SendPick(mm, m, free[Random.Range(0, free.Count)], uid, uid == mm.MyUid);
    }

    void SendPick(MultiMatchManager mm, MultiMarketState m, int itemIdx, string uid, bool mine)
    {
        string k = $"{m.wave}/{uid}";
        if (pickCooldown.TryGetValue(k, out float until) && Time.realtimeSinceStartup < until)
            return; // 보낸 응답을 기다리는 중
        pickCooldown[k] = Time.realtimeSinceStartup + 1f;
        SendPickAsync(mm, m.wave, itemIdx, uid, mine).Forget();
    }

    async UniTaskVoid SendPickAsync(MultiMatchManager mm, int wave, int itemIdx, string uid, bool mine)
    {
        if (mm.Backend == null || string.IsNullOrEmpty(MultiGame.RoomId))
            return;
        bool ok = await mm.Backend.PickMarketAsync(MultiGame.RoomId, wave, itemIdx, uid);
        if (this == null)
            return;
        if (!ok)
        {
            pickCooldown.Remove($"{wave}/{uid}"); // 실패 = 누가 먼저 가져감 → 바로 다시 고를 수 있게
            if (mine)
                ToastCanvas.Toast(TranslateManager.GetText("Market_Taken"));
        }
    }

    void Finish(MultiMarketState m)
    {
        int wave = activeWave;
        activeWave = 0;
        finishedWaves.Add(wave);
        Time.timeScale = MultiGame.MULTI_TIME_SCALE;
        if (panel != null)
            panel.Close();
        GameManager.Instance?.RestartMultiWaveFallbackTimer();
        string me = MultiMatchManager.Exists ? MultiMatchManager.Instance.MyUid : null;
        int idx = m != null ? m.PickOf(me) : -1;
        Debug.Log($"[MultiMarket] wave {wave} 시장 끝 → 게임 재개 (받은 물건 {(idx >= 0 && idx < m.items.Count ? m.items[idx].Encode() : "없음")})");
        if (idx >= 0 && idx < m.items.Count)
            MultiMarketRewards.Grant(m.items[idx]);
        // 시장 동안 밀린 창 (wave 시작 룬·장비 보상, 레벨업)
        RuneRewardSystem.TryOpen();
        MinionGearRewardSystem.TryOpen();
        InGame.LevelUpCanvas.OpenPending();
        ItemSupplySystem.TryOpen();
    }

    // ---- 방장
    void HostWork(MultiMatchManager mm, MultiRoomState room, long now)
    {
        if (room.fullAtMs <= 0 || mm.Backend == null)
            return;
        int wave = room.waveIdx + 1;
        if (!MultiMarket.IsMarketWave(wave))
            return;
        MultiMarketState m = room.GetMarket(wave);
        if (m == null)
        {
            if (!createRequested.Contains(wave) && now - room.CurrentWaveAtMs < MultiMarket.CREATE_WAIT_MS)
            {
                createRequested.Add(wave);
                CreateMarket(mm, room, wave, now);
            }
            return;
        }
        int turn = m.CurrentTurn(out long turnStart);
        if (turn < 0)
            return;
        foreach (string uid in m.Members(turn))
        {
            if (uid == mm.MyUid || m.HasPicked(uid))
                continue;
            MultiPlayerState p = room.Get(uid);
            bool bot = p == null || p.ai || mm.Backend is FakeMultiBackend;
            long botDelay = (long)(1000f * Mathf.Lerp(MultiMarket.BOT_PICK_MIN_SEC, MultiMarket.BOT_PICK_MAX_SEC, MultiGame.StableHash(uid + "/" + wave) % 1000 / 999f));
            bool due = bot ? now >= turnStart + botDelay : now >= turnStart + MultiMarket.TURN_MS + MultiMarket.HOST_AUTO_PICK_GRACE_MS;
            if (due)
                PickRandom(mm, m, uid);
        }
    }

    void CreateMarket(MultiMatchManager mm, MultiRoomState room, int wave, long now)
    {
        var rng = new System.Random();
        // 살아 있는 사람 (판이 끝나지 않음 + 접속 중, 봇은 접속 상관없음)
        List<MultiPlayerState> alive = room.players.Where(p => p != null && !p.ended && (p.ai || p.online || p.uid == mm.MyUid)).ToList();
        if (alive.Count == 0)
            return;
        int refMax = Mathf.Max(20, alive.Where(p => p.hpMax > 0).Select(p => p.hpMax).DefaultIfEmpty(0).Max());
        // 체력 = 사람은 실제 체력량, 봇(체력량 없음)은 랜덤 (사용자 확정: 봇도 체력 순으로 섞이되 체력은 랜덤)
        var hps = alive.Select(p => (p.uid, p.hpMax > 0 ? p.hpCur : rng.Next(1, refMax + 1))).ToList();
        Dictionary<string, int> order = MultiMarket.BuildOrder(hps);

        var minionPool = new List<string>();
        foreach (MultiPlayerState p in alive)
        {
            List<string> keys = MultiMarket.ParseDeck(p.deck);
            if (keys.Count == 0) // 봇·예전 앱 = 판의 미니언 종
                keys = MultiGame.ParseMinions(p.minions).Select(x => x.key).ToList();
            minionPool.AddRange(keys);
        }
        if (!string.IsNullOrEmpty(MultiCommonMinionFlow.CommonKey))
            minionPool.Add(MultiCommonMinionFlow.CommonKey);
        minionPool.AddRange(InGameDeck.Keys);
        if (MinionManager.Instance != null)
            minionPool = minionPool.Where(k => MinionManager.Instance.GetMinionData(k) != null).Distinct().ToList();
        List<string> runePool = RuneManager.Instance != null ? RuneManager.Instance.GetSheetRunes().Select(r => r.key).ToList() : new List<string>();
        List<string> gearPool = MinionGearDataTable.Instance != null
            ? MinionGearDataTable.Instance.gears.Where(g => g != null && g.effect != MinionGearEffect.None).Select(g => g.key).ToList()
            : new List<string>();

        List<MarketItem> items = MultiMarket.GenerateItems(alive.Count, MultiMarket.MarketIndex(wave), minionPool, runePool, gearPool, rng);
        Debug.Log($"[MultiMarket] 방장: wave {wave} 시장 만들기 ({alive.Count}명) 차례 {MultiMarket.FormatOrder(order)} 물건 {MultiMarket.FormatItems(items)}");
        mm.Backend.CreateMarketAsync(MultiGame.RoomId, wave, MultiMarket.FormatItems(items), MultiMarket.FormatOrder(order), now).Forget();
    }
}
