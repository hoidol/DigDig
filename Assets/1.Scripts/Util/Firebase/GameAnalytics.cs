using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

// (2026-12-21 사용자) Firebase Analytics 게임 로그 모음. 각 기능 코드는 여기 함수를 한 줄씩 부르기만 한다.
// 알고 싶은 것 → 이벤트
//  1. 어디서 그만두나      tutorial_begin / tutorial_step / tutorial_complete, stage_start, stage_end(result=quit)
//  2. 어디가 어렵나         stage_fail(wave), wave_reach(5 wave마다, 싱글·멀티 구분 mode, elite_miss = 그 5 wave 동안 놓친 엘리트)
//     부활은 어디서 쓰나    revive_choice(choice = revive/ad_fail/giveup + 죽은 상황: wave·보스·엘리트·최고 기록과의 차이)
//  3. 무엇이 세고 안 쓰이나 stage_end(deck = 장착 미니언, dmg = 피해 비중 %)
//  4. 어떤 용사를 고르나    hero_pick(hero, offered = 제시된 후보)
//  5. 무엇을 결제하나       iap_click → iap_success / iap_fail
//  6. 어떤 광고를 보나      ad_show(ad_place, ad_type, success)
//  7. 광고 뒤 이탈          ad_leave(광고 끝난 뒤 60초 안에 앱을 내림·판을 나감) ÷ ad_show(success=1)
//  8. 멀티 대기             multi_join → multi_matched(wait_sec) / multi_cancel(wait_sec) / multi_wait_leave
//  9. 싱글·멀티 중 무엇을 많이 하나  single_start / multi_start (이벤트 이름부터 갈라서 콘솔 이벤트 목록에서 바로 횟수 비교)
//     + 유저 속성 single_played·multi_played(누적 판 수) · stage_end mode·play_sec(모드별 플레이 시간)
// 공통: mode(single/multi)·data_ver(서버 게임 수치 버전)를 판 관련 이벤트에 넣음 → 수치를 바꾸기 전과 후를 비교할 수 있게
public static class GameAnalytics
{
    public const int WAVE_REACH_INTERVAL = 5;
    public const float AD_LEAVE_WINDOW_SEC = 60f;

    const string GAMES_PLAYED_KEY = "Analytics_GamesPlayed";
    const string MAX_WAVE_KEY = "Analytics_MaxWave";

    static string Mode => MultiGame.IsActive ? "multi" : "single";
    // (2026-12-29) 판 이벤트는 판 시작 때 정한 모드로 (멀티를 나가면 MultiGame.Reset이 씬을 떠나기 전에 불려 stage_end가 single로 찍히던 문제)
    static string stageMode = "single";
    static string StageMode => stageOpen ? stageMode : Mode;

    const string SINGLE_PLAYED_KEY = "Analytics_SinglePlayed";
    const string MULTI_PLAYED_KEY = "Analytics_MultiPlayed";
    static string DataVer => RemoteGameData.ActiveVersion ?? "";
    static string Scene => SceneManager.GetActiveScene().name;

    #region 판 진행
    static bool stageOpen;      // stage_start를 보냈고 아직 stage_end 전
    static bool stageDead;      // 마지막 EndGame이 사망 (부활하면 false)
    static bool stageCleared;
    static int reviveCount;
    static int failCount;
    static int eliteMissSinceReach;                     // 마지막 wave_reach 뒤 놓친 엘리트
    static readonly List<int> eliteMissWaves = new();   // 엘리트를 놓친 wave 번호 (stage_end)
    static int bestWaveAtStart;                         // 이 판 시작 전 싱글 최고 wave (부활 판단: 기록 근처에서 부활하나)
    static double deathAt = -1;                         // 사망 시각 → 부활 선택까지 걸린 시간
    static (int wave, string waveType, bool boss, int elite, int enemies) death;

    // 판 정보는 살아 있을 때 받아 둠 (판을 떠날 때 = GameManager.OnDestroy엔 슬라임이 먼저 사라졌을 수 있음)
    static string StageKey = "";
    static string Difficulty = "";
    static int WaveNum;
    static string HeroKey = "none";
    static int HeroLevel;

    static void Capture()
    {
        GameManager gm = GameManager.Instance;
        if (gm != null)
        {
            WaveNum = gm.waveIdx + 1;
            if (gm.stageData != null)
            {
                StageKey = gm.stageData.key;
                Difficulty = gm.stageData.difficulty.ToString();
            }
        }
        Slime slime = Slime.Instance;
        if (slime != null && slime.abilityInventory != null)
        {
            HeroSlimeAbility hero = slime.abilityInventory.Get<HeroSlimeAbility>();
            HeroKey = hero != null && hero.data != null ? hero.data.key : "none"; // hero_pick과 같은 key
            HeroLevel = hero != null ? hero.level : 0;
        }
    }

