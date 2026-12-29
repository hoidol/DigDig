using System;
using System.Collections;
using UnityEngine;
#if UNITY_ANDROID && !UNITY_EDITOR
using Unity.Notifications.Android;
#elif UNITY_IOS && !UNITY_EDITOR
using Unity.Notifications.iOS;
#endif

// (2026-12-19 사용자) 매일 저녁 8시(기기 시간 = 나라마다 그 나라 저녁 8시) 앱 알림
//   제목 "🆘 도와주세요!" · 내용 "마을로 괴물들이 다가오고 있어요! 👹🏘️" · iOS 부제목 "👣 쿵쿵쿵!" (Android는 부제목 칸이 없어 제목·내용만)
//   글씨 = 번역 Noti_Daily_Title / Noti_Daily_Subtitle / Noti_Daily_Body (예약할 때의 게임 언어)
//   앱 시작(권한 요청 뒤)·앱이 백그라운드로 갈 때마다 다시 예약 → 언어를 바꿔도 다음 알림에 반영, 같은 ID라 겹치지 않음
//   패키지 = com.unity.mobile.notifications. 에디터에선 아무것도 안 함
// (2026-12-22 사용자) 매일 밤 10시 "같이 플레이해요" 알림 추가 — (2026-12-29 사용자) 레벨과 상관없이 모든 유저 (이전: Lv.3 이상)
//   번역 Noti_Multi_Title / Noti_Multi_Subtitle(iOS만) / Noti_Multi_Body. 레벨이 모자라면 예약을 지움
//   레벨은 예약할 때(앱 시작·백그라운드로 갈 때) 확인 → Lv.3이 된 뒤 처음 백그라운드로 갈 때부터 예약됨
public class NotificationManager : MonoBehaviour
{
    public const int DAILY_HOUR = 20;
    public const int MULTI_HOUR = 22;
    const string ANDROID_CHANNEL_ID = "daily_reminder";
    const int ANDROID_DAILY_ID = 2000;
    const int ANDROID_MULTI_ID = 2001;
    const string IOS_DAILY_ID = "daily_reminder";
    const string IOS_MULTI_ID = "multi_reminder";

    static NotificationManager instance;
    bool permissionDone;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        if (instance != null)
            return;
        var go = new GameObject(nameof(NotificationManager));
        DontDestroyOnLoad(go);
        instance = go.AddComponent<NotificationManager>();
    }

    IEnumerator Start()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        AndroidNotificationCenter.RegisterNotificationChannel(new AndroidNotificationChannel
        {
            Id = ANDROID_CHANNEL_ID,
            Name = TranslateManager.GetText("Noti_ChannelName"),
            Description = TranslateManager.GetText("Noti_ChannelDesc"),
            Importance = Importance.Default,
            EnableVibration = true,
        });
        var request = new PermissionRequest(); // Android 13+ 알림 권한 (이미 정했으면 바로 끝남)
        while (request.Status == PermissionStatus.RequestPending)
            yield return null;
#elif UNITY_IOS && !UNITY_EDITOR
        using (var request = new AuthorizationRequest(AuthorizationOption.Alert | AuthorizationOption.Badge | AuthorizationOption.Sound, false))
        {
            while (!request.IsFinished)
                yield return null;
        }
#else
        yield return null;
#endif
        permissionDone = true;
        ScheduleDaily();
    }

    void OnApplicationPause(bool paused)
    {
        if (paused && permissionDone)
            ScheduleDaily();
    }

    // 다음 hour시 정각 (오늘 그 시각이 지났으면 내일)
    public static DateTime NextFireTime(DateTime now, int hour = DAILY_HOUR)
    {
        DateTime t = now.Date.AddHours(hour);
        return t > now ? t : t.AddDays(1);
    }

    static int UserLevel => UserDataManager.Instance != null ? UserDataManager.Instance.userMyInfoManager?.userMyInfoData?.lv ?? 0 : 0;

    public static bool IsMultiNotiOn(int userLevel) => true; // (2026-12-29 사용자) 레벨과 상관없이 모든 유저에게 (이전: 멀티 해금 레벨 이상)

    public static void ScheduleDaily()
    {
        string title = TranslateManager.GetText("Noti_Daily_Title");
        string body = TranslateManager.GetText("Noti_Daily_Body");
        string subtitle = TranslateManager.GetText("Noti_Daily_Subtitle");
#if UNITY_ANDROID && !UNITY_EDITOR
        var n = new AndroidNotification
        {
            Title = title,
            Text = body,
            FireTime = NextFireTime(DateTime.Now),
            RepeatInterval = TimeSpan.FromDays(1),
            ShowInForeground = false,
            SmallIcon = "icon_small",
            LargeIcon = "icon_large",
        };
        AndroidNotificationCenter.SendNotificationWithExplicitID(n, ANDROID_CHANNEL_ID, ANDROID_DAILY_ID); // 같은 ID = 이전 예약 교체
        if (IsMultiNotiOn(UserLevel))
        {
            AndroidNotificationCenter.SendNotificationWithExplicitID(new AndroidNotification
            {
                Title = TranslateManager.GetText("Noti_Multi_Title"),
                Text = TranslateManager.GetText("Noti_Multi_Body"),
                FireTime = NextFireTime(DateTime.Now, MULTI_HOUR),
                RepeatInterval = TimeSpan.FromDays(1),
                ShowInForeground = false,
                SmallIcon = "icon_small",
                LargeIcon = "icon_large",
            }, ANDROID_CHANNEL_ID, ANDROID_MULTI_ID);
        }
        else
            AndroidNotificationCenter.CancelScheduledNotification(ANDROID_MULTI_ID);
#elif UNITY_IOS && !UNITY_EDITOR
        iOSNotificationCenter.RemoveScheduledNotification(IOS_DAILY_ID);
        iOSNotificationCenter.ScheduleNotification(new iOSNotification
        {
            Identifier = IOS_DAILY_ID,
            Title = title,
            Subtitle = subtitle,
            Body = body,
            ShowInForeground = false,
            Trigger = new iOSNotificationCalendarTrigger { Hour = DAILY_HOUR, Minute = 0, Repeats = true }, // 기기 현지 시간
        });
        iOSNotificationCenter.RemoveScheduledNotification(IOS_MULTI_ID);
        if (IsMultiNotiOn(UserLevel))
        {
            iOSNotificationCenter.ScheduleNotification(new iOSNotification
            {
                Identifier = IOS_MULTI_ID,
                Title = TranslateManager.GetText("Noti_Multi_Title"),
                Subtitle = TranslateManager.GetText("Noti_Multi_Subtitle"),
                Body = TranslateManager.GetText("Noti_Multi_Body"),
                ShowInForeground = false,
                Trigger = new iOSNotificationCalendarTrigger { Hour = MULTI_HOUR, Minute = 0, Repeats = true },
            });
        }
#else
        Debug.Log($"[NotificationManager] (에디터) 매일 {DAILY_HOUR}시 알림 예약 생략: {title} / {subtitle} / {body}");
        if (IsMultiNotiOn(UserLevel))
            Debug.Log($"[NotificationManager] (에디터) 매일 {MULTI_HOUR}시 멀티 알림 예약 생략: {TranslateManager.GetText("Noti_Multi_Title")} / {TranslateManager.GetText("Noti_Multi_Body")}");
#endif
    }
}
