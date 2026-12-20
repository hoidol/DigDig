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
public class NotificationManager : MonoBehaviour
{
    public const int DAILY_HOUR = 20;
    const string ANDROID_CHANNEL_ID = "daily_reminder";
    const int ANDROID_DAILY_ID = 2000;
    const string IOS_DAILY_ID = "daily_reminder";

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

    // 다음 저녁 8시 (오늘 8시가 지났으면 내일)
    public static DateTime NextFireTime(DateTime now)
    {
        DateTime t = now.Date.AddHours(DAILY_HOUR);
        return t > now ? t : t.AddDays(1);
    }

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
#else
        Debug.Log($"[NotificationManager] (에디터) 매일 {DAILY_HOUR}시 알림 예약 생략: {title} / {subtitle} / {body}");
#endif
    }
}