    static int HpPct => Slime.Instance != null && Slime.Instance.MaxHp > 0 ? Mathf.RoundToInt(Slime.Instance.CurHp / Slime.Instance.MaxHp * 100f) : 0;

    // GameManager.StartGame (wave 0 시작)
    public static void OnStageStart(bool resumed)
    {
        StageKey = Difficulty = "";
        WaveNum = 0;
        HeroKey = "none";
        HeroLevel = 0;
        Capture();
        stageOpen = true;
        stageDead = false;
        stageCleared = false;
        reviveCount = 0;
        failCount = 0;
        eliteMissSinceReach = 0;
        eliteMissWaves.Clear();
        bestWaveAtStart = PlayerPrefs.GetInt(MAX_WAVE_KEY, 0);
        deathAt = -1;
        stageMode = Mode;

        int played = PlayerPrefs.GetInt(GAMES_PLAYED_KEY, 0) + 1;
        PlayerPrefs.SetInt(GAMES_PLAYED_KEY, played);
        FirebaseEvent.SetUserProperty("games_played", played.ToString());

        // 9. 모드별 누적 판 수 (이어하기는 같은 판이라 안 셈)
        bool multi = stageMode == "multi";
        string modeKey = multi ? MULTI_PLAYED_KEY : SINGLE_PLAYED_KEY;
        int modePlayed = PlayerPrefs.GetInt(modeKey, 0) + (resumed ? 0 : 1);
        PlayerPrefs.SetInt(modeKey, modePlayed);
        FirebaseEvent.SetUserProperty(multi ? "multi_played" : "single_played", modePlayed.ToString());
        if (!resumed)
            FirebaseEvent.Log(multi ? FirebaseEventName.MULTI_START : FirebaseEventName.SINGLE_START,
                ("stage", StageKey), ("difficulty", Difficulty), ("mode_played", modePlayed),
                ("single_played", PlayerPrefs.GetInt(SINGLE_PLAYED_KEY, 0)), ("multi_played", PlayerPrefs.GetInt(MULTI_PLAYED_KEY, 0)),
                ("data_ver", DataVer));

        FirebaseEvent.Log(FirebaseEventName.STAGE_START,
            ("mode", stageMode), ("stage", StageKey), ("difficulty", Difficulty),
            ("resumed", resumed), ("games_played", played), ("deck", Deck()), ("data_ver", DataVer));
    }

    // GameManager.EndWave: 5 wave마다 (싱글·멀티 mode로 구분)
    public static void OnWaveEnd(int waveIdx)
    {
        Capture();
        int waveNum = waveIdx + 1;
        if (waveNum % WAVE_REACH_INTERVAL != 0)
            return;
        FirebaseEvent.Log(FirebaseEventName.WAVE_REACH,
            ("mode", StageMode), ("stage", StageKey), ("difficulty", Difficulty), ("wave", waveNum),
            ("hp_pct", HpPct), ("hero", HeroKey), ("hero_lv", HeroLevel),
            ("play_sec", Mathf.RoundToInt(GameResultStats.PlayTime)), ("leak", GameResultStats.LeakCount),
            ("elite_miss", eliteMissSinceReach), ("elite_alive", EliteAlive),
            ("data_ver", DataVer));
        eliteMissSinceReach = 0;
        UpdateMaxWave(waveNum);
    }

    static int EliteAlive => EnemyFieldController.Instance != null ? EnemyFieldController.Instance.CountActiveElite() : 0;

    // GameResultStats: 엘리트(보너스 엘리트 포함)가 경로 끝에 도착 (= 놓침)
    public static void OnEliteLeak()
    {
        eliteMissSinceReach++;
        int wave = GameManager.Instance != null ? GameManager.Instance.waveIdx + 1 : WaveNum;
        if (!eliteMissWaves.Contains(wave))
            eliteMissWaves.Add(wave);
    }

