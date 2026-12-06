using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-05 사용자) 용사 정보 창: 로비 [용사] 탭에서 보유한 용사 칸을 누르면 열림 (HeroCollectionContainer.OnClickedSlot)
//   이름·썸네일 + 레벨(◀▶, 1 ~ SLIME_MAX_LEVEL) → 레벨을 바꾸면 설명(정예 버프 수치)·스탯 칸이 그 레벨 값으로
//   스탯 = HeroData.csv 기본 + Add열 × (Lv-1) + 수련 포인트 (로비 KS 화면과 같은 계산)
//   스킬 3칸 = 아이콘·이름·해방 레벨, 누르면 스킬 정보(이름·단계·소모 에너지·설명) 말풍선 (다시 누르면 닫힘)
// UI는 씬에 있음 (MinionInfoCanvas를 복사해 만든 것, 메뉴 Tools/Lobby/Setup HeroInfoCanvas). 실행 중 생성 없음
public class HeroInfoCanvas : CanvasUI<HeroInfoCanvas>
{
    public TMP_Text nameText;
    public Image thumImage;
    public TMP_Text levelText;
    public GameObject levelUpButton;
    public GameObject levelDownButton;
    public TMP_Text descText;
    public HeroInfoStatPanel[] statPanels;
    public HeroInfoSkillSlot[] skillSlots;

    [Header("스킬 정보 말풍선")]
    public GameObject skillTooltip;
    public TMP_Text skillTooltipTitle;
    public TMP_Text skillTooltipDesc;

    // 스탯 칸 순서 (칸이 더 많으면 남는 칸 숨김)
    public static readonly StatType[] STATS =
    {
        StatType.AttackPower, StatType.AttackSpeed, StatType.CritChance, StatType.CritPower, StatType.AttackRange,
    };

    HeroDataTable.HeroData hero;
    HeroSlimeAbility ability;
    AbilityData card;
    int level = 1;
    int shownSkill = -1;

    public int Level => level;
    public HeroDataTable.HeroData Hero => hero;

    public void OpenCanvas(HeroDataTable.HeroData hero, Action closeCallback = null)
    {
        this.hero = hero;
        card = HeroCollectionContainer.GetHeroCard(hero.key);
        ability = card != null ? card.prefab as HeroSlimeAbility : null;
        level = 1;
        base.OpenCanvas(closeCallback);
        for (int i = 0; i < skillSlots.Length; i++)
            if (skillSlots[i] != null)
                skillSlots[i].Bind(this, i);
        HideSkillTooltip();
        UpdateCanvas();
    }

    public void UpdateCanvas()
    {
        if (hero == null)
            return;
        if (nameText != null)
            nameText.text = card != null && !string.IsNullOrEmpty(card.title) ? card.title : hero.key;
        if (thumImage != null)
        {
            thumImage.sprite = card != null ? card.thum : null;
            thumImage.enabled = thumImage.sprite != null;
            thumImage.preserveAspect = true;
        }
        if (levelText != null)
            levelText.text = level.ToString();
        if (levelUpButton != null)
            levelUpButton.SetActive(level < GameSetting.SLIME_MAX_LEVEL);
        if (levelDownButton != null)
            levelDownButton.SetActive(level > 1);
        if (descText != null)
            descText.text = GetDescription(level);

        for (int i = 0; i < statPanels.Length; i++)
        {
            if (statPanels[i] == null)
                continue;
            bool on = i < STATS.Length;
            statPanels[i].gameObject.SetActive(on);
            if (on)
                statPanels[i].Set(STATS[i], GetStat(STATS[i], level));
        }
        for (int i = 0; i < skillSlots.Length; i++)
            if (skillSlots[i] != null)
                skillSlots[i].Refresh(ability, level);
        if (shownSkill >= 0)
            ShowSkillTooltip(shownSkill);
    }

    // 설명 + 정예 버프(지금 레벨 수치)
    public string GetDescription(int lv)
    {
        string text = hero.Desc;
        if (ability != null && hero.HasEliteBuff)
            text += $"\n\n<color=#FFD95A>{TranslateManager.GetText("HeroSelect_EliteBuff")}</color>  {ability.GetEliteBuffText(lv)}";
        return text;
    }

    // 용사 그 레벨 스탯 (표에 없으면 슬라임 기본) + 수련 포인트
    public float GetStat(StatType statType, int lv)
    {
        SlimeManager sm = SlimeManager.Instance;
        if (hero.TryGetStat(statType, lv, out float v))
            return sm.GetTotalStatValue(v, statType);
        SlimeData slime = sm.GetSlimeData(Enum.Parse<SlimeName>(UserDataManager.Instance.userData.characterName));
        return sm.GetTotalStatValue(slime, statType);
    }

    public void OnClickedLevelUp()
    {
        if (level >= GameSetting.SLIME_MAX_LEVEL)
            return;
        level++;
        SoundManager.Play(SFXType.TabChange);
        UpdateCanvas();
    }

    public void OnClickedLevelDown()
    {
        if (level <= 1)
            return;
        level--;
        SoundManager.Play(SFXType.TabChange);
        UpdateCanvas();
    }

    // 스킬 칸 누름: 같은 칸 = 닫기, 다른 칸 = 그 스킬
    public void OnClickedSkill(int idx)
    {
        if (shownSkill == idx)
        {
            HideSkillTooltip();
            return;
        }
        SoundManager.Play(SFXType.TabChange);
        ShowSkillTooltip(idx);
    }

    public void ShowSkillTooltip(int idx)
    {
        shownSkill = idx;
        for (int i = 0; i < skillSlots.Length; i++)
            if (skillSlots[i] != null)
                skillSlots[i].SetSelected(i == idx);
        if (skillTooltip == null || ability == null)
            return;
        skillTooltip.SetActive(true);
        int unlockLv = LevelUpChoiceRule.GetSkillUnlockLevel(idx);
        if (skillTooltipTitle != null)
            skillTooltipTitle.text = $"<b>{ability.GetSkillName(idx)}</b>  <size=75%><color=#B8B8C8>{HeroSlimeAbility.GetSkillStageName(idx)}</color></size>";
        if (skillTooltipDesc != null)
        {
            string unlock = level >= unlockLv
                ? ""
                : $"\n<color=#FFD95A>{string.Format(TranslateManager.GetText("HeroHud_UnlockAt"), unlockLv)}</color>";
            skillTooltipDesc.text = $"{ability.GetSkillDesc(idx)}\n{ability.GetSkillCostText(idx)}{unlock}";
        }
    }

    public void HideSkillTooltip()
    {
        shownSkill = -1;
        if (skillTooltip != null)
            skillTooltip.SetActive(false);
        foreach (HeroInfoSkillSlot s in skillSlots)
            if (s != null)
                s.SetSelected(false);
    }

    public override void CloseCanvas()
    {
        HideSkillTooltip();
        base.CloseCanvas();
    }
}
