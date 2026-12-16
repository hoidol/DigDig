using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// (2026-12-16 사용자) 가격 칸(PricePanel) 없앰 → 그 자리에 고르면 바로 합성되는 아이템(mergeObj: 아이콘 + "{이름} 합성", ItemShop.GetMergeResult)
// (2026-12-14 사용자) 상점 진열 카드 한 장 → (2026-12-16) 보급 카드: 썸네일 + 등급 + 이름 + 설명 + [선택] (가격·판매 완료는 안 씀)
//   등급 색 = ItemManager.GetGradeColor → gradeText 글씨 · gradeImage(테두리 등) 색
//   골드가 모자라면 가격 글씨 빨강 (구매 버튼은 그대로 누를 수 있음 → 누르면 "골드가 부족합니다")
// (2026-12-15 사용자) 카드(구매 버튼 밖)를 누르면 설명 창(ItemShopOwnedInfo.OpenOffer). 카드 배경 그림이 Raycast Target이어야 눌림
public class ItemShopCard : MonoBehaviour, IPointerClickHandler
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
    [Header("(2026-12-16 사용자) 고르면 합성되는 아이템 (가격 칸 대신, 비워도 됨)")]
    public GameObject mergeObj;
    public Image mergeIcon;
    public Image mergeGradeImage;     // 등급 색 (비워도 됨)
    public TMP_Text mergeText;        // "{이름} 합성" (번역 Loot_MergePreview)
    public Color priceColor = Color.white;
    public Color priceNotEnoughColor = new Color(1f, 0.42f, 0.4f);

    LootCanvas owner;
    int index;

    public void Bind(LootCanvas owner, int index)
    {
        this.owner = owner;
        this.index = index;
        if (buyButton != null)
            buyButton.onClick.AddListener(() => this.owner.OnClickBuy(this.index));
    }

    // (2026-12-16) 보급 카드: 무료 선택 → 가격 칸은 쓰지 않음 (씬에서 PricePanel 끔)
    public void Set(ItemShop.Offer offer, ItemData mergeResult = null)
    {
        SetMerge(offer != null ? mergeResult : null);
        gameObject.SetActive(offer != null);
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
            gradeText.text = ItemManager.GetGradeName(item.grade);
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

    void SetMerge(ItemData result)
    {
        if (mergeObj != null && mergeObj.activeSelf != (result != null))
            mergeObj.SetActive(result != null);
        if (result == null)
            return;
        Color gc = ItemManager.GetGradeColor(result.grade);
        if (mergeIcon != null)
        {
            mergeIcon.sprite = result.icon;
            mergeIcon.enabled = result.icon != null;
        }
        if (mergeGradeImage != null)
            mergeGradeImage.color = gc;
        if (mergeText != null)
            mergeText.text = string.Format(TranslateManager.GetText("Loot_MergePreview"), $"<color=#{ColorUtility.ToHtmlStringRGB(gc)}>{result.Name}</color>");
    }

    // 구매 버튼은 자기 클릭을 먼저 받으므로 여기로 안 옴
    public void OnPointerClick(PointerEventData eventData)
    {
        if (owner != null)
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
