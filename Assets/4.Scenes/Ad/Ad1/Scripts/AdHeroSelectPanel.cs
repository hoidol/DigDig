// (2026-12-17) 광고 전용: 씬에 붙는 스크립트는 Editor 폴더에 둘 수 없어서(Unity가 막음) 파일 전체를 UNITY_EDITOR로 감쌈 → 빌드(플레이어)에는 코드가 없음
#if UNITY_EDITOR
using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;

// (2026-12-17 사용자) 광고 녹화용 용사 선택 화면: 용사 카드 N장 → 하나 고르면 onPicked
//   카드는 씬에 1장(cardTemplate)만 두면 모자란 만큼 복사. 광고 전용 = UNITY_EDITOR. 씬: Ad1 AdCanvas/HeroSelectPanel
public class AdHeroSelectPanel : MonoBehaviour
{
    public RectTransform window;   // 튀어나올 창 (비우면 자기 자신)
    public TMP_Text titleText;     // "용사를 선택하세요" (씬 글씨 그대로 씀, 비워도 됨)
    public AdHeroCard cardTemplate;

    readonly List<AdHeroCard> cards = new List<AdHeroCard>();
    System.Action<AbilityData> onPicked;
    bool picked;

    public IReadOnlyList<AdHeroCard> Cards => cards;

    void Awake()
    {
        if (onPicked == null)
            gameObject.SetActive(false);
    }

    public void Open(IList<AbilityData> heroes, System.Action<AbilityData> picked)
    {
        onPicked = picked;
        this.picked = false;
        gameObject.SetActive(true);
        RectTransform w = window != null ? window : (RectTransform)transform;
        w.DOKill();
        w.localScale = Vector3.one * 0.8f;
        w.DOScale(1f, 0.25f).SetEase(Ease.OutBack).SetUpdate(true);

        if (cards.Count == 0 && cardTemplate != null)
            cards.Add(cardTemplate);
        while (cardTemplate != null && cards.Count < heroes.Count)
        {
            AdHeroCard copy = Instantiate(cardTemplate, cardTemplate.transform.parent);
            copy.name = $"{cardTemplate.name}_{cards.Count}";
            cards.Add(copy);
        }
        for (int i = 0; i < cards.Count; i++)
        {
            bool active = i < heroes.Count;
            cards[i].gameObject.SetActive(active);
            if (!active)
                continue;
            cards[i].Set(heroes[i]);
            cards[i].onClicked = OnCardClicked;
            cards[i].PlayAppear(i);
        }
        SoundManager.Play(SFXType.PopupOpen);
    }

    public AdHeroCard FindCard(AbilityData data) => cards.Find(c => c.gameObject.activeSelf && c.Data == data);

    void OnCardClicked(AdHeroCard card)
    {
        if (picked || card.Data == null)
            return;
        picked = true;
        card.PlaySelected();
        SoundManager.Play(SFXType.AuthoritySelect);
        AbilityData data = card.Data;
        System.Action<AbilityData> cb = onPicked;
        // 고른 카드가 튀는 걸 잠깐 보여 준 뒤 닫음
        DOVirtual.DelayedCall(0.45f, () =>
        {
            Close();
            cb?.Invoke(data);
        }).SetUpdate(true);
    }

    public void Pick(AbilityData data)
    {
        AdHeroCard card = FindCard(data);
        if (card != null)
            OnCardClicked(card);
    }

    public void Close()
    {
        onPicked = null;
        gameObject.SetActive(false);
    }
}
#endif
