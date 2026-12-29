using System;
using Cysharp.Threading.Tasks;
using UnityEngine;

// (2026-12-28 사용자) 유저 신고 = Firebase 함수 reportUser (원본 firebase/functions/index.js)
// - 서버 기록: 랭킹 DB reports/{대상 uid}/{신고자 uid} (콘솔에서 확인). 서로 다른 5명이 신고하면 그 유저 팁을 모두 숨김(clearTipBans)
// - 신고하면 내 화면에서도 바로 숨김(BlockedUsers) — 서버 실패와 상관없이
// - source = "tip"(클리어 팁 띠지) / "multi"(멀티 참가자)
// - (2026-12-29 사용자) 숨기기 = 함수 hideUser → 랭킹 DB blocks/{대상}/{숨긴 사람}. 신고하거나 숨긴 사람(중복 제외)이 10명·20명…이면
//   함수가 운영자 디스코드 채널로 알림 (웹훅, firebase/README.md "신고·숨김 디스코드 알림")
public static class UserReport
{
    public const string FUNCTION_NAME = "reportUser";
    public const string HIDE_FUNCTION_NAME = "hideUser"; // (2026-12-29 사용자) 숨기기도 서버에 기록 → 신고·숨김 10명마다 운영자 디스코드 알림
    public const string SOURCE_TIP = "tip";
    public const string SOURCE_MULTI = "multi";

    public static Func<string, string, string, string, string, bool> ReportForTest;

    [Serializable] class RequestData
    {
        public string targetUid;
        public string nickname;
        public string text;
        public string source;
        public string tipKey;
    }

    // 성공 = true (서버에 기록됨). 실패해도 숨기기는 이미 됨
    public static async UniTask<bool> ReportAsync(string targetUid, string nickname, string text, string source, string tipKey = null)
    {
        if (string.IsNullOrEmpty(targetUid))
            return false;
        BlockedUsers.Add(targetUid, nickname);
        if (ReportForTest != null)
            return ReportForTest(targetUid, nickname, text, source, tipKey);
        if (Application.isEditor)
        {
            Debug.Log($"[UserReport] (에디터) 신고 {targetUid} {nickname} : {text}");
            return true;
        }
        string json = JsonUtility.ToJson(new RequestData
        {
            targetUid = targetUid,
            nickname = nickname ?? "",
            text = text ?? "",
            source = source,
            tipKey = tipKey ?? "",
        });
        FirebaseCallable.Response res = await FirebaseCallable.CallAsync(FUNCTION_NAME, json);
        Debug.Log($"[UserReport] 신고 {targetUid} → {(res.ok ? "접수" : "실패")} {res.text}");
        return res.ok;
    }

    // 숨기기: 내 화면에서 바로 숨기고(BlockedUsers) 서버에 기록 (실패해도 숨기기는 됨)
    public static async UniTask<bool> HideAsync(string targetUid, string nickname, string source)
    {
        if (string.IsNullOrEmpty(targetUid))
            return false;
        BlockedUsers.Add(targetUid, nickname);
        if (Application.isEditor)
        {
            Debug.Log($"[UserReport] (에디터) 숨기기 {targetUid} {nickname}");
            return true;
        }
        string json = JsonUtility.ToJson(new RequestData { targetUid = targetUid, nickname = nickname ?? "", text = "", source = source ?? SOURCE_TIP, tipKey = "" });
        FirebaseCallable.Response res = await FirebaseCallable.CallAsync(HIDE_FUNCTION_NAME, json);
        Debug.Log($"[UserReport] 숨기기 {targetUid} → {(res.ok ? "기록" : "실패")} {res.text}");
        return res.ok;
    }
}
