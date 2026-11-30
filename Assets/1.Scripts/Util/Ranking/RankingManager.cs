using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Cysharp.Threading.Tasks;

// (2026-11-30) 랭킹 = 멀티 플레이 점수 하나 (난이도 구분 없음). 점수 = 우승 × CHAMPION_SCORE(10) + 클리어 × CLEAR_SCORE(1)
//   (1등 = 우승 + 클리어라 한 판에 11점, UserDataManager.AddMultiRecord)
// Realtime Database 랭킹 인스턴스 (FirebaseDatabaseConfig.Ranking)
// 경로 : multiRankings/{uid} = { nickname, score, champion, clear, updatedAt }
//   updatedAt : 그 점수를 처음 올린 서버 시간. 같은 점수면 먼저 달성한 사람이 위
// (이전: 난이도별 wave 랭킹 rankings/{난이도}/{uid})
//
// 갱신 정책
// - 내 기록 업로드 : 랭킹을 요청할 때마다 확인하되, 서버보다 점수가 높거나 닉네임이 바뀐 경우에만 쓴다.
// - 목록 불러오기 : 10분(REFRESH_INTERVAL_SEC)에 한 번. 캔버스를 껐다 켜도 캐시를 쓴다.
//   단, 내 점수가 올라 업로드했으면 목록에 바로 보이도록 캐시를 버리고 다시 불러온다.
// - 로그인 계정(uid)이 바뀌면 캐시 초기화.
public static class RankingManager
{
    public const int TOP_COUNT = 100;
    public const float REFRESH_INTERVAL_SEC = 600f;

    public const int CHAMPION_SCORE = 10;
    public const int CLEAR_SCORE = 1;

    const string RANKINGS_PATH = "multiRankings";
    const string NICKNAME_KEY = "nickname";
    const string SCORE_KEY = "score";
    const string CHAMPION_KEY = "champion";
    const string CLEAR_KEY = "clear";
    const string UPDATED_AT_KEY = "updatedAt";

    class UploadedInfo
    {
        public int score;
        public string nickname;
    }

    static RankingResult cache;
    static UploadedInfo uploaded;
    static bool loading;
    static string cachedUid;

    // 테스트용: 에디터에는 Firebase 네이티브 라이브러리가 없어서, 값을 넣으면 서버 대신 이 함수로 랭킹을 만든다 (기본 null)
    // 로그인 확인(RankingButton)도 건너뛰고 내 uid는 UidForTest
    public static Func<RankingResult> FetchForTest;
    public static string UidForTest;
    public static bool IsTestMode => FetchForTest != null;

    // 내 uid (로그인 전이면 null)
    public static string MyUid
    {
        get
        {
            if (IsTestMode)
                return UidForTest;
            return FirebaseManager.Instance != null && FirebaseManager.Instance.firebaseAuth != null ? FirebaseManager.Instance.firebaseAuth.UserId : null;
        }
    }

    public static int CalcScore(int champion, int clear) => Mathf.Max(0, champion) * CHAMPION_SCORE + Mathf.Max(0, clear) * CLEAR_SCORE;

    // 내 점수 (멀티 전적 기준). 멀티를 한 판도 안 했으면 0
    public static int GetMyScore()
    {
        UserData user = UserDataManager.Instance.userData;
        return CalcScore(user.multiChampion, user.multiClear);
    }

    // 멀티를 한 판이라도 했는지 (안 했으면 내 순위 "-")
    public static bool HasMyRecord() => UserDataManager.Instance.userData.multiGames > 0 || GetMyScore() > 0;

    // 내 기록 업로드 → (10분 지났으면) 랭킹 목록 불러오기. 실패 시 null (이전 캐시가 있으면 그걸 반환)
    public static async UniTask<RankingResult> GetRankingAsync()
    {
        if (IsTestMode)
            return FetchForTest();

        await UniTask.WaitWhile(() => loading); // 중복 요청 방지
        loading = true;
        try
        {
            string uid = await FirebaseManager.Instance.firebaseAuth.EnsureSignedInAsync();
            if (string.IsNullOrEmpty(uid))
                return null;

            if (uid != cachedUid)
            {
                cache = null;
                uploaded = null;
                cachedUid = uid;
            }

            bool scoreUpdated = await UploadMyRankAsync(uid);

            bool expired = cache == null || Time.realtimeSinceStartup - cache.fetchedAt >= REFRESH_INTERVAL_SEC;
            if (!expired && !scoreUpdated)
                return cache;

            RankingResult result = await FetchRankingAsync(uid);
            if (result == null)
                return cache;

            cache = result;
            return result;
        }
        catch (Exception e)
        {
            Debug.LogError($"[RankingManager] 랭킹 처리 실패 : {e}");
            return cache;
        }
        finally
        {
            loading = false;
        }
    }

    // 다음 갱신까지 남은 시간(초). 캐시 없으면 0
    public static float GetRemainRefreshSec()
    {
        if (cache == null)
            return 0;
        return Mathf.Max(0, REFRESH_INTERVAL_SEC - (Time.realtimeSinceStartup - cache.fetchedAt));
    }

