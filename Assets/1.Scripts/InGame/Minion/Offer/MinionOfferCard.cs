using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// wave 카드 한 장. 드래그하면 그림이 손가락을 따라가고, 놓은 위치의 타일에 소환/합성 (MinionOfferSystem.TryPlace)
// (2026-11-21) 드래그하지 않고 누르면 카드 줄 위에 미니언 설명 (MinionOfferCardInfo), 드래그를 시작하면 닫힘
public class MinionOfferCard : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerClickHandler
{
    public Image thumImage;
    public Canvas rootCanvas;
    public TMPro.TMP_Text priceText; // 주사위 코인 가격 (선택, 비우면 표시 안 함)
    public GameObject mergeLvBadge;   // (2026-11-22) 머지 레벨 배지 (미니언 머리 위 MergeLv와 같은 모양, 드래그 그림에도 복사)
    public TMPro.TMP_Text mergeLvText; // 머지 레벨 = mergeLevel + 1 (MinionGameStatePanel.GetMergeLevelText)

    static readonly Color UNAFFORDABLE_COLOR = new Color(0.45f, 0.45f, 0.45f, 1f);

    MinionOfferSystem system;
    int handIdx;
    MinionData data;
    bool affordable = true;
    RectTransform ghost; // 드래그 중 따라다니는 그림

    static readonly Color DiscountPriceColor = new Color(0.45f, 1f, 0.45f); // (2026-11-25) 용사 강화로 가격이 깎인 카드

    // (2026-11-26) 머지 레벨이 높은 카드(표시 Lv.2 이상) 강조: 카드 바탕 금색 + 금색 테두리 반짝임 + 배지 금색·통통, 지급될 때 카드가 튀어오름
    static readonly Color HIGH_LEVEL_BG_COLOR = new Color(1f, 0.86f, 0.35f, 1f);
    static readonly Color HIGH_LEVEL_GLOW_COLOR = new Color(1f, 0.8f, 0.1f, 1f);
    static readonly Color HIGH_LEVEL_BADGE_COLOR = new Color(1f, 0.75f, 0.1f, 1f);
    const float GLOW_DISTANCE = 7f;

    bool highLevel;
    Image bgImage;
    Color bgBaseColor;
    Outline glow;
    Image badgeImage;
    Color badgeBaseColor;
    bool styleInit;

    void InitStyle()
    {
        if (styleInit)
            return;
        styleInit = true;
        bgImage = GetComponent<Image>();
        if (bgImage != null)
        {
            bgBaseColor = bgImage.color;
            glow = bgImage.gameObject.AddComponent<Outline>();
            glow.effectDistance = new Vector2(GLOW_DISTANCE, -GLOW_DISTANCE);
            glow.useGraphicAlpha = false;
            glow.enabled = false;
        }
        if (mergeLvBadge != null)
        {
            badgeImage = mergeLvBadge.GetComponent<Image>();
            if (badgeImage != null)
                badgeBaseColor = badgeImage.color;
        }
    }

    void ApplyLevelStyle(int mergeLevel)
    {
        InitStyle();
        highLevel = mergeLevel >= 1;
        if (bgImage != null)
            bgImage.color = highLevel ? HIGH_LEVEL_BG_COLOR : bgBaseColor;
        if (glow != null)
            glow.enabled = highLevel;
        if (badgeImage != null)
            badgeImage.color = highLevel ? HIGH_LEVEL_BADGE_COLOR : badgeBaseColor;
        if (!highLevel && mergeLvBadge != null)
            mergeLvBadge.transform.localScale = Vector3.one;
    }

