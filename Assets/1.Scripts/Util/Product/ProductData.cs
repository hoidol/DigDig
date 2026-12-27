using UnityEngine;
[System.Serializable]
public class ProductData
{
    public string key;
    // (2026-12-26) 인앱 상품 ID는 스토어마다 따로 (ProductData.csv AndroidProductId · IosProductId 열)
    [UnityEngine.Serialization.FormerlySerializedAs("productId")]
    public string androidProductId;
    public string iosProductId;
    // 지금 플랫폼의 상품 ID (에디터 = 선택한 빌드 타깃). 값을 넣으면 둘 다 같은 ID
    public string productId
    {
#if UNITY_IOS
        get => iosProductId;
#else
        get => androidProductId;
#endif
        set => androidProductId = iosProductId = value;
    }
    // 상품 설명 = 번역 시트 Product.{key}.Desc
    public static string GetDesc(string key) => TranslateManager.GetText($"Product.{key}.Desc");
    // public string adId; //광고용
    public CurrencyType currencyType;
    // (2026-11-27) 인앱 상품 종류 (ProductData.csv ProductType 열: NonConsumable / Consumable / Subscription). 인앱이 아니면 안 씀
    public UnityEngine.Purchasing.ProductType productType = UnityEngine.Purchasing.ProductType.NonConsumable;
    public float price; // 재화 = 개수, 인앱 = 스토어 가격을 못 받을 때 표시용(USD)
    public string GetPriceToString()
    {
        // 인앱 매니저가 아직 없으면(StartSetting에서 생성 안 함) price 그대로
        if (!string.IsNullOrEmpty(productId) && InAppPurchaseManager.Instance != null)
        {
            string formattedPrice = InAppPurchaseManager.Instance.GetFormattedPrice(productId);
            if (!string.IsNullOrEmpty(formattedPrice))
            {
                return formattedPrice;
            }
        }
        if (currencyType == CurrencyType.InApp)
            return $"${price:0.##}";
        return Mathf.RoundToInt(price).ToString();
    }
}
