using System;
using System.Collections.Generic;
using UnityEngine;
using Cysharp.Threading.Tasks;

// 유저 데이터 클라우드 저장/불러오기 (Realtime Database).
// 경로 : (유저 샤드 인스턴스) users/{uid}/
//          data/{항목} = JSON 문자열   (항목 = 각 매니저의 UserDataFileName : UserData, UserStageData ...)
//          savedAt     = 마지막 저장 서버 시간(ms)
//          rev         = 저장 번호 (저장할 때마다 +1). 기기는 마지막으로 맞춘 번호를 PlayerPrefs(UserDataRev_{uid})에 기억
// - (2026-12-25) 로그인하면 rev만 읽어서 기기가 아는 번호와 다를 때만 전체를 받는다(SyncOnLoginAsync). 같으면 안 받음
// - 저장은 **바뀐 항목만** 올린다(마지막으로 올리거나 받은 JSON과 비교). 한 번의 다중 경로 업데이트라 항목들이 원자적으로 반영됨.
// - 불러오기는 서버에 있는 항목만 로컬에 덮어쓴다.
// 샤드는 처음 저장할 때 배정되어 shardMap/{uid}에 고정된다 (FirebaseDatabaseConfig 참고)
// 항목을 JSON 문자열로 저장하는 이유 : RTDB는 빈 배열/null을 지우고 배열을 맵으로 바꿀 수 있어서, 로컬 저장(JsonUtility) 형식을 그대로 보존하려고.
// (Firebase.Database.FirebaseDatabase와 이름이 같아서 SDK 쪽은 전체 이름으로 쓴다)
public class FirebaseDatabase : MonoBehaviour
{
    const string USERS_PATH = "users";
    const string DATA_PATH = "data";
    const string SAVED_AT_KEY = "savedAt";
    const string REV_KEY = "rev";
    const string REV_PREFS_KEY = "UserDataRev_"; // + uid. 이 기기가 서버와 맞춘 마지막 저장 번호
    static readonly TimeSpan READ_TIMEOUT = TimeSpan.FromSeconds(10);

    // 서버와 같다고 알고 있는 항목 JSON (uid별). 이것과 다른 항목만 업로드
    readonly Dictionary<string, string> syncedSections = new Dictionary<string, string>();
    string syncedUid;

    const string SHARD_PREFS_KEY = "UserDataShard_"; // + uid. 배정은 바뀌지 않으므로 기기에 캐시

    public bool IsBusy { get; private set; }

    string cachedShardUid;
    int cachedShard = -1;

    // users/{uid} 참조. assignIfMissing : 배정된 샤드가 없으면 새로 배정 (저장 시 true, 불러오기 시 false → 데이터 없음으로 처리)
    async UniTask<(Firebase.Database.DatabaseReference userRef, string uid)> GetUserRefAsync(bool assignIfMissing)
    {
        string uid = await FirebaseManager.Instance.firebaseAuth.EnsureSignedInAsync();
        if (string.IsNullOrEmpty(uid))
            return (null, null);

        int shard = await GetShardAsync(uid, assignIfMissing);
        if (shard < 0)
            return (null, uid);

        if (syncedUid != uid)
        {
            syncedSections.Clear(); // 계정이 바뀌면 비교 기준 초기화 → 다음 저장은 전체 업로드
            syncedUid = uid;
        }

        var userRef = FirebaseDatabaseConfig.UserData(shard).RootReference.Child(USERS_PATH).Child(uid);
        return (userRef, uid);
    }

    async UniTask<int> GetShardAsync(string uid, bool assignIfMissing)
    {
        if (cachedShardUid == uid && IsValidShard(cachedShard))
            return cachedShard;

        int shard = PlayerPrefs.GetInt(SHARD_PREFS_KEY + uid, -1);
        if (!IsValidShard(shard))
        {
            shard = await LoadOrAssignShardAsync(uid, assignIfMissing);
            if (!IsValidShard(shard))
                return -1;
            PlayerPrefs.SetInt(SHARD_PREFS_KEY + uid, shard);
            PlayerPrefs.Save();
        }

        cachedShardUid = uid;
        cachedShard = shard;
        return shard;
    }

