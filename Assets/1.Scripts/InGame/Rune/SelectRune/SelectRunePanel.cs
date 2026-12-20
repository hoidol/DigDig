using UnityEngine.Serialization;
using Cysharp.Threading.Tasks;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class SelectRunePanel : MonoBehaviour
{
    [SerializeField] [FormerlySerializedAs("itemData")] protected RuneData runeData;

    [Tooltip("(2026-11-29) 룬 바탕 돌 칸 (2.Sprites/Rune/Tile.png). thumImage 바로 뒤에 둠, 메뉴 Tools/InGame/Add Rune Tile Bg To SelectRune Cards")]
    public Image tileBgImage;
    public Image thumImage;
    public TMP_Text descText;
    [Header("(2026-12-20 사용자) 코어 카드 모양 (메뉴 Tools/InGame/Restyle SelectRune Like Core Canvas). 비워도 됨")]
    public TMP_Text nameText;   // 룬 이름
    public TMP_Text gradeText;  // "새 룬" / "보유 N칸" (같은 룬 칸을 고르면 레벨 +1)
    public Image gradeImage;    // 위 띠 (보유 = 금색, 새 룬 = 보라)
    public Color newColor = new Color(0.75f, 0.55f, 1f);
    public Color ownedColor = new Color(1f, 0.83f, 0.35f);

    public void SetRuneData(RuneData runeData)
    {
        this.runeData = runeData;
        thumImage.sprite = runeData.thum;
        thumImage.preserveAspect = true;

        descText.text = runeData.GetDescription();
        if (nameText != null)
            nameText.text = runeData.Title;
        int owned = CountOwned(runeData.key);
        Color c = owned > 0 ? ownedColor : newColor;
        if (gradeText != null)
        {
            gradeText.text = owned > 0 ? string.Format(TranslateManager.GetText("RuneCard_Owned"), owned) : TranslateManager.GetText("RuneCard_New");
            gradeText.color = c;
        }
        if (gradeImage != null)
            gradeImage.color = c;
    }

    // 지금 같은 룬이 새겨진 칸 수 (최대 레벨 칸 제외)
    static int CountOwned(string key)
    {
        RuneInventory inv = Slime.Instance != null ? Slime.Instance.runeInventory : null;
        if (inv == null)
            return 0;
        return inv.curRunes.Count(r => r is TileRune t && t != null && t.key == key && !t.IsMaxLevel);
    }

    public void OnClickedButton()
    {
        // (2026-12-20 사용자) 고르는 연출 뒤 선택 (칸 선택 단계 패널 selectedPanel은 누를 게 없음)
        SelectRuneCanvas canvas = GetComponentInParent<SelectRuneCanvas>();
        if (canvas != null && canvas.selectedPanel != this)
            canvas.SelectFromPanel(this, runeData);
    }
}
