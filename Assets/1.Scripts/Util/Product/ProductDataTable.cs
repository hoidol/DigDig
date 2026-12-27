using System.Collections.Generic;
using UnityEngine;

// 상품 데이터. Json/ProductData.csv 한 행 = 상품 하나 (Key, AndroidProductId, IosProductId, CurrencyType, Price, ProductType)
// (2026-11-27) 인앱 상품의 스토어 ID·종류도 CSV가 원본 (AndroidProductId·IosProductId·ProductType 열, 이전엔 InAppProductInfo 코드 목록)
// DataTableImporter가 CSV → Resources/ProductData.asset, ProductManager가 시작할 때 불러옴
public class ProductDataTable : ScriptableObject
{
    public const string RESOURCE_PATH = "ProductData";

    static ProductDataTable instance;
    public static ProductDataTable Instance
    {
        get
        {
            if (instance == null)
                instance = Resources.Load<ProductDataTable>(RESOURCE_PATH);
            return instance;
        }
    }

    public List<ProductData> productDatas = new List<ProductData>();

#if UNITY_EDITOR
    const string ASSET_PATH = "Assets/Resources/" + RESOURCE_PATH + ".asset";

    // 에셋이 없으면 만든 뒤 CSV 반영 (DataTableImporter에서 호출)
    public static int ImportAsset()
    {
        var data = UnityEditor.AssetDatabase.LoadAssetAtPath<ProductDataTable>(ASSET_PATH);
        if (data == null)
        {
            data = CreateInstance<ProductDataTable>();
            UnityEditor.AssetDatabase.CreateAsset(data, ASSET_PATH);
        }
        data.LoadData();
        return 1;
    }

    public void LoadData()
    {
        TableReader table = TableReader.Load("ProductData.csv");
        if (table == null) return;

        var datas = new List<ProductData>();
        foreach (TableReader.Row row in table.rows)
        {
            string key = row.Get("key");
            if (string.IsNullOrEmpty(key))
                continue;
            if (!row.TryGetEnum("currencyType", out CurrencyType currencyType))
            {
                Debug.LogWarning($"[ProductDataTable] {row.lineNumber}줄 {key} currencyType '{row.Get("currencyType")}' 없음 (무시)");
                continue;
            }

            var data = new ProductData { key = key, currencyType = currencyType };
            if (row.TryGetFloat("price", out float price)) data.price = price;
            if (currencyType == CurrencyType.InApp)
            {
                data.androidProductId = row.Get("androidProductId");
                data.iosProductId = row.Get("iosProductId");
                if (string.IsNullOrEmpty(data.androidProductId))
                    Debug.LogWarning($"[ProductDataTable] {row.lineNumber}줄 {key} 인앱 상품인데 AndroidProductId 없음 → Android 결제 불가");
                if (string.IsNullOrEmpty(data.iosProductId))
                    Debug.LogWarning($"[ProductDataTable] {row.lineNumber}줄 {key} 인앱 상품인데 IosProductId 없음 → iOS 결제 불가");
                string typeText = row.Get("productType");
                if (!string.IsNullOrEmpty(typeText))
                {
                    if (System.Enum.TryParse(typeText, true, out UnityEngine.Purchasing.ProductType productType))
                        data.productType = productType;
                    else
                        Debug.LogWarning($"[ProductDataTable] {row.lineNumber}줄 {key} ProductType '{typeText}' 알 수 없음 → NonConsumable");
                }
            }
            datas.Add(data);
        }
        productDatas = datas;
        UnityEditor.EditorUtility.SetDirty(this);
        Debug.Log($"[ProductDataTable] LoadData 완료 ({datas.Count}개)");
    }
#endif
}
