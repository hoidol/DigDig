using TMPro;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-29 사용자) 미니언 정보 창 장비 줄의 칸 하나 (MinionGearInfoPanel). 누르면 장비 설명 토스트
public class MinionGearSlot : MonoBehaviour
{
    public Image bgImage;     // 계열 색 테두리·바탕 (비워도 됨)
    public Image iconImage;
    public TMP_Text nameText;
    public GameObject resonanceMark; // 잘 맞을 때 켜는 표시 (비워도 됨)

    Minion minion;
    MinionGearData gear;

    public void Set(Minion minion, MinionGearData gear, int count)
    {
        this.minion = minion;
        this.gear = gear;
        if (iconImage != null)
        {
            iconImage.sprite = gear.Icon;
            iconImage.preserveAspect = true;
            iconImage.enabled = iconImage.sprite != null;
        }
        if (nameText != null)
            nameText.text = count > 1 ? $"{gear.Name} ×{count}" : gear.Name;
        if (bgImage != null)
            bgImage.color = MinionGearData.KindColor(gear.kind);
        if (resonanceMark != null)
            resonanceMark.SetActive(MinionGearSystem.IsResonant(minion, gear));
    }

    public void OnClicked()
    {
        if (gear == null)
            return;
        string text = $"{gear.Name}: {gear.GetDescription()}";
        if (minion != null && MinionGearSystem.IsResonant(minion, gear))
            text += $"\n{string.Format(TranslateManager.GetText("MinionGear_ResLine"), gear.GetResonanceDescription())}";
        ToastCanvas.Toast(text);
    }
}