    // 서버보다 점수가 높으면 점수·전적·updatedAt까지, 닉네임만 다르면 닉네임만 쓴다. 점수를 올렸으면 true
    static async UniTask<bool> UploadMyRankAsync(string uid)
    {
        int score = GetMyScore();
        if (score <= 0)
            return false; // 점수가 없으면 올리지 않음

        UserData user = UserDataManager.Instance.userData;
        string nickname = GetMyNickname(uid);
        if (uploaded != null && uploaded.score >= score && uploaded.nickname == nickname)
            return false;

        var myRef = GetRankingRef().Child(uid);
        var snapshot = await myRef.GetValueAsync().AsUniTask();
        int serverScore = snapshot.Exists ? ToInt(snapshot.Child(SCORE_KEY).Value) : 0;
        string serverNickname = snapshot.Exists ? snapshot.Child(NICKNAME_KEY).Value as string : null;

        var dic = new Dictionary<string, object>();
        if (serverNickname != nickname)
            dic[NICKNAME_KEY] = nickname;
        bool scoreUpdated = score > serverScore; // 다른 기기에서 더 높게 올린 기록은 유지
        if (scoreUpdated)
        {
            dic[SCORE_KEY] = score;
            dic[CHAMPION_KEY] = user.multiChampion;
            dic[CLEAR_KEY] = user.multiClear;
            dic[UPDATED_AT_KEY] = Firebase.Database.ServerValue.Timestamp;
        }

        if (dic.Count > 0)
        {
            if (!dic.ContainsKey(NICKNAME_KEY))
                dic[NICKNAME_KEY] = nickname; // 보안 규칙 검증(필수 필드)용으로 함께 보냄
            await myRef.UpdateChildrenAsync(dic).AsUniTask();
            Debug.Log($"[RankingManager] 내 기록 업로드 점수 {Mathf.Max(score, serverScore)} / {nickname}");
        }

        uploaded = new UploadedInfo { score = Mathf.Max(score, serverScore), nickname = nickname };
        return scoreUpdated;
    }

    static async UniTask<RankingResult> FetchRankingAsync(string uid)
    {
        var snapshot = await GetRankingRef()
            .OrderByChild(SCORE_KEY)
            .LimitToLast(TOP_COUNT)
            .GetValueAsync().AsUniTask();

        var ranks = new List<RankData>();
        foreach (var child in snapshot.Children)
        {
            ranks.Add(new RankData
            {
                uid = child.Key,
                nickname = child.Child(NICKNAME_KEY).Value as string ?? "",
                score = ToInt(child.Child(SCORE_KEY).Value),
                champion = ToInt(child.Child(CHAMPION_KEY).Value),
                clear = ToInt(child.Child(CLEAR_KEY).Value),
                updatedAt = ToLong(child.Child(UPDATED_AT_KEY).Value),
            });
        }

        Debug.Log($"[RankingManager] 랭킹 불러오기 완료 {ranks.Count}명");
        return BuildResult(ranks, uid, Time.realtimeSinceStartup);
    }

    // 순위 매기기: 점수 내림차순, 같은 점수면 먼저 달성한(updatedAt이 작은) 순. 0점은 빼고 상위 TOP_COUNT명만, 내 기록이 그 안에 있으면 my
    public static RankingResult BuildResult(IEnumerable<RankData> datas, string myUid, float fetchedAt)
    {
        List<RankData> ranks = datas.Where(e => e.score > 0).OrderByDescending(e => e.score).ThenBy(e => e.updatedAt).Take(TOP_COUNT).ToList();
        for (int i = 0; i < ranks.Count; i++)
            ranks[i].num = i + 1;

        return new RankingResult
        {
            ranks = ranks,
            my = ranks.FirstOrDefault(e => e.uid == myUid),
            fetchedAt = fetchedAt,
        };
    }

    // 내 순위가 목록 밖일 때 순위 칸 글씨: 점수가 있으면 "100+", 없으면 "-"
    public static string GetOutOfRankLabel(int myScore) => myScore > 0 ? $"{TOP_COUNT}+" : "-";

    // 닉네임이 기본값(GUID)이면 Guest#uid앞4자리
    public static string GetMyNickname(string uid)
    {
        return GetDisplayNickname(UserDataManager.Instance.userMyInfoManager.userMyInfoData.nickname, uid);
    }

    public static string GetDisplayNickname(string nickname, string uid)
    {
        if (string.IsNullOrWhiteSpace(nickname) || Guid.TryParse(nickname, out _))
            return $"Guest#{(uid ?? "????").Substring(0, Mathf.Min(4, (uid ?? "????").Length))}";
        return nickname;
    }

    static Firebase.Database.DatabaseReference GetRankingRef()
    {
        return FirebaseDatabaseConfig.Ranking.RootReference.Child(RANKINGS_PATH);
    }

    static int ToInt(object value) => value == null ? 0 : Convert.ToInt32(value);
    static long ToLong(object value) => value == null ? 0 : Convert.ToInt64(value);
}

public class RankingResult
{
    public List<RankData> ranks;
    public RankData my; // 상위 TOP_COUNT 안에 없으면 null
    public float fetchedAt; // Time.realtimeSinceStartup
}

public class RankData
{
    public int num;
    public string uid;
    public string nickname;
    public int score;     // 우승 × 10 + 클리어 × 1
    public int champion;  // 우승 횟수 (표시용)
    public int clear;     // 클리어 횟수 (표시용)
    public long updatedAt;
}
