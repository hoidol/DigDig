using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-18 사용자) 로비 [강제 광고 영구 제거] 버튼 (NoForcedAdsButton)을 Lobby 씬에 추가
// 업적 버튼(BattleCanvas/Panel/AchievementButton)을 복사 → 바로 아래 같은 간격, 아이콘 = 광고 제거 아이콘, 글씨 = Lobby_NoForcedAds
// 이미 있으면 지우고 다시 만듦 (위치·모양은 만든 뒤 씬에서 직접 수정)
public static class NoForcedAdsButtonBuilder
{
    const string NAME = "NoForcedAdsButton";
    const string ICON = "Assets/2.Sprites/Shop/UI_Common_AD_Remove_01_Gray.png";
    const float GAP_Y = 207f; // 랭킹(473) → 업적(266) 간격

    [MenuItem("Tools/Lobby/Add No Forced Ads Button")]
    public static void Build()
    {
        GameObject canvas = GameObject.Find("BattleCanvas");
        Transform panel = canvas != null ? canvas.transform.Find("Panel") : null;
        Transform source = panel != null ? panel.Find("AchievementButton") : null;
        if (source == null)
        {
            Debug.LogWarning("[NoForcedAdsButtonBuilder] Lobby 씬의 BattleCanvas/Panel/AchievementButton 없음 — Lobby 씬을 열고 실행");
            return;
        }
        Transform old = panel.Find(NAME);
        if (old != null)
            Undo.DestroyObjectImmediate(old.gameObject);

        GameObject go = Object.Instantiate(source.gameObject, panel);
        go.name = NAME;
        Undo.RegisterCreatedObjectUndo(go, "Add No Forced Ads Button");
        go.transform.SetSiblingIndex(source.GetSiblingIndex() + 1);
        Object.DestroyImmediate(go.GetComponent<AchievementButton>());
        Transform redDot = go.transform.Find("Image/RedDot");
        if (redDot != null)
            Object.DestroyImmediate(redDot.gameObject);

        var rt = (RectTransform)go.transform;
        rt.anchoredPosition = ((RectTransform)source).anchoredPosition - new Vector2(0f, GAP_Y);

        Image icon = go.transform.Find("Image")?.GetComponent<Image>();
        Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(ICON);
        if (icon != null && sprite != null)
        {
            icon.sprite = sprite;
            icon.preserveAspect = true;
        }
        else
            Debug.LogWarning($"[NoForcedAdsButtonBuilder] 아이콘 없음 : {ICON}");

        TMP_Text label = go.GetComponentInChildren<TMP_Text>(true);
        if (label != null)
        {
            label.text = "강제 광고\n영구 제거";
            label.fontSize = 32f;
            var labelRt = (RectTransform)label.transform;
            labelRt.sizeDelta = new Vector2(labelRt.sizeDelta.x, 80f);
            labelRt.anchoredPosition += new Vector2(0f, -15f);
            TranslateText tt = label.GetComponent<TranslateText>();
            if (tt != null)
                tt.key = "Lobby_NoForcedAds";
        }

        Button uiButton = go.GetComponent<Button>();
        for (int i = uiButton.onClick.GetPersistentEventCount() - 1; i >= 0; i--) // 업적 버튼에서 복사된 인스펙터 등록 지움
            UnityEditor.Events.UnityEventTools.RemovePersistentListener(uiButton.onClick, i);
        NoForcedAdsButton button = go.AddComponent<NoForcedAdsButton>();
        button.button = uiButton;
        EditorUtility.SetDirty(go);
        EditorSceneManager.MarkSceneDirty(go.scene);
        Selection.activeGameObject = go;
        Debug.Log("[NoForcedAdsButtonBuilder] 로비 강제 광고 영구 제거 버튼 추가 (BattleCanvas/Panel/NoForcedAdsButton)");
    }
}
