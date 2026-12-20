using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// (2026-12-14 사용자) 상점 진열 카드 한 장 → (2026-12-16) 보급 카드: 썸네일 + 등급 + 이름 + 설명 + [선택] (가격·판매 완료는 안 씀)
//   등급 색 = ItemManager.GetGradeColor → gradeText 글씨 · gradeImage(테두리 등) 색
// (2026-12-15 사용자) 카드(구매 버튼 밖)를 누르면 설명 창(CoreOwnedInfo.OpenOffer). 카드 배경 그림이 Raycast Target이어야 눌림
// (2026-12-16 사용자) 가격 칸(PricePanel) 없앰 → 그 자리에 고르면 바로 합성되는 아이템(mergeObj: 아이콘 + "{이름} 합성")
// (2026-12-19 사용자) 합성 없음 → 아래 합성 표시는 안 씀 (오브젝트가 남아 있으면 숨김)
// (이전 2026-12-17 사용자) 합성 표시 강화 (ItemSupply.MergePreview = 최종 결과·보유 재료·연쇄 횟수), 모양 = UI Picker "보급품 카드 합성 표시"
//   합성될 때만: mergeObj 켜짐 · hideOnMerge 꺼짐 · 결과 등급 색 = mergeGradeImage / mergeTint / mergeGlow(깜빡임)
//   글씨 = mergeBadgeText "합성!"/"연쇄 합성!" · mergeText "{이름} 합성" · mergeNameText 이름 · mergeGradeText 등급
//   그림 = mergeIcon(결과) · mergeMaterialIcon(같이 쓰이는 보유 아이템) · mergePickedIcon(이 카드 아이템)
//   showResultInfo = 카드의 썸네일·등급·이름·설명을 결과 아이템으로 바꿔 보여줌
public class CoreCard : MonoBehaviour, IPointerClickHandler
{
    public Image thumImage;
    public TMP_Text gradeText;        // 비워도 됨
    public Image gradeImage;          // 등급 색으로 칠할 그림 (비워도 됨)
    public TMP_Text nameText;
    public TMP_Text descText;
    public TMP_Text priceText;
    public Button buyButton;
    public GameObject soldOutObj;     // 판매 완료 표시 (산 뒤 켜짐)
    public CanvasGroup contentGroup;  // 판매 완료 때 흐리게 (비워도 됨)
    [Header("(2026-12-19 안 씀 · 합성 없음) 고르면 합성되는 아이템")]
    public GameObject mergeObj;
    public Image mergeIcon;
    public Image mergeGradeImage;     // 결과 등급 색 (비워도 됨)
    public TMP_Text mergeText;        // "{이름} 합성" / "{이름} 연쇄 합성" (번역 Supply_MergePreview / Supply_MergeChainPreview)
    [Header("(2026-12-17) 합성 표시 강화 (모두 비워도 됨)")]
    public TMP_Text mergeBadgeText;   // "합성!" / "연쇄 합성!"
    public TMP_Text mergeNameText;    // 결과 이름 (등급 색)
    public TMP_Text mergeGradeText;   // 결과 등급 이름 (등급 색)
    public Image mergeMaterialIcon;   // 같이 쓰이는 보유 아이템
    public Image mergeMaterialFrame;  // 그 등급 색
    public Image mergePickedIcon;     // 이 카드 아이템
    public Image mergePickedFrame;    // 그 등급 색
    public Image[] mergeTint;         // 결과 등급 색으로 칠함 (리본·띠 등)
    public Image mergeGlow;           // 결과 등급 색 + 깜빡임
    public GameObject[] hideOnMerge;  // 합성될 때 숨김 (설명 등)
    public bool showResultInfo;       // (2026-12-19 안 씀) 합성될 때 카드 정보 = 결과 아이템
    [Header("(2026-12-19) 이미 가진 아이템이면 \"보유 ×n\" (비워도 됨)")]
    public TMP_Text ownedStackText;
    [Header("(2026-12-17) 합성 아이콘 누르면 그 아이템 정보 (비워도 됨)")]
    public Button mergeMaterialButton;
    public Button mergePickedButton;
    public Button mergeResultButton;
    [Header("(2026-12-19 사용자) 카드를 누르면 바로 선택 ([선택] 버튼 없이). 끄면 카드 누름 = 설명 창")]
    public bool tapToPick;
    public float glowMinAlpha = 0.25f;
    public float glowPeriod = 0.9f;

