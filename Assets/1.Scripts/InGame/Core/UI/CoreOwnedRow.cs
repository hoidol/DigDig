using TMPro;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-19 사용자) "내 보급품"(CoreOwnedPanel) 한 줄 = 아이템 종류 하나: 아이콘 · 등급 · 이름 · ×개수 · 설명
//   같은 아이템을 여러 번 고르면 능력이 그만큼 쌓임 → stackText "×2"
public class CoreOwnedRow : MonoBehaviour
{
    public Image icon;
    public Image gradeImage;   // 등급 색 (테두리·띠, 비워도 됨)
    public TMP_Text gradeText; // 비워도 됨
    public TMP_Text nameText;
    public TMP_Text stackText; // "×2" (1개면 숨김, 비워도 됨)
    public TMP_Text descText;

    public void Set(ItemData data, int count)
    {
        if (data == null)
            return;
        Color gc = ItemManager.GetGradeColor(data.grade);
        if (icon != null)
        {
            icon.sprite = data.icon;
            icon.enabled = data.icon != null;
        }
        if (gradeImage != null)
            gradeImage.color = new Color(gc.r, gc.g, gc.b, gradeImage.color.a);
        if (gradeText != null)
        {
            gradeText.text = HeroCoreManager.GradeLabel(data);
            gradeText.color = gc;
        }
        if (nameText != null)
            nameText.text = data.Name;
        if (stackText != null)
        {
            bool on = count > 1;
            if (stackText.gameObject.activeSelf != on)
                stackText.gameObject.SetActive(on);
            stackText.text = $"×{count}";
        }
        if (descText != null)
            descText.text = data.Description;
    }
}
