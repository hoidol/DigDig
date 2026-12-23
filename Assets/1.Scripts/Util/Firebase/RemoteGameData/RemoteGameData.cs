using System;
using System.Collections.Generic;
using System.Linq;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;

// (2026-12-17) 서버 게임 수치 → 앱 업데이트 없이 밸런스 조정
// 서버 = 게임 수치 전용 DB(FirebaseDatabaseConfig.GameData = 프로덕션 gamedata-prod, 테스트는 개발 gamedata-dev) 경로 gameData
//   보안 규칙 firebase/gamedata-prod.rules.json(누구나 읽기, 쓰기는 관리자 키만) · gamedata-dev.rules.json(로그인 없이 읽기·쓰기)
//   gameData = { version: "0.0.0"(올릴 때마다 올림, 앱은 이것만 먼저 읽고 저장해 둔 값과 같으면 전체를 안 받음), memo: "올린 시각 메모",
//                UserExp:    { BaseExp, ExpPerLevel, ExpPerWave, LevelExps },
//                EnemyData:  { "{Type}_{DefenceType}": { HpMultiplier, MoveSpeed } },
//                StageData:  { "{난이도}_{order}" · "MultiGame": { EnemyHp, AddHpRatioPerWave, MultiHpPerWave, CycleHpMuls, BossDefenceType } },
//                MinionData: { key: { AttackPower, AttackSpeed, AttackRange, CritChance, Values, BaseSkillValues, BaseSkillCoolTime, Coin, ReinforceAttackPower } },
//                HeroData:   { key: { AttackPower, MaxHp, …, Add{스탯}, InitBuffValue, AddBuffValue, Skill1Value~Skill3Value } } }
//   열 이름 = CSV 열 이름. 서버에 없는 표·행·열은 앱에 든 값(CSV 임포트 값) 그대로 → 바꿀 값만 넣어도 됨
//   올리는 법 = 에디터 창 Tools/Data/Remote Game Data (지금 에셋 값 → 개발 DB 올리기 / 프로덕션 올리기(관리자 키) / 개발 → 프로덕션 복사 / JSON 파일)
// 흐름
//   - Firebase 초기화가 끝나면 받음(FirebaseManager). Title은 로비로 가기 전 최대 FIRST_FETCH_TIMEOUT_SEC 기다림
//   - (2026-12-17 사용자) 앱에 든 기본값 = Resources/RemoteGameData/gameData.bytes (암호화, 빌드 전 RemoteGameDataBuildStep이 지금 데이터로 갱신 + 개발 DB에 올림)
//   - 받은 값은 기기에 암호화 파일로 저장(persistentDataPath/RemoteGameData.dat, 개발 DB는 _Dev). 그 앱 버전(기본값 버전)에서 받은 것만 씀
//     → 내 값 = 받아 둔 값, 없으면 앱에 든 기본값. 서버 version이 내 값 version과 다를 때만 전체를 받음
//   - 판 중(InGame)엔 바꾸지 않음 → 로비에 오면 적용. 로비에 올 때 REFRESH_INTERVAL_SEC 지났으면 다시 받음
//   - 멀티: 방을 만들 때 Firebase에 있는 gameData를 새로 받아 rooms/{id}/gameData에 넣음(FetchRoomPayloadAsync) → 들어온 사람 모두 멀티 판 동안 그 값(UseRoom)
//     로비로 돌아오면 내 값. 사용자 경험치(UserExp)는 계정 성장이라 방 값을 안 따름
// 데이터 등록 = 그 데이터가 로드되는 곳(EnemyManager·StageManager·MinionManager·HeroDataTable.Instance)에서 Register
// 에디터: 기본은 서버 값을 안 씀(CSV가 기준). BuildSetting '에디터도 서버 게임 수치' 체크 시 사용. Play가 끝나면 에셋 값을 앱 값으로 되돌림
public static class RemoteGameData
{
    public const string ROOT_PATH = "gameData";
    public const string VERSION_KEY = "version";
    public const string MEMO_KEY = "memo";
    public const string BUILTIN_RESOURCE = "RemoteGameData/gameData"; // Resources (TextAsset .bytes, SaveManager.EncryptText)
    // (2026-12-17 사용자) 받은 gameData = 기기에 암호화 파일로 저장 (SaveManager AES). 버전이 같으면 이 파일 값을 씀
    const string CACHE_FILE = "RemoteGameData";
    public const float FIRST_FETCH_TIMEOUT_SEC = 4f;
    const float REFRESH_INTERVAL_SEC = 600f;
    const string INGAME_SCENE = "InGame";

