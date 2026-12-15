using TMPro;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-14 사용자) 상점 아래 보유 아이템 한 칸: 아이템이 있으면 썸네일(+ 등급 색), 없으면 빈 칸, 아직 안 열린 칸이면 자물쇠 + "용사 Lv.N"
//   누르면 설명 창 → [버리기] (ItemShopCanvas.OnClickOwned → ItemShopOwnedInfo)
public class ItemShopSlot : MonoBehaviour
{
    public Image thumImage;
    public Image gradeImage;      // 등급 색 (비워도 됨)
    public GameObject emptyObj;   // 빈 칸 표시 (비워도 됨)
    public GameObject lockObj;    // 잠긴 칸 표시 (비워도 됨)
    public TMP_Text lockText;     // "용사 Lv.7" (비워도 됨)
    public Button button;

    ItemShopCanvas owner;
    int index;

    public void Bind(ItemShopCanvas owner, int index)
    {
        this.owner = owner;
        this.index = index;
        if (button != null)
            button.onClick.AddListener(() => this.owner.OnClickOwned(this.index));
    }

    public void Set(ItemData item, bool locked, int unlockLevel)
    {
        if (thumImage != null)
        {
            thumImage.sprite = item?.icon;
            thumImage.enabled = item != null && item.icon != null;
        }
        if (gradeImage != null)
        {
            gradeImage.gameObject.SetActive(item != null);
            if (item != null)
                gradeImage.color = ItemManager.GetGradeColor(item.grade);
        }
        if (emptyObj != null)
            emptyObj.SetActive(item == null && !locked);
        if (lockObj != null)
            lockObj.SetActive(locked);
        if (lockText != null)
            lockText.text = locked ? string.Format(TranslateManager.GetText("ItemShop_SlotUnlock"), unlockLevel) : "";
        if (button != null)
            button.interactable = item != null;
    }
}
