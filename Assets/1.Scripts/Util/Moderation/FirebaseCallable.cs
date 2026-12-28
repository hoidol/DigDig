using System;
using System.Text;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

// (2026-12-28) Firebase Callable 함수 부르기 (Functions SDK 없이, PurchaseVerifier와 같은 방식)
// - POST {"data":…}, 헤더 Authorization: Bearer <Firebase ID 토큰> → 응답 {"result":…} 또는 {"error":…}
// - 함수 원본 = firebase/functions/index.js (지역 asia-northeast3)
public static class FirebaseCallable
{
    public const string PROJECT_ID = PurchaseVerifier.PROJECT_ID;
    public const string REGION = PurchaseVerifier.REGION;
    const int TIMEOUT_SECONDS = 20;

    public static string Url(string functionName) => $"https://{REGION}-{PROJECT_ID}.cloudfunctions.net/{functionName}";

    public struct Response
    {
        public bool ok;      // HTTP 성공
        public long code;    // HTTP 코드 (0 = 보내지 못함)
        public string text;  // 응답 본문
    }

    // dataJson = data 자리에 들어갈 JSON (JsonUtility.ToJson 결과)
    public static async UniTask<Response> CallAsync(string functionName, string dataJson)
    {
        await UniTask.SwitchToMainThread();
        var user = FirebaseManager.Instance != null && FirebaseManager.Instance.firebaseAuth != null
            ? FirebaseManager.Instance.firebaseAuth.CurrentUser : null;
        if (user == null)
            return new Response { ok = false, code = 0, text = "not_signed_in" };

        string idToken;
        try
        {
            idToken = await user.TokenAsync(false).AsUniTask();
            await UniTask.SwitchToMainThread();
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[FirebaseCallable] ID 토큰 실패 ({functionName}) : {e.Message}");
            return new Response { ok = false, code = 0, text = "token" };
        }

        using var req = new UnityWebRequest(Url(functionName), UnityWebRequest.kHttpVerbPOST);
        req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes("{\"data\":" + dataJson + "}"));
        req.downloadHandler = new DownloadHandlerBuffer();
        req.SetRequestHeader("Content-Type", "application/json");
        req.SetRequestHeader("Authorization", "Bearer " + idToken);
        req.timeout = TIMEOUT_SECONDS;
        try
        {
            await req.SendWebRequest();
        }
        catch (Exception)
        {
            // 아래에서 결과 코드로 판단
        }
        string text = req.downloadHandler?.text;
        bool ok = req.result == UnityWebRequest.Result.Success;
        if (!ok)
            Debug.LogWarning($"[FirebaseCallable] {functionName} 실패 ({req.responseCode}) : {req.error} {text}");
        return new Response { ok = ok, code = req.responseCode, text = text };
    }
}
