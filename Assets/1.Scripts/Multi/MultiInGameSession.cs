using System.Collections;
using System.Linq;
using Cysharp.Threading.Tasks;
using UnityEngine;

// (2026-11-27) 멀티 판 진행 중 (멀티 InGame에 MultiMatchManager가 만듦, 씬과 같이 사라짐)
// - 내 판 상황 올리기: 브레이크타임 시작(다음 프레임, 카드 지급 후)·wave 시작 때 wave·슬라임 레벨·용사·미니언·판 배치
//   (2026-12-13) 멀티 진행 방식(브레이크타임 없음) = wave 시작 + STATUS_INTERVAL초마다 바뀐 게 있으면
// - 웨이브 50 보스 처치(= 클리어) → 도착 기록(서버 시각) + 가장 먼저면 우승 → 전적 우승·클리어
// - 내 판이 끝남(클리어 또는 사망 — 멀티는 부활 없음) → 종료 기록 + 판수 → 멀티 결과 창 (ResultCanvas 대신, 싱글 보상 없음)
public class MultiInGameSession : MonoBehaviour
{
    public static MultiInGameSession Instance { get; private set; }

    public bool Ended { get; private set; }
    public bool Reached { get; private set; }
    public bool IsChampion { get; private set; }

    void Awake() => Instance = this;

    void OnEnable()
    {
        GameEventBus.Subscribe<BreakTimeStartEvent>(OnBreakTimeStart);
        GameEventBus.Subscribe<WaveStartEvent>(OnWaveStart);
        GameEventBus.Subscribe<HeroSkillUsedEvent>(OnHeroSkillUsed);
    }

    void OnDisable()
    {
        GameEventBus.Unsubscribe<BreakTimeStartEvent>(OnBreakTimeStart);
        GameEventBus.Unsubscribe<WaveStartEvent>(OnWaveStart);
        GameEventBus.Unsubscribe<HeroSkillUsedEvent>(OnHeroSkillUsed);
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
        MultiStatus status = BuildStatus();
        lastSentKey = StatusKey(status);
        statusTimer = 0f;
        MultiMatchManager.Instance.UpdateStatus(status);
    }

    // (2026-12-13 사용자) 멀티 = 브레이크타임 없이 wave 중에도 카드를 놓으므로 STATUS_INTERVAL초(실제 시간)마다 바뀐 게 있으면 올림
    public const float STATUS_INTERVAL = 4f;
    float statusTimer;
    string lastSentKey;

    static string StatusKey(MultiStatus s) => $"{s.wave}|{s.slimeLv}|{s.heroKey}|{s.minions}|{s.board}";

    // (2026-12-17 사용자) 내 슬라임 체력 % → 바뀌었으면 HP_INTERVAL(실제 시간)마다 올림 (판 상황과 따로, 작은 값 하나만 씀)
    float hpTimer;
    int lastSentHp = 100;

    void UpdateHp()
    {
        if (!MultiGame.IsActive || Ended || !MultiMatchManager.Exists || GameManager.Instance == null || !GameManager.Instance.IsGameStarted)
            return;
        hpTimer += Time.unscaledDeltaTime;
        if (hpTimer < MultiGame.HP_INTERVAL)
            return;
        hpTimer = 0f;
        Slime slime = Slime.Instance;
        if (slime == null || slime.MaxHp <= 0f)
            return;
        int hp = MultiGame.ToHpPercent(slime.CurHp / slime.MaxHp);
        if (hp == lastSentHp)
            return;
        lastSentHp = hp;
        MultiMatchManager.Instance.UpdateHp(hp);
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
        MultiStatus status = BuildStatus();
        string key = StatusKey(status);
        if (key == lastSentKey || !MultiMatchManager.Exists)
            return;
        lastSentKey = key;
        MultiMatchManager.Instance.UpdateStatus(status);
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
            status.board = JsonUtility.ToJson(board);
        }
        return status;
    }

    // ---- 판 끝 (ResultCanvas.OpenCanvas가 멀티면 대신 부름)
    public void OnLocalGameEnded(bool cleared)
    {
        if (Ended)
            return;
        Ended = true;
        if (!cleared && lastSentHp != 0 && MultiMatchManager.Exists) // (2026-12-17) 탈락 = 체력 0 (1초 확인 전에 끝나도)
        {
            lastSentHp = 0;
            MultiMatchManager.Instance.UpdateHp(0);
        }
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