    // shardMap/{uid}를 읽고, 없으면 트랜잭션으로 배정 (여러 기기가 동시에 배정해도 먼저 쓴 값 하나로 고정)
    async UniTask<int> LoadOrAssignShardAsync(string uid, bool assignIfMissing)
    {
        var shardRef = FirebaseDatabaseConfig.ShardMap.RootReference
            .Child(FirebaseDatabaseConfig.SHARD_MAP_PATH).Child(uid);

        var snapshot = await shardRef.GetValueAsync().AsUniTask().Timeout(READ_TIMEOUT);
        if (snapshot.Exists)
            return Convert.ToInt32(snapshot.Value);
        if (!assignIfMissing)
            return -1;

        int pick = FirebaseDatabaseConfig.PickShardForNewUser(uid);
        if (!IsValidShard(pick))
        {
            Debug.LogError("[FirebaseDatabase] 배정 가능한 샤드 없음 (FirebaseDatabaseConfig 확인)");
            return -1;
        }

        var result = await shardRef.RunTransaction(data =>
        {
            if (data.Value == null)
                data.Value = pick;
            return Firebase.Database.TransactionResult.Success(data);
        }).AsUniTask();

        int shard = Convert.ToInt32(result.Value);
        Debug.Log($"[FirebaseDatabase] 유저 데이터 샤드 배정 : {shard}");
        return shard;
    }

    static bool IsValidShard(int shard) => shard >= 0 && shard < FirebaseDatabaseConfig.USERDATA_URLS.Length;

    // (2026-12-25) 상품 구매·결제 지급 직후 자동 서버 저장 (UserPurchaseManager.AddUserPurchase, InAppPurchaseManager 소모성 지급)
    // - 같은 결제에서 이어지는 지급(콜백의 구매 기록·보상)을 한 번에 올리려고 잠깐 기다렸다가 저장
    // - 다른 저장/불러오기 중이면 끝난 뒤 저장, 실패하면 잠시 후 몇 번 다시 시도 (그래도 실패하면 다음 구매·[저장] 버튼 때 올라감)
    const float AUTO_SAVE_DELAY = 1f;
    const float AUTO_SAVE_RETRY_DELAY = 5f;
    const int AUTO_SAVE_TRIES = 3;
    bool autoSaveQueued;

    public static void RequestAutoSave(string reason)
    {
        FirebaseManager manager = FirebaseManager.Instance;
        if (manager == null || manager.firebaseDB == null)
            return;
        manager.firebaseDB.QueueAutoSave(reason);
    }

    void QueueAutoSave(string reason)
    {
        Debug.Log($"[FirebaseDatabase] 자동 저장 요청 : {reason}");
        if (autoSaveQueued)
            return; // 이미 예약됨 → 그 저장에 같이 올라감
        autoSaveQueued = true;
        AutoSaveAsync().Forget();
    }

    async UniTaskVoid AutoSaveAsync()
    {
        await UniTask.SwitchToMainThread(); // 결제 SDK 콜백에서 불릴 수 있음
        await UniTask.Delay(TimeSpan.FromSeconds(AUTO_SAVE_DELAY), ignoreTimeScale: true);
        for (int i = 0; i < AUTO_SAVE_TRIES; i++)
        {
            if (i > 0)
                await UniTask.Delay(TimeSpan.FromSeconds(AUTO_SAVE_RETRY_DELAY), ignoreTimeScale: true);
            await UniTask.WaitWhile(() => IsBusy);
            if (this == null)
                return;
            autoSaveQueued = false; // 지금부터 들어오는 요청은 다음 저장으로
            // 로그인 때 서버 번호 확인을 못 했으면 여기서 확인만 (번호가 다르면 덮어쓰지 않음)
            if (!IsLoginSynced)
            {
                SyncResult sync = await SyncOnLoginAsync(allowLoad: false);
                if (sync == SyncResult.ServerDiffers)
                {
                    Debug.LogWarning("[FirebaseDatabase] 서버 번호가 기기와 달라서 자동 저장 안 함 (다음 로그인 때 받음)");
                    return;
                }
                if (this == null)
                    return;
            }
            if (IsLoginSynced && await SaveUserDataAsync())
                return;
            if (autoSaveQueued)
                return; // 새 요청이 이미 예약됨 → 그쪽이 다시 시도
            autoSaveQueued = true;
        }
        autoSaveQueued = false;
        Debug.LogWarning("[FirebaseDatabase] 자동 저장 실패 → 다음 구매 또는 [저장] 때 다시 올림");
    }

