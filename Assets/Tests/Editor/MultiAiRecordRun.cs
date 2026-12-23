using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

// (2026-12-20 사용자) AI 플레이어(MultiAiPlayer)가 멀티 판을 실제로 플레이해 AI 봇 기록을 만듦 (앱 내장 AiPlayRecordLibrary용)
// - 판마다: 미니언 덱 5종 랜덤 · 성향(Persona) 랜덤 → 가짜 서버로 멀티 매칭 → Ready → 탈락하거나 마지막 wave(멀티 60, MultiGame.GOAL_WAVE) 클리어까지 플레이 → 기록 저장 → 로비 → 다음 판
// - 방 wave: 실제 방에서는 가장 빠른 사람이 정리하면 모두 다음 wave → "다른 사람" 대신 판마다 정한 속도(rivalSec, 게임 시간)로 방 wave를 올림
//   (60초 시간 초과 = 게임 시간 90초가 상한)
// - 빨리 돌리려고 배속(timeScale)을 올리지만 기록 시간(t)은 실제 멀티 속도(1.5배) 기준으로 바꿔 저장 → 봇 재생·스킬 연출 시간이 사람 판과 같음
// 실행 = Tools/make-ai-records.sh [판 수] (테스트 복사본에서 돌리고 Assets/Resources/AiPlayRecords로 복사)
// 설정 파일 Library/AiRecordRun.txt (스크립트가 씀): count=판 수, timeScale=배속, seed=시작 시드, out=저장 폴더
[Explicit]
public class MultiAiRecordRun : InGamePlayTestBase
{
    const string SETTINGS_FILE = "Library/AiRecordRun.txt";
    const float MAX_REAL_SEC_PER_GAME = 2400f; // 한 판이 이보다 오래 걸리면 멈춘 것으로 보고 중단
    static readonly Vector2 RIVAL_SEC = new Vector2(35f, 90f); // 방 wave가 오르는 시간 (게임 시간, 판마다 하나 + wave마다 ±20%)

    [UnityTest, Timeout(36000000)]
    public IEnumerator MakeRecords()
    {
        if (!Application.isPlaying) { BeforeEnterPlayMode(); yield return new EnterPlayMode(); }
        yield return WaitGameStart();
        yield return Body();
    }

    static Dictionary<string, string> ReadSettings()
    {
        var d = new Dictionary<string, string>();
        if (File.Exists(SETTINGS_FILE))
            foreach (string line in File.ReadAllLines(SETTINGS_FILE))
            {
                int i = line.IndexOf('=');
                if (i > 0)
                    d[line.Substring(0, i).Trim()] = line.Substring(i + 1).Trim();
            }
        return d;
    }

    IEnumerator Body()
    {
        var settings = ReadSettings();
        int count = settings.TryGetValue("count", out string c) && int.TryParse(c, out int n) ? n : 10;
        float timeScale = settings.TryGetValue("timeScale", out string ts) && float.TryParse(ts, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float f) ? f : 6f;
        int seed = settings.TryGetValue("seed", out string sd) && int.TryParse(sd, out int s) ? s : System.Environment.TickCount;
        string outDir = settings.TryGetValue("out", out string o) ? o : "Library/AiPlayRecords";
        Directory.CreateDirectory(outDir);
        var rng = new System.Random(seed);
        string summaryPath = Path.Combine(outDir, "summary.tsv");
        if (!File.Exists(summaryPath))
            File.WriteAllText(summaryPath, "file\tfinalWave\tcleared\tplayTimeSec\tframes\tskillUses\tactions\tdeck\trivalSec\tpersona\n");
        Debug.Log($"[AiRecord] 시작: {count}판 · {timeScale}배속 · seed {seed} → {outDir}");

        MultiMatchManager.ForceFakeBackend = true;
        float prevJoin = FakeMultiBackend.botJoinInterval;
        FakeMultiBackend.botJoinInterval = 0.05f;
        PlayRecordStore.ForceFake = true;
        try
        {
            for (int g = 0; g < count; g++)
            {
                bool ok = false;
                yield return PlayOne(g, rng, timeScale, outDir, summaryPath, r => ok = r);
                if (!ok)
                {
                    Debug.LogWarning($"[AiRecord] {g + 1}번째 판 실패 → 중단");
                    break;
                }
            }
        }
        finally
        {
            Time.timeScale = 1f;
            FakeMultiBackend.botJoinInterval = prevJoin;
            MultiMatchManager.ForceFakeBackend = null;
            PlayRecordStore.ForceFake = null;
            MultiMatchManager.ResetForTest();
        }
    }

