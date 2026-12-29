using System.Collections;
using System.Linq;
using Cysharp.Threading.Tasks;
using UnityEngine;

// (2026-11-27) 멀티 판 진행 중 (멀티 InGame에 MultiMatchManager가 만듦, 씬과 같이 사라짐)
// - 내 판 상황 올리기: 브레이크타임 시작(다음 프레임, 카드 지급 후)·wave 시작 때 wave·슬라임 레벨·용사·미니언·판 배치
//   (2026-12-13) 멀티 진행 방식(브레이크타임 없음) = wave 시작 + STATUS_INTERVAL초마다 바뀐 게 있으면
//   (2026-12-20 사용자) 바뀐 칸만 올림 · 체력 = 체력량(현재·최대)이 바뀔 때만
// - 웨이브 50 보스 처치(= 클리어) → 도착 기록(서버 시각) + 가장 먼저면 우승 → 전적 우승·클리어
// - 내 판이 끝남(클리어 또는 사망 — 멀티는 부활 없음) → 종료 기록 + 판수 → 멀티 결과 창 (ResultCanvas 대신, 싱글 보상 없음)
public class MultiInGameSession : MonoBehaviour
{
    public static MultiInGameSession Instance { get; private set; }

    public bool Ended { get; private set; }
    public bool Reached { get; private set; }
    public bool IsChampion { get; private set; }

    void Awake()
    {
        Instance = this;
        gameObject.AddComponent<MultiMarketController>(); // (2026-12-29 사용자) 공용 시장
    }

    void OnEnable()
    {
        GameEventBus.Subscribe<BreakTimeStartEvent>(OnBreakTimeStart);
        GameEventBus.Subscribe<WaveStartEvent>(OnWaveStart);
        GameEventBus.Subscribe<HeroSkillUsedEvent>(OnHeroSkillUsed);
        GameEventBus.Subscribe<SlimeHpChangedEvent>(OnSlimeHpChanged);
    }

    void OnDisable()
    {
        GameEventBus.Unsubscribe<BreakTimeStartEvent>(OnBreakTimeStart);
        GameEventBus.Unsubscribe<WaveStartEvent>(OnWaveStart);
        GameEventBus.Unsubscribe<HeroSkillUsedEvent>(OnHeroSkillUsed);
        GameEventBus.Unsubscribe<SlimeHpChangedEvent>(OnSlimeHpChanged);
        if (Instance == this)
            Instance = null;
    }

    void OnBreakTimeStart(BreakTimeStartEvent e) => StartCoroutine(SendNextFrame());
    void OnWaveStart(WaveStartEvent e) => SendStatus();

    // (2026-12-02) 용사 스킬 사용 → 서버 lastSkill (번호가 바뀌면 보기 화면이 그 자리에 연출)
    int skillSeq;
    void OnHeroSkillUsed(HeroSkillUsedEvent e)
    {
        if (!MultiGame.IsActive || Ended || !MultiMatchManager.Exists)
            return;
        MultiMatchManager.Instance.UpdateSkill(MultiGame.FormatSkill(++skillSeq, PlayRecorder.MakeSkillUse(e)));
    }

    IEnumerator SendNextFrame()
    {
        yield return null;
        SendStatus();
    }

    public void SendStatus()
    {
        if (!MultiGame.IsActive || Ended || !MultiMatchManager.Exists)
            return;
        statusTimer = 0f;
        Send(BuildStatus());
    }

    // (2026-12-13 사용자) 멀티 = 브레이크타임 없이 wave 중에도 카드를 놓으므로 STATUS_INTERVAL초(실제 시간)마다 바뀐 게 있으면 올림
    public const float STATUS_INTERVAL = 4f;
    float statusTimer;
    MultiStatus lastSent; // (2026-12-20 사용자) 지난번에 올린 값 → 바뀐 칸만 올림 (통신량 줄이기)

    void Send(MultiStatus status)
    {
        if (lastSent != null && status.Diff(lastSent).Count == 0)
            return;
        MultiMatchManager.Instance.UpdateStatus(status, lastSent);
        lastSent = status.Clone();
    }

    // (2026-12-20 사용자) 내 슬라임 체력량(현재·최대, 정수) → 바뀔 때만 올림 (예전: 1초마다 확인해 5% 단위)
    //   한 순간에 여러 번 바뀌면 HP_MIN_INTERVAL(실제 시간)로 묶어 마지막 값만, 바뀐 칸(현재/최대)만. 0(탈락)은 바로
    int sentHpCur = -1, sentHpMax = -1;
    bool hpDirty = true; // 판 시작 때 한 번 올림
    float hpCooldown;

    void OnSlimeHpChanged(SlimeHpChangedEvent e) => hpDirty = true;

