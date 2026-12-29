using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-29 사용자) 미니언 장비 카드 한 장 (MinionGearCanvas). 룬 카드(SelectRunePanel)를 복사해 만든 칸을 그대로 씀
//   이름 · 위 띠(계열: 변환/상성/대응 + 색) · 그림 · 설명(+ 잘 맞는 미니언 줄: 필드에 있는 종 이름)
public class MinionGearPanel : MonoBehaviour
{
    public Image thumImage;
    public TMP_Text nameText;
    public TMP_Text descText;
    public TMP_Text gradeText;  // 계열 글씨
    public Image gradeImage;    // 계열 색 띠
    [Tooltip("룬 카드에서 복사돼 온 돌 칸 그림 (장비엔 안 씀 → 숨김). 비워도 됨")]
    public Image tileBgImage;

    MinionGearData gear;

    public void SetGear(MinionGearData data, Color resonanceColor)
    {
        gear = data;
        if (data == null)
            return;
        if (tileBgImage != null)
            tileBgImage.gameObject.SetActive(false);
        if (thumImage != null)
        {
            thumImage.sprite = data.Icon;
            thumImage.preserveAspect = true;
            thumImage.enabled = thumImage.sprite != null;
        }
        if (nameText != null)
            nameText.text = data.Name;
        Color kindColor = MinionGearData.KindColor(data.kind);
        if (gradeText != null)
        {
            gradeText.text = MinionGearData.KindText(data.kind);
            gradeText.color = kindColor;
        }
        if (gradeImage != null)
            gradeImage.color = kindColor;
        if (descText != null)
            descText.text = BuildDescription(data, resonanceColor);
    }

    // 설명 + 잘 맞음 줄 ("잘 맞음: 탄을 쏘는 미니언 → 확률 50%" + 필드에 있는 그 종 이름)
    public static string BuildDescription(MinionGearData data, Color resonanceColor)
    {
        string desc = data.GetDescription();
        string res = data.GetResonanceDescription();
        if (string.IsNullOrEmpty(res))
            return desc;
        string hex = ColorUtility.ToHtmlStringRGB(resonanceColor);
        string line = $"<color=#{hex}>{string.Format(TranslateManager.GetText("MinionGear_ResLine"), res)}</color>";
        List<MinionData> fits = MinionGearRewardSystem.ResonantMinionData(data);
        if (fits.Count > 0)
        {
            var names = new List<string>();
            foreach (MinionData d in fits)
                names.Add(d.Title);
            line += $"\n<color=#{hex}>{string.Format(TranslateManager.GetText("MinionGear_FieldFits"), string.Join(", ", names))}</color>";
        }
        return desc + "\n" + line;
    }

    public void OnClickedButton()
    {
        MinionGearCanvas canvas = GetComponentInParent<MinionGearCanvas>();
        if (canvas != null && canvas.selectedPanel != this)
            canvas.SelectFromPanel(this, gear);
    }
}