    static IEnumerator WaitFor(System.Func<bool> cond, float seconds)
    {
        double end = EditorApplication.timeSinceStartup + seconds;
        while (!cond() && EditorApplication.timeSinceStartup < end)
        {
            if (EditorApplication.isPaused)
                EditorApplication.isPaused = false;
            yield return null;
        }
    }

    IEnumerator PlayOne(int gameNo, System.Random rng, float timeScale, string outDir, string summaryPath, System.Action<bool> done)
    {
        MultiMatchManager.ResetForTest();
        string[] deck = PickDeck(rng);
        UserDataManager.Instance.AddEnerge(GameSetting.PLAY_COST_ENERGE * 2);
        GameManager before = GameManager.Instance;

        MultiMatchManager.Instance.Join().Forget();
        yield return WaitFor(() => MultiGame.IsActive && GameManager.Instance != null && GameManager.Instance != before
            && Object.FindFirstObjectByType<MultiReadyPanel>() != null, 90f);
        MultiReadyPanel ready = Object.FindFirstObjectByType<MultiReadyPanel>();
        if (ready == null) { done(false); yield break; }
        yield return WaitFor(() => ready.readyButton != null && ready.readyButton.interactable, 30f);
        ready.readyButton.onClick.Invoke();
        yield return WaitFor(() => GameManager.Instance != null && GameManager.Instance.IsGameStarted, 60f);
        if (GameManager.Instance == null || !GameManager.Instance.IsGameStarted) { done(false); yield break; }

        var persona = MultiAiPlayer.Persona.Random(rng);
        var ai = new MultiAiPlayer(persona, rng.Next());
        float rivalBase = Mathf.Lerp(RIVAL_SEC.x, RIVAL_SEC.y, (float)rng.NextDouble());
        PlayRecord finished = null;
        void OnFinished(PlayRecord r) => finished = r;
        PlayRecorder.Finished += OnFinished;

        // PlayTime(실제 시간) → 1.5배속이었다면의 실제 시간 (게임 시간 / MULTI_TIME_SCALE)
        var timeMap = new List<(float play, float sim)> { (0f, 0f) };
        float sim = 0f;
        int seenRoomWave = -1;
        float roomWaveAt = Time.time, rivalSec = rivalBase;
        double end = EditorApplication.timeSinceStartup + MAX_REAL_SEC_PER_GAME;
        try
        {
            while (finished == null && EditorApplication.timeSinceStartup < end)
            {
                if (EditorApplication.isPaused)
                    EditorApplication.isPaused = false;
                GameManager gm = GameManager.Instance;
                if (gm != null && gm.isPlaying)
                {
                    Time.timeScale = timeScale;
                    sim += Time.deltaTime / MultiGame.MULTI_TIME_SCALE;
                    float play = GameResultStats.PlayTime;
                    if (play > timeMap[timeMap.Count - 1].play + 0.25f)
                        timeMap.Add((play, sim));
                    ai.Tick();
                    // 다른 사람이 먼저 정리한 것처럼 방 wave 올리기
                    int roomWave = MultiGame.RoomWaveIdx;
                    if (roomWave != seenRoomWave)
                    {
                        seenRoomWave = roomWave;
                        roomWaveAt = Time.time;
                        rivalSec = Mathf.Min(rivalBase * (0.8f + 0.4f * (float)rng.NextDouble()), MultiGame.MULTI_WAVE_TIMEOUT_SEC * MultiGame.MULTI_TIME_SCALE);
                    }
                    else if (Time.time - roomWaveAt >= rivalSec && MultiMatchManager.Instance.Backend != null)
                    {
                        roomWaveAt = Time.time + 9999f; // 응답이 올 때까지 한 번만
                        MultiMatchManager.Instance.Backend.AdvanceWaveAsync(MultiGame.RoomId, roomWave).Forget();
                    }
                }
                yield return null;
            }
        }
        finally
        {
            PlayRecorder.Finished -= OnFinished;
            Time.timeScale = 1f;
        }
        if (finished == null)
        {
            Debug.LogWarning($"[AiRecord] 판이 끝나지 않음 (wave {(GameManager.Instance != null ? GameManager.Instance.waveIdx + 1 : 0)})");
            done(false);
            yield break;
        }

        timeMap.Add((GameResultStats.PlayTime + 1f, sim + 1f / MultiGame.MULTI_TIME_SCALE));
        PlayRecord rec = ToNormalSpeed(finished, timeMap);
        rec.id = $"ai_{System.DateTime.Now:yyyyMMddHHmmss}_{gameNo:000}";
        string file = $"{rec.id}_W{rec.finalWave}{(rec.cleared ? "_clear" : "")}.json";
        if (rec.frames.Count >= PlayRecordStore.MIN_FRAMES)
        {
            File.WriteAllText(Path.Combine(outDir, file), JsonUtility.ToJson(rec));
            File.AppendAllText(summaryPath, $"{file}\t{rec.finalWave}\t{rec.cleared}\t{rec.playTime:0}\t{rec.frames.Count}\t{rec.skillUses.Count}\t{ai.actions}\t{string.Join(",", deck)}\t{rivalBase:0}\t{persona}\n");
            Debug.Log($"[AiRecord] {gameNo + 1}판 W{rec.finalWave}{(rec.cleared ? " 클리어" : "")} · {rec.playTime:0}초 · 장면 {rec.frames.Count} · 행동 {ai.actions} · 덱 {string.Join(",", deck)} · {persona}");
        }
        else
            Debug.Log($"[AiRecord] {gameNo + 1}판 너무 짧아 버림 (장면 {rec.frames.Count})");

        // 결과 → 로비
        MultiResultPanel result = Object.FindFirstObjectByType<MultiResultPanel>(FindObjectsInactive.Include);
        yield return WaitFor(() => result != null && result.root.activeSelf, 30f);
        if (result == null || !result.root.activeSelf) { done(false); yield break; }
        result.lobbyButton.onClick.Invoke();
        yield return WaitFor(() => SceneManager.GetActiveScene().name == "Lobby" && !MultiGame.IsActive, 60f);
        yield return WaitFrames(10);
        done(SceneManager.GetActiveScene().name == "Lobby");
    }

