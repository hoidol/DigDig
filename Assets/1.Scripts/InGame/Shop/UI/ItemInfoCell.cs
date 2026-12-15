using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-15 사용자) 아이템 설명 창(ItemShopOwnedInfo)의 목록 한 칸: [재료] / [만들 수 있는 아이템]
//   썸네일 · 등급 색 테두리 · 이름 · 보유 표시(체크). 누르면 그 아이템 정보로 넘어감
//   창 안 템플릿 1개(꺼 둠)를 목록마다 복사해서 씀 (ItemShopOwnedInfo.cellTemplate)
// (2026-12-15 사용자) [만들 수 있는 아이템] 칸이면 아래에 그 아이템의 재료를 작은 그림으로 나열 + 보유 중이면 체크 (materialRow)
//   [재료] 목록 칸은 재료 줄을 숨김. 같은 재료가 2개면 가진 개수만큼만 체크
public class ItemInfoCell : MonoBehaviour
{
    public Image thumImage;
    public Image gradeImage;      // 등급 색 테두리 (비워도 됨)
    public TMP_Text nameText;     // 비워도 됨
    public GameObject ownedMark;  // 지금 보유 중이면 켬 (비워도 됨)
    public Button button;

    [Header("재료 줄 (2026-12-15)")]
    public GameObject materialRow;          // 재료 줄 묶음 (비면 숨김)
    public Transform materialContainer;
    public ItemMaterialIcon materialTemplate; // 작은 재료 그림 템플릿 (꺼 둠, 복사해서 씀)
    readonly List<ItemMaterialIcon> materialIcons = new List<ItemMaterialIcon>();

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

    // 재료 줄 채우기 (materials가 비면 숨김). owned = 보유 Key → 개수
    public void SetMaterials(List<ItemData> materials, Dictionary<string, int> owned)
    {
        bool show = materials != null && materials.Count > 0;
        if (materialRow != null)
            materialRow.SetActive(show);
        if (!show || materialContainer == null || materialTemplate == null)
            return;
        materialTemplate.gameObject.SetActive(false);
        var left = owned != null ? new Dictionary<string, int>(owned) : new Dictionary<string, int>();
        for (int i = 0; i < materials.Count; i++)
        {
            if (i >= materialIcons.Count)
            {
                ItemMaterialIcon icon = Instantiate(materialTemplate, materialContainer, false);
                icon.name = $"Material_{i}";
                materialIcons.Add(icon);
            }
            ItemData d = materials[i];
            bool has = d != null && left.TryGetValue(d.key, out int n) && n > 0;
            if (has)
                left[d.key]--;
            materialIcons[i].gameObject.SetActive(true);
            materialIcons[i].Set(d, has);
        }
        for (int i = materials.Count; i < materialIcons.Count; i++)
            materialIcons[i].gameObject.SetActive(false);
    }
}
