using System.Linq;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// (2026-11-27) 레벨업 Lv.1 용사 선택 카드 (일반 레벨업 카드 LevelUpStatPanel과 따로)
// 보여주는 것 = 용사 아이콘 · 이름 · 제목 "정예 버프"(씬 고정 글씨, 번역) + 수치 "공격력 +10%" · 정예 버프 칸 3×3 그림 (그 밖의 글씨 없음)
// 씬: InGame LevelUpCanvas/Panel/Bg/HeroSelectContainer/HeroSelectCard (메뉴 Tools/InGame/Add Hero Select Cards To LevelUpCanvas)
//   카드는 1장만 두면 됨: 모자라면 LevelUpCanvas가 복사. 모양·위치는 씬에서 직접 수정
// 카드 어디를 눌러도 선택 (튀어나오는 중엔 무시)
public class HeroSelectCard : MonoBehaviour, IPointerClickHandler
{
    public TMP_Text titleText;
    public TMP_Text eliteBuffText;   // 정예 버프 수치 "공격력 +10%" (제목 "정예 버프"는 씬의 EliteBuffTitle 글씨 + TranslateText HeroSelect_EliteBuff)
    public TMP_Text attackFormText;  // (2026-12-11 사용자) 비워도 됨. 기본 공격 형태 "물리 · 2명의 적을 동시 공격" (제목 "공격 형태" = 씬 AttackFormTitle + TranslateText HeroSelect_AttackForm)
    public Image thumImage;
    public Image borderImage;        // 비워도 됨 (용사 색)
    public Image iconBgImage;        // 비워도 됨 (용사 색)
    [Header("정예 버프 칸 (3×3, 왼위부터 가로 순서, 가운데 = 슬라임)")]
    public Image[] shapeCells;
    public Color shapeEmptyColor = new Color(1f, 1f, 1f, 0.15f);

    AbilityData data;
    Vector2Int[] tiles;
    public AbilityData Data => data;
    public Vector2Int[] Tiles => tiles;

    // (2026-11-29) 카드 바탕 그림의 Raycast Target이 꺼져 있으면 눌러도 선택이 안 됨 → 켬 (바탕 그림이 없으면 투명 그림을 붙임)
    void Awake()
    {
        Graphic g = GetComponent<Graphic>();
        if (g == null)
        {
            Image img = gameObject.AddComponent<Image>();
            img.color = new Color(1f, 1f, 1f, 0f);
            g = img;
        }
        g.raycastTarget = true;
    }

    public void Set(AbilityData data, Vector2Int[] tiles)
    {
        this.data = data;
        this.tiles = tiles;
        HeroSlimeAbility hero = data.prefab as HeroSlimeAbility;
        Color color = hero != null ? hero.tileColor : Color.white;
        color.a = 1f;

        if (titleText != null)
            titleText.text = data.title;
        if (eliteBuffText != null)
            eliteBuffText.text = hero != null ? hero.GetEliteBuffText(1) : "";
        if (attackFormText != null)
            attackFormText.text = hero != null ? hero.GetAttackFormLine() : "";
        if (thumImage != null)
        {
            thumImage.sprite = data.thum;
            thumImage.enabled = data.thum != null;
            thumImage.preserveAspect = true;
        }
        if (borderImage != null)
            borderImage.color = color;
        if (iconBgImage != null)
            iconBgImage.color = color;
        if (shapeCells != null && shapeCells.Length == 9)
            for (int i = 0; i < 9; i++)
            {
                if (i == 4 || shapeCells[i] == null)
                    continue; // 가운데 = 슬라임 (씬 그림 그대로)
                var offset = new Vector2Int(i % 3 - 1, i / 3 - 1);
                shapeCells[i].color = tiles != null && System.Array.IndexOf(tiles, offset) >= 0 ? color : shapeEmptyColor;
            }
    }

    public void PlayAppear(int order)
    {
        var rt = (RectTransform)transform;
        rt.DOKill();
        rt.localScale = Vector3.zero;
        rt.DOScale(1.1f, 0.2f + order * 0.15f).SetUpdate(true).OnComplete(() => rt.DOScale(1, 0.25f).SetUpdate(true));
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.dragging || transform.localScale.x < 0.5f)
            return;
        OnClickedSelect();
    }

    public void OnClickedSelect()
    {
        if (data == null || Slime.Instance == null)
            return;
        Vector2Int[] picked = tiles;
        // (2026-12-21) hero_pick: 고른 용사 + 같이 제시된 후보 (픽률 = 고른 ÷ 제시)
        HeroSelectCard[] cards = InGame.LevelUpCanvas.Instance != null ? InGame.LevelUpCanvas.Instance.heroSelectCards : null;
        GameAnalytics.OnHeroPick(data.key, (cards ?? new HeroSelectCard[0])
            .Where(c => c != null && c.gameObject.activeInHierarchy && c.Data != null).Select(c => c.Data.key));
        Slime.Instance.abilityInventory.Add(data, a =>
        {
            if (a is HeroSlimeAbility hero && picked != null && hero.level == 1)
                hero.eliteOffsets = picked;
        });
        data = null; // 연타로 두 번 적용 방지
        InGame.LevelUpCanvas.Instance.CloseCanvas();
    }
}
