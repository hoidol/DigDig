using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

// (2026-12-24 사용자) 베트남어 폰트 에셋 만들기: Resources/Font/VI/BeVietnamPro-SemiBold.ttf → 같은 폴더 "… SDF.asset"
// Dynamic, 빌드 때 동적 글자 비움. 샘플 크기·여백 비율 = Main_Regular SDF(37·9)와 같게 (외곽선 두께가 같아 보이게)
// Fallback = Main_Regular SDF (베트남어 화면에서도 한글 닉네임 등이 보이게). 이미 있으면 그대로 둠
public static class VietnameseFontBuilder
{
    const string DIR = "Assets/Resources/Font/VI/";
    const string FONT_FILE = "BeVietnamPro-SemiBold.ttf";
    const int SAMPLING_SIZE = 74;
    const int PADDING = 18;
    const int ATLAS_SIZE = 2048;
    const string KOREAN_FALLBACK = "Assets/Font/Main_Regular SDF.asset";

    [MenuItem("Tools/Translate/Create Vietnamese Font")]
    public static void Build()
    {
        string name = System.IO.Path.GetFileName(VietnameseFont.RESOURCE_PATH);
        string assetPath = DIR + name + ".asset";
        var asset = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(assetPath);
        if (asset != null)
        {
            Debug.Log($"[VietnameseFontBuilder] 이미 있음: {assetPath}");
            return;
        }
        var font = AssetDatabase.LoadAssetAtPath<Font>(DIR + FONT_FILE);
        if (font == null)
        {
            Debug.LogError($"[VietnameseFontBuilder] 폰트 파일 없음: {DIR + FONT_FILE}");
            return;
        }
        asset = TMP_FontAsset.CreateFontAsset(font, SAMPLING_SIZE, PADDING, GlyphRenderMode.SDFAA, ATLAS_SIZE, ATLAS_SIZE, AtlasPopulationMode.Dynamic, true);
        asset.name = name;
        AssetDatabase.CreateAsset(asset, assetPath);
        Texture2D tex = asset.atlasTexture;
        tex.name = name + " Atlas";
        AssetDatabase.AddObjectToAsset(tex, asset);
        asset.material.name = name + " Material";
        AssetDatabase.AddObjectToAsset(asset.material, asset);
        var korean = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(KOREAN_FALLBACK);
        if (korean != null)
            asset.fallbackFontAssetTable = new System.Collections.Generic.List<TMP_FontAsset> { korean };
        var so = new SerializedObject(asset);
        SerializedProperty clear = so.FindProperty("m_ClearDynamicDataOnBuild");
        if (clear != null)
            clear.boolValue = true;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(asset);
        AssetDatabase.SaveAssets();
        Debug.Log($"[VietnameseFontBuilder] 생성: {assetPath}");
    }
}