    static readonly List<RemoteDataEntry> entries = new List<RemoteDataEntry>();
    static readonly Dictionary<string, RemoteDataEntry> entryDic = new Dictionary<string, RemoteDataEntry>();

    static Dictionary<string, object> ownSet;  // 내 값 = 받아 둔 서버 값 → 없으면 앱에 든 기본값. null = 앱 값(에셋)
    static Dictionary<string, object> builtInSet;
    static Dictionary<string, object> roomSet; // 멀티 방 값
    static bool useRoom;
    static bool pendingApply;                  // 판 중에 받은 값 → 로비에서 적용
    static bool inited;
    static bool fetching;
    static float lastFetchRealtime = -1f;
    static UniTaskCompletionSource firstFetchTcs;

    // 서버 값을 쓸지 (출시 = 항상, 에디터 = BuildSetting 체크)
    public static bool Enabled => !Application.isEditor || BuildSetting.RemoteGameDataInEditor;
    public static bool IsUsingRoom => useRoom;
    public static string OwnVersion => GetVersion(ownSet);
    public static string ActiveVersion => useRoom ? GetVersion(roomSet) : OwnVersion;
    // (2026-12-23) 화면 표시용(VersionLabel): 아직 안 읽었으면 먼저 읽음. null = 서버 값 안 씀(에디터)·없음
    public static string DisplayVersion
    {
        get
        {
            EnsureInit();
            return ActiveVersion;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        entries.Clear();
        entryDic.Clear();
        ownSet = roomSet = builtInSet = null;
        useRoom = pendingApply = inited = fetching = false;
        lastFetchRealtime = -1f;
        firstFetchTcs = null;
        UserExpConfig.ResetToDefault();
    }

    static void EnsureInit()
    {
        if (inited)
            return;
        inited = true;
        if (Enabled)
        {
            builtInSet = LoadBuiltIn();
            var cache = LoadCache();
            ownSet = cache ?? builtInSet;
            Debug.Log($"[RemoteGameData] 시작 값 = {(cache != null ? "받아 둔 서버 값" : builtInSet != null ? "앱에 든 기본값" : "없음(에셋 값)")} (version {OwnVersion}, 기본값 {GetVersion(builtInSet)})");
        }
        SceneManager.sceneLoaded += OnSceneLoaded;
        Application.quitting += RestoreAll; // 에디터 = Play 끝. 데이터 에셋을 앱 값으로 (출시는 영향 없음)
        Register(UserExpEntry.Instance);
    }

    // ---- 등록 (데이터가 로드될 때). 같은 대상이면 무시, 같은 key의 다른 대상(다시 로드)이면 바꿈
    public static void Register(RemoteDataEntry entry)
    {
        if (entry?.Target == null || string.IsNullOrEmpty(entry.Table))
            return;
        EnsureInit();
        string id = Id(entry.Table, entry.Key);
        if (entryDic.TryGetValue(id, out RemoteDataEntry old))
        {
            if (ReferenceEquals(old.Target, entry.Target))
                return;
            entries.Remove(old);
        }
        entry.CaptureBaseline();
        entries.Add(entry);
        entryDic[id] = entry;
        ApplyEntry(entry);
    }

    static string Id(string table, string key) => key == null ? table : $"{table}/{key}";

    static Dictionary<string, object> SetFor(RemoteDataEntry entry) => useRoom && entry.SharedInRoom ? roomSet : ownSet;

    static void ApplyEntry(RemoteDataEntry entry)
    {
        Dictionary<string, object> fields = GetFields(SetFor(entry), entry.Table, entry.Key);
        try
        {
            if (entry.Modified)
            {
                entry.RestoreBaseline();
                entry.Modified = false;
            }
            if (fields != null && fields.Count > 0)
            {
                entry.Apply(fields);
                entry.Modified = true;
            }
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[RemoteGameData] {Id(entry.Table, entry.Key)} 적용 실패 : {e.Message}");
        }
    }

    static void ApplyAll()
    {
        pendingApply = false;
        foreach (RemoteDataEntry entry in entries)
            ApplyEntry(entry);
        Debug.Log($"[RemoteGameData] 적용 ({(useRoom ? $"멀티 방 값 {GetVersion(roomSet)}" : $"내 값 {OwnVersion ?? "앱 값"}")}, {entries.Count}개)");
    }

    static void RestoreAll()
    {
        foreach (RemoteDataEntry entry in entries)
        {
            if (!entry.Modified)
                continue;
            try { entry.RestoreBaseline(); }
            catch (Exception e) { Debug.LogWarning($"[RemoteGameData] {Id(entry.Table, entry.Key)} 되돌리기 실패 : {e.Message}"); }
            entry.Modified = false;
        }
    }

    static Dictionary<string, object> GetFields(Dictionary<string, object> set, string table, string key)
    {
        if (set == null || !set.TryGetValue(table, out object t) || !(t is Dictionary<string, object> rows))
            return null;
        if (key == null)
            return rows;
        return rows.TryGetValue(key, out object row) ? row as Dictionary<string, object> : null;
    }

    static string GetVersion(Dictionary<string, object> set) =>
        set != null && set.TryGetValue(VERSION_KEY, out object v) && v != null ? Convert.ToString(v) : null;

    // 개발/프로덕션 값이 섞이지 않게 DB마다 따로 저장
    static string CacheFile => CACHE_FILE + (FirebaseDatabaseConfig.UseDevGameData ? "_Dev" : "") + ".dat";

    // 앱에 든 기본값 (없거나 못 읽으면 null)
    static Dictionary<string, object> LoadBuiltIn()
    {
        var asset = Resources.Load<TextAsset>(BUILTIN_RESOURCE);
        if (asset == null)
        {
            Debug.LogWarning($"[RemoteGameData] Resources/{BUILTIN_RESOURCE} 없음 (빌드 전 단계에서 만듦)");
            return null;
        }
        var data = GameDataJson.Parse(SaveManager.DecryptText(asset.text));
        if (data == null)
            Debug.LogWarning($"[RemoteGameData] Resources/{BUILTIN_RESOURCE} 읽기 실패");
        return data;
    }

    // 받아 둔 값 파일 = 첫 줄 "받을 때의 기본값 버전" + JSON. 앱이 바뀌어 기본값 버전이 다르면 버림(새 앱 기본값부터 다시 비교)
    static string BuiltInVersion => GetVersion(builtInSet) ?? "";

    static Dictionary<string, object> LoadCache()
    {
        string text = SaveManager.LoadEncryptedText(CacheFile);
        if (text == null)
            return null;
        int nl = text.IndexOf('\n');
        string marker = nl >= 0 ? text.Substring(0, nl) : null;
        var data = nl >= 0 && marker == BuiltInVersion ? GameDataJson.Parse(text.Substring(nl + 1)) : null;
        if (data == null)
            SaveManager.DeleteFile(CacheFile); // 손상·변조·이전 앱에서 받은 값 → 기본값부터
        return data;
    }

    static void SaveCache(string json) => SaveManager.SaveEncryptedText(CacheFile, BuiltInVersion + "\n" + json);

    static bool IsSafeToApply() => SceneManager.GetActiveScene().name != INGAME_SCENE;

    // ---- 서버에서 받기
    // Title: 첫 받기가 끝날 때까지(최대 timeout) 기다림. 서버 값을 안 쓰면 바로
    public static async UniTask WaitFirstFetchAsync(float timeoutSec = FIRST_FETCH_TIMEOUT_SEC)
    {
        EnsureInit();
        if (!Enabled)
            return;
        if (firstFetchTcs == null)
            FetchAsync().Forget();
        if (firstFetchTcs == null)
            return;
        await UniTask.WhenAny(firstFetchTcs.Task, UniTask.Delay(TimeSpan.FromSeconds(timeoutSec), ignoreTimeScale: true));
    }

    public static async UniTask FetchAsync()
    {
        EnsureInit();
        if (!Enabled || fetching)
            return;
        if (FirebaseManager.Instance == null)
            return;
        fetching = true;
        firstFetchTcs ??= new UniTaskCompletionSource();
        try
        {
            if (!await FirebaseManager.Instance.WaitInitAsync())
                return;
            await FetchFromServerAsync(null);
            lastFetchRealtime = Time.realtimeSinceStartup;
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[RemoteGameData] 받기 실패 (저장해 둔 값/앱 값 유지) : {e.Message}");
        }
        finally
        {
            fetching = false;
            firstFetchTcs.TrySetResult();
        }
    }

    static string DbName => FirebaseDatabaseConfig.UseDevGameData ? "개발 DB" : "프로덕션 DB";
    static Firebase.Database.DatabaseReference GameDataRef => FirebaseDatabaseConfig.GameData.RootReference.Child(ROOT_PATH);

    // (2026-12-17 사용자) 먼저 gameData/version 한 칸만 읽고, 저장해 둔 값과 버전이 같으면 전체를 안 받음 (버전은 0.0.0부터, 올릴 때마다 올림)
    //   버전이 다르거나 없으면 전체를 받음 → store면 저장·적용(내 값). 받은(또는 같은 버전의) 값 반환. timeoutSec이 있으면 넘을 때 예외
    static async UniTask<Dictionary<string, object>> FetchFromServerAsync(float? timeoutSec, bool store = true)
    {
        UniTask<Firebase.Database.DataSnapshot> versionTask = GameDataRef.Child(VERSION_KEY).GetValueAsync().AsUniTask();
        var versionSnap = timeoutSec.HasValue ? await versionTask.Timeout(TimeSpan.FromSeconds(timeoutSec.Value)) : await versionTask;
        string serverVersion = versionSnap != null && versionSnap.Exists ? Convert.ToString(versionSnap.Value) : null;
        if (!string.IsNullOrEmpty(serverVersion) && ownSet != null && serverVersion == OwnVersion)
        {
            Debug.Log($"[RemoteGameData] {DbName} 버전 {serverVersion} = 저장해 둔 값 → 안 받음");
            return ownSet;
        }

        UniTask<Firebase.Database.DataSnapshot> fullTask = GameDataRef.GetValueAsync().AsUniTask();
        var snap = timeoutSec.HasValue ? await fullTask.Timeout(TimeSpan.FromSeconds(timeoutSec.Value)) : await fullTask;
        string json = snap != null && snap.Exists ? snap.GetRawJsonValue() : null;
        var data = GameDataJson.Parse(json);
        if (!store)
            return data;
        if (data == null)
        {
            Debug.Log($"[RemoteGameData] {DbName}에 서버 게임 수치 없음 → 앱에 든 기본값");
            SaveManager.DeleteFile(CacheFile);
            data = builtInSet;
        }
        else
        {
            SaveCache(json);
            Debug.Log($"[RemoteGameData] 서버 게임 수치 받음 ({DbName}, 버전 {OwnVersion} → {GetVersion(data)})");
        }
        SetOwn(data);
        return data;
    }

    static void SetOwn(Dictionary<string, object> data)
    {
        ownSet = data;
        if (useRoom || !IsSafeToApply())
        {
            pendingApply = true; // 멀티 판·판 중 → 로비에서
            return;
        }
        ApplyAll();
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single || scene.name == INGAME_SCENE)
            return;
        if (useRoom && !MultiGame.IsActive)
        {
            UseOwn();
            return;
        }
        if (pendingApply && !useRoom)
            ApplyAll();
        if (Enabled && !fetching && lastFetchRealtime >= 0f && Time.realtimeSinceStartup - lastFetchRealtime > REFRESH_INTERVAL_SEC)
            FetchAsync().Forget();
    }

