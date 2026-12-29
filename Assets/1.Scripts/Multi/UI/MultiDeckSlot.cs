using TMPro;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-29 사용자) 공용 미니언 교환 창의 덱 한 칸 (MultiCommonMinionPanel.slotTemplate)
public class MultiDeckSlot : MonoBehaviour
{
    public Button button;
    public Image icon;
    public TMP_Text nameText;
    public GameObject selectedMark; // 뺄 미니언으로 고른 칸
    public GameObject commonMark;   // 공용 미니언 칸 (교환 뒤·이미 덱에 있을 때)

    public void Set(MinionData d, bool selected, bool common)
    {
        if (icon != null)
        {
            icon.sprite = d != null ? d.thum : null;
            icon.enabled = icon.sprite != null;
        }
        if (nameText != null)
            nameText.text = d != null ? d.Title : "";
        if (selectedMark != null)
            selectedMark.SetActive(selected);
        if (commonMark != null)
            commonMark.SetActive(common);
    }
}
