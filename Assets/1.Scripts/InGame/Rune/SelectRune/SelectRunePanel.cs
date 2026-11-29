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

    public void SetRuneData(RuneData runeData)
    {
        this.runeData = runeData;
        thumImage.sprite = runeData.thum;
        thumImage.preserveAspect = true;

        descText.text = runeData.GetDescription();
    }

    public void OnClickedButton()
    {
        GetComponentInParent<SelectRuneCanvas>().Selected(runeData);


    }
}
