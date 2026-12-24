using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// (2026-12-24 사용자) 싱글 연속 진행(WaveFlow, 브레이크타임·Next 없음)용 하단 UI = 멀티 하단 배치를 SingleGameUI 씬에 그대로
//   - 카드 창(BreaktimePanel)·용사 스킬 바(HeroSkillHud) = 멀티처럼 0.8배, 카드 창은 스킬 바 위 (둘 다 wave 중 상시)
//   - 카드 창 안 자원 줄·카드 줄·경험치 구매 자리 = 멀티 값 (Next 자리만큼 아래로)
//   - 다시 뽑기(RerollButton) 삭제 → 그 자리에 슬롯 잠금(SlotLockButton) + 카드 줄 자물쇠(SlotLockMark) = 멀티 오브젝트 복사
//   - Next 버튼: (2026-12-24 사용자) 씬에서 삭제함 → 있으면 잠금 버튼 자리로만 옮김 (튜토리얼은 버튼이 없으면 바로 wave 시작)
//   - 잠금 버튼이 이미 연결돼 있으면 자리는 그대로 둠 (사용자가 옮긴 자리)
//   - 각인 칸 줄(ItemStatusBar) = 카드 창 위 (멀티 값)
//   MultiGameUI 씬 값을 기준으로 읽음 (열려 있지 않으면 잠깐 열었다 닫음, 저장 안 함). 씬 저장은 직접 (SingleGameUI)
public static class SingleContinuousUiBuilder
{
    const string SINGLE_UI_SCENE = "Assets/4.Scenes/SingleGameUI.unity";
    const string MULTI_UI_SCENE = "Assets/4.Scenes/MultiGameUI.unity";

