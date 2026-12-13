using DG.Tweening;
using TMPro;
using UnityEngine;

public class DiceCoinPanel : MonoBehaviour
{
    public TMP_Text coinText;
    [Tooltip("(2026-12-13) 멀티 wave 시작 \"+3\" 글씨 (꺼 둔 채로, ShowGain이 켜고 위로 떠오르며 사라짐). 메뉴 Tools/Multi/Add Multi Rule UI")]
    public TMP_Text gainText;
    Vector2 gainBasePos;
    bool gainBaseSaved;
    void Start()
    {
        GameEventBus.Subscribe<DiceCoinEvent>(OnDiceCoinEvent);
        GameEventBus.Subscribe<LevelUpCanvasClosedEvent>(OnLevelUpClosed); // (2026-11-25) 레벨업 창을 닫으면 갱신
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
            UpdatePanel();
    }
    void OnDiceCoinEvent(DiceCoinEvent e)
    {
        UpdatePanel();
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
        // (2026-12-13 사용자) 멀티 = 개수만 (브레이크타임마다 채우지 않고 쌓임)
        coinText.text = GameSetting.USE_WAVE_MINION_OFFER && !MultiGame.IsRuleActive ? $"{slime.diceCoin}/{GameSetting.WAVE_DICE_COIN}" : slime.diceCoin.ToString();
    }

    // (2026-12-13 사용자) 멀티 wave 시작 보상 "+N": 코인 칸 위로 떠오르며 사라짐 (실제 시간)
    public void ShowGain(int amount)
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