    #region 슬롯머신 연출 (2026-12-07)
    // 카드를 지급할 때(MinionOfferSystem.DealOffers) 칸마다 미니언 그림이 릴처럼 빠르게 바뀌다가 stopTime에 멈춤.
    // 도는 동안 머지 레벨 배지·가격·Lv.2 강조는 숨김 → 멈출 때 공개. 도는 카드를 누르거나 끌면 모든 칸이 바로 멈춤(MinionOfferSystem.FinishAllSpins)
    const float SPIN_TICK = 0.06f;          // 그림이 바뀌는 간격 (실제 시간)
    const float SPIN_SCROLL_RATIO = 0.22f;  // 한 칸 지나갈 때 그림이 위→아래로 움직이는 폭 (그림 높이 비율)
    const float SPIN_SQUASH_Y = 0.85f;      // 도는 동안 그림 세로 크기 (흐릿하게 지나가는 느낌)
    public const float STOP_DROP_TIME = 0.2f;

    public bool IsSpinning => spinCo != null;
    Coroutine spinCo;
    int curMergeLevel;
    bool badgeWasActive;
    Vector2 thumBasePos;

    // (2026-12-09) 멈춤 여러 번: 같은 종 3장 → 2·3번째 칸은 멈췄다가(중간 결과) 다시 돎. 마지막 멈춤 = 실제 카드(SetData)
    public struct SpinStop
    {
        public float spinStart;  // 이 시간부터 돎 (실제 시간, 지급 순간 0)
        public float stopTime;   // 이 시간에 멈춤
        public Sprite sprite;    // 중간 멈춤에 보일 그림 (마지막은 실제 카드 그림)
        public int mergeLevel;   // 중간 멈춤에 보일 머지 레벨
        public int spinMergeLevel; // (2026-12-16) 1 이상이면 도는 동안에도 그 머지 레벨 배지·금색 프레임 유지 (잭팟 다시 돌기)
    }

    public void PlaySpin(Sprite[] pool, float stopTime) =>
        PlaySpin(pool, new System.Collections.Generic.List<SpinStop> { new SpinStop { spinStart = 0f, stopTime = stopTime } });

    public void PlaySpin(Sprite[] pool, System.Collections.Generic.IList<SpinStop> stops)
    {
        if (!gameObject.activeInHierarchy || pool == null || pool.Length == 0 || stops == null || stops.Count == 0)
        {
            PlayDealPop();
            return;
        }
        FinishSpin(false);
        InitStyle();
        thumBasePos = thumImage.rectTransform.anchoredPosition;
        badgeWasActive = mergeLvBadge != null && mergeLvBadge.activeSelf;
        HideResult();
        spinCo = StartCoroutine(SpinRoutine(pool, stops));
    }

    // 도는 동안: 강조·배지·가격 숨김
    void HideResult()
    {
        ApplyLevelStyle(0);
        if (mergeLvBadge != null)
            mergeLvBadge.SetActive(false);
        if (priceText != null)
            priceText.enabled = false;
    }

    System.Collections.IEnumerator SpinRoutine(Sprite[] pool, System.Collections.Generic.IList<SpinStop> stops)
    {
        RectTransform thumRt = thumImage.rectTransform;
        float h = thumRt.rect.height;
        float t = 0f;
        for (int s = 0; s < stops.Count; s++)
        {
            while (t < stops[s].spinStart) // 중간 결과를 보여 주며 대기
            {
                t += Time.unscaledDeltaTime;
                yield return null;
            }
            if (s > 0)
            {
                thumRt.DOKill();
                HideResult();
            }
            if (stops[s].spinMergeLevel > 0)
                ShowSpinLevel(stops[s].spinMergeLevel);
            int last = -1;
            while (t < stops[s].stopTime)
            {
                int tick = Mathf.FloorToInt(t / SPIN_TICK);
                if (tick != last)
                {
                    last = tick;
                    Sprite prev = thumImage.sprite;
                    Sprite next = pool[Random.Range(0, pool.Length)];
                    if (pool.Length > 1 && next == prev)
                        next = pool[(System.Array.IndexOf(pool, next) + 1) % pool.Length];
                    thumImage.sprite = next;
                }
                float phase = (t % SPIN_TICK) / SPIN_TICK; // 0 → 1: 위에서 아래로 지나감
                thumRt.anchoredPosition = thumBasePos + Vector2.up * (h * SPIN_SCROLL_RATIO * (1f - 2f * phase));
                thumRt.localScale = new Vector3(1f, SPIN_SQUASH_Y, 1f);
                t += Time.unscaledDeltaTime;
                yield return null;
            }
            if (s < stops.Count - 1)
                RevealStage(stops[s].sprite, stops[s].mergeLevel);
        }
        spinCo = null;
        system?.MarkBreatheStart();
        Reveal(true);
    }