    // ---- 멀티 (방 값 = 방을 만들 때 Firebase에 있는 gameData)
    // 방을 만든 사람의 앱이 서버 gameData를 새로 받아 그대로 방에 넣음 (그 사람이 지금 쓰는 값·앱 값이 아님)
    //   받기 실패 = 기기에 저장해 둔 마지막 서버 값, 그것도 없으면 null(방 값 없음 → 모두 각자 값)
    //   사용자 경험치(UserExp)는 방 값을 안 따르므로 뺌. 받는 쪽에 없는 행·열 = 받는 쪽 앱 값
    public const float ROOM_FETCH_TIMEOUT_SEC = 5f;

    // 방을 만들 때: 서버 버전이 저장해 둔 값과 같으면 그 값, 다르면 새로 받아(내 값도 갱신) 방 값으로
    public static async UniTask<string> FetchRoomPayloadAsync()
    {
        EnsureInit();
        try
        {
            if (FirebaseManager.Instance != null && await FirebaseManager.Instance.WaitInitAsync())
            {
                // 서버 값을 안 쓰는 에디터: 받기만 하고 내 값은 그대로
                var data = await FetchFromServerAsync(ROOM_FETCH_TIMEOUT_SEC, store: Enabled);
                if (Enabled)
                    lastFetchRealtime = Time.realtimeSinceStartup;
                return ToRoomPayload(data, $"{DbName} 최신 값");
            }
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[RemoteGameData] 방 게임 수치 받기 실패 → 저장해 둔 서버 값 : {e.Message}");
        }
        return ToRoomPayload(ownSet, "저장해 둔 서버 값");
    }

