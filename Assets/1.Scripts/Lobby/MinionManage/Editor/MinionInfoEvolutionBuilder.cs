using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

// (2026-12-10 사용자) 미니언 정보 창 진화 형태 칸 + 말풍선 (Lobby 씬)
//   칸 = 용사 정보 창 SkllInfos/SkillSlots/SkillSlot_1 복사 → Bg/EvolutionSlot (설명 DescriptionBg와 Buttons 사이)
//   말풍선 = 용사 정보 창 SkillTooltip 복사 → Bg/EvolutionTooltip (칸 위로 펼쳐짐)
//   처음 만들 때만 창(Bg) 높이를 EXTRA_HEIGHT만큼 늘림. 이미 있으면 다시 만들지 않고 연결만 (모양은 씬에서 직접 수정)
public static class MinionInfoEvolutionBuilder
{
    const float EXTRA_HEIGHT = 240f;

    [MenuItem("Tools/Lobby/Add Minion Info Evolution Slot")]
    public static void Run()
    {
        var info = Resources.FindObjectsOfTypeAll<Lobby.MinionInfoCanvas>().FirstOrDefault(c => c.gameObject.scene.IsValid());
        var hero = Resources.FindObjectsOfTypeAll<HeroInfoCanvas>().FirstOrDefault(c => c.gameObject.scene.IsValid());
        if (info == null)
        {
            Debug.LogWarning("[MinionInfoEvolution] MinionInfoCanvas 없음 (Lobby 씬을 열고 실행)");
            return;
        }
        RectTransform bg = info.transform.Find("Panel/Bg") as RectTransform;
        if (bg == null)
        {
            Debug.LogWarning("[MinionInfoEvolution] MinionInfoCanvas/Panel/Bg 없음");
            return;
        }
        Undo.RegisterFullObjectHierarchyUndo(info.gameObject, "Add Minion Info Evolution");

        RectTransform slot = bg.Find("EvolutionSlot") as RectTransform;
        RectTransform tip = bg.Find("EvolutionTooltip") as RectTransform;
        if (slot == null)
        {
            Transform heroSlot = hero != null ? hero.transform.Find("Panel/Bg/SkllInfos/SkillSlots/SkillSlot_1") : null;
            if (heroSlot == null)
            {
                Debug.LogWarning("[MinionInfoEvolution] 복사할 HeroInfoCanvas SkillSlot_1 없음");
                return;
            }
            // 창 높이를 늘림 (위 고정 요소는 그대로, 아래 고정 Buttons도 그대로 → 사이에 자리 생김)
            bg.sizeDelta += new Vector2(0f, EXTRA_HEIGHT);

            slot = (RectTransform)Object.Instantiate(heroSlot.gameObject, bg).transform;
            slot.name = "EvolutionSlot";
            Object.DestroyImmediate(slot.GetComponent<HeroInfoSkillSlot>());
            Transform unlock = slot.Find("UnlockLvText");
            if (unlock != null) Object.DestroyImmediate(unlock.gameObject);
            slot.anchorMin = slot.anchorMax = new Vector2(0.5f, 1f);
            slot.pivot = new Vector2(0.5f, 0.5f);
            slot.sizeDelta = new Vector2(282f, 225f);
            // 설명 아래 끝 ~ Buttons 위 끝 가운데
            float descBottom = 1123f;
            RectTransform desc = bg.Find("DescriptionBg") as RectTransform;
            if (desc != null) descBottom = -desc.anchoredPosition.y + desc.sizeDelta.y * 0.5f;
            float buttonsTop = bg.sizeDelta.y - 245f;
            RectTransform buttons = bg.Find("Buttons") as RectTransform;
            if (buttons != null) buttonsTop = bg.sizeDelta.y - (buttons.anchoredPosition.y + buttons.sizeDelta.y * 0.5f);
            slot.anchoredPosition = new Vector2(0f, -(descBottom + buttonsTop) * 0.5f);
            slot.SetSiblingIndex(buttons != null ? buttons.GetSiblingIndex() : bg.childCount - 1);
        }
        if (tip == null)
        {
            Transform heroTip = hero != null ? hero.transform.Find("Panel/Bg/SkillTooltip") : null;
            if (heroTip == null)
            {
                Debug.LogWarning("[MinionInfoEvolution] 복사할 HeroInfoCanvas SkillTooltip 없음");
                return;
            }
            tip = (RectTransform)Object.Instantiate(heroTip.gameObject, bg).transform;
            tip.name = "EvolutionTooltip";
            tip.anchorMin = tip.anchorMax = new Vector2(0.5f, 1f);
            tip.pivot = new Vector2(0.5f, 0f); // 아래 기준 → 글씨가 많으면 위로 늘어남
            tip.anchoredPosition = new Vector2(0f, slot.anchoredPosition.y + slot.sizeDelta.y * 0.5f + 10f);
        }
        tip.SetAsLastSibling(); // 다른 UI 위에 그림
        tip.gameObject.SetActive(false);

        // 칸 연결
        info.evolutionSlot = slot.gameObject;
        info.evolutionThumImage = slot.GetComponentsInChildren<Image>(true).FirstOrDefault(x => x.name == "SkillThum");
        info.evolutionNameText = slot.Find("NameText")?.GetComponent<TMP_Text>();
        info.evolutionSelected = slot.Find("Highlight")?.gameObject;
        if (info.evolutionSelected != null)
        {
            foreach (Graphic g in info.evolutionSelected.GetComponentsInChildren<Graphic>(true))
                g.raycastTarget = false;
            info.evolutionSelected.SetActive(false);
        }
        Button button = slot.GetComponent<Button>() ?? slot.gameObject.AddComponent<Button>();
        for (int i = button.onClick.GetPersistentEventCount() - 1; i >= 0; i--)
            UnityEventTools.RemovePersistentListener(button.onClick, i);
        UnityEventTools.AddPersistentListener(button.onClick, new UnityAction(info.OnClickedEvolution));
        EditorUtility.SetDirty(button);

        // 말풍선 연결 (DecoLine 안 Title·Desc)
        Transform deco = tip.Find("DecoLine") ?? tip;
        info.evolutionTooltip = tip.gameObject;
        info.evolutionTooltipTitle = deco.Find("Title")?.GetComponent<TMP_Text>();
        info.evolutionTooltipDesc = deco.Find("Desc")?.GetComponent<TMP_Text>();
        foreach (Graphic g in tip.GetComponentsInChildren<Graphic>(true))
            g.raycastTarget = false; // 말풍선이 아래 버튼 누름을 막지 않게

        EditorUtility.SetDirty(info);
        EditorSceneManager.MarkSceneDirty(info.gameObject.scene);
        Debug.Log($"[MinionInfoEvolution] 진화 칸 {(info.evolutionThumImage != null)} · 이름 {(info.evolutionNameText != null)} · 말풍선 {(info.evolutionTooltipDesc != null)} (씬 저장은 직접)");
    }
}
