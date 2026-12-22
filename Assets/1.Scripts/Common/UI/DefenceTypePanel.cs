using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class DefenceTypePanel : MonoBehaviour 
{
    public TMP_Text titleText;
    public TMP_Text descText;
    public Image thumImage;
    public void SetDefenceType(DefenceType defenceType)
    {
        
        titleText.text = DefenceInfo.Title(defenceType); // (2026-12-22 사용자) "유형:중장갑" → "중장갑"만 (DefenceType_Label 안 씀)
        descText.text = DefenceInfo.Desc(defenceType);
        thumImage.sprite = DefenceInfo.GetSprite(defenceType);
    }
}