using System;
using Cysharp.Threading.Tasks;
using UnityEngine;

// (2026-12-16 사용자) 닉네임 정하기·바꾸기 공용
// - 처음 정하기 = Title 씬 NicknamePanel (무료)
// - 바꾸기 = 로비 설정 창 [닉네임 변경] → NicknameChangeCanvas. 닉네임 변경권(인앱 NicknameChange, 소모성 $0.99) 1장 사용
//   변경권 = 결제 성공 때 +1(InAppPurchaseManager), 변경 성공 때 -1 → 결제 후 닉네임이 이미 있거나 창을 닫아도 변경권은 남음
public static class NicknameChange
{
    public static ProductData Product => ProductManager.Instance != null ? ProductManager.Instance.GetProductData(InAppProductInfo.NICKNAME_CHANGE_KEY) : null;

    static UserMyInfoManager MyInfo => UserDataManager.Instance.userMyInfoManager;

    public static int Tickets => MyInfo.NicknameTickets;

    // 서버에 묻기 전 규칙 확인 (바꾸기면 지금 닉네임과 같아도 X). 문제가 없으면 null, 있으면 번역 key
    public static string Validate(string raw, bool isChange, out string nickname)
    {
        string error = UserMyInfoManager.ValidateNickname(raw, out nickname);
        if (error != null)
            return error;
        if (isChange && NicknameRegistry.Key(nickname) == NicknameRegistry.Key(MyInfo.userMyInfoData.nickname))
            return "NicknameChange_Same";
        return null;
    }

    // 규칙 → 2차 검사(TextModeration) → 서버 선점(이전 닉네임은 비움) → 저장. useTicket이면 성공했을 때만 변경권 -1. 성공 = null, 실패 = 번역 key
    public static async UniTask<string> ApplyAsync(string raw, bool useTicket)
    {
        string error = Validate(raw, useTicket, out string nickname);
        if (error != null)
            return error;
        if (useTicket && Tickets <= 0)
            return "NicknameChange_NoTicket";
        // (2026-12-28 사용자) 2차 검사(TextModeration, 서버). 검사 못 하면(오류) 통과
        if (!TextModeration.IsAllowed(await TextModeration.CheckAsync(TextModeration.Kind.Nickname, nickname)))
            return "Nickname_Banned";
        NicknameRegistry.Result result = await NicknameRegistry.ClaimAsync(nickname, MyInfo.userMyInfoData.nickname);
        if (result != NicknameRegistry.Result.Ok)
            return result == NicknameRegistry.Result.Taken ? "Nickname_Taken" : "Nickname_CheckFailed";
        if (!MyInfo.SetNickname(nickname))
            return "Nickname_Invalid";
        if (useTicket)
            MyInfo.AddNicknameTicket(-1);
        return null;
    }

    // 변경권 1장 결제. 지급은 InAppPurchaseManager(결제 확정 때 한 번), 테스트 결제 생략이면 여기서
    public static void BuyTicket(Action<bool> done)
    {
        ProductData data = Product;
        if (data == null)
        {
            Debug.LogWarning("[NicknameChange] ProductData.csv에 NicknameChange 행이 없음");
            ToastCanvas.Toast(TranslateManager.GetText("Purchase_Unavailable"));
            done?.Invoke(false);
            return;
        }
        bool skip = ProductManager.SkipInAppPurchaseForTest;
        ProductManager.Instance.TryToBuy(data, ok =>
        {
            if (ok && skip)
                MyInfo.AddNicknameTicket();
            done?.Invoke(ok);
        });
    }

    // 표시용 가격 (스토어 가격, 못 받으면 $0.99)
    public static string PriceText => Product != null ? Product.GetPriceToString() : "$0.99";
}
