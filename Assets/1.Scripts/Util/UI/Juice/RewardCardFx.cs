using System;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

// (2026-12-20 사용자) 룬 선택 창(SelectRuneCanvas)·코어 선택 창(CoreCanvas) 공통 연출 (DOTween, 실제 시간)
//   TitleIn = 제목이 위에서 툭 떨어지며 통 튐
//   CardsIn = 카드가 작게·살짝 기울어 시작해 차례로 튀어나옴 + 자리 잡을 때 RewardCardAppear 이펙트
//   PickOut = 고른 카드는 커지며 RewardCardPick 이펙트, 나머지는 작아지며 사라짐 → done
//   카드는 레이아웃 그룹 안이라 위치는 안 건드리고 크기·회전만 (UiPressScale은 트윈 중엔 끼어들지 않음)
public static class RewardCardFx
{
    public const float PICK_TIME = 0.35f;

    public static void TitleIn(RectTransform title, float delay = 0f)
    {
        if (title == null)
            return;
        title.DOKill(true);
        Vector2 basePos = title.anchoredPosition;
        title.anchoredPosition = basePos + new Vector2(0f, 160f);
        title.localScale = Vector3.one * 0.8f;
        DOTween.Sequence()
            .AppendInterval(delay)
            .Append(title.DOAnchorPos(basePos, 0.35f).SetEase(Ease.OutBack))
            .Join(title.DOScale(1f, 0.35f).SetEase(Ease.OutBack))
            .Append(title.DOPunchScale(Vector3.one * 0.08f, 0.25f, 6, 0.8f))
            .SetUpdate(true)
            .SetLink(title.gameObject)
            .OnKill(() => { if (title != null) { title.anchoredPosition = basePos; title.localScale = Vector3.one; } });
    }

    // step = 카드 사이 간격 (0 = 한꺼번에), effectScale = 등장 이펙트 크기 (0 = 이펙트 없음)
    public static void CardsIn(IReadOnlyList<Transform> cards, float delay = 0f, float step = 0.09f, float effectScale = 1f)
    {
        int n = 0;
        for (int i = 0; i < cards.Count; i++)
        {
            Transform tr = cards[i];
            if (tr == null || !tr.gameObject.activeSelf)
                continue;
            float d = delay + n * step;
            float tilt = (n % 2 == 0 ? -1f : 1f) * 9f;
            n++;
            tr.DOKill();
            tr.localScale = Vector3.one * 0.4f;
            tr.localRotation = Quaternion.Euler(0f, 0f, tilt);
            RectTransform rt = tr as RectTransform;
            DOTween.Sequence()
                .AppendInterval(d)
                .AppendCallback(() =>
                {
                    if (rt != null && effectScale > 0f)
                        UIEffectSystem.Play(UIEffectType.RewardCardAppear, rt, Vector2.zero, effectScale);
                })
                .Append(tr.DOScale(1.06f, 0.26f).SetEase(Ease.OutBack))
                .Join(tr.DOLocalRotate(Vector3.zero, 0.3f).SetEase(Ease.OutBack))
                .Append(tr.DOScale(1f, 0.14f).SetEase(Ease.OutQuad))
                .SetUpdate(true)
                .SetLink(tr.gameObject)
                .OnKill(() => { if (tr != null) { tr.localScale = Vector3.one; tr.localRotation = Quaternion.identity; } });
        }
        if (n > 0)
            DOVirtual.DelayedCall(delay, () => SoundManager.Play(SFXType.CardFlip)).SetUpdate(true);
    }

    // 고른 카드 강조 + 나머지 사라짐 → PICK_TIME 뒤 done (카드 크기는 끝나면 원래대로)
    public static void PickOut(Transform picked, IReadOnlyList<Transform> all, Action done)
    {
        if (picked is RectTransform prt)
            UIEffectSystem.Play(UIEffectType.RewardCardPick, prt);
        for (int i = 0; i < all.Count; i++)
        {
            Transform tr = all[i];
            if (tr == null || !tr.gameObject.activeSelf)
                continue;
            tr.DOKill(true);
            Tween t = tr == picked
                ? (Tween)DOTween.Sequence().Append(tr.DOScale(1.12f, 0.12f).SetEase(Ease.OutQuad)).Append(tr.DOPunchRotation(new Vector3(0, 0, 6f), 0.2f, 8, 0.6f))
                : tr.DOScale(0.75f, 0.2f).SetEase(Ease.InBack);
            t.SetUpdate(true).SetLink(tr.gameObject);
        }
        DOVirtual.DelayedCall(PICK_TIME, () =>
        {
            for (int i = 0; i < all.Count; i++)
                if (all[i] != null)
                {
                    all[i].DOKill();
                    all[i].localScale = Vector3.one;
                    all[i].localRotation = Quaternion.identity;
                }
            done?.Invoke();
        }).SetUpdate(true);
    }

    // 다시 뽑기: 카드가 옆으로 뒤집히듯 (가로 크기 1 → 0 → 1)
    public static void CardsFlip(IReadOnlyList<Transform> cards, float step = 0.06f)
    {
        int n = 0;
        foreach (Transform tr in cards)
        {
            if (tr == null || !tr.gameObject.activeSelf)
                continue;
            tr.DOKill(true);
            tr.localScale = Vector3.one;
            RectTransform rt = tr as RectTransform;
            DOTween.Sequence()
                .AppendInterval(n++ * step)
                .Append(tr.DOScaleX(0f, 0.11f).SetEase(Ease.InQuad))
                .AppendCallback(() => { if (rt != null) UIEffectSystem.Play(UIEffectType.RewardCardAppear, rt); })
                .Append(tr.DOScaleX(1f, 0.16f).SetEase(Ease.OutBack))
                .SetUpdate(true)
                .SetLink(tr.gameObject)
                .OnKill(() => { if (tr != null) tr.localScale = Vector3.one; });
        }
    }
}
