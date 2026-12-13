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
// (2026-12-11 사용자) 칸에 미니언이 없으면(미니언 정보 창이 안 뜸) 패널을 화면 맨 아래(noMinionPosition)로 내림.
//   미니언이 있으면 씬에 놓인 원래 자리(미니언 정보 창 위). 아래 자리일 땐 꼬리(tailObj, 선택)를 숨김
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

    [Header("미니언 없는 칸일 때 위치")]
    [Tooltip("칸에 미니언이 없을 때 패널의 anchoredPosition (화면 맨 아래). 미니언이 있으면 씬에 놓인 원래 자리")]
    public Vector2 noMinionPosition = new Vector2(0f, 100f);
    [Tooltip("선택: 미니언 정보 창을 가리키는 말풍선 꼬리. 아래 자리일 땐 숨김")]
    public GameObject tailObj;

    RectTransform rect;
    Vector2 withMinionPosition;

    void Awake()
    {
        rect = transform as RectTransform;
        if (rect != null) withMinionPosition = rect.anchoredPosition;
    }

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
        if (tile != null) SetPlacement(tile.tileObject != null);
    }

    // 미니언이 있으면 원래 자리(미니언 정보 창 위), 없으면 맨 아래
    void SetPlacement(bool hasMinion)
    {
        if (rect != null) rect.anchoredPosition = hasMinion ? withMinionPosition : noMinionPosition;
        if (tailObj != null) tailObj.SetActive(hasMinion);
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