    public Color priceColor = Color.white;
    public Color priceNotEnoughColor = new Color(1f, 0.42f, 0.4f);

    CoreCanvas owner;
    int index;
    Tween glowTween;

    public void Bind(CoreCanvas owner, int index)
    {
        this.owner = owner;
        this.index = index;
        if (buyButton != null)
            buyButton.onClick.AddListener(() => this.owner.OnClickBuy(this.index));
    }

    // (2026-12-16) 보급 카드: 무료 선택 → 가격 칸은 쓰지 않음
    // (2026-12-19 사용자) 합성 없음 → 합성 표시(merge*)는 항상 꺼짐. 이미 가진 아이템이면 ownedStackText "보유 ×n" (고르면 한 번 더 쌓임)
    public void Set(ItemSupply.Offer offer, int ownedCount = 0)
    {
        gameObject.SetActive(offer != null);
        HideMerge();
        if (ownedStackText != null)
        {
            bool on = offer != null && ownedCount > 0;
            if (ownedStackText.gameObject.activeSelf != on)
                ownedStackText.gameObject.SetActive(on);
            if (on)
                ownedStackText.text = string.Format(TranslateManager.GetText("Supply_OwnedStack"), ownedCount);
        }
        if (offer == null)
            return;
        ItemData item = offer.item;
        if (thumImage != null)
        {
            thumImage.sprite = item.icon;
            thumImage.enabled = item.icon != null;
        }
        Color gradeColor = ItemManager.GetGradeColor(item.grade);
        if (gradeText != null)
        {
            gradeText.text = HeroCoreManager.GradeLabel(item);
            gradeText.color = gradeColor;
        }
        if (gradeImage != null)
            gradeImage.color = gradeColor;
        if (nameText != null)
            nameText.text = item.Name;
        if (descText != null)
            descText.text = item.Description;
        if (soldOutObj != null)
            soldOutObj.SetActive(false);
        if (buyButton != null)
            buyButton.gameObject.SetActive(true);
        if (contentGroup != null)
            contentGroup.alpha = 1f;
    }

    // (2026-12-19) 예전 합성 표시 오브젝트는 남아 있어도 숨김
    void HideMerge()
    {
        if (mergeObj != null && mergeObj.activeSelf)
            mergeObj.SetActive(false);
        foreach (GameObject go in hideOnMerge ?? new GameObject[0])
            if (go != null && !go.activeSelf)
                go.SetActive(true);
        if (mergeGlow != null)
        {
            glowTween?.Kill();
            glowTween = null;
            mergeGlow.gameObject.SetActive(false);
        }
    }

    static void SetIcon(Image img, ItemData d)
    {
        if (img == null)
            return;
        img.sprite = d != null ? d.icon : null;
        img.enabled = img.sprite != null;
    }

    void OnDisable()
    {
        glowTween?.Kill();
        glowTween = null;
    }

    // 구매 버튼은 자기 클릭을 먼저 받으므로 여기로 안 옴
    public void OnPointerClick(PointerEventData eventData)
    {
        if (owner == null)
            return;
        if (tapToPick)
            owner.OnClickBuy(index);
        else
            owner.OnClickOfferInfo(index);
    }

    public void PlayBought()
    {
        transform.DOKill(true);
        transform.DOPunchScale(Vector3.one * 0.08f, 0.25f, 8, 0.8f);
    }

    public void PlayRefresh(float delay)
    {
        transform.DOKill(true);
        transform.localScale = Vector3.one * 0.85f;
        transform.DOScale(1f, 0.25f).SetDelay(delay).SetEase(Ease.OutBack);
    }
}
