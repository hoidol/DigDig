using UnityEngine;
using UnityEngine.UI;

// (2026-12-15 사용자) 아이템 설명 창 [만들 수 있는 아이템] 칸(ItemInfoCell) 아래에 붙는 작은 재료 그림 한 개
//   썸네일 · 등급 색 테두리 · 보유 체크. 칸 안 템플릿 1개(꺼 둠)를 재료 수만큼 복사해서 씀 (ItemInfoCell.materialTemplate)
public class ItemMaterialIcon : MonoBehaviour
{
    public Image thumImage;
    public Image gradeImage;      // 등급 색 테두리 (비워도 됨)
    public GameObject ownedMark;  // 보유 중이면 켬 (비워도 됨)

    public void Set(ItemData item, bool owned)
    {
        if (thumImage != null)
        {
            thumImage.sprite = item?.icon;
            thumImage.enabled = item?.icon != null;
        }
        if (gradeImage != null && item != null)
            gradeImage.color = ItemManager.GetGradeColor(item.grade);
        if (ownedMark != null)
            ownedMark.SetActive(owned);
    }
}
