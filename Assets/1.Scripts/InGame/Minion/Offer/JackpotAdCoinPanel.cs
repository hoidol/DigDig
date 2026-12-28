using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-28 사용자) 슬롯머신 잭팟 카드 3장 중 2장을 쓰면(남은 1장) 화면 오른쪽에서 작은 창이 밀려 나옴
//   [광고 보고 주사위 코인 +3] → 광고 성공 = 주사위 코인 +AD_DICE_COIN. 슬라임 체력이 MIN_HP_LOST 이상 깎였을 때만
//   잭팟 한 번에 한 번. wave 시작·새 카드 지급 때 들어감. 조건 판단 = MinionOfferSystem.CheckJackpotAdCoin
//   씬 오브젝트 = SingleGameUI BottomGameCanvas/JackpotAdCoinPanel (메뉴 Tools/InGame/Add Jackpot Ad Coin Panel), 모양은 씬에서 수정
public class JackpotAdCoinPanel : MonoBehaviour
{
    public const int AD_DICE_COIN = 3;
    public const float MIN_HP_LOST = 5f;

    [Tooltip("밀려 나오는 몸통 (화면 오른쪽 밖 → 제자리)")]
    public RectTransform body;
    public Button adButton;
    [Tooltip("\"+3\" 글씨 (비우면 그대로)")]
    public TMP_Text amountText;
    public float slideTime = 0.35f;

    Vector2 shownPos;
    bool inited;
    bool watching;
    Tween tween;

    void Init()
    {
        if (inited)
            return;
        inited = true;
        if (body == null)
            body = (RectTransform)transform;
        shownPos = body.anchoredPosition;
        if (adButton != null)
            adButton.onClick.AddListener(OnClickedAd);
        else
            Debug.LogWarning("[JackpotAdCoinPanel] adButton 연결 없음");
    }

    public bool IsShown => gameObject.activeSelf;

    public void Show()
    {
        Init();
        if (amountText != null)
            amountText.text = $"+{AD_DICE_COIN}";
        watching = false;
        if (adButton != null)
            adButton.interactable = true;
        gameObject.SetActive(true);
        tween?.Kill();
        float hiddenX = shownPos.x + body.rect.width + 40f; // 오른쪽 밖
        body.anchoredPosition = new Vector2(hiddenX, shownPos.y);
        tween = body.DOAnchorPosX(shownPos.x, slideTime).SetEase(Ease.OutBack).SetUpdate(true);
        SoundManager.Play(SFXType.PopupOpen);
    }

    public void Hide()
    {
        if (!inited || !gameObject.activeSelf)
            return;
        tween?.Kill();
        float hiddenX = shownPos.x + body.rect.width + 40f;
        tween = body.DOAnchorPosX(hiddenX, slideTime * 0.7f).SetEase(Ease.InBack).SetUpdate(true)
            .OnComplete(() =>
            {
                body.anchoredPosition = shownPos;
                gameObject.SetActive(false);
            });
    }

    public void HideImmediate()
    {
        tween?.Kill();
        if (inited)
            body.anchoredPosition = shownPos;
        gameObject.SetActive(false);
    }

    void OnClickedAd()
    {
        if (watching)
            return;
        watching = true;
        if (adButton != null)
            adButton.interactable = false;
        SoundManager.Play(SFXType.Click);
        AdManager.Show("jackpot_dice_coin", AdType.RA, success =>
        {
            watching = false;
            if (this == null)
                return;
            if (!success)
            {
                if (adButton != null)
                    adButton.interactable = true;
                return;
            }
            if (Slime.Instance != null)
                Slime.Instance.AddDiceCoin(AD_DICE_COIN);
            Hide();
        });
    }

    void OnDestroy() => tween?.Kill();
}
