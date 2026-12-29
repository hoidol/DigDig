using System;
using Cysharp.Threading.Tasks;
using UnityEngine;

// (2026-12-19 사용자) 타이틀 앱 버전 체크
// 서버 = 게임 수치 DB(FirebaseDatabaseConfig.GameData: 출시 gamedata-prod, 에디터·테스트 gamedata-dev)의 appVersion 칸
//   appVersion = { minVersion: "1.0.3"     (이보다 낮으면 업데이트해야 들어감 = 강제),
//                  latestVersion: "1.0.4"  (이보다 낮으면 [업데이트]/[나중에] 권장),
//                  androidStoreUrl, iosStoreUrl (비우면 Android = Play 스토어 기본 주소, iOS = 안내만) }
//   gameData 칸은 올릴 때 통째로 덮어써서 따로 둠. 올리기 = 에디터 창 Tools/Data/Remote Game Data 아래 '앱 버전'
//   규칙 = firebase/gamedata-prod.rules.json의 appVersion 읽기 허용 (콘솔에 게시해야 앱이 읽음)
// 서버에 없거나 못 읽으면(시간 초과·오프라인) 그냥 통과 → 서버 문제로 게임에 못 들어가는 일은 없음
public static class AppVersionCheck
{
    public const string ROOT_PATH = "appVersion";
    public const string MIN_KEY = "minVersion";
    public const string LATEST_KEY = "latestVersion";
    public const string ANDROID_URL_KEY = "androidStoreUrl";
    public const string IOS_URL_KEY = "iosStoreUrl";
    public const string DISCORD_URL_KEY = "discordUrl"; // (2026-12-29 사용자) 멀티 운영자 채팅의 디스코드 초대 주소 (MultiChat.DiscordUrl, 비우면 코드 기본값)
    public const float TIMEOUT_SEC = 4f;

    public enum Result { Ok, Optional, Required }

    public struct Info
    {
        public Result result;
        public string current, min, latest, storeUrl;
    }

    public static async UniTask<Info> CheckAsync()
    {
        var info = new Info { result = Result.Ok, current = Application.version };
        try
        {
            if (FirebaseManager.Instance == null || !await FirebaseManager.Instance.WaitInitAsync())
                return info;
            var snap = await FirebaseDatabaseConfig.GameData.RootReference.Child(ROOT_PATH).GetValueAsync().AsUniTask()
                .Timeout(TimeSpan.FromSeconds(TIMEOUT_SEC));
            if (snap == null || !snap.Exists)
                return info;
            info.min = Str(snap, MIN_KEY);
            info.latest = Str(snap, LATEST_KEY);
            info.storeUrl = Str(snap, Application.platform == RuntimePlatform.IPhonePlayer ? IOS_URL_KEY : ANDROID_URL_KEY);
            MultiChat.DiscordUrlOverride = Str(snap, DISCORD_URL_KEY);
            if (Compare(info.current, info.min) < 0)
                info.result = Result.Required;
            else if (Compare(info.current, info.latest) < 0)
                info.result = Result.Optional;
            Debug.Log($"[AppVersionCheck] 앱 {info.current} · 최소 {info.min ?? "-"} · 최신 {info.latest ?? "-"} → {info.result}");
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[AppVersionCheck] 버전 정보를 못 읽음 → 통과 : {e.Message}");
        }
        return info;
    }

    static string Str(Firebase.Database.DataSnapshot s, string key)
    {
        var c = s.Child(key);
        string v = c != null && c.Exists ? Convert.ToString(c.Value)?.Trim() : null;
        return string.IsNullOrEmpty(v) ? null : v;
    }

    // a < b → 음수, 같으면 0, a > b → 양수. 점으로 나눈 숫자("1.2", "1.2.3")끼리 비교, 비었거나 숫자가 아니면 0(체크 안 함)
    public static int Compare(string a, string b)
    {
        if (string.IsNullOrWhiteSpace(a) || string.IsNullOrWhiteSpace(b))
            return 0;
        string[] pa = a.Trim().Split('.'), pb = b.Trim().Split('.');
        int n = Math.Max(pa.Length, pb.Length);
        for (int i = 0; i < n; i++)
        {
            int x = 0, y = 0;
            if (i < pa.Length && !int.TryParse(pa[i], out x))
                return 0;
            if (i < pb.Length && !int.TryParse(pb[i], out y))
                return 0;
            if (x != y)
                return x < y ? -1 : 1;
        }
        return 0;
    }

    // 스토어 열기 (서버 주소 → 없으면 Android = Play 스토어 앱 페이지)
    public static void OpenStore(string configuredUrl)
    {
        string url = configuredUrl;
        if (string.IsNullOrEmpty(url) && Application.platform != RuntimePlatform.IPhonePlayer)
            url = "https://play.google.com/store/apps/details?id=" + Application.identifier;
        if (string.IsNullOrEmpty(url))
        {
            Debug.LogWarning("[AppVersionCheck] 스토어 주소 없음 → Remote Game Data 창 '앱 버전'에 iosStoreUrl 입력");
            return;
        }
        Application.OpenURL(url);
    }
}
