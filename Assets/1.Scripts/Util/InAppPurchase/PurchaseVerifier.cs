using System;
using System.Text;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.Purchasing;

// (2026-12-18) 결제 영수증 서버 확인 = Firebase Functions verifyPurchase (원본 firebase/functions/index.js)
// - 결제가 오면(InAppPurchaseManager.HandlePurchasePending) 지급·확정 전에 여기서 확인 → Valid일 때만 지급
// - Google = 구매 토큰을 Google Play Developer API로, Apple = StoreKit 2 서명 거래(JWS)를 Apple 인증서로 서버가 확인
// - 서버는 같은 영수증을 기록해(purchases/…) 소모성 상품을 두 번 지급하지 않음
// - 호출 = Callable 함수 HTTP 규약 (POST {"data":…}, 헤더 Authorization: Bearer <Firebase ID 토큰>) → Firebase Functions SDK 없이 UnityWebRequest
// - 에디터(가짜 스토어)·테스트 결제 생략(ProductManager.SkipInAppPurchaseForTest)은 확인 없이 Valid
public static class PurchaseVerifier
{
    public const string PROJECT_ID = "dreamofslime-37cb2";
    public const string REGION = "asia-northeast3"; // 서울 (functions/index.js REGION과 같게)
    public const string FUNCTION_NAME = "verifyPurchase";
    const int TIMEOUT_SECONDS = 20;

    public static string Url => $"https://{REGION}-{PROJECT_ID}.cloudfunctions.net/{FUNCTION_NAME}";

    public enum Status
    {
        Valid,   // 진짜 결제 → 지급
        Invalid, // 서버가 가짜·취소·환불로 판정 → 지급 안 함
        Error,   // 네트워크·서버 문제 → 지급도 확정도 안 함 (다음 실행 때 스토어가 다시 보내 줌)
    }

    public struct Result
    {
        public Status status;
        public string reason;
        public long expiryTimeMillis; // 구독 만료 시각 (UTC ms, 구독이 아니면 0)
    }

    [Serializable] class RequestBody { public RequestData data; }
    [Serializable] class RequestData
    {
        public string platform;      // google / apple
        public string productId;
        public string productType;   // NonConsumable / Consumable / Subscription
        public string transactionId; // Google = 구매 토큰
        public string receipt;       // Unity IAP 통합 영수증 JSON (Google 토큰 예비)
        public string jws;           // Apple StoreKit 2 서명 거래
    }
    [Serializable] class ResponseBody { public ResponseData result; public ResponseError error; }
    [Serializable] class ResponseData { public bool valid; public string reason; public long expiryTimeMillis; }
    [Serializable] class ResponseError { public string status; public string message; }

    public static bool ShouldSkip => Application.isEditor || ProductManager.SkipInAppPurchaseForTest;

    static string Platform =>
        Application.platform == RuntimePlatform.IPhonePlayer ? "apple"
        : Application.platform == RuntimePlatform.Android ? "google"
        : null;

    public static async UniTask<Result> VerifyAsync(Product product, IOrderInfo info)
    {
        if (ShouldSkip)
            return new Result { status = Status.Valid, reason = "skip" };

        await UniTask.SwitchToMainThread();
        string platform = Platform;
        if (platform == null || product?.definition == null || info == null)
            return new Result { status = Status.Error, reason = "unsupported" };

        var user = FirebaseManager.Instance != null && FirebaseManager.Instance.firebaseAuth != null
            ? FirebaseManager.Instance.firebaseAuth.CurrentUser : null;
        if (user == null)
            return new Result { status = Status.Error, reason = "not_signed_in" };

        string idToken;
        try
        {
            idToken = await user.TokenAsync(false).AsUniTask();
            await UniTask.SwitchToMainThread();
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[IAP] ID 토큰 실패 : {e.Message}");
            return new Result { status = Status.Error, reason = "token" };
        }

        var body = new RequestBody
        {
            data = new RequestData
            {
                platform = platform,
                productId = product.definition.id,
                productType = product.definition.type.ToString(),
                transactionId = info.TransactionID,
                receipt = info.Receipt,
                jws = info.Apple?.jwsRepresentation,
            }
        };

        using var req = new UnityWebRequest(Url, UnityWebRequest.kHttpVerbPOST);
        req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(JsonUtility.ToJson(body)));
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
        if (req.result != UnityWebRequest.Result.Success)
        {
            Debug.LogWarning($"[IAP] 영수증 확인 요청 실패 ({req.responseCode}) : {req.error} {text}");
            return new Result { status = Status.Error, reason = $"http_{req.responseCode}" };
        }

        ResponseBody res = null;
        try { res = JsonUtility.FromJson<ResponseBody>(text); }
        catch (Exception e) { Debug.LogWarning($"[IAP] 영수증 확인 응답 해석 실패 : {e.Message}"); }
        if (res?.result == null)
            return new Result { status = Status.Error, reason = "bad_response" };

        Debug.Log($"[IAP] 영수증 확인 {product.definition.id} → {(res.result.valid ? "정상" : "거부")} ({res.result.reason})");
        return new Result
        {
            status = res.result.valid ? Status.Valid : Status.Invalid,
            reason = res.result.reason,
            expiryTimeMillis = res.result.expiryTimeMillis,
        };
    }
}
