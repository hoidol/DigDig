using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-22 사용자) 설정 창 하단 글씨를 버튼으로:
//   Text_Privacy (1) → SettingCanvas.privacyButton (개인정보 처리방침 주소) · Text_TermsOfService (1) → termsButton (이용약관 주소)
//   + AdPrivacyOptionsButton = 광고 개인정보 설정(UMP 다시 열기, 동의가 필요한 지역만 보임). Privacy 글씨 복사, 자리 = 하단 줄 바로 아래
//   다시 실행하면 AdPrivacyOptionsButton은 지우고 새로, 글씨 버튼은 그대로 연결만. 이후 위치·모양은 씬에서 직접 수정
public static class PolicyLinksBuilder
{
    const string PRIVACY = "Text_Privacy (1)";
    const string TERMS = "Text_TermsOfService (1)";
    const string AD_OPTIONS = "AdPrivacyOptionsButton";

    [MenuItem("Tools/Lobby/Add Policy Links To SettingCanvas")]
    public static void Build()
    {
        var setting = Object.FindFirstObjectByType<SettingCanvas>(FindObjectsInactive.Include);
        if (setting == null)
        {
            Debug.LogWarning("[PolicyLinksBuilder] SettingCanvas가 없음 (Lobby 씬을 열고 실행)");
            return;
        }
        Transform privacy = FindDeep(setting.transform, PRIVACY);
        Transform terms = FindDeep(setting.transform, TERMS);
        if (privacy == null || terms == null)
        {
            Debug.LogWarning($"[PolicyLinksBuilder] {PRIVACY} / {TERMS} 글씨가 SettingCanvas 안에 없음");
            return;
        }

        Undo.RecordObject(setting, "Policy Links");
        setting.privacyButton = MakeTextButton(privacy.gameObject);
        setting.termsButton = MakeTextButton(terms.gameObject);

        Transform parent = privacy.parent;
        Transform old = parent.Find(AD_OPTIONS);
        if (old != null)
            Undo.DestroyObjectImmediate(old.gameObject);
        GameObject ad = Object.Instantiate(privacy.gameObject, parent);
        ad.name = AD_OPTIONS;
        Undo.RegisterCreatedObjectUndo(ad, "Policy Links");
        var rt = (RectTransform)ad.transform;
        var src = (RectTransform)privacy;
        rt.anchorMin = rt.anchorMax = src.anchorMin;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = new Vector2(0f, src.anchoredPosition.y - 50f);
        rt.sizeDelta = new Vector2(420f, src.sizeDelta.y);
        TMP_Text text = ad.GetComponentInChildren<TMP_Text>(true);
        if (text != null)
        {
            text.text = "광고 개인정보 설정";
            text.alignment = TextAlignmentOptions.Center;
        }
        var tt = ad.GetComponentInChildren<TranslateText>(true);
        if (tt != null)
        {
            tt.key = "Setting_AdPrivacy";
            tt.formatArg = "";
        }
        foreach (var b in ad.GetComponentsInChildren<Button>(true))
            Object.DestroyImmediate(b);
        setting.adPrivacyOptionsButton = MakeTextButton(ad);

        EditorUtility.SetDirty(setting);
        EditorSceneManager.MarkSceneDirty(setting.gameObject.scene);
        Debug.Log("[PolicyLinksBuilder] 개인정보 처리방침·이용약관 버튼 연결 + AdPrivacyOptionsButton 생성");
    }

    // 글씨 오브젝트에 Button을 붙이고(있으면 그대로) 밑줄로 누를 수 있다는 표시
    static Button MakeTextButton(GameObject go)
    {
        TMP_Text text = go.GetComponentInChildren<TMP_Text>(true);
        if (text != null)
        {
            Undo.RecordObject(text, "Policy Links");
            text.raycastTarget = true;
            text.fontStyle |= FontStyles.Underline;
            EditorUtility.SetDirty(text);
        }
        var button = go.GetComponent<Button>();
        if (button == null)
            button = Undo.AddComponent<Button>(go);
        button.targetGraphic = text;
        button.transition = Selectable.Transition.ColorTint;
        EditorUtility.SetDirty(button);
        return button;
    }

    static Transform FindDeep(Transform root, string name)
    {
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == name)
                return t;
        return null;
    }
}
