using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using UnityEngine;

// (2026-11-30) 계정 삭제 (Google Play 계정 삭제 정책). 설정 창 [계정 삭제] → 확인 → 여기
// 순서 = 서버 데이터 → Firebase 로그인 계정 → 기기 데이터. 서버 단계가 하나라도 실패하면 계정은 남겨 둠(다시 시도 가능)
// 지우는 서버 데이터 (내 uid로 찾을 수 있는 것 전부)
// - 유저 데이터 인스턴스 users/{uid} (배정된 샤드)
// - 랭킹 인스턴스 rankings/{난이도}/{uid} · clearTips/{스테이지 key}/{uid} · shardMap/{uid}
// - 공용 인스턴스 nicknames/{닉네임 key} (내 것일 때만)
// 지우지 않는 것: 멀티 방(시작 5시간 뒤 자동 삭제) · 플레이 기록(uid 없이 해시만, 100칸 돌려쓰기로 덮어써짐)
// 보안 규칙: shardMap/{uid} 삭제 허용이 필요 (firebase/ranking.rules.json)
public static class AccountDeletion
{
    const string SHARD_PREFS_KEY = "UserDataShard_"; // FirebaseDatabase와 같은 key

    public enum Result { Ok, NotSignedIn, ServerFailed, AuthFailed }

    public static bool IsRunning { get; private set; }

    public static async UniTask<Result> DeleteAsync()
    {
        if (IsRunning)
            return Result.ServerFailed;
        IsRunning = true;
        try
        {
            FirebaseAuth auth = FirebaseManager.Instance != null ? FirebaseManager.Instance.firebaseAuth : null;
            if (auth == null || !auth.IsReady || !auth.IsSignedIn)
                return Result.NotSignedIn;
            string uid = auth.UserId;

            if (!await DeleteServerDataAsync(uid))
                return Result.ServerFailed;

            if (!await auth.DeleteCurrentUserAsync())
                return Result.AuthFailed;

            DeleteLocalData();
            return Result.Ok;
        }
        finally
        {
            IsRunning = false;
        }
    }

    static async UniTask<bool> DeleteServerDataAsync(string uid)
    {
        try
        {
            // 1. 유저 데이터 (샤드 기록이 없으면 서버에 저장한 적 없음)
            var shardRef = FirebaseDatabaseConfig.ShardMap.RootReference.Child(FirebaseDatabaseConfig.SHARD_MAP_PATH).Child(uid);
            var shardSnap = await shardRef.GetValueAsync().AsUniTask();
            if (shardSnap.Exists)
            {
                int shard = Convert.ToInt32(shardSnap.Value);
                if (shard >= 0 && shard < FirebaseDatabaseConfig.USERDATA_URLS.Length)
                    await FirebaseDatabaseConfig.UserData(shard).RootReference.Child("users").Child(uid).RemoveValueAsync().AsUniTask();
            }

            // 2. 랭킹 · 클리어 팁 (한 번에 여러 경로 삭제)
            var updates = new Dictionary<string, object>();
            foreach (DifficultyType d in Enum.GetValues(typeof(DifficultyType)))
                updates[$"rankings/{d}/{uid}"] = null;
            foreach (string stageKey in GetStageKeys())
                updates[$"clearTips/{stageKey}/{uid}"] = null;
            await FirebaseDatabaseConfig.Ranking.RootReference.UpdateChildrenAsync(updates).AsUniTask();

            // 3. 닉네임 선점 (내 것일 때만)
            string nickname = UserDataManager.Instance != null ? UserDataManager.Instance.userMyInfoManager?.userMyInfoData?.nickname : null;
            string key = NicknameRegistry.Key(nickname);
            if (!string.IsNullOrEmpty(key) && !Guid.TryParse(nickname, out _) && key.IndexOfAny(NicknameRegistry.FORBIDDEN_CHARS) < 0)
            {
                var nickRef = FirebaseDatabaseConfig.Shared.RootReference.Child("nicknames").Child(key);
                var nickSnap = await nickRef.GetValueAsync().AsUniTask();
                if (nickSnap.Exists && nickSnap.Value as string == uid)
                    await nickRef.RemoveValueAsync().AsUniTask();
            }

            // 4. 샤드 배정 기록 (마지막: 앞 단계가 실패하면 다시 시도할 때 유저 데이터를 찾아야 해서)
            await shardRef.RemoveValueAsync().AsUniTask();
            PlayerPrefs.DeleteKey(SHARD_PREFS_KEY + uid);

            Debug.Log("[AccountDeletion] 서버 데이터 삭제 완료");
            return true;
        }
        catch (Exception e)
        {
            Debug.LogError($"[AccountDeletion] 서버 데이터 삭제 실패 : {e}");
            return false;
        }
    }

    static IEnumerable<string> GetStageKeys()
    {
        var keys = new HashSet<string>();
        if (StageManager.Instance != null && StageManager.Instance.allStageDatas != null)
            foreach (StageData s in StageManager.Instance.allStageDatas)
                if (s != null)
                    keys.Add(StageData.MakeKey(s.order, s.difficulty));
        // 스테이지 데이터를 못 읽었을 때도 기본 스테이지는 지움
        foreach (DifficultyType d in Enum.GetValues(typeof(DifficultyType)))
            keys.Add(StageData.MakeKey(StageData.FIRST_STAGE_ORDER, d));
        return keys;
    }

    // 기기 데이터: 저장 파일 · PlayerPrefs(튜토리얼·설정 등) · 분석 ID. 이후 앱이 꺼질 때까지 저장 안 함
    static void DeleteLocalData()
    {
        SaveManager.DeleteAllLocalData();
        PlayerPrefs.DeleteAll();
        PlayerPrefs.Save();
#if !UNITY_EDITOR
        try
        {
            Firebase.Analytics.FirebaseAnalytics.ResetAnalyticsData();
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[AccountDeletion] 분석 데이터 초기화 실패 : {e.Message}");
        }
#endif
        Debug.Log("[AccountDeletion] 기기 데이터 삭제 완료");
    }
}