    // GameManager.EndGame
    public static void OnGameEnd(bool clear)
    {
        Capture();
        if (clear)
        {
            stageCleared = true;
            stageDead = false;
            UpdateMaxWave(WaveNum);
            return;
        }
        stageDead = true;
        failCount++;
        Wave wave = GameManager.Instance != null ? GameManager.Instance.CurrentWave : null;
        EnemyFieldController field = EnemyFieldController.Instance;
        death = (WaveNum, wave != null ? wave.waveType.ToString() : "",
            field != null && field.HasLiveBoss, EliteAlive, field != null ? field.ActiveEnemyCount : 0);
        deathAt = Time.realtimeSinceStartupAsDouble;
        FirebaseEvent.Log(FirebaseEventName.STAGE_FAIL,
            ("mode", StageMode), ("stage", StageKey), ("difficulty", Difficulty), ("wave", WaveNum),
            ("wave_type", death.waveType), ("fail_count", failCount),
            ("boss_alive", death.boss), ("elite_alive", death.elite), ("enemies", death.enemies),
            ("hero", HeroKey), ("hero_lv", HeroLevel), ("leak", GameResultStats.LeakCount),
            ("play_sec", Mathf.RoundToInt(GameResultStats.PlayTime)), ("data_ver", DataVer));
    }

    // FailCanvas: 부활 창에서 고른 것. choice = revive(광고 보고 부활) / ad_fail(광고 실패) / giveup(포기, 남은 횟수 0 포함)
    //   "어떤 상황에서 부활하나" = 죽은 상황(wave·보스·엘리트·남은 적)·최고 기록과의 차이(best_gap)·이 판 몇 번째 부활인지·고민한 시간
    public static void OnReviveChoice(string choice, int reviveLeft)
    {
        int bestGap = bestWaveAtStart > 0 ? death.wave - bestWaveAtStart : 0; // + = 최고 기록을 넘은 판, - = 기록 아래에서 죽음
        FirebaseEvent.Log(FirebaseEventName.REVIVE_CHOICE,
            ("choice", choice), ("mode", StageMode), ("stage", StageKey), ("difficulty", Difficulty),
            ("wave", death.wave), ("wave_type", death.waveType),
            ("boss_alive", death.boss), ("elite_alive", death.elite), ("enemies", death.enemies),
            ("revive", reviveCount), ("revive_left", reviveLeft), ("fail_count", failCount),
            ("best_wave", bestWaveAtStart), ("best_gap", bestGap),
            ("decide_sec", deathAt < 0 ? 0 : Mathf.RoundToInt((float)(Time.realtimeSinceStartupAsDouble - deathAt))),
            ("hero", HeroKey), ("hero_lv", HeroLevel), ("slime_lv", Slime.Instance != null ? Slime.Instance.lv : 0),
            ("play_sec", Mathf.RoundToInt(GameResultStats.PlayTime)),
            ("games_played", PlayerPrefs.GetInt(GAMES_PLAYED_KEY, 0)), ("data_ver", DataVer));
    }

    // GameManager.Resume (부활)
    public static void OnRevive()
    {
        reviveCount++;
        stageDead = false;
    }

    // GameManager.OnDestroy = 판을 떠남 (결과 화면에서 로비로·중간에 나감 모두). 앱을 강제로 끄면 안 옴
    public static void OnStageExit()
    {
        if (!stageOpen)
            return;
        stageOpen = false;
        Capture(); // 아직 살아 있으면 최신 값
        string result = stageCleared ? "clear" : stageDead ? "dead" : "quit";
        var p = new List<(string, object)>
        {
            ("mode", StageMode), ("stage", StageKey), ("difficulty", Difficulty), ("result", result),
            ("wave", WaveNum), ("revive", reviveCount),
            ("hero", HeroKey), ("hero_lv", HeroLevel),
            ("deck", Deck()), ("dmg", DamageShare()),
            ("play_sec", Mathf.RoundToInt(GameResultStats.PlayTime)),
            ("kill", GameResultStats.KillCount), ("leak", GameResultStats.LeakCount),
            ("evolve", GameResultStats.EvolveCount),
            ("elite_miss", GameResultStats.EliteLeakCount), ("elite_miss_waves", string.Join(",", eliteMissWaves)),
            ("data_ver", DataVer),
        };
        // 7. 광고를 보고 1분 안에 판을 나감 (quit만 = 광고 때문에 그만뒀을 수 있음)
        if (result == "quit" && IsRightAfterAd(out double sec))
        {
            p.Add(("after_ad", lastAdPlace));
            LogAdLeave("stage_quit", sec);
        }
        FirebaseEvent.Log(FirebaseEventName.STAGE_END, p.ToArray());
    }

