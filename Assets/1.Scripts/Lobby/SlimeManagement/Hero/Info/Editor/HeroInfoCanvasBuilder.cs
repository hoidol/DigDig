using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-05) Lobby 씬 HeroInfoCanvas 연결 (사용자가 씬에서 만든 모양 기준)
//   스킬 칸: SkillSlots/SkillSlot_1 = 기준 → 2·3을 SkillSlot_1 복사본으로 다시 만듦 (SkillThum·NameText·UnlockLvText·Highlight 연결)
//   말풍선: SkillTooltip/DecoLine 안에 Title·Desc (DecoLine이 글씨 높이에 맞게 늘어남)
//   용사 칸 InfoButton 글씨 = 번역 Hero_Detail "자세히보기"
// 처음 정리(미니언 컴포넌트 삭제)는 2026-12-05에 이미 함. 모양을 바꾸면 SkillSlot_1을 고치고 이 메뉴를 다시 실행
public static class HeroInfoCanvasBuilder
{
    [MenuItem("Tools/Lobby/Connect HeroInfoCanvas (Skill Slots From SkillSlot_1 · Tooltip)")]
    public static void Run()
    {
        HeroInfoCanvas canvas = Resources.FindObjectsOfTypeAll<HeroInfoCanvas>().FirstOrDefault(c => c.gameObject.scene.IsValid());
        if (canvas == null)
        {
            Debug.LogWarning("[HeroInfoCanvas] Lobby 씬에 HeroInfoCanvas 없음");
            return;
        }
        Undo.RegisterFullObjectHierarchyUndo(canvas.gameObject, "Connect HeroInfoCanvas");
        Transform bg = canvas.transform.Find("Panel/Bg");

        // 1) 스킬 칸
        Transform row = bg.Find("SkllInfos/SkillSlots");
        Transform tpl = row != null ? row.Find("SkillSlot_1") : null;
        if (tpl != null)
        {
            for (int i = row.childCount - 1; i >= 0; i--)
                if (row.GetChild(i) != tpl)
                    Object.DestroyImmediate(row.GetChild(i).gameObject);
            var slots = new HeroInfoSkillSlot[3];
            for (int i = 0; i < 3; i++)
            {
                Transform t = i == 0 ? tpl : Object.Instantiate(tpl.gameObject, row).transform;
                t.name = $"SkillSlot_{i + 1}";
                slots[i] = Connect(t);
            }
            canvas.skillSlots = slots;
        }
        else
            Debug.LogWarning("[HeroInfoCanvas] SkllInfos/SkillSlots/SkillSlot_1 없음");

        // 2) 말풍선: DecoLine 안에 Title·Desc
        Transform tip = bg.Find("SkillTooltip");
        Transform deco = tip != null ? tip.Find("DecoLine") : null;
        if (deco != null)
        {
            foreach (string n in new[] { "Title", "Desc" })
            {
                Transform c = tip.Find(n) ?? deco.Find(n);
                if (c != null) c.SetParent(deco, false);
            }
            var rootV = tip.GetComponent<VerticalLayoutGroup>() ?? tip.gameObject.AddComponent<VerticalLayoutGroup>();
            rootV.padding = new RectOffset(14, 14, 14, 14);
            rootV.spacing = 0f;
            rootV.childControlWidth = rootV.childControlHeight = true;
            rootV.childForceExpandWidth = true;
            rootV.childForceExpandHeight = false;
            var decoV = deco.GetComponent<VerticalLayoutGroup>() ?? deco.gameObject.AddComponent<VerticalLayoutGroup>();
            decoV.padding = new RectOffset(32, 32, 24, 24);
            decoV.spacing = 10f;
            decoV.childControlWidth = decoV.childControlHeight = true;
            decoV.childForceExpandWidth = true;
            decoV.childForceExpandHeight = false;
            Image decoImg = deco.GetComponent<Image>();
            if (decoImg != null) decoImg.raycastTarget = false;
            canvas.skillTooltip = tip.gameObject;
            canvas.skillTooltipTitle = deco.Find("Title")?.GetComponent<TMP_Text>();
            canvas.skillTooltipDesc = deco.Find("Desc")?.GetComponent<TMP_Text>();
        }
        else
            Debug.LogWarning("[HeroInfoCanvas] SkillTooltip/DecoLine 없음");

        // 3) 용사 칸 [자세히보기]
        KSManagementCanvas ksm = Resources.FindObjectsOfTypeAll<KSManagementCanvas>().FirstOrDefault(c => c.gameObject.scene.IsValid());
        Transform info = ksm != null && ksm.heroContainer != null && ksm.heroContainer.slotTemplate != null
            ? ksm.heroContainer.slotTemplate.transform.Find("OwnedObject/InfoButton") : null;
        TranslateText tt = info != null ? info.GetComponentInChildren<TranslateText>(true) : null;
        if (tt != null)
        {
            Undo.RecordObject(tt, "InfoButton text");
            tt.key = "Hero_Detail";
            tt.formatArg = null;
            TMP_Text label = tt.GetComponent<TMP_Text>();
            if (label != null) { Undo.RecordObject(label, "InfoButton text"); label.text = "자세히보기"; EditorUtility.SetDirty(label); }
            EditorUtility.SetDirty(tt);
        }

        EditorUtility.SetDirty(canvas);
        EditorSceneManager.MarkSceneDirty(canvas.gameObject.scene);
        Debug.Log($"[HeroInfoCanvas] 스킬 칸 {canvas.skillSlots?.Length ?? 0} · 말풍선 {(canvas.skillTooltipDesc != null)} · 자세히보기 {(tt != null)} (씬 저장은 직접)");
    }

    static HeroInfoSkillSlot Connect(Transform t)
    {
        HeroInfoSkillSlot slot = t.GetComponent<HeroInfoSkillSlot>() ?? t.gameObject.AddComponent<HeroInfoSkillSlot>();
        slot.button = t.GetComponent<Button>();
        if (slot.button != null)
            for (int i = slot.button.onClick.GetPersistentEventCount() - 1; i >= 0; i--)
                UnityEventTools.RemovePersistentListener(slot.button.onClick, i);
        slot.thumImage = t.GetComponentsInChildren<Image>(true).FirstOrDefault(x => x.name == "SkillThum");
        slot.nameText = t.Find("NameText")?.GetComponent<TMP_Text>();
        slot.levelText = t.Find("UnlockLvText")?.GetComponent<TMP_Text>();
        slot.selectedObject = t.Find("Highlight")?.gameObject;
        if (slot.selectedObject != null)
        {
            foreach (Graphic g in slot.selectedObject.GetComponentsInChildren<Graphic>(true))
                g.raycastTarget = false;
            slot.selectedObject.SetActive(false);
        }
        EditorUtility.SetDirty(slot);
        return slot;
    }
}
