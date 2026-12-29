using TMPro;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-29 사용자) 공용 시장 차례 목록 한 줄 (MultiMarketPanel.rowTemplate): 차례 번호 · 닉네임 · 고른 물건 그림
public class MultiMarketRow : MonoBehaviour
{
    public TMP_Text turnText;
    public TMP_Text nameText;
    public Image pickedIcon;        // 고른 물건 (아직이면 숨김)
    public GameObject currentMark;  // 지금 차례 (강조)
    public GameObject meMark;       // 나
    public Color meColor = new Color(1f, 0.85f, 0.3f);
    public Color otherColor = Color.white;

    public void Set(int turnNum, string nickname, bool isMe, bool current, MarketItem picked, Sprite pickedSprite)
    {
        if (turnText != null)
            turnText.text = turnNum.ToString();
        if (nameText != null)
        {
            nameText.text = nickname;
            nameText.color = isMe ? meColor : otherColor;
        }
        if (pickedIcon != null)
        {
            pickedIcon.sprite = pickedSprite;
            pickedIcon.enabled = picked != null && pickedSprite != null;
            pickedIcon.preserveAspect = true;
        }
        if (currentMark != null)
            currentMark.SetActive(current);
        if (meMark != null)
            meMark.SetActive(isMe);
    }
}
