using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// (2026-12-14 사용자) 상점 진열 카드 한 장: 썸네일 + 등급 + 이름 + 설명 + 가격(골드) + 구매 버튼, 산 뒤엔 "판매 완료"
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
    public Color priceColor = Color.white;
    public Color priceNotEnoughColor = new Color(1f, 0.42f, 0.4f);

    ItemShopCanvas owner;
    int index;

    public void Bind(ItemShopCanvas owner, int index)
    {
        this.owner = owner;
        this.index = index;
        if (buyButton != null)
            buyButton.onClick.AddListener(() => this.owner.OnClickBuy(this.index));
    }

    public void Set(ItemShop.Offer offer, bool affordable)
    {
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
        if (priceText != null)
        {
            priceText.text = item.price.ToString();
            priceText.color = affordable ? priceColor : priceNotEnoughColor;
        }
        if (soldOutObj != null)
            soldOutObj.SetActive(offer.sold);
        if (buyButton != null)
            buyButton.gameObject.SetActive(!offer.sold);
        if (contentGroup != null)
            contentGroup.alpha = offer.sold ? 0.45f : 1f;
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
