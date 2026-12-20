using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// (2026-12-18 사용자) 멀티 하단 [보급품] 다시 열기 버튼(CoreReopenButton)을 MultiGameUI 씬에 만듦 (이미 있으면 지우고 다시)
//   모양 = 같은 씬 BreaktimePanel/RerollButton 복사 → 글씨 "보급품"(Supply_Title) + 알약 칸 = 상자 그림 + 남은 보급 수
//   자리 = BreaktimePanel 안 오른쪽 위 (RerollButton 위, 자원 줄 오른쪽 옆). 모양·위치는 씬에서 직접 수정
//   MultiGameUI 씬이 안 열려 있으면 잠깐 열고 저장 후 닫음 / 열려 있으면 고치기만 (저장은 직접)
public static class CoreReopenButtonBuilder
{
    const string SCENE_PATH = "Assets/4.Scenes/MultiGameUI.unity";
    const string PANEL_PATH = "Panel/BreaktimePanel";
    const string NAME = "CoreReopenButton";
    const string CHEST_ICON = "Assets/2.Sprites/Event/Item_Chest_01_Red.png";
    static readonly Vector2 POS = new Vector2(485f, 185f);
    static readonly Vector2 SIZE = new Vector2(210f, 120f);

    [MenuItem("Tools/InGame/Add Supply Reopen Button To MultiGameUI")]
    public static void Build()
    {
        Scene scene = SceneManager.GetSceneByPath(SCENE_PATH);
        bool openedHere = !scene.isLoaded;
        if (openedHere)
            scene = EditorSceneManager.OpenScene(SCENE_PATH, OpenSceneMode.Additive);

        Transform panel = null;
        foreach (GameObject root in scene.GetRootGameObjects())
            if (root.name == "BottomGameCanvas")
                panel = root.transform.Find(PANEL_PATH);
        Transform reroll = panel != null ? panel.Find("RerollButton") : null;
        if (reroll == null)
        {
            Debug.LogWarning($"[CoreReopenButton] {SCENE_PATH}에 BottomGameCanvas/{PANEL_PATH}/RerollButton 없음");
            if (openedHere)
                EditorSceneManager.CloseScene(scene, true);
            return;
        }

        Transform old = panel.Find(NAME);
        if (old != null)
            Undo.DestroyObjectImmediate(old.gameObject);

        GameObject go = Object.Instantiate(reroll.gameObject, panel);
        go.name = NAME;
        Undo.RegisterCreatedObjectUndo(go, "Add Supply Reopen Button");
        RectTransform rt = (RectTransform)go.transform;
        rt.anchoredPosition = POS;
        rt.sizeDelta = SIZE;

        Button button = go.GetComponent<Button>();
        button.onClick = new Button.ButtonClickedEvent(); // 복사한 RerollButton 연결 지움 (CoreReopenButton이 코드로 연결)
        go.AddComponent<CanvasGroup>();
        CoreReopenButton comp = go.AddComponent<CoreReopenButton>();
        comp.button = button;

        // 글씨 "보급품"
        Transform text = go.transform.Find("Text");
        TranslateText tr = text != null ? text.GetComponent<TranslateText>() : null;
        if (tr != null)
        {
            SerializedObject so = new SerializedObject(tr);
            SerializedProperty key = so.FindProperty("key");
            if (key != null)
            {
                key.stringValue = "Core_ReopenButton"; // (2026-12-20 사용자) "코어"
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            else
                Debug.LogWarning("[CoreReopenButton] TranslateText에 key 필드 없음 → 씬에서 번역 key를 ItemShop_Title로");
        }
        if (text != null && text.TryGetComponent(out TMP_Text tmp))
            tmp.text = "보급품";

        // 알약 칸 = 상자 그림 + 남은 보급 수
        Transform price = go.transform.Find("PricePanel");
        if (price != null)
        {
            Transform ad = price.Find("AD");
            if (ad != null)
                Object.DestroyImmediate(ad.gameObject);
            Transform icon = price.Find("DiceIcon");
            if (icon != null)
            {
                icon.name = "ChestIcon";
                Sprite chest = AssetDatabase.LoadAssetAtPath<Sprite>(CHEST_ICON);
                if (chest != null && icon.TryGetComponent(out Image img))
                {
                    img.sprite = chest;
                    img.preserveAspect = true;
                }
            }
            Transform count = price.Find("CountText");
            if (count != null && count.TryGetComponent(out TMP_Text ct))
            {
                ct.text = "1";
                comp.countText = ct;
            }
        }

        EditorUtility.SetDirty(go);
        EditorSceneManager.MarkSceneDirty(scene);
        if (openedHere)
        {
            EditorSceneManager.SaveScene(scene);
            EditorSceneManager.CloseScene(scene, true);
            Debug.Log($"[CoreReopenButton] {SCENE_PATH}에 만들고 저장");
        }
        else
            Debug.Log($"[CoreReopenButton] {SCENE_PATH}에 만듦 (씬 저장은 직접)");
    }
}
