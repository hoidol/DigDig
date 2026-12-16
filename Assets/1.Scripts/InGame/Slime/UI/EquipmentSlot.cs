using TMPro;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-16 사용자) 장비 창(EquipmentPanel) 3×2 칸 하나: 장착 아이템 아이콘 + 등급 색 + 이름 + 상태 배지(남은 횟수 등)
//   빈 칸 = emptyObj · 아직 안 열린 칸 = lockObj + "용사 Lv.N" · 고른 칸 = selectedObj
public class EquipmentSlot : MonoBehaviour
{
    public Button button;
    public Image icon;
    public Image frame;            // 등급 색 테두리 (비워도 됨)
    public TMP_Text nameText;      // 비워도 됨
    public GameObject countObject; // 상태 배지 (비워도 됨)
    public TMP_Text countText;
    public GameObject emptyObj;
    public GameObject lockObj;
    public TMP_Text lockText;
    public GameObject selectedObj;

    public void Set(Item item, bool locked, int unlockLevel, bool selected)
    {
        ItemData d = item != null ? item.Data : null;
        if (icon != null)
        {
            icon.sprite = d != null ? d.icon : null;
            icon.enabled = icon.sprite != null;
        }
        if (frame != null)
        {
            frame.gameObject.SetActive(d != null);
            if (d != null)
                frame.color = ItemManager.GetGradeColor(d.grade);
        }
        if (nameText != null)
            nameText.text = d != null ? d.Name : "";
        string count = d != null ? item.GetStatus().count : null;
        bool hasCount = !string.IsNullOrEmpty(count);
        if (countObject != null && countObject.activeSelf != hasCount)
            countObject.SetActive(hasCount);
        if (countText != null)
            countText.text = hasCount ? count : "";
        if (emptyObj != null)
            emptyObj.SetActive(d == null && !locked);
        if (lockObj != null)
            lockObj.SetActive(locked);
        if (lockText != null)
            lockText.text = locked ? string.Format(TranslateManager.GetText("ItemShop_SlotUnlock"), unlockLevel) : "";
        if (selectedObj != null)
            selectedObj.SetActive(selected && d != null);
        if (button != null)
            button.interactable = d != null;
    }
}