    static void UpdateMaxWave(int waveNum)
    {
        if (StageMode == "multi" || waveNum <= PlayerPrefs.GetInt(MAX_WAVE_KEY, 0))
            return;
        PlayerPrefs.SetInt(MAX_WAVE_KEY, waveNum);
        FirebaseEvent.SetUserProperty("max_wave", waveNum.ToString());
    }

    // 장착 미니언 key "Ray,Rob,Snap,..."
    static string Deck()
    {
        UserMinion[] equipped = UserDataManager.Instance != null ? UserDataManager.Instance.userMinionManager?.userMinionData?.equiptedMinions : null;
        if (equipped == null)
            return "";
        return string.Join(",", equipped.Where(m => m != null && !string.IsNullOrEmpty(m.key)).Select(m => m.key));
    }

    // 피해 비중 % (큰 순) "Slime:35,Ray:30,Rob:20,..." — 100자 제한이라 앞쪽만 남을 수 있음
    static string DamageShare()
    {
        double all = DamageMeterSystem.AllDamage;
        if (all <= 0)
            return "";
        var list = new List<(string key, double dmg)>();
        foreach (string key in Deck().Split(',').Where(k => k.Length > 0).Distinct())
            list.Add((key, DamageMeterSystem.GetDamage(key)));
        list.Add(("Slime", DamageMeterSystem.SlimeTotalDamage));
        return string.Join(",", list.OrderByDescending(x => x.dmg).Select(x => $"{x.key}:{x.dmg / all * 100:0}"));
    }
    #endregion

    #region 튜토리얼
    public static void OnTutorialBegin(TutorialType type) =>
        FirebaseEvent.Log(FirebaseEventName.TUTORIAL_BEGIN, ("type", type.ToString()));

    // stepIdx 0부터. step_name = 단계 오브젝트 이름 (프리팹에서 순서가 바뀌어도 알아볼 수 있게)
    public static void OnTutorialStep(TutorialType type, int stepIdx, string stepName) =>
        FirebaseEvent.Log(FirebaseEventName.TUTORIAL_STEP, ("type", type.ToString()), ("step", stepIdx), ("step_name", stepName ?? ""));

    public static void OnTutorialComplete(TutorialType type) =>
        FirebaseEvent.Log(FirebaseEventName.TUTORIAL_COMPLETE, ("type", type.ToString()));
    #endregion

    #region 용사 선택
    // offered = 제시된 용사 key들 (픽률 = 고른 횟수 ÷ 제시된 횟수)
    public static void OnHeroPick(string heroKey, IEnumerable<string> offered)
    {
        Capture();
        FirebaseEvent.Log(FirebaseEventName.HERO_PICK,
            ("mode", StageMode), ("hero", heroKey ?? ""), ("offered", string.Join(",", offered ?? Enumerable.Empty<string>())),
            ("wave", WaveNum), ("data_ver", DataVer));
    }
    #endregion

    #region 결제
    public static void OnIapClick(string productId) =>
        FirebaseEvent.Log(FirebaseEventName.IAP_CLICK, ("product", productId ?? ""), ("scene", Scene));

    // restored = 지난 실행에서 못 끝낸 결제를 이번에 처리 (결제창에서 바로 산 게 아님)
    public static void OnIapSuccess(string productId, double price, string currency, bool restored) =>
        FirebaseEvent.Log(FirebaseEventName.IAP_SUCCESS, ("product", productId ?? ""), ("price", price),
            ("currency", currency ?? ""), ("restored", restored), ("scene", Scene));

    public static void OnIapFail(string productId, string reason) =>
        FirebaseEvent.Log(FirebaseEventName.IAP_FAIL, ("product", productId ?? ""), ("reason", reason ?? ""), ("scene", Scene));
    #endregion

    #region 광고
    static string lastAdPlace;
    static double lastAdEndAt = -1;
    static bool adShowing; // 광고가 떠 있는 동안 앱이 pause되는 기기 → 그건 이탈이 아님

    // AdManager.Show가 실제 광고를 띄우기 직전
    public static void OnAdRequest() => adShowing = true;

    // ad_id를 묶음 이름으로 (forced_wave_10 → forced_wave, product_xxx → product). wave·상품은 따로 파라미터
    static string AdPlace(string adId)
    {
        if (string.IsNullOrEmpty(adId))
            return "";
        if (adId.StartsWith("forced_wave_")) return "forced_wave";
        if (adId.StartsWith("product_")) return "product";
        if (adId.StartsWith("unlock_")) return "unlock";
        return adId;
    }

