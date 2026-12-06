using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-05) HeroManagementCanvas
//  1) HeroSlot_Template 연결: OwnedObject / ThumBg/Thum / InfoButton(자세히 → 용사 정보 창, Button 없으면 추가) / UnownObject(Thum 검은 그림·UnlockLvText)
//     선택 표시는 칸 테두리(Outline, selectedObject 비움)
//  2) HeroState/HeroThum·HeroName 연결 + 슬라임 그림(2.Sprites/Hero/Slime.png)
public static class HeroSlotTemplateBuilder
{
    const string SLIME_SPRITE = "Assets/2.Sprites/Hero/Slime.png";

    [MenuItem("Tools/Lobby/Connect Hero Slot Template · Hero State")]
    public static void Run()
    {
        KSManagementCanvas ksm = Resources.FindObjectsOfTypeAll<KSManagementCanvas>().FirstOrDefault(c => c.gameObject.scene.IsValid());
        if (ksm == null)
        {
            Debug.LogWarning("[HeroSlotTemplate] Lobby 씬을 열고 실행하세요.");
            return;
        }

        HeroSlotPanel slot = ksm.heroContainer != null ? ksm.heroContainer.slotTemplate : null;
        if (slot != null)
        {
            Undo.RegisterFullObjectHierarchyUndo(slot.gameObject, "Connect Hero Slot");
            Transform t = slot.transform;
            slot.button = slot.GetComponent<Button>();
            slot.bgImage = slot.GetComponent<Image>();
            slot.ownedObject = t.Find("OwnedObject")?.gameObject;
            slot.thumImage = t.Find("OwnedObject/ThumBg/Thum")?.GetComponent<Image>();
            slot.selectedObject = null;
            slot.lockObject = t.Find("UnownObject")?.gameObject;
            slot.lockedThumImage = t.Find("UnownObject/Thum")?.GetComponent<Image>();
            slot.lockText = t.Find("UnownObject/UnlockLvText")?.GetComponent<TMP_Text>();
            Transform info = t.Find("OwnedObject/InfoButton");
            if (info != null)
            {
                Button b = info.GetComponent<Button>() ?? info.gameObject.AddComponent<Button>();
                Image bg = info.Find("Bg")?.GetComponent<Image>();
                if (bg != null)
                {
                    b.targetGraphic = bg;
                    bg.raycastTarget = true;
                }
                for (int i = b.onClick.GetPersistentEventCount() - 1; i >= 0; i--)
                    UnityEventTools.RemovePersistentListener(b.onClick, i);
                slot.infoButton = b;
            }
            Debug.Log($"[HeroSlotTemplate] 칸 연결: owned={slot.ownedObject != null} thum={slot.thumImage != null} info={slot.infoButton != null} unown={slot.lockObject != null} lockedThum={slot.lockedThumImage != null} lvText={slot.lockText != null}");
            EditorUtility.SetDirty(slot);
        }
        else
            Debug.LogWarning("[HeroSlotTemplate] heroContainer.slotTemplate 연결 없음");

        Undo.RecordObject(ksm, "Connect Hero State");
        Transform state = ksm.kSStatStateContainer != null ? ksm.kSStatStateContainer.transform : null;
        ksm.heroThumImage = state?.Find("HeroThum")?.GetComponent<Image>();
        ksm.heroNameText = state?.Find("HeroName")?.GetComponent<TMP_Text>();
        ksm.slimeSprite = AssetDatabase.LoadAssetAtPath<Sprite>(SLIME_SPRITE);
        Debug.Log($"[HeroSlotTemplate] HeroState: thum={ksm.heroThumImage != null} name={ksm.heroNameText != null} slime={ksm.slimeSprite != null}");
        EditorUtility.SetDirty(ksm);
        EditorSceneManager.MarkSceneDirty(ksm.gameObject.scene);
    }
}