    // 방 값의 버전 (방에 gameDataVersion으로 같이 넣음 → 들어오는 사람이 내 버전과 같으면 방 값을 안 받음)
    public static string GetPayloadVersion(string payload) => GetVersion(GameDataJson.Parse(payload));

    // 지금 가진 서버 값(없으면 null). 방 버전이 내 버전과 같을 때·가짜 멀티 서버(에디터)
    public static string OwnRoomPayload()
    {
        EnsureInit();
        return ToRoomPayload(ownSet, "내 서버 값");
    }

    static string ToRoomPayload(Dictionary<string, object> data, string from)
    {
        if (data == null)
            return null;
        var copy = new Dictionary<string, object>(data);
        foreach (RemoteDataEntry entry in entries.Where(e => !e.SharedInRoom))
            copy.Remove(entry.Table);
        Debug.Log($"[RemoteGameData] 방 게임 수치 = {from} (version {GetVersion(copy)})");
        return GameDataJson.Serialize(copy);
    }

    // 멀티 판에 들어갈 때. payload가 없으면(예전 방·받기 실패) 내 값 그대로
    public static void UseRoom(string payload)
    {
        EnsureInit();
        var data = GameDataJson.Parse(payload);
        if (data == null)
        {
            Debug.LogWarning("[RemoteGameData] 멀티 방 게임 수치 없음 → 내 값으로 진행");
            if (useRoom)
                UseOwn();
            return;
        }
        roomSet = data;
        useRoom = true;
        ApplyAll();
    }

    // 멀티 판이 끝나 로비로 (sceneLoaded에서 자동)
    public static void UseOwn()
    {
        if (!useRoom)
            return;
        useRoom = false;
        roomSet = null;
        ApplyAll();
    }
}
