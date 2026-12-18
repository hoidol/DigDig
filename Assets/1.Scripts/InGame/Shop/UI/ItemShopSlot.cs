using TMPro;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-14 사용자) 상점 아래 보유 아이템 한 칸: 아이템이 있으면 썸네일(+ 등급 색), 없으면 빈 칸
//   (2026-12-17 사용자) 칸 수 제한 없음 → 잠긴 칸 없음 (lockObj는 항상 꺼짐), 모자라면 LootCanvas가 칸을 복사
//   누르면 설명 창 → [버리기] (LootCanvas.OnClickOwned → ItemShopOwnedInfo)
public class ItemShopSlot : MonoBehaviour
{
    public Image thumImage;
    public Image gradeImage;      // 등급 색 (비워도 됨)
    public GameObject emptyObj;   // 빈 칸 표시 (비워도 됨)
    public GameObject lockObj;    // 잠긴 칸 표시 (비워도 됨)
    public TMP_Text lockText;     // "용사 Lv.7" (비워도 됨)
    public Button button;

    LootCanvas owner;
    int index;

    public void Bind(LootCanvas owner, int index)
    {
        this.owner = owner;
        this.index = index;
        if (button != null)
            button.onClick.AddListener(() => this.owner.OnClickOwned(this.index));
    }

    public void Set(ItemData item)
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
            emptyObj.SetActive(item == null);
        if (lockObj != null && lockObj.activeSelf)
            lockObj.SetActive(false);
        if (button != null)
            button.interactable = item != null;
    }
}