    void UpdateHp()
    {
        if (hpCooldown > 0f)
            hpCooldown -= Time.unscaledDeltaTime;
        if (!hpDirty || !MultiGame.IsActive || Ended || !MultiMatchManager.Exists || GameManager.Instance == null || !GameManager.Instance.IsGameStarted)
            return;
        Slime slime = Slime.Instance;
        if (slime == null)
            return;
        int cur = Mathf.Max(0, Mathf.CeilToInt(slime.CurHp));
        int max = Mathf.Max(0, Mathf.RoundToInt(slime.MaxHp));
        if (cur == sentHpCur && max == sentHpMax)
        {
            hpDirty = false;
            return;
        }
        if (hpCooldown > 0f && cur > 0)
            return;
        SendHp(cur, max);
    }

    void SendHp(int cur, int max)
    {
        hpDirty = false;
        hpCooldown = MultiGame.HP_MIN_INTERVAL;
        int? c = cur != sentHpCur ? cur : (int?)null;
        int? m = max != sentHpMax ? max : (int?)null;
        sentHpCur = cur;
        sentHpMax = max;
        MultiMatchManager.Instance.UpdateHpValue(c, m);
    }

    void Update()
    {
        UpdateHp();
        if (!MultiGame.IsRuleActive || Ended || GameManager.Instance == null || !GameManager.Instance.IsGameStarted)
            return;
        statusTimer += Time.unscaledDeltaTime;
        if (statusTimer < STATUS_INTERVAL)
            return;
        statusTimer = 0f;
        if (MultiMatchManager.Exists)
            Send(BuildStatus());
    }

    // ---- 내 판 상황
    public static MultiStatus BuildStatus()
    {
        GameManager gm = GameManager.Instance;
        Slime slime = Slime.Instance;
        TileManager tm = TileManager.Instance;
        var status = new MultiStatus();
        if (gm != null)
        {
            status.wave = (gm.isBreakTime ? gm.breakTimeNextWaveIdx : gm.waveIdx) + 1;
            status.breakTime = gm.isBreakTime; // (2026-12-02) 보기 화면: false면 그 wave 적이 나옴
        }
        if (slime != null)
        {
            status.slimeLv = slime.lv;
            HeroSlimeAbility hero = slime.abilityInventory != null ? slime.abilityInventory.Get<HeroSlimeAbility>() : null;
            status.heroKey = hero != null ? hero.HeroDataKey : "";
        }
        if (tm != null)
        {
            var board = new MultiBoard();
            var minions = new System.Collections.Generic.List<(string, int)>();
            foreach (Tile t in tm.tiles)
            {
                if (t == null)
                    continue;
                var cell = new MultiBoard.Cell { x = t.index.x, y = t.index.y, blocked = t.isBlocked };
                bool any = t.isBlocked;
                if (t.tileObject is Minion m)
                {
                    cell.minion = m.key;
                    cell.lv = m.mergeLevel + 1;
                    cell.evolved = m.isEvolved;
                    minions.Add((m.key, m.mergeLevel + 1));
                    any = true;
                }
                else if (t.tileObject is Slime)
                {
                    cell.slime = true;
                    any = true;
                }
                if (t.tileRune is TileRune rune)
                {
                    cell.rune = rune.key;
                    cell.runeLv = rune.upgradeLevel;
                    any = true;
                }
                if (any)
                    board.cells.Add(cell);
            }
            status.minions = MultiGame.FormatMinions(minions);
            status.board = board.ToText(); // (2026-12-20) 짧은 형식 (JSON 대비 약 1/5)
        }
        return status;
    }

    // ---- 판 끝 (ResultCanvas.OpenCanvas가 멀티면 대신 부름)
    public void OnLocalGameEnded(bool cleared)
    {
        if (Ended)
            return;
        Ended = true;
        if (!cleared && sentHpCur != 0 && MultiMatchManager.Exists) // (2026-12-17) 탈락 = 체력 0 (묶어 보내기 전에 끝나도)
            SendHp(0, Slime.Instance != null ? Mathf.Max(0, Mathf.RoundToInt(Slime.Instance.MaxHp)) : sentHpMax);
        PlayRecorder.Finish(cleared); // (2026-11-27) 플레이 기록: 로컬 백업 → 서버
        FinishAsync(cleared).Forget();
    }

    async UniTaskVoid FinishAsync(bool cleared)
    {
        MultiMatchManager mm = MultiMatchManager.Instance;
        if (cleared)
        {
            Reached = true;
            IsChampion = await mm.ReportReach();
        }
        await mm.ReportEnd();
        UserDataManager.Instance.AddMultiRecord(IsChampion, Reached);
        MultiResultPanel panel = FindFirstObjectByType<MultiResultPanel>(FindObjectsInactive.Include);
        if (panel != null)
            panel.Show(this);
        else
        {
            Debug.LogWarning("[Multi] MultiResultPanel 없음 — 메뉴 Tools/Multi/Create MultiGameUI Scene · 로비로");
            mm.ExitMultiGame();
        }
    }
}
