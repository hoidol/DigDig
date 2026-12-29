using TMPro;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-29 사용자) 공용 시장 물건 카드 한 장 (MultiMarketPanel.cardTemplate). 누르면 MultiMarketController.TryPick
public class MultiMarketCard : MonoBehaviour
{
    public Button button;
    public Image icon;
    public TMP_Text nameText;
    public TMP_Text descText;
    public TMP_Text levelText;      // 미니언 "Lv.2" (나머지는 숨김)
    public GameObject takenMark;    // 누가 가져감 (어둡게 + 닉네임)
    public TMP_Text takenText;
    public GameObject mineMark;     // 내가 가져감
    public GameObject pickableMark; // 지금 내가 고를 수 있음 (반짝 테두리)

    int index = -1;

    public void Bind(int idx)
    {
        index = idx;
        if (button != null)
        {
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(() => MultiMarketController.Instance?.TryPick(index));
        }
    }

    public void Set(MarketItem item, MultiMarketPanel panel, string takerName, bool mine, bool pickable)
    {
        if (icon != null)
        {
            icon.sprite = MultiMarketRewards.Icon(item, panel);
            icon.enabled = icon.sprite != null;
            icon.preserveAspect = true;
        }
        if (nameText != null)
            nameText.text = MultiMarketRewards.Name(item);
        if (descText != null)
            descText.text = MultiMarketRewards.Desc(item);
        if (levelText != null)
        {
            string lv = MultiMarketRewards.LevelText(item);
            levelText.gameObject.SetActive(lv.Length > 0);
            levelText.text = lv;
        }
        bool taken = takerName != null;
        if (takenMark != null)
            takenMark.SetActive(taken);
        if (takenText != null)
            takenText.text = takerName ?? "";
        if (mineMark != null)
            mineMark.SetActive(mine);
        if (pickableMark != null)
            pickableMark.SetActive(pickable);
        if (button != null)
            button.interactable = pickable;
    }
}
