using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-15 사용자) 아이템 설명 창(ItemShopOwnedInfo)의 목록 한 칸: [재료] / [만들 수 있는 아이템]
//   썸네일 · 등급 색 테두리 · 이름 · 보유 표시(체크). 누르면 그 아이템 정보로 넘어감
//   창 안 템플릿 1개(꺼 둠)를 목록마다 복사해서 씀 (ItemShopOwnedInfo.cellTemplate)
public class ItemInfoCell : MonoBehaviour
{
    public Image thumImage;
    public Image gradeImage;      // 등급 색 테두리 (비워도 됨)
    public TMP_Text nameText;     // 비워도 됨
    public GameObject ownedMark;  // 지금 보유 중이면 켬 (비워도 됨)
    public Button button;

    ItemData item;
    Action<ItemData> onClick;

    void Awake()
    {
        if (button != null)
            button.onClick.AddListener(() => onClick?.Invoke(item));
    }

    public void Set(ItemData item, bool owned, Action<ItemData> onClick)
    {
        this.item = item;
        this.onClick = onClick;
        if (thumImage != null)
        {
            thumImage.sprite = item?.icon;
            thumImage.enabled = item?.icon != null;
        }
        if (gradeImage != null && item != null)
            gradeImage.color = ItemManager.GetGradeColor(item.grade);
        if (nameText != null)
            nameText.text = item != null ? item.Name : "";
        if (ownedMark != null)
            ownedMark.SetActive(owned);
    }
}
