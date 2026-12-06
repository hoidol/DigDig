using TMPro;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-05) 용사 정보 창 스탯 한 줄 (아이콘 · 이름 · 값)
public class HeroInfoStatPanel : MonoBehaviour
{
    public Image thumImage;
    public TMP_Text titleText;
    public TMP_Text valueText;

    public void Set(StatType statType, float value)
    {
        if (thumImage != null)
        {
            Sprite s = StatData.GetThum(statType);
            if (s != null)
                thumImage.sprite = s;
        }
        if (titleText != null)
            titleText.text = StatData.GetTitle(statType);
        if (valueText != null)
            valueText.text = StatData.GetValueToString(statType, value);
    }
}
