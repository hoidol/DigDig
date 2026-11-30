using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

// (2026-11-30) 일본어·중국어 보조 폰트 에셋 만들기
// Resources/Font/CJK/NotoSans{JP,SC,TC}-Medium.otf → 같은 폴더 "… SDF.asset" (Dynamic, 여러 아틀라스, 빌드 때 동적 글자 비움)
// → TMP Settings 전역 Fallback 목록에 등록 (모든 TMP 폰트가 없는 글자를 여기서 가져옴). 이미 있으면 그대로 두고 등록만
public static class CjkFontBuilder
{
    const string DIR = "Assets/Resources/" + CjkFontFallback.RESOURCE_DIR;
    const int SAMPLING_SIZE = 90;  // hippie SDF와 같은 크기·여백
    const int PADDING = 9;
    const int ATLAS_SIZE = 2048;

    [MenuItem("Tools/Translate/Create CJK Fallback Fonts")]
    public static void Build()
    {
        var created = new List<TMP_FontAsset>();
        foreach (string name in CjkFontFallback.FONT_NAMES)
        {
            string assetPath = DIR + name + ".asset";
            var asset = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(assetPath);
            if (asset == null)
            {
                string fontPath = DIR + name.Replace(" SDF", "") + ".otf";
                var font = AssetDatabase.LoadAssetAtPath<Font>(fontPath);
                if (font == null)
                {
                    Debug.LogError($"[CjkFontBuilder] 폰트 파일 없음: {fontPath}");
                    continue;
                }
                asset = TMP_FontAsset.CreateFontAsset(font, SAMPLING_SIZE, PADDING, GlyphRenderMode.SDFAA, ATLAS_SIZE, ATLAS_SIZE, AtlasPopulationMode.Dynamic, true);
                asset.name = name;
                AssetDatabase.CreateAsset(asset, assetPath);
                Texture2D tex = asset.atlasTexture;
                tex.name = name + " Atlas";
                AssetDatabase.AddObjectToAsset(tex, asset);
                asset.material.name = name + " Material";
                AssetDatabase.AddObjectToAsset(asset.material, asset);
                var so = new SerializedObject(asset);
                SerializedProperty clear = so.FindProperty("m_ClearDynamicDataOnBuild");
                if (clear != null)
                    clear.boolValue = true;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(asset);
                Debug.Log($"[CjkFontBuilder] 생성: {assetPath}");
            }
            created.Add(asset);
        }

        TMP_Settings settings = Resources.Load<TMP_Settings>("TMP Settings");
        if (settings != null)
        {
            var so = new SerializedObject(settings);
            SerializedProperty list = so.FindProperty("m_fallbackFontAssets");
            foreach (TMP_FontAsset f in created)
            {
                bool found = false;
                for (int i = 0; i < list.arraySize; i++)
                    if (list.GetArrayElementAtIndex(i).objectReferenceValue == f)
                        found = true;
                if (found)
                    continue;
                list.arraySize++;
                list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = f;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(settings);
        }
        else
            Debug.LogError("[CjkFontBuilder] TMP Settings 없음");
        AssetDatabase.SaveAssets();
        Debug.Log($"[CjkFontBuilder] 완료: 보조 폰트 {created.Count}개 → TMP Settings Fallback");
    }
}