    // 도는 동안에도 머지 레벨 배지·금색 프레임 표시 (가격은 숨긴 채)
    void ShowSpinLevel(int mergeLevel)
    {
        if (mergeLvText != null)
            mergeLvText.text = MinionGameStatePanel.GetMergeLevelText(mergeLevel);
        if (mergeLvBadge != null)
            mergeLvBadge.SetActive(badgeWasActive);
        ApplyLevelStyle(mergeLevel);
    }

    // 중간 멈춤: 그 단계 그림·머지 레벨을 잠깐 보여 줌 (가격은 마지막에)
    void RevealStage(Sprite sprite, int mergeLevel)
    {
        RectTransform thumRt = thumImage.rectTransform;
        thumRt.DOKill();
        thumRt.localScale = Vector3.one;
        thumImage.sprite = sprite;
        thumImage.color = NormalColor;
        if (mergeLvText != null)
            mergeLvText.text = MinionGameStatePanel.GetMergeLevelText(mergeLevel);
        if (mergeLvBadge != null)
            mergeLvBadge.SetActive(badgeWasActive);
        ApplyLevelStyle(mergeLevel);
        thumRt.anchoredPosition = thumBasePos + Vector2.up * (thumRt.rect.height * SPIN_SCROLL_RATIO);
        thumRt.DOAnchorPos(thumBasePos, STOP_DROP_TIME).SetEase(Ease.OutBack).SetUpdate(true);
        SoundManager.Play(mergeLevel >= 1 ? SFXType.DrawItemSuccess : SFXType.CardFlip);
        transform.DOKill(true);
        transform.localScale = Vector3.one;
        transform.DOPunchScale(Vector3.one * 0.08f, 0.25f, 5, 0.6f).SetUpdate(true);
    }

    // 같은 종 3장 → 세 칸이 다시 돌기 시작할 때 크게 통통 (MinionOfferSystem.JackpotCue)
    public void PlayJackpotCue()
    {
        transform.DOKill(true);
        transform.localScale = Vector3.one;
        transform.DOPunchScale(Vector3.one * 0.2f, 0.4f, 6, 0.6f).SetUpdate(true);
    }

    // 바로 멈춤 (playStop = 멈추는 연출·소리)
    public void FinishSpin(bool playStop)
    {
        if (spinCo == null)
            return;
        StopCoroutine(spinCo);
        spinCo = null;
        system?.MarkBreatheStart();
        Reveal(playStop);
    }

    void Reveal(bool playStop)
    {
        RectTransform thumRt = thumImage.rectTransform;
        thumRt.DOKill();
        thumRt.localScale = Vector3.one;
        thumImage.sprite = data != null ? data.thum : null;
        thumImage.color = NormalColor;
        if (mergeLvText != null)
            mergeLvText.text = MinionGameStatePanel.GetMergeLevelText(curMergeLevel); // 중간 멈춤이 바꿨을 수 있음
        if (mergeLvBadge != null)
            mergeLvBadge.SetActive(badgeWasActive);
        if (priceText != null)
            priceText.enabled = true;
        ApplyLevelStyle(curMergeLevel);
        if (!playStop || !gameObject.activeInHierarchy)
        {
            thumRt.anchoredPosition = thumBasePos;
            return;
        }
        // 멈춤: 그림이 살짝 위에서 떨어져 '척' 자리 잡음 + 카드 통통
        thumRt.anchoredPosition = thumBasePos + Vector2.up * (thumRt.rect.height * SPIN_SCROLL_RATIO);
        thumRt.DOAnchorPos(thumBasePos, STOP_DROP_TIME).SetEase(Ease.OutBack).SetUpdate(true);
        if (highLevel)
        {
            SoundManager.Play(SFXType.DrawItemSuccess);
            PlayDealPop();
        }
        else
        {
            SoundManager.Play(SFXType.CardFlip);
            transform.DOKill(true);
            transform.localScale = Vector3.one;
            transform.DOPunchScale(Vector3.one * 0.08f, 0.25f, 5, 0.6f).SetUpdate(true);
        }
    }
    #endregion

