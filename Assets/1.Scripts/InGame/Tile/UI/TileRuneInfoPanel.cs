using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;

// 선택된 타일의 아이템 이름/설명. 아이템 없는 타일은 표시 안 함
// (2026-11-22) 룬 강화(UpgradeTileItemButton)·제거(SellTileItemButton) 버튼 삭제
// (2026-12-01) 룬 강화 버튼(주사위 코인으로 레벨 +1) 삭제
// (2026-11-21) 슬라임 버프 칸(빈 칸·미니언이 있는 칸)이면 같은 자리에 버프 칸 정보: 종족·직업·패시브가 주는 버프 (EliteArea.GetEliteDescription)
// (2026-12-07) 룬 정보 / 정예 버프 정보를 게임 오브젝트 2개로 분리해서 따로 표시
//   룬: runeTitleText = "크리티컬룬 Lv.1", runeDescText = 룬 설명, thumImage = 룬 그림
//   정예: eliteDescText = 정예 버프 설명만 (예: "공격 시 10% 확률로 2발 발사합니다.")
//   룬이 있는 버프 칸은 두 오브젝트를 모두 켬
public class TileRuneInfoPanel : MonoBehaviour
{
    public GameObject obj; // 선택: 룬·정예 오브젝트를 묶는 부모

    [Header("룬")]
    public GameObject runeObj;
    [FormerlySerializedAs("lvText")] public TMP_Text runeTitleText;
    [FormerlySerializedAs("descText")] public TMP_Text runeDescText;
    public Image thumImage;

    [Header("정예 버프")]
    public GameObject eliteObj;
    public TMP_Text eliteDescText;

    void Start()
    {
        SetTile(null);
    }

    // 룬도 없고 버프 칸도 아니면 둘 다 숨김 (위에 유닛이 있어도 마찬가지)
    // obj(두 오브젝트를 묶는 부모)는 선택: 연결돼 있으면 함께 켜고 끔
    public void SetTile(Tile tile)
    {
        TileRune rune = tile != null ? tile.tileRune as TileRune : null;
        bool isBuffTile = tile != null && EliteArea.IsEliteTile(tile);

        SetRune(rune);
        SetElite(isBuffTile);
        if (obj != null) obj.SetActive(rune != null || isBuffTile);
    }

    // 룬 정보: 제목 "룬 이름 Lv.n" (강화 가능한 룬만 레벨 표시), 설명, 그림
    void SetRune(TileRune rune)
    {
        if (runeObj != null) runeObj.SetActive(rune != null);
        if (rune == null) return;

        RuneData data = rune.runeData;
        if (runeTitleText != null) runeTitleText.text = rune.CanUpgrade ? $"{data.Title} Lv.{rune.upgradeLevel}" : data.Title;
        if (runeDescText != null) runeDescText.text = rune.GetDescription();
        if (thumImage != null)
        {
            thumImage.sprite = data.thum;
            thumImage.gameObject.SetActive(data.thum != null);
        }
    }

    // 정예 버프 정보: 설명만
    void SetElite(bool isBuffTile)
    {
        if (eliteObj != null) eliteObj.SetActive(isBuffTile);
        if (!isBuffTile) return;

        if (eliteDescText != null) eliteDescText.text = EliteArea.Current.GetEliteDescription();
    }

    public void UpdatePanel()
    {

    }
}
