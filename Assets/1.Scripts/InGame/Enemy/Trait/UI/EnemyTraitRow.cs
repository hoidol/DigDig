using TMPro;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-28 사용자) 적 특성 한 줄: [아이콘] 이름 + 설명. 모양은 씬에서 수정
public class EnemyTraitRow : MonoBehaviour
{
    public Image icon;           // 그림 = Resources/Icons/EnemyTrait/{특성}, 없으면 숨김
    public TMP_Text nameText;
    public TMP_Text descText;    // 비워도 됨
    public GameObject stageMark; // 예전 "맵 특성" 표시 (지금은 항상 숨김, 비워도 됨)

    public void Set(EnemyTraitData data)
    {
        if (data == null)
            return;
        if (icon != null)
        {
            Sprite s = data.Icon;
            icon.sprite = s;
            icon.gameObject.SetActive(s != null);
        }
        if (nameText != null)
            nameText.text = data.Name;
        if (descText != null)
            descText.text = data.Desc;
        if (stageMark != null)
            stageMark.SetActive(false);
    }
}
