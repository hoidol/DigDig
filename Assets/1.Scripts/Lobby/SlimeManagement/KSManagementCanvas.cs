using System;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;

// 슬라임 관리: 상단 능력치(SlimeState) + 탭 2개
// (2026-11-26) 탭: [용사] = 보유 용사 3열 그리드(HeroCollectionContainer) / [수련] = 레벨 스탯(LevelStatContainer, 이전 화면 이름 "용사 강화")
//   씬의 탭 버튼(KSMMenuTapButton) 0 = 용사, 1 = 수련 (글씨는 실행 중 번역 key KSM_Tab_Hero / KSM_Tab_Training으로 바꿈)
//   용사를 고르면 슬라임 그림(SlimeBody) 자리에 용사 정보(그림·이름·설명) + 능력치 칸이 그 용사 Lv.1 스탯(+ 수련 포인트)으로, 다시 누르면 해제
//   용사 탭 창·용사 정보·탭 글씨는 씬에 만들어 둠 (메뉴 Tools/Lobby/Add Hero Tab To KSManagement, KSHeroTabBuilder). 실행 중 생성 없음 → 씬에서 직접 수정
public class KSManagementCanvas : BaseLobbyCanvas
{
    public KSStatStateContainer kSStatStateContainer;
    [FormerlySerializedAs("authorityContainer")][FormerlySerializedAs("kSEquipmentContainer")]
    public LevelStatContainer levelStatContainer;

    [Header("용사 탭 (2026-11-26, 씬에 만들어 연결: Tools/Lobby/Add Hero Tab To KSManagement)")]
    public HeroCollectionContainer heroContainer;
    [Header("(2026-12-05) 위쪽 HeroState: 고른 용사 그림·이름, 안 골랐으면 슬라임 (메뉴 Tools/Lobby/Connect Hero Slot Template · Hero State)")]
    [UnityEngine.Serialization.FormerlySerializedAs("slimeBody")]
    public Image heroThumImage;      // HeroState/HeroThum
    [UnityEngine.Serialization.FormerlySerializedAs("heroPreviewName")]
    public TMP_Text heroNameText;     // HeroState/HeroName
    public Sprite slimeSprite;        // 2.Sprites/Hero/Slime.png

    KSMenuType currentMenu = KSMenuType.Hero;
    HeroDataTable.HeroData shownHero;

    // 용사 칸 바탕 그림 (수련 탭 칸과 같은 모양)
    public Image SlotStyleSource => levelStatContainer != null && levelStatContainer.slotPanels != null
        ? levelStatContainer.slotPanels.Where(p => p != null).Select(p => p.GetComponent<Image>()).FirstOrDefault(i => i != null) : null;

    void Awake()
    {
        if (heroContainer != null)
            heroContainer.owner = this;
        else
            Debug.LogWarning("[KSManagementCanvas] 용사 탭(heroContainer) 연결 없음 → 메뉴 Tools/Lobby/Add Hero Tab To KSManagement");
    }

    public override void OpenCanvas(Action closeCallback = null)
    {
        base.OpenCanvas(closeCallback);

        kSStatStateContainer.OpenContainer();
        levelStatContainer.OpenContainer();
        if (heroContainer != null)
            heroContainer.ClearSelection();
        ShowHero(null);
        SelectMenu(currentMenu);
        UpdateCanvas();
    }

    public void SelectMenu(KSMenuType menuType)
    {
        currentMenu = heroContainer != null ? menuType : KSMenuType.LevelStat;
        levelStatContainer.gameObject.SetActive(currentMenu == KSMenuType.LevelStat);
        if (heroContainer != null)
        {
            heroContainer.gameObject.SetActive(currentMenu == KSMenuType.Hero);
            if (currentMenu == KSMenuType.Hero)
                heroContainer.OpenContainer();
        }
        foreach (KSMMenuTapButton btn in GetComponentsInChildren<KSMMenuTapButton>(true))
            btn.SetSelected(btn.menuType == currentMenu);
    }

    public override void UpdateCanvas()
    {
        kSStatStateContainer.UpdatePanel(shownHero);
        levelStatContainer.UpdateContainer();
        if (heroContainer != null && heroContainer.gameObject.activeInHierarchy)
            heroContainer.Refresh();
    }

    // 용사 정보 보이기 (null = 슬라임): 그림·이름 + 능력치 칸
    public void ShowHero(HeroDataTable.HeroData hero)
    {
        shownHero = hero;
        AbilityData card = hero != null ? HeroCollectionContainer.GetHeroCard(hero.key) : null;
        if (heroThumImage != null)
        {
            heroThumImage.sprite = card != null && card.thum != null ? card.thum : slimeSprite;
            heroThumImage.enabled = heroThumImage.sprite != null;
            heroThumImage.preserveAspect = true;
        }
        if (heroNameText != null)
            heroNameText.text = hero == null ? TranslateManager.GetText("DamageMeter_Slime")
                : card != null && !string.IsNullOrEmpty(card.title) ? card.title : hero.key;
        kSStatStateContainer.UpdatePanel(shownHero);
    }

    public HeroDataTable.HeroData ShownHero => shownHero;


}
