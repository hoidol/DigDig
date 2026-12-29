using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-29 사용자) 멀티 판 시작 직후 공용 미니언 교환 창 (MultiCommonMinionFlow)
//   위 = 공용 미니언 카드 · 가운데 = 내 덱 5칸(누르면 고름 + 설명) · 아래 = 설명 상자 · [교환] · 남은 초
//   씬 오브젝트 = 메뉴 Tools/Multi/Add Market UI (MultiGameUI 씬). 모양은 에디터에서 수정
public class MultiCommonMinionPanel : MonoBehaviour
{
    public GameObject root;            // 창 전체 (비우면 이 오브젝트)
    public TMP_Text countdownText;     // 남은 초
    public TMP_Text guideText;         // "덱에서 뺄 미니언을 고르세요" / "이미 덱에 있어요" / "다른 플레이어를 기다리는 중"
    public Image commonIcon;
    public TMP_Text commonNameText;
    public Button commonButton;        // 누르면 공용 미니언 설명
    public MultiDeckSlot slotTemplate; // 꺼 둔 템플릿 1개 → 덱 수만큼 복사
    public Transform slotContainer;
    public TMP_Text infoNameText;      // 설명 상자 이름
    public TMP_Text infoDescText;      // 설명 상자 내용
    public Button confirmButton;       // [교환]

    readonly List<MultiDeckSlot> slots = new List<MultiDeckSlot>();
    string commonKey;
    bool already, confirmed;
    int selected = -1;
    Action<int> onConfirm;

    GameObject Root => root != null ? root : gameObject;

    void Awake()
    {
        if (commonButton != null)
            commonButton.onClick.AddListener(() => ShowInfo(commonKey));
        if (confirmButton != null)
            confirmButton.onClick.AddListener(OnClickedConfirm);
    }

    public void Open(string key, bool alreadyInDeck, Action<int> confirm)
    {
        commonKey = key;
        already = alreadyInDeck;
        confirmed = false;
        selected = -1;
        onConfirm = confirm;
        gameObject.SetActive(true);
        Root.SetActive(true);
        MinionData d = MinionManager.Instance != null ? MinionManager.Instance.GetMinionData(key) : null;
        if (commonIcon != null)
        {
            commonIcon.sprite = d != null ? d.thum : null;
            commonIcon.enabled = commonIcon.sprite != null;
        }
        if (commonNameText != null)
            commonNameText.text = d != null ? d.Title : key;
        RefreshSlots();
        ShowInfo(key);
        UpdateState();
    }

    public void Close() => Root.SetActive(false);

    public void SetRemain(int sec)
    {
        if (countdownText != null)
            countdownText.text = Mathf.Max(0, sec).ToString();
    }

    void RefreshSlots()
    {
        if (slotTemplate == null)
        {
            Debug.LogWarning("[MultiCommonMinionPanel] slotTemplate 없음 — 메뉴 Tools/Multi/Add Market UI");
            return;
        }
        slotTemplate.gameObject.SetActive(false);
        UserMinion[] deck = InGameDeck.Minions;
        Transform parent = slotContainer != null ? slotContainer : slotTemplate.transform.parent;
        while (slots.Count < deck.Length)
        {
            MultiDeckSlot s = Instantiate(slotTemplate, parent);
            int idx = slots.Count;
            if (s.button != null)
                s.button.onClick.AddListener(() => OnClickedSlot(idx));
            slots.Add(s);
        }
        for (int i = 0; i < slots.Count; i++)
        {
            bool active = i < deck.Length && deck[i] != null;
            slots[i].gameObject.SetActive(active);
            if (!active)
                continue;
            MinionData d = MinionManager.Instance != null ? MinionManager.Instance.GetMinionData(deck[i].key) : null;
            slots[i].Set(d, i == selected, deck[i].key == commonKey);
        }
    }

    void OnClickedSlot(int idx)
    {
        UserMinion[] deck = InGameDeck.Minions;
        if (idx < 0 || idx >= deck.Length || deck[idx] == null)
            return;
        SoundManager.Play(SFXType.Click);
        ShowInfo(deck[idx].key);
        if (already || confirmed)
            return;
        selected = idx;
        RefreshSlots();
        UpdateState();
    }

    void OnClickedConfirm()
    {
        if (already || confirmed || selected < 0)
            return;
        confirmed = true;
        SoundManager.Play(SFXType.MinionAppear);
        onConfirm?.Invoke(selected);
        selected = -1;
        RefreshSlots(); // 바뀐 덱 (공용 미니언 칸 강조)
        ShowInfo(commonKey);
        UpdateState();
    }

    void ShowInfo(string key)
    {
        MinionData d = MinionManager.Instance != null && !string.IsNullOrEmpty(key) ? MinionManager.Instance.GetMinionData(key) : null;
        if (infoNameText != null)
            infoNameText.text = d != null ? $"<b>{d.Title}</b>" : "";
        if (infoDescText != null)
            infoDescText.text = MultiCommonMinionFlow.Describe(d);
    }

    void UpdateState()
    {
        if (guideText != null)
            guideText.text = TranslateManager.GetText(already ? "CommonMinion_Already" : confirmed ? "CommonMinion_Waiting" : "CommonMinion_Guide");
        if (confirmButton != null)
        {
            confirmButton.gameObject.SetActive(!already && !confirmed);
            confirmButton.interactable = selected >= 0;
        }
    }
}
