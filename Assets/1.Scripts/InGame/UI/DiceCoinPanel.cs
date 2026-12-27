using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class DiceCoinPanel : MonoBehaviour
{
    public TMP_Text coinText;
    [Tooltip("(2026-12-13) 멀티 wave 시작 \"+3\" 글씨 (꺼 둔 채로, ShowGain이 켜고 위로 떠오르며 사라짐). 메뉴 Tools/Multi/Add Multi Rule UI")]
    public TMP_Text gainText;
    [Tooltip("(2026-12-19) 코인을 받을 때 화면 가운데서 코인 칸으로 날아오는 아이콘 (꺼 둔 템플릿, 복사해서 씀). 메뉴 Tools/UI/Juice/Apply To Open Scene")]
    public Image flyIconTemplate;
    [Tooltip("(2026-12-19) 날아온 아이콘이 들어가는 곳 (코인 아이콘). 비우면 이 패널")]
    public RectTransform flyTarget;
    [Tooltip("(2026-12-23) 코인이 늘면 패널이 빠르게 커졌다 돌아오는 크기 (1.25 = 25% 커짐)")]
    public float gainPopScale = 1.25f;
    Vector2 gainBasePos;
    bool gainBaseSaved;
    int lastCoin = -1;
    Tween popTween;
    Vector3 popBaseScale = Vector3.one;
    bool popBaseSaved;
    void Start()
    {
        GameEventBus.Subscribe<DiceCoinEvent>(OnDiceCoinEvent);
        GameEventBus.Subscribe<LevelUpCanvasClosedEvent>(OnLevelUpClosed); // (2026-11-25) 레벨업 창을 닫으면 갱신
        if (Slime.Instance != null)
            lastCoin = Slime.Instance.diceCoin;
        UpdatePanel();
    }
    void OnDestroy()
    {
        GameEventBus.Unsubscribe<DiceCoinEvent>(OnDiceCoinEvent);
        GameEventBus.Unsubscribe<LevelUpCanvasClosedEvent>(OnLevelUpClosed);
    }
    // 꺼져 있던 동안(wave 중·레벨업 창) 바뀐 값도 다시 켜질 때 반영
    void OnEnable()
    {
        if (Slime.Instance != null)
        {
            lastCoin = Slime.Instance.diceCoin; // 켜질 때는 튀지 않게
            UpdatePanel();
        }
    }
    void OnDisable()
    {
        popTween?.Kill();
        if (popBaseSaved)
            transform.localScale = popBaseScale;
    }
    void OnDiceCoinEvent(DiceCoinEvent e)
    {
        // (2026-12-23 사용자) 코인을 얻으면 빠르게 커졌다가 원래 크기로
        if (lastCoin >= 0 && e.curCoin > lastCoin && isActiveAndEnabled)
            PopGain();
        lastCoin = e.curCoin;
        UpdatePanel();
    }
    void PopGain()
    {
        if (!popBaseSaved)
        {
            popBaseSaved = true;
            popBaseScale = transform.localScale;
        }
        popTween?.Kill();
        transform.localScale = popBaseScale;
        popTween = DOTween.Sequence().SetUpdate(true).SetLink(gameObject)
            .Append(transform.DOScale(popBaseScale * gainPopScale, 0.08f).SetEase(Ease.OutQuad))
            .Append(transform.DOScale(popBaseScale, 0.18f).SetEase(Ease.OutBack));
    }
    void OnLevelUpClosed(LevelUpCanvasClosedEvent e)
    {
        UpdatePanel();
    }
    public void UpdatePanel()
    {
        // (2026-11-22) 카드 소환 모드 = "남은/기본 지급량" (5/5, 보너스 엘리트로 더 받으면 6/5)
        Slime slime = Slime.Instance;
        if (slime == null || coinText == null)
            return;
        // (2026-12-27 사용자) 멀티 = "보유/최대 보유 수" (7/10)
        if (MultiGame.IsRuleActive)
            coinText.text = $"{slime.diceCoin}/{MultiGame.MULTI_MAX_DICE_COIN}";
        else
            coinText.text = GameSetting.USE_WAVE_MINION_OFFER ? $"{slime.diceCoin}/{GameSetting.WAVE_DICE_COIN}" : slime.diceCoin.ToString();
    }

    // (2026-12-13 사용자) 멀티 wave 시작 보상 "+N": 코인 칸 위로 떠오르며 사라짐 (실제 시간)
    public void ShowGain(int amount)
    {
        // (2026-12-19) 코인 아이콘이 화면 가운데서 날아와 들어간 뒤 "+N"
        if (flyIconTemplate != null && amount > 0)
        {
            PlayFly(amount, () => ShowGainText(amount));
            return;
        }
        ShowGainText(amount);
    }

    void PlayFly(int amount, System.Action onAllArrived)
    {
        RectTransform parent = flyIconTemplate.transform.parent as RectTransform;
        Canvas canvas = flyIconTemplate.canvas;
        Camera cam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
        RectTransformUtility.ScreenPointToWorldPointInRectangle(parent, new Vector2(Screen.width * 0.5f, Screen.height * 0.5f), cam, out Vector3 start);
        RectTransform target = flyTarget != null ? flyTarget : (RectTransform)transform;
        float unit = canvas != null ? canvas.transform.lossyScale.x : 1f;
        int count = Mathf.Clamp(amount, 3, 8);
        int arrived = 0;
        for (int i = 0; i < count; i++)
        {
            Image icon = Instantiate(flyIconTemplate, parent);
            icon.gameObject.SetActive(true);
            RectTransform rt = icon.rectTransform;
            rt.position = start;
            rt.localScale = Vector3.zero;
            Vector3 scatter = start + (Vector3)(Random.insideUnitCircle * 140f * unit);
            Sequence s = DOTween.Sequence().SetUpdate(true).SetLink(icon.gameObject);
            s.AppendInterval(i * 0.05f);
            s.Append(rt.DOScale(1f, 0.2f).SetEase(Ease.OutBack));
            s.Join(rt.DOMove(scatter, 0.25f).SetEase(Ease.OutCubic));
            s.AppendInterval(0.08f);
            s.Append(rt.DOMove(target.position, 0.42f).SetEase(Ease.InCubic));
            s.Join(rt.DOScale(0.6f, 0.42f).SetEase(Ease.InQuad));
            s.OnComplete(() =>
            {
                Destroy(icon.gameObject);
                if (target != null)
                {
                    target.DOKill(true);
                    target.DOPunchScale(Vector3.one * 0.18f, 0.2f, 6, 0.6f).SetUpdate(true);
                }
                arrived++;
                if (arrived == count)
                    onAllArrived?.Invoke();
            });
        }
    }

    void ShowGainText(int amount)
    {
        if (gainText == null)
        {
            Debug.LogWarning("[DiceCoinPanel] gainText 연결 없음 → 메뉴 Tools/Multi/Add Multi Rule UI 실행 후 씬 저장");
            return;
        }
        var rt = gainText.rectTransform;
        if (!gainBaseSaved)
        {
            gainBaseSaved = true;
            gainBasePos = rt.anchoredPosition;
        }
        DOTween.Kill(gainText);
        DOTween.Kill(rt);
        gainText.text = $"+{amount}";
        gainText.gameObject.SetActive(true);
        rt.anchoredPosition = gainBasePos;
        rt.localScale = Vector3.one * 0.6f;
        Color c = gainText.color;
        c.a = 1f;
        gainText.color = c;
        rt.DOScale(1f, 0.25f).SetEase(Ease.OutBack).SetUpdate(true);
        rt.DOAnchorPosY(gainBasePos.y + 70f, 1.2f).SetEase(Ease.OutCubic).SetUpdate(true);
        gainText.DOFade(0f, 0.4f).SetDelay(0.9f).SetUpdate(true).OnComplete(() => gainText.gameObject.SetActive(false));
    }
}
