using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEngine;

// (2026-12-23) 앱 용량 줄이기: Tools/subset-fonts.py로 폰트 원본을 줄인 뒤 실행
// 글자 번호(glyph index)가 바뀌므로 에디터에 쌓인 동적 글자·아틀라스를 비움 (빌드 때도 비워지지만 에디터 화면이 깨지지 않게)
// hippie는 한글 2350자만 남기므로 없는 글자는 Main_Regular로 보이게 Fallback 연결
public static class SubsetFontTool
{
    static readonly string[] FONT_ASSETS =
    {
        "Assets/Resources/Font/CJK/NotoSansJP-Medium SDF.asset",
        "Assets/Resources/Font/CJK/NotoSansSC-Medium SDF.asset",
        "Assets/Resources/Font/CJK/NotoSansTC-Medium SDF.asset",
        "Assets/Font/hippie SDF.asset",
    };
    const string HIPPIE = "Assets/Font/hippie SDF.asset";
    const string MAIN_REGULAR = "Assets/Font/Main_Regular SDF.asset";

    [MenuItem("Tools/Translate/Clear Subset Font Atlases")]
    public static void ClearAll()
    {
        foreach (string path in FONT_ASSETS)
        {
            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
            if (font == null)
            {
                Debug.LogWarning($"[SubsetFontTool] 없음: {path}");
                continue;
            }
            font.ClearFontAssetData(true);
            EditorUtility.SetDirty(font);
        }

        var hippie = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(HIPPIE);
        var main = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(MAIN_REGULAR);
        if (hippie != null && main != null)
        {
            hippie.fallbackFontAssetTable ??= new List<TMP_FontAsset>();
            if (!hippie.fallbackFontAssetTable.Contains(main))
                hippie.fallbackFontAssetTable.Add(main);
            EditorUtility.SetDirty(hippie);
        }

        AssetDatabase.SaveAssets();
        Debug.Log("[SubsetFontTool] 줄인 폰트 아틀라스 비움 + hippie Fallback = Main_Regular");
    }
}