    // AdManager.Show 결과 (광고 없이 성공 처리된 경우 = 광고 제거 구매자·AdManager 없음 → noad=1)
    public static void OnAdResult(string adId, AdType type, bool success, bool noAd)
    {
        adShowing = false;
        string place = AdPlace(adId);
        FirebaseEvent.Log(FirebaseEventName.AD_SHOW,
            ("ad_place", place), ("ad_id", adId ?? ""), ("ad_type", type.ToString()), ("success", success), ("noad", noAd),
            ("mode", MultiGame.IsActive ? "multi" : "single"), ("scene", Scene));
        if (success && !noAd)
        {
            lastAdPlace = place;
            lastAdEndAt = Time.realtimeSinceStartupAsDouble;
        }
    }

    static bool IsRightAfterAd(out double sec)
    {
        sec = lastAdEndAt < 0 ? double.MaxValue : Time.realtimeSinceStartupAsDouble - lastAdEndAt;
        return sec <= AD_LEAVE_WINDOW_SEC;
    }

    // how = background(앱을 내림) / stage_quit(판을 나감)
    static void LogAdLeave(string how, double sec)
    {
        FirebaseEvent.Log(FirebaseEventName.AD_LEAVE,
            ("ad_place", lastAdPlace ?? ""), ("how", how), ("sec", Mathf.RoundToInt((float)sec)), ("scene", Scene));
        lastAdEndAt = -1; // 한 광고에 한 번만
    }

    // AnalyticsRunner.OnApplicationPause(true). 광고가 떠 있는 동안의 pause는 광고 결과 전이라 lastAdEndAt이 갱신 안 돼 안 걸림
    static void OnAppBackground()
    {
        if (adShowing)
            return;
        if (IsRightAfterAd(out double sec))
            LogAdLeave("background", sec);
        if (multiWaitStart >= 0)
            FirebaseEvent.Log(FirebaseEventName.MULTI_WAIT_LEAVE, ("wait_sec", MultiWaitSec), ("join_mode", multiJoinMode ?? ""));
    }
    #endregion

    #region 멀티 대기
    static double multiWaitStart = -1;
    static string multiJoinMode;
    static int MultiWaitSec => multiWaitStart < 0 ? 0 : Mathf.RoundToInt((float)(Time.realtimeSinceStartupAsDouble - multiWaitStart));

    public static void OnMultiJoin(string joinMode)
    {
        multiJoinMode = joinMode;
        multiWaitStart = Time.realtimeSinceStartupAsDouble;
        FirebaseEvent.Log(FirebaseEventName.MULTI_JOIN, ("join_mode", joinMode ?? ""));
    }

    public static void OnMultiJoinFail(string error)
    {
        FirebaseEvent.Log(FirebaseEventName.MULTI_JOIN_FAIL, ("join_mode", multiJoinMode ?? ""), ("error", error ?? ""), ("wait_sec", MultiWaitSec));
        multiWaitStart = -1;
    }

    // players = 방 인원 (사람·AI 봇 따로)
    public static void OnMultiCancel(int humans, int ais)
    {
        if (multiWaitStart < 0)
            return;
        FirebaseEvent.Log(FirebaseEventName.MULTI_CANCEL, ("join_mode", multiJoinMode ?? ""), ("wait_sec", MultiWaitSec), ("humans", humans), ("ais", ais));
        multiWaitStart = -1;
    }

    public static void OnMultiMatched(int humans, int ais)
    {
        if (multiWaitStart < 0)
            return;
        FirebaseEvent.Log(FirebaseEventName.MULTI_MATCHED, ("join_mode", multiJoinMode ?? ""), ("wait_sec", MultiWaitSec), ("humans", humans), ("ais", ais));
        multiWaitStart = -1;
    }
    #endregion

    #region 앱 내림 감지 (씬을 넘어 유지되는 숨은 오브젝트, UI 아님)
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatic()
    {
        stageOpen = false;
        lastAdPlace = null;
        lastAdEndAt = -1;
        adShowing = false;
        multiWaitStart = -1;
        multiJoinMode = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void CreateRunner()
    {
        var go = new GameObject(nameof(GameAnalytics));
        go.hideFlags = HideFlags.HideInHierarchy;
        Object.DontDestroyOnLoad(go);
        go.AddComponent<AnalyticsRunner>();
    }

    class AnalyticsRunner : MonoBehaviour
    {
        void OnApplicationPause(bool paused)
        {
            if (paused)
                OnAppBackground();
        }
    }
    #endregion
}