    // 덱 = 게임에서 쓰는 미니언 중 5종 랜덤 (보유 처리 후 장착)
    static string[] PickDeck(System.Random rng)
    {
        var keys = MinionManager.Instance.minionDataDic.Keys.Where(GameSetting.IsUsedMinion).OrderBy(_ => rng.Next()).Take(GameSetting.MINION_SLOT_COUNT).ToArray();
        var umm = UserDataManager.Instance.userMinionManager;
        for (int i = 0; i < keys.Length; i++)
            umm.EquiptUserMinion(umm.AddUserMinion(keys[i]), i);
        return keys;
    }

    // 기록 시간(실제 시간, 빠르게 돌린 값) → 1.5배속 실제 시간
    static PlayRecord ToNormalSpeed(PlayRecord src, List<(float play, float sim)> map)
    {
        float Conv(float play)
        {
            for (int i = 1; i < map.Count; i++)
                if (play <= map[i].play)
                {
                    var (p0, s0) = map[i - 1];
                    var (p1, s1) = map[i];
                    return p1 > p0 ? Mathf.Lerp(s0, s1, (play - p0) / (p1 - p0)) : s1;
                }
            return map[map.Count - 1].sim;
        }
        PlayRecord r = JsonUtility.FromJson<PlayRecord>(JsonUtility.ToJson(src));
        foreach (PlayRecord.Frame fr in r.frames)
        {
            fr.t = Conv(fr.t);
            fr.at = r.startedAt + (long)(fr.t * 1000f);
        }
        foreach (PlayRecord.SkillUse u in r.skillUses)
            u.t = Conv(u.t);
        r.playTime = Conv(r.playTime);
        return r;
    }
}