    // (2026-12-11) 카드 안 미니언 그림이 살짝 줄었다 커졌다 (숨 쉬기)
    // (2026-12-12 사용자) 모든 칸이 같은 박자, 슬롯이 다 돌고 멈춘 뒤 시작 (MinionOfferSystem.BreatheStartTime)
    [Header("미니언 그림 숨 쉬기")]
    [Tooltip("줄어드는 정도 (0.06 = 94%까지 줄었다 100%로)")]
    public float thumBreatheAmount = 0.06f;
    [Tooltip("한 번 줄었다 커지는 데 걸리는 시간(초)")]
    public float thumBreathePeriod = 1.2f;

    void UpdateThumBreathe()
    {
        if (thumImage == null || IsSpinning || thumBreathePeriod <= 0f)
            return;
        if (system != null && system.IsSpinning)
        {
            if (!DOTween.IsTweening(thumImage.rectTransform))
                thumImage.rectTransform.localScale = Vector3.one;
            return;
        }
        float start = system != null ? system.BreatheStartTime : 0f;
        float phase = (Time.unscaledTime - start) / thumBreathePeriod;
        float k = 0.5f + 0.5f * Mathf.Cos(phase * Mathf.PI * 2f); // 1 → 0 → 1
        thumImage.rectTransform.localScale = Vector3.one * (1f - thumBreatheAmount * (1f - k));
    }

    void Update()
    {
        UpdateThumBreathe();
        if (!highLevel) // 금색 프레임은 도는 중에도 반짝임 (잭팟 다시 돌기)
            return;
        float wave = Mathf.Sin(Time.unscaledTime * 5f);
        if (glow != null)
        {
            Color c = HIGH_LEVEL_GLOW_COLOR;
            c.a = 0.6f + 0.4f * wave;
            glow.effectColor = c;
        }
        if (mergeLvBadge != null)
            mergeLvBadge.transform.localScale = Vector3.one * (1.1f + 0.1f * wave);
    }

    // 새 카드로 지급될 때 (MinionOfferSystem.DealOffers): 높은 레벨 카드만 튀어오름
    public void PlayDealPop()
    {
        if (!highLevel || !gameObject.activeInHierarchy)
            return;
        transform.DOKill(true);
        transform.localScale = Vector3.one;
        transform.DOPunchScale(Vector3.one * 0.25f, 0.45f, 6, 0.6f).SetUpdate(true);
    }

    void OnDisable()
    {
        if (ghost != null) // 끄는 중에 꺼지면 OnEndDrag가 안 올 수 있음 → 칸 강조만 끔
            TileManager.Instance?.HideBonusTiles();
        FinishSpin(false);
        if (thumImage != null)
            thumImage.rectTransform.localScale = Vector3.one;
        transform.DOKill(true);
        transform.localScale = Vector3.one;
    }

