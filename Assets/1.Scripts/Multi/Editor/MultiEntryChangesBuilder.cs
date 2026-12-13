using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using static UiKit;

// (2026-12-11 사용자) 멀티 입구 정리 — 열린 Lobby 씬에 적용 (다시 실행해도 됨, Undo 가능, 씬 저장은 직접)
//   1. 하단 [멀티 플레이](MultiButton): 글씨 key Lobby_Town("타운") → Multi_MenuTitle("멀티 플레이")
//      + 잠금 표시 Locked(어둡게 + 자물쇠 + "Lv.3") → MultiMenuButton.lockedObject·lockLevelText (레벨 3 미만이면 켜짐, 누르면 토스트)
//   2. MultiMenuCanvas [참여하기](PlayButton): 안의 EnergePanel("-5") 삭제, 글씨 = 버튼 전체 가운데 정렬 (글씨 = MultiGameButton이 "참여하기"로 채움)
//   3. OnlineWaitingCanvas: 에너지 안내 칸 EnergeNotice(번개 아이콘 · "-5" · "게임이 시작될 때 에너지가 소모됩니다") → MultiWaitingPanel.energeCostText
public static class MultiEntryChangesBuilder
{
    [MenuItem("Tools/Lobby/Apply Multi Entry Changes")]
    public static void Apply()
    {
        ClearCache();
        Sprite energySprite = null;
        int done = 0;

        // ---- 1. 하단 멀티 버튼
        MultiMenuButton mb = Find<MultiMenuButton>();
        if (mb != null)
        {
            Undo.RegisterFullObjectHierarchyUndo(mb.gameObject, "Multi Entry");
            TranslateText label = mb.GetComponentsInChildren<TranslateText>(true).FirstOrDefault();
            if (label != null)
            {
                label.key = "Multi_MenuTitle";
                if (label.text != null)
                    label.text.text = "멀티 플레이";
                EditorUtility.SetDirty(label);
            }
            // 배경색 = 다른 하단 버튼의 안 눌린 색(LobbyStateButton: Color.gray). 멀티 버튼은 LobbyStateButton이 아니라 코드가 안 칠함
            Image bg = mb.GetComponent<Image>();
            if (bg != null)
            {
                bg.color = Color.gray;
                EditorUtility.SetDirty(bg);
            }
            Transform old = mb.transform.Find("Locked");
            if (old != null)
                Undo.DestroyObjectImmediate(old.gameObject);
            Image dim = Img(mb.transform, "Locked", null, new Color(0, 0, 0, 0.62f));
            dim.rectTransform.Stretch();
            dim.raycastTarget = false; // 눌러도 버튼이 받음 → 토스트
            Image lockIcon = Img(dim.transform, "LockIcon", "UI_Common_Lock_01_Silver");
            lockIcon.preserveAspect = true;
            lockIcon.rectTransform.Center(0, 52, 72, 72);
            TMP_Text lv = Label(dim.transform, "LevelText", $"Lv.{GameSetting.MULTI_UNLOCK_LEVEL}", 42, Hex("FFD45A"), TextAlignmentOptions.Center, true);
            lv.rectTransform.Center(0, -14, 220, 50);
            Undo.RegisterCreatedObjectUndo(dim.gameObject, "Multi Entry");
            var so = new SerializedObject(mb);
            so.FindProperty("lockedObject").objectReferenceValue = dim.gameObject;
            so.FindProperty("lockLevelText").objectReferenceValue = lv;
            so.ApplyModifiedProperties();
            done++;
        }
        else
            Debug.LogWarning("[MultiEntry] 씬에 MultiMenuButton 없음");

        // ---- 2. 멀티 창 [참여하기]
        MultiMenuCanvas mc = Find<MultiMenuCanvas>();
        if (mc != null)
        {
            MultiGameButton play = mc.GetComponentsInChildren<MultiGameButton>(true).FirstOrDefault(b => b.mode == MultiMatchManager.JoinMode.Quick);
            if (play != null)
            {
                Undo.RegisterFullObjectHierarchyUndo(play.gameObject, "Multi Entry");
                Transform energe = play.transform.Find("EnergePanel");
                if (energe != null)
                {
                    energySprite = energe.Find("Icon")?.GetComponent<Image>()?.sprite;
                    Undo.DestroyObjectImmediate(energe.gameObject);
                }
                if (play.labelText != null)
                {
                    RectTransform rt = play.labelText.rectTransform;
                    rt.anchorMin = Vector2.zero;
                    rt.anchorMax = Vector2.one;
                    rt.pivot = new Vector2(0.5f, 0.5f);
                    rt.offsetMin = new Vector2(24, 14);
                    rt.offsetMax = new Vector2(-24, -10);
                    play.labelText.alignment = TextAlignmentOptions.Center;
                    play.labelText.text = "참여하기";
                    EditorUtility.SetDirty(play.labelText);
                }
                var so = new SerializedObject(mc);
                so.FindProperty("energeCostText").objectReferenceValue = null;
                so.ApplyModifiedProperties();
                done++;
            }
            else
                Debug.LogWarning("[MultiEntry] MultiMenuCanvas 안에 빠른 매칭 MultiGameButton 없음");
        }
        else
            Debug.LogWarning("[MultiEntry] 씬에 MultiMenuCanvas 없음");

        // ---- 3. 대기 창 에너지 안내
        MultiWaitingPanel wp = Find<MultiWaitingPanel>();
        if (wp != null)
        {
            Transform parent = wp.aiNoticeText != null ? wp.aiNoticeText.transform.parent : wp.transform;
            Undo.RegisterFullObjectHierarchyUndo(parent.gameObject, "Multi Entry");
            Transform old = parent.Find("EnergeNotice");
            if (old != null)
                Undo.DestroyObjectImmediate(old.gameObject);
            Image box = Img(parent, "EnergeNotice", "BasicFrame_Rectangle_01~04_Bg", Hex("1D1C1D"));
            box.rectTransform.Center(0, -262, 820, 96);
            if (wp.aiNoticeText != null)
                box.transform.SetSiblingIndex(wp.aiNoticeText.transform.GetSiblingIndex() + 1);
            Image icon = Img(box.transform, "Icon", null);
            icon.sprite = energySprite != null ? energySprite : Sp("Energy");
            icon.preserveAspect = true;
            icon.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(24, 0), new Vector2(70, 70));
            TMP_Text cost = Label(box.transform, "CostText", $"-{GameSetting.PLAY_COST_ENERGE}", 50, Hex("FF8A6A"), TextAlignmentOptions.Left, true);
            cost.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(104, 0), new Vector2(110, 80));
            TMP_Text desc = Label(box.transform, "DescText", "게임이 시작될 때 에너지가 소모됩니다", 32, Hex("E8E2DA"), TextAlignmentOptions.Left);
            desc.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(214, 0), new Vector2(580, 80));
            desc.enableAutoSizing = true;
            desc.fontSizeMin = 22;
            desc.fontSizeMax = 32;
            desc.Key("Multi_EnergeNotice");
            Undo.RegisterCreatedObjectUndo(box.gameObject, "Multi Entry");
            var so = new SerializedObject(wp);
            so.FindProperty("energeCostText").objectReferenceValue = cost;
            so.ApplyModifiedProperties();
            done++;
        }
        else
            Debug.LogWarning("[MultiEntry] 씬에 MultiWaitingPanel(OnlineWaitingCanvas) 없음");

        EditorSceneManager.MarkAllScenesDirty();
        Debug.Log($"[MultiEntry] {done}/3 적용 (씬 저장은 직접)");
    }

    static T Find<T>() where T : Component =>
        Resources.FindObjectsOfTypeAll<T>().FirstOrDefault(c => c.gameObject.scene.IsValid() && !EditorUtility.IsPersistent(c));
}