    // 현재 유저 데이터를 서버에 저장. 성공 여부 반환
    public async UniTask<bool> SaveUserDataAsync()
    {
        if (IsBusy)
            return false;
        IsBusy = true;
        try
        {
            var (userRef, uid) = await GetUserRefAsync(assignIfMissing: true);
            if (userRef == null)
                return false;

            Dictionary<string, string> sections = UserDataManager.Instance.GetCloudSections();
            var updates = new Dictionary<string, object>();
            foreach (var pair in sections)
            {
                if (!syncedSections.TryGetValue(pair.Key, out string synced) || synced != pair.Value)
                    updates[$"{DATA_PATH}/{pair.Key}"] = pair.Value;
            }

            if (updates.Count == 0)
            {
                Debug.Log("[FirebaseDatabase] 바뀐 항목 없음, 저장 생략");
                return true;
            }

            int sectionCount = updates.Count;
            int newRev = GetLocalRev(uid) + 1;
            updates[SAVED_AT_KEY] = Firebase.Database.ServerValue.Timestamp;
            updates[REV_KEY] = newRev;
            await userRef.UpdateChildrenAsync(updates).AsUniTask();

            foreach (var pair in sections)
                syncedSections[pair.Key] = pair.Value;
            SetLocalRev(uid, newRev);
            loginSyncedUid = uid; // 방금 올림 → 서버 번호 = 기기 번호
            Debug.Log($"[FirebaseDatabase] 유저 데이터 저장 완료 ({sectionCount}개 항목, rev {newRev})");
            return true;
        }
        catch (Exception e)
        {
            Debug.LogError($"[FirebaseDatabase] 유저 데이터 저장 실패 : {e}");
            return false;
        }
        finally
        {
            IsBusy = false;
        }
    }

    // 서버의 유저 데이터를 불러와 로컬에 덮어씀([불러오기] 버튼). 저장된 데이터가 없거나 실패하면 false (로컬 데이터 유지)
    public async UniTask<bool> LoadUserDataAsync()
    {
        if (IsBusy)
            return false;
        IsBusy = true;
        try
        {
            var (userRef, uid) = await GetUserRefAsync(assignIfMissing: false);
            if (userRef == null)
            {
                Debug.LogWarning("[FirebaseDatabase] 서버에 저장된 유저 데이터 없음 (배정된 샤드 없음)");
                return false;
            }
            return await LoadCoreAsync(userRef, uid);
        }
        catch (Exception e)
        {
            Debug.LogError($"[FirebaseDatabase] 유저 데이터 불러오기 실패 : {e}");
            return false;
        }
        finally
        {
            IsBusy = false;
        }
    }

    // users/{uid} 전체(data·rev)를 받아 로컬에 덮어씀
    async UniTask<bool> LoadCoreAsync(Firebase.Database.DatabaseReference userRef, string uid)
    {
        var snapshot = await userRef.GetValueAsync().AsUniTask().Timeout(READ_TIMEOUT);
        var sections = new Dictionary<string, string>();
        foreach (var child in snapshot.Child(DATA_PATH).Children)
        {
            if (child.Value is string json && !string.IsNullOrEmpty(json))
                sections[child.Key] = json;
        }

        if (sections.Count == 0)
        {
            Debug.LogWarning("[FirebaseDatabase] 서버에 저장된 유저 데이터 없음");
            return false;
        }

        UserDataManager.Instance.ApplyCloudSections(sections);
        UserDataManager.Instance.SetUid(uid); // 서버 UserData가 uid 기록 전에 저장된 것일 수 있어 다시 맞춤

        // 받은 항목은 로컬과 서버가 같아짐 → 다음 저장에서 안 바뀌었으면 생략
        syncedSections.Clear();
        foreach (var pair in sections)
            syncedSections[pair.Key] = pair.Value;
        int rev = RevFromSnapshot(snapshot);
        SetLocalRev(uid, rev);
        loginSyncedUid = uid;
        Debug.Log($"[FirebaseDatabase] 유저 데이터 불러오기 완료 ({sections.Count}개 항목, rev {rev})");
        return true;
    }

    // ---------- (2026-12-25) 로그인 때 저장 번호 비교 ----------
    public enum SyncResult
    {
        Failed,       // 서버 확인 실패 (네트워크 등)
        NoServerData, // 서버에 저장된 데이터 없음 → 로컬 그대로
        UpToDate,     // 서버 번호 == 이 기기 번호 → 안 받음
        Loaded,       // 번호가 달라서 받아서 덮어씀
        ServerDiffers, // 서버 번호가 다른데 받지 않음 (allowLoad false)
    }

