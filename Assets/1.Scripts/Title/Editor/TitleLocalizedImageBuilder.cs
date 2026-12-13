using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-13 사용자) TitleIntroCanvas/Title에 TitleLocalizedImage를 붙이고 언어별 그림을 채움 — Title 씬을 열고 메뉴 실행
//   그림 폴더의 Title_{SystemLanguage 이름}.png 를 찾아 연결 (새 언어 그림 = 이 이름으로 넣고 메뉴 다시 실행)
public static class TitleLocalizedImageBuilder
{
    const string FOLDER = "Assets/2.Sprites/Title/Title";

    [MenuItem("Tools/Title/Setup Title Localized Images")]
    public static void Setup()
    {
        GameObject canvas = GameObject.Find("TitleIntroCanvas");
        Transform title = canvas != null ? canvas.transform.Find("Title") : null;
        if (title == null)
        {
            Debug.LogWarning("[TitleLocalizedImageBuilder] Title 씬(TitleIntroCanvas/Title)을 열고 실행");
            return;
        }
        var image = title.GetComponent<Image>();
        if (image == null)
        {
            Debug.LogWarning("[TitleLocalizedImageBuilder] TitleIntroCanvas/Title에 Image 없음");
            return;
        }

        var comp = title.GetComponent<TitleLocalizedImage>();
        if (comp == null)
            comp = Undo.AddComponent<TitleLocalizedImage>(title.gameObject);
        Undo.RecordObject(comp, "Title Localized Images");

        var list = new List<TitleLocalizedImage.Entry>();
        foreach (SystemLanguage lang in Enum.GetValues(typeof(SystemLanguage)))
        {
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{FOLDER}/Title_{lang}.png");
            if (sprite != null)
                list.Add(new TitleLocalizedImage.Entry { language = lang, sprite = sprite });
        }
        comp.target = image;
        comp.entries = list.ToArray();
        comp.fallback = AssetDatabase.LoadAssetAtPath<Sprite>($"{FOLDER}/Title_English.png");
        EditorUtility.SetDirty(comp);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(title.gameObject.scene);

        Debug.Log($"[TitleLocalizedImageBuilder] 언어 {list.Count}개 연결: {string.Join(", ", list.ConvertAll(e => e.language.ToString()))}");
    }
}
