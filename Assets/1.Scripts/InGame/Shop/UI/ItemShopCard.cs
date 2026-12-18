using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// (2026-12-14 사용자) 상점 진열 카드 한 장 → (2026-12-16) 보급 카드: 썸네일 + 등급 + 이름 + 설명 + [선택] (가격·판매 완료는 안 씀)
//   등급 색 = ItemManager.GetGradeColor → gradeText 글씨 · gradeImage(테두리 등) 색
// (2026-12-15 사용자) 카드(구매 버튼 밖)를 누르면 설명 창(ItemShopOwnedInfo.OpenOffer). 카드 배경 그림이 Raycast Target이어야 눌림
// (2026-12-16 사용자) 가격 칸(PricePanel) 없앰 → 그 자리에 고르면 바로 합성되는 아이템(mergeObj: 아이콘 + "{이름} 합성")
// (2026-12-17 사용자) 합성 표시 강화 (ItemShop.MergePreview = 최종 결과·보유 재료·연쇄 횟수), 모양 = UI Picker "전리품 카드 합성 표시"
//   합성될 때만: mergeObj 켜짐 · hideOnMerge 꺼짐 · 결과 등급 색 = mergeGradeImage / mergeTint / mergeGlow(깜빡임)
//   글씨 = mergeBadgeText "합성!"/"연쇄 합성!" · mergeText "{이름} 합성" · mergeNameText 이름 · mergeGradeText 등급
//   그림 = mergeIcon(결과) · mergeMaterialIcon(같이 쓰이는 보유 아이템) · mergePickedIcon(이 카드 아이템)
//   showResultInfo = 카드의 썸네일·등급·이름·설명을 결과 아이템으로 바꿔 보여줌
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
    [Header("고르면 합성되는 아이템 (비워도 됨)")]
    public GameObject mergeObj;
    public Image mergeIcon;
    public Image mergeGradeImage;     // 결과 등급 색 (비워도 됨)
    public TMP_Text mergeText;        // "{이름} 합성" / "{이름} 연쇄 합성" (번역 Loot_MergePreview / Loot_MergeChainPreview)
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
    public bool showResultInfo;       // 합성될 때 카드 정보 = 결과 아이템
    [Header("(2026-12-17) 합성 아이콘 누르면 그 아이템 정보 (비워도 됨)")]
    public Button mergeMaterialButton;
    public Button mergePickedButton;
    public Button mergeResultButton;
    public float glowMinAlpha = 0.25f;
    public float glowPeriod = 0.9f;

    public Color priceColor = Color.white;
    public Color priceNotEnoughColor = new Color(1f, 0.42f, 0.4f);

    LootCanvas owner;
    int index;
    Tween glowTween;
    ItemData shownMaterial, shownPicked, shownResult;

    public void Bind(LootCanvas owner, int index)
    {
        this.owner = owner;
        this.index = index;
        if (buyButton != null)
            buyButton.onClick.AddListener(() => this.owner.OnClickBuy(this.index));
        mergeMaterialButton?.onClick.AddListener(() => this.owner.OnClickItemInfo(shownMaterial));
        mergePickedButton?.onClick.AddListener(() => this.owner.OnClickItemInfo(shownPicked));
        mergeResultButton?.onClick.AddListener(() => this.owner.OnClickItemInfo(shownResult));
    }

    public void Set(ItemShop.Offer offer, ItemData mergeResult) =>
        Set(offer, mergeResult != null ? new ItemShop.MergePreview { result = mergeResult, first = mergeResult, steps = 1 } : null);

    // (2026-12-16) 보급 카드: 무료 선택 → 가격 칸은 쓰지 않음
    public void Set(ItemShop.Offer offer, ItemShop.MergePreview merge = null)
    {
        if (offer == null)
            merge = null;
        gameObject.SetActive(offer != null);
        SetMerge(offer?.item, merge);
        if (offer == null)
            return;
        ItemData item = showResultInfo && merge != null ? merge.result : offer.item;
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

    void SetMerge(ItemData picked, ItemShop.MergePreview merge)
    {
        bool on = merge != null && merge.result != null;
        if (mergeObj != null && mergeObj.activeSelf != on)
            mergeObj.SetActive(on);
        foreach (GameObject go in hideOnMerge ?? new GameObject[0])
            if (go != null && go.activeSelf == on)
                go.SetActive(!on);
        SetGlow(on ? ItemManager.GetGradeColor(merge.result.grade) : (Color?)null);
        shownMaterial = on ? merge.material : null;
        shownPicked = on ? picked : null;
        shownResult = on ? merge.result : null;
        if (!on)
            return;
        ItemData result = merge.result;
        Color gc = ItemManager.GetGradeColor(result.grade);
        string colored = $"<color=#{ColorUtility.ToHtmlStringRGB(gc)}>{result.Name}</color>";
        bool chain = merge.steps > 1;
        SetIcon(mergeIcon, result);
        if (mergeGradeImage != null)
            mergeGradeImage.color = gc;
        if (mergeText != null)
            mergeText.text = string.Format(TranslateManager.GetText(chain ? "Loot_MergeChainPreview" : "Loot_MergePreview"), colored);
        if (mergeBadgeText != null)
            mergeBadgeText.text = TranslateManager.GetText(chain ? "Loot_MergeChainBadge" : "Loot_MergeBadge");
        if (mergeNameText != null)
        {
            mergeNameText.text = result.Name;
            mergeNameText.color = gc;
        }
        if (mergeGradeText != null)
        {
            mergeGradeText.text = ItemManager.GetGradeName(result.grade);
            mergeGradeText.color = gc;
        }
        SetIcon(mergeMaterialIcon, merge.material);
        if (mergeMaterialFrame != null && merge.material != null)
            mergeMaterialFrame.color = ItemManager.GetGradeColor(merge.material.grade);
        SetIcon(mergePickedIcon, picked);
        if (mergePickedFrame != null && picked != null)
            mergePickedFrame.color = ItemManager.GetGradeColor(picked.grade);
        foreach (Image img in mergeTint ?? new Image[0])
            if (img != null)
                img.color = new Color(gc.r, gc.g, gc.b, img.color.a);
    }

    static void SetIcon(Image img, ItemData d)
    {
        if (img == null)
            return;
        img.sprite = d != null ? d.icon : null;
        img.enabled = img.sprite != null;
    }

    // 결과 등급 색으로 깜빡임 (null = 끔)
    void SetGlow(Color? color)
    {
        if (mergeGlow == null)
            return;
        glowTween?.Kill();
        glowTween = null;
        mergeGlow.gameObject.SetActive(color.HasValue);
        if (!color.HasValue)
            return;
        Color c = color.Value;
        mergeGlow.color = new Color(c.r, c.g, c.b, 1f);
        if (!Application.isPlaying)
            return; // 에디터 미리보기(UI Picker)는 깜빡임 없이
        glowTween = mergeGlow.DOFade(glowMinAlpha, glowPeriod * 0.5f).SetLoops(-1, LoopType.Yoyo).SetEase(Ease.InOutSine).SetUpdate(true).SetLink(gameObject);
    }

    void OnDisable()
    {
        glowTween?.Kill();
        glowTween = null;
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