    [MenuItem("Tools/InGame/Apply Continuous Layout To Single UI")]
    public static void Build()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("[SingleContinuousUi] 플레이 중에는 실행 안 함");
            return;
        }
        Scene single = SceneManager.GetSceneByPath(SINGLE_UI_SCENE);
        if (!single.isLoaded)
            single = EditorSceneManager.OpenScene(SINGLE_UI_SCENE, OpenSceneMode.Additive);
        Scene multi = SceneManager.GetSceneByPath(MULTI_UI_SCENE);
        bool openedMulti = false;
        if (!multi.isLoaded)
        {
            multi = EditorSceneManager.OpenScene(MULTI_UI_SCENE, OpenSceneMode.Additive);
            openedMulti = true;
        }
        try
        {
            Apply(single, multi);
        }
        finally
        {
            if (openedMulti)
                EditorSceneManager.CloseScene(multi, true);
        }
    }

    static void Apply(Scene single, Scene multi)
    {
        GameBottomUI sBottom = Find<GameBottomUI>(single), mBottom = Find<GameBottomUI>(multi);
        MinionOfferSystem sOffer = Find<MinionOfferSystem>(single), mOffer = Find<MinionOfferSystem>(multi);
        if (sBottom == null || mBottom == null || sOffer == null || mOffer == null || sBottom.offerButtonObject == null || mBottom.offerButtonObject == null)
        {
            Debug.LogWarning("[SingleContinuousUi] SingleGameUI·MultiGameUI의 GameBottomUI(BreaktimePanel)·MinionOfferSystem을 찾지 못함");
            return;
        }
        Transform sPanel = sBottom.offerButtonObject.transform, mPanel = mBottom.offerButtonObject.transform;

        // 1) 카드 창·스킬 바·각인 칸 줄 자리 = 멀티 값 (하위까지 이름이 같은 오브젝트끼리, 한쪽에만 있는 건 그대로)
        CopyRectDeep(mPanel, sPanel);
        if (sBottom.heroSkillHud != null && mBottom.heroSkillHud != null)
            CopyRectDeep(mBottom.heroSkillHud.transform, sBottom.heroSkillHud.transform);
        CopyRect(mPanel.parent.Find("ItemStatusBar"), sPanel.parent.Find("ItemStatusBar"));

        // 2) 슬롯 잠금 버튼 + 자물쇠 = 멀티 오브젝트 복사 (이미 있으면 자리만 맞춤)
        if (mOffer.slotLockButton == null || mOffer.slotLockMark == null)
        {
            Debug.LogWarning("[SingleContinuousUi] MultiGameUI에 SlotLockButton·SlotLockMark 연결 없음 (메뉴 Tools/Multi/Add Slot Lock Button)");
            return;
        }
        Undo.RecordObject(sOffer, "Apply Continuous Layout To Single UI");
        GameObject lockGo = sOffer.slotLockButton != null ? sOffer.slotLockButton.gameObject : null;
        if (lockGo == null)
        {
            lockGo = Object.Instantiate(mOffer.slotLockButton.gameObject, sPanel, false);
            lockGo.name = "SlotLockButton";
            Undo.RegisterCreatedObjectUndo(lockGo, "Apply Continuous Layout To Single UI");
            CopyRect(mOffer.slotLockButton.transform, lockGo.transform);
        }
        lockGo.SetActive(false); // 코드가 연속 진행일 때 켬

        Transform offerPanel = sPanel.Find("MinionOfferPanel");
        GameObject markGo = sOffer.slotLockMark;
        if (markGo == null && offerPanel != null)
        {
            markGo = Object.Instantiate(mOffer.slotLockMark, offerPanel, false);
            markGo.name = "SlotLockMark";
            Undo.RegisterCreatedObjectUndo(markGo, "Apply Continuous Layout To Single UI");
            markGo.transform.SetAsLastSibling();
        }
        if (markGo != null)
        {
            CopyRect(mOffer.slotLockMark.transform, markGo.transform);
            markGo.SetActive(false);
        }

        TMP_Text label = null;
        Transform price = lockGo.transform.Find("PricePanel");
        foreach (TMP_Text t in lockGo.GetComponentsInChildren<TMP_Text>(true))
            if (price == null || !t.transform.IsChildOf(price)) { label = t; break; }
        sOffer.slotLockButton = lockGo.GetComponent<Button>();
        sOffer.slotLockButton.onClick = new Button.ButtonClickedEvent(); // 코드가 연결 (MinionOfferSystem.Init)
        sOffer.slotLockText = label;
        sOffer.slotLockPrice = price != null ? price.gameObject : null;
        sOffer.slotLockMark = markGo;

        // 3) 다시 뽑기 삭제 (싱글 연속 진행 = 잠금, 첫 플레이 튜토리얼은 다시 뽑기를 안 씀)
        if (sOffer.rerollButton != null)
        {
            GameObject reroll = sOffer.rerollButton.gameObject;
            sOffer.rerollButton = null;
            sOffer.rerollCount = null;
            sOffer.rerollAdImage = null;
            sOffer.rerollDiceIcon = null;
            Undo.DestroyObjectImmediate(reroll);
        }

        // 4) Next 버튼 = 잠금 버튼 자리 (첫 플레이 튜토리얼 브레이크타임에만 보임)
        if (sOffer.nextButton != null)
        {
            RectTransform next = (RectTransform)sOffer.nextButton.transform;
            RectTransform lockRt = (RectTransform)lockGo.transform;
            Undo.RecordObject(next, "Apply Continuous Layout To Single UI");
            next.anchorMin = lockRt.anchorMin;
            next.anchorMax = lockRt.anchorMax;
            next.pivot = lockRt.pivot;
            next.anchoredPosition = lockRt.anchoredPosition;
            next.sizeDelta = lockRt.sizeDelta;
            TMP_Text nextText = next.GetComponentInChildren<TMP_Text>(true);
            if (nextText != null)
            {
                Undo.RecordObject(nextText, "Apply Continuous Layout To Single UI");
                nextText.enableAutoSizing = true;
                nextText.fontSizeMin = 20f;
                nextText.fontSizeMax = Mathf.Max(nextText.fontSizeMax, 48f);
            }
        }

        EditorUtility.SetDirty(sOffer);
        EditorSceneManager.MarkSceneDirty(single);
        Debug.Log("[SingleContinuousUi] SingleGameUI 하단 = 멀티 배치 (0.8배 카드 창 + 스킬 바, 다시 뽑기 → 잠금, Next = 잠금 자리) — 씬 저장은 직접");
    }

    static void CopyRectDeep(Transform src, Transform dst)
    {
        CopyRect(src, dst);
        foreach (Transform c in src)
        {
            Transform d = dst.Find(c.name);
            if (d != null)
                CopyRectDeep(c, d);
        }
    }

    static void CopyRect(Transform src, Transform dst)
    {
        if (!(src is RectTransform s) || !(dst is RectTransform d))
        {
            if (src != null || dst != null)
                Debug.LogWarning($"[SingleContinuousUi] 자리 복사 실패: {(src != null ? src.name : dst.name)}");
            return;
        }
        Undo.RecordObject(d, "Apply Continuous Layout To Single UI");
        d.anchorMin = s.anchorMin;
        d.anchorMax = s.anchorMax;
        d.pivot = s.pivot;
        d.anchoredPosition = s.anchoredPosition;
        d.sizeDelta = s.sizeDelta;
        d.localScale = s.localScale;
    }

    static T Find<T>(Scene scene) where T : Component
    {
        foreach (GameObject r in scene.GetRootGameObjects())
        {
            T c = r.GetComponentInChildren<T>(true);
            if (c != null)
                return c;
        }
        return null;
    }
}
