using System;
using Cysharp.Threading.Tasks;
using UnityEngine;

// (2026-12-28 사용자) 닉네임·클리어 팁 2차 검사 = Firebase 함수 checkText (서버 규칙 + OpenAI 무료 Moderation API, 원본 firebase/functions/index.js)
// - 1차 = 앱의 금칙어 목록(ClearTipManager.MaskNow). 1차를 통과한 글을 저장하기 직전에만 부름 (화면에 보일 때마다 부르지 않음)
// - 서버·네트워크 오류 = Unavailable → 부르는 쪽은 통과시킴 (서버 장애로 닉네임을 못 정하거나 팁을 못 남기는 일 없게, 신고로 보완)
// - 에디터엔 Firebase가 없음 → Unavailable (테스트는 CheckForTest)
public static class TextModeration
{
    public const string FUNCTION_NAME = "checkText";

    public enum Kind { Nickname, Tip }

    public enum Result
    {
        Allowed,     // 통과
        Rejected,    // 부적절 → 저장 안 함
        Unavailable, // 검사 못 함 → 통과로 처리
    }

    public static Func<Kind, string, Result> CheckForTest;

    [Serializable] class RequestData { public string kind; public string text; }
    [Serializable] class ResponseBody { public ResponseData result; }
    [Serializable] class ResponseData { public bool allowed; public string category; }

    public static async UniTask<Result> CheckAsync(Kind kind, string text)
    {
        if (CheckForTest != null)
            return CheckForTest(kind, text);
        if (Application.isEditor || string.IsNullOrWhiteSpace(text))
            return Result.Unavailable;

        string json = JsonUtility.ToJson(new RequestData { kind = kind == Kind.Nickname ? "nickname" : "tip", text = text });
        FirebaseCallable.Response res = await FirebaseCallable.CallAsync(FUNCTION_NAME, json);
        if (!res.ok)
            return Result.Unavailable;
        ResponseBody body = null;
        try { body = JsonUtility.FromJson<ResponseBody>(res.text); }
        catch (Exception e) { Debug.LogWarning($"[TextModeration] 응답 해석 실패 : {e.Message}"); }
        if (body?.result == null)
            return Result.Unavailable;
        if (!body.result.allowed)
            Debug.Log($"[TextModeration] 거부 ({kind}, {body.result.category}) : {text}");
        return body.result.allowed ? Result.Allowed : Result.Rejected;
    }

    public static bool IsAllowed(Result r) => r != Result.Rejected;
}