    public void SetData(MinionOfferSystem system, int handIdx, MinionData data, int mergeLevel, int price, bool affordable, bool discounted = false)
    {
        if (mergeLvText != null)
            mergeLvText.text = MinionGameStatePanel.GetMergeLevelText(mergeLevel);
        curMergeLevel = mergeLevel;
        this.system = system;
        this.handIdx = handIdx;
        this.affordable = affordable;
        this.data = data;
        if (!IsSpinning) // 도는 중이면 그림·강조는 멈출 때 공개 (코인 변경 등으로 다시 불려도 릴은 계속)
        {
            ApplyLevelStyle(mergeLevel);
            thumImage.sprite = data != null ? data.thum : null;
            if (ghost == null)
                thumImage.color = NormalColor;
        }
        if (priceText != null)
        {
            priceText.text = price.ToString();
            priceText.color = !affordable ? Color.red : discounted ? DiscountPriceColor : Color.white;
        }
    }

    // 주사위 코인이 모자라면 카드 그림을 어둡게
    Color NormalColor => affordable ? Color.white : UNAFFORDABLE_COLOR;

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.dragging || system == null)
            return;
        system.FinishAllSpins(); // 도는 중이면 바로 멈추고 설명
        system.ToggleCardInfo(handIdx, data, (RectTransform)transform);
    }

    bool dragBlocked; // 튜토리얼: 이 카드는 드래그할 수 없음 (MinionOfferSystem.cardDragFilter)

    public void OnBeginDrag(PointerEventData eventData)
    {
        dragBlocked = system != null && !system.CanDragCard(handIdx);
        if (dragBlocked)
            return;
        if (system != null)
        {
            system.FinishAllSpins(); // 도는 중에 끌면 바로 멈추고 그 카드를 끎
            system.HideCardInfo();
        }
        GameObject go = new GameObject("DragGhost", typeof(RectTransform), typeof(Image));
        ghost = go.GetComponent<RectTransform>();
        ghost.SetParent(rootCanvas.transform, false);
        ghost.sizeDelta = thumImage.rectTransform.rect.size;
        Image img = go.GetComponent<Image>();
        img.sprite = thumImage.sprite;
        img.preserveAspect = true;
        img.raycastTarget = false;
        if (highLevel) // 드래그 그림에도 금색 테두리
        {
            Outline o = go.AddComponent<Outline>();
            o.effectColor = HIGH_LEVEL_GLOW_COLOR;
            o.effectDistance = new Vector2(4f, -4f);
        }
        thumImage.color = new Color(1f, 1f, 1f, 0.3f);
        // 드래그 그림에도 머지 레벨 배지 (그림 왼쪽 위)
        if (mergeLvBadge != null)
        {
            RectTransform badge = (RectTransform)Instantiate(mergeLvBadge, ghost).transform;
            badge.anchorMin = badge.anchorMax = new Vector2(0f, 1f);
            badge.anchoredPosition = Vector2.zero;
            foreach (Graphic g in badge.GetComponentsInChildren<Graphic>())
                g.raycastTarget = false;
        }
        if (system != null)
        {
            system.IsCardDragging = true;
            system.BeginCardDrag(handIdx); // (2026-12-17) 끄는 중 손이 새로 바뀌어도(멀티 wave 시작 스핀) 끌던 카드를 기억
        }
        MoveGhost(eventData);
    }

    public void OnDrag(PointerEventData eventData)
    {
        MoveGhost(eventData);
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        if (dragBlocked)
        {
            dragBlocked = false;
            return;
        }
        if (ghost != null)
            Destroy(ghost.gameObject);
        ghost = null;
        thumImage.color = NormalColor;
        if (system != null)
            system.IsCardDragging = false;

        Vector3 world = Camera.main.ScreenToWorldPoint(eventData.position);
        if (system != null)
            system.EndCardDrag(world); // 손에 있으면 TryPlace(실패하면 그대로), 손에서 떨어져 나간 카드면 칸이 아니면 사라짐
    }

    void MoveGhost(PointerEventData eventData)
    {
        if (ghost == null)
            return;
        RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)rootCanvas.transform, eventData.position, null, out Vector2 local);
        ghost.anchoredPosition = local;
    }
}
