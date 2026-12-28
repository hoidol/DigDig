using System.Collections.Generic;
using System.Linq;
using UnityEngine.Purchasing;

// 인앱 결제 상품 정보.
// (2026-11-27) 원본 = ProductData.csv (Key·AndroidProductId·IosProductId·CurrencyType InApp·Price·ProductType) → 인앱 상품을 추가하면 CSV에 행만 추가.
// 여기엔 코드에서 구매 여부를 확인하는 key 상수만 둔다. PRODUCTS = ProductDataTable의 InApp 행
public static class InAppProductInfo
{
    public class Info
    {
        public readonly string key;
        public readonly string productId;
        public readonly ProductType productType;

        public Info(string key, string productId, ProductType productType)
        {
            this.key = key;
            this.productId = productId;
            this.productType = productType;
        }
    }

    // (2026-11-27) 판매 상품 4개: 광고 제거 · 게임 속도 · 기본 게임 팩 · 용사 패스 (스테이지 이용권·광고 제거/배속 패키지 삭제)
    // (2026-12-18) key 이름 변경 (ProductData.csv): RemoveAd → NoForcedAds(강제 광고 제거), BaseGamePack → PremiumGamePack, HeroPass → HeroFullEdition
    //   예전 key로 산 구매 기록은 불러올 때 새 key로 (UserPurchaseManager.MigrateKeys, OLD_KEY_RENAMES)
    public const string REMOVE_AD_KEY = "NoForcedAds"; // 강제 광고(전면)만 제거, 보상형 광고는 그대로 (ForcedAdSystem)
    public const string GAME_SPEED_UP_KEY = "GameSpeedUp"; // 구매하면 인게임 배속 5배까지
    // 프리미엄 게임팩 = 강제 광고 제거 + 게임 속도 + 모든 용사 영구 (2026-12-24, 이전 용사 패스 30일)
    public const string BASE_GAME_PACK_KEY = "PremiumGamePack";
    // 용사 패스 (2026-12-24 영구 구매, 월 구독 아님): 있으면 isFree가 아닌 용사도 모두 이용 (HeroPass). 용사 개별 상품 key = 용사 key
    public const string HERO_PASS_KEY = "HeroFullEdition";
    // (2026-12-16 사용자) 닉네임 변경권 (소모성 $0.99): 결제 = 변경권 +1 (InAppPurchaseManager.HandlePurchasePending), 설정 창 [닉네임 변경]
    public const string NICKNAME_CHANGE_KEY = "NicknameChange";
    // (2026-12-20 사용자) 상점 에너지: 인앱 $0.99 = 에너지 50 (소모성, 지급 = InAppPurchaseManager.GrantConsumable) · 광고 = 에너지 10 (하루 3번, EnergyProductPanel)
    public const string ENERGY_FULL_KEY = "EnergyFull";
    public const int ENERGY_FULL_AMOUNT = 50;
    public const string ENERGY_AD_KEY = "EnergyAd";
    public const int ENERGY_AD_AMOUNT = 10;
    public const int ENERGY_AD_DAILY_LIMIT = 3;
    // (2026-12-28 사용자) 개발자 후원 "개발자에게 커피 한 잔" (소모성 $1.99, 게임 내 보상 없음 → 감사 토스트만, DevSupportPanel)
    public const string DEV_SUPPORT_KEY = "DevSupport";

    public static readonly (string from, string to)[] OLD_KEY_RENAMES =
    {
        ("RemoveAd", REMOVE_AD_KEY), ("BaseGamePack", BASE_GAME_PACK_KEY), ("HeroPass", HERO_PASS_KEY),
    };

    // 이 중 하나라도 샀으면 효과 적용
    public static readonly string[] REMOVE_AD_KEYS = { REMOVE_AD_KEY, BASE_GAME_PACK_KEY };
    public static readonly string[] HERO_PASS_KEYS = { HERO_PASS_KEY, BASE_GAME_PACK_KEY };
    public static readonly string[] GAME_SPEED_UP_KEYS = { GAME_SPEED_UP_KEY, BASE_GAME_PACK_KEY };

    public static IReadOnlyList<Info> PRODUCTS
    {
        get
        {
            ProductDataTable table = ProductDataTable.Instance;
            if (table == null)
                return new List<Info>();
            return table.productDatas
                .Where(d => d != null && d.currencyType == CurrencyType.InApp && !string.IsNullOrEmpty(d.productId))
                .Select(d => new Info(d.key, d.productId, d.productType))
                .ToList();
        }
    }

    public static Info GetByKey(string key)
    {
        for (int i = 0; i < PRODUCTS.Count; i++)
            if (PRODUCTS[i].key == key) return PRODUCTS[i];
        return null;
    }

    public static Info GetByProductId(string productId)
    {
        for (int i = 0; i < PRODUCTS.Count; i++)
            if (PRODUCTS[i].productId == productId) return PRODUCTS[i];
        return null;
    }

    public static string GetProductId(string key) => GetByKey(key)?.productId;
}