    string loginSyncedUid; // 서버 번호 확인을 끝낸 uid. 이 uid로만 자동 저장

    public bool IsLoginSynced
    {
        get
        {
            string uid = FirebaseManager.Instance?.firebaseAuth?.UserId;
            return !string.IsNullOrEmpty(uid) && uid == loginSyncedUid;
        }
    }

    static int GetLocalRev(string uid) => string.IsNullOrEmpty(uid) ? 0 : PlayerPrefs.GetInt(REV_PREFS_KEY + uid, 0);

    static void SetLocalRev(string uid, int rev)
    {
        if (string.IsNullOrEmpty(uid))
            return;
        PlayerPrefs.SetInt(REV_PREFS_KEY + uid, rev);
        PlayerPrefs.Save();
    }

    // rev가 없는 예전 저장(번호 도입 전)은 savedAt이 있으면 1로 봄
    static int RevFromSnapshot(Firebase.Database.DataSnapshot userSnapshot)
    {
        var rev = userSnapshot.Child(REV_KEY);
        if (rev.Exists && rev.Value != null)
            return Convert.ToInt32(rev.Value);
        return userSnapshot.Child(SAVED_AT_KEY).Exists ? 1 : 0;
    }

    async UniTask<int> ReadServerRevAsync(Firebase.Database.DatabaseReference userRef)
    {
        var rev = await userRef.Child(REV_KEY).GetValueAsync().AsUniTask().Timeout(READ_TIMEOUT);
        if (rev.Exists && rev.Value != null)
            return Convert.ToInt32(rev.Value);
        var savedAt = await userRef.Child(SAVED_AT_KEY).GetValueAsync().AsUniTask().Timeout(READ_TIMEOUT);
        return savedAt.Exists ? 1 : 0;
    }

    // 로그인 직후: 서버 저장 번호(rev)만 읽어 이 기기가 아는 번호와 다를 때만 전체를 받음.
    // allowLoad false = 확인만 (자동 저장 전 확인용, 게임 중에 데이터를 바꾸지 않음)
    public async UniTask<SyncResult> SyncOnLoginAsync(bool allowLoad = true)
    {
        await UniTask.WaitWhile(() => IsBusy);
        IsBusy = true;
        try
        {
            var (userRef, uid) = await GetUserRefAsync(assignIfMissing: false);
            if (string.IsNullOrEmpty(uid))
                return SyncResult.Failed;
            if (userRef == null)
            {
                loginSyncedUid = uid; // 샤드 배정 없음 = 한 번도 저장 안 한 계정
                Debug.Log("[FirebaseDatabase] 로그인 확인 : 서버 데이터 없음");
                return SyncResult.NoServerData;
            }

            int serverRev = await ReadServerRevAsync(userRef);
            int localRev = GetLocalRev(uid);
            if (serverRev == 0)
            {
                loginSyncedUid = uid; // 서버에 저장 기록 없음 (삭제 등) → 로컬 유지, 다음 저장 때 올라감
                Debug.Log("[FirebaseDatabase] 로그인 확인 : 서버 데이터 없음");
                return SyncResult.NoServerData;
            }
            if (serverRev == localRev)
            {
                loginSyncedUid = uid;
                Debug.Log($"[FirebaseDatabase] 로그인 확인 : 같음 (rev {serverRev}) → 안 받음");
                return SyncResult.UpToDate;
            }

            if (!allowLoad)
            {
                Debug.LogWarning($"[FirebaseDatabase] 서버 번호가 다름 (서버 rev {serverRev}, 기기 rev {localRev})");
                return SyncResult.ServerDiffers;
            }

            Debug.Log($"[FirebaseDatabase] 로그인 확인 : 번호가 다름 (서버 rev {serverRev}, 기기 rev {localRev}) → 받음");
            if (await LoadCoreAsync(userRef, uid))
                return SyncResult.Loaded;
            loginSyncedUid = uid; // 번호는 있는데 data가 빔 → 로컬 유지
            return SyncResult.NoServerData;
        }
        catch (Exception e)
        {
            Debug.LogError($"[FirebaseDatabase] 로그인 확인 실패 : {e}");
            return SyncResult.Failed;
        }
        finally
        {
            IsBusy = false;
        }
    }
}
