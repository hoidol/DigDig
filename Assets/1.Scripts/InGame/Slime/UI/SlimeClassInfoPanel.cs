using TMPro;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;

// (2026-11-21) 유닛 정보 패널(AllySettingPanel)에서 슬라임을 선택했을 때: 공격 타입 칸 옆에 현재 종족·직업 칸 + 설명 칸에
//   "종족 이름 : 설명" / "직업 이름 : 설명" (설명 칸은 세로 스크롤)
// (2026-12-18 사용자) 이름 칸 = HeroBadge 하나: 슬라임이면 "슬라임"(AllyInfo_SlimeName), 미니언이면 미니언 이름. 메뉴 Tools/InGame/Use Hero Badge As Ally Name
public class SlimeClassInfoPanel : MonoBehaviour
{
    // (2026-11-28) 종족·직업 칸(RaceBadge·JobBadge) → 용사 칸 하나(씬 HeroBadge). 메뉴 Tools/InGame/Replace Race·Job Badge With Hero Badge
    [Header("용사 칸")]
    [FormerlySerializedAs("raceBadge")] public CanvasGroup heroBadge;
    // (2026-12-18 사용자) 이름 칸 = HeroBadge 하나(미니언·슬라임 공용, 그림 없음·글씨 왼쪽 정렬). 이전 NameText 삭제
    [FormerlySerializedAs("raceText")] public TMP_Text heroText;
    [Header("공용")]
    public TMP_Text descText;    // 설명 (미니언 설명과 같은 글씨)
    public ScrollRect descScroll; // 설명 스크롤
    public float disabledAlpha = 0.35f;

    // (2026-11-23) 종족·직업 → 용사 하나: 용사 칸(heroBadge) = 고른 용사 그림·이름(미선택이면 흐리게 "용사"). 설명 = 용사 설명 + 에너지
    public void ShowSlime(Slime slime)
    {
        SlimeAbilityInventory inv = slime != null ? slime.abilityInventory : null;
        HeroSlimeAbility hero = inv?.Get<HeroSlimeAbility>();

        // (2026-12-18 사용자) 이름 칸 = HeroBadge 하나: 슬라임이면 "슬라임"
        // (2026-12-22 사용자) 용사로 변신한 뒤엔 용사 직업 이름("레인저"·"기사")
        bool hasHero = hero != null && hero.data != null;
        SetName(hasHero ? hero.data.title : TranslateManager.GetText("AllyInfo_SlimeName"));

        if (descText != null)
        {
            // (2026-12-05) 용사를 고르기 전 = 슬라임 설명 (SlimeData.csv Desc)
            // (2026-12-22 사용자) 고른 뒤 = 공격 형태 + 정예 버프 두 줄만 (에너지·스킬 줄 삭제)
            string slimeDesc = slime != null && slime.statMgr != null && slime.statMgr.slimeData != null ? slime.statMgr.slimeData.Desc : null;
            if (hasHero)
                descText.text = hero.GetAllyInfoText();
            else
                descText.text = !string.IsNullOrEmpty(slimeDesc)
                    ? slimeDesc
                    : GetLine(null, TranslateManager.GetText("KSM_Tab_Hero"), string.Format(TranslateManager.GetText("HeroInfo_PickAt"), LevelUpChoiceRule.HERO_LEVEL));
        }
        ResetScroll();
    }

    public void ShowMinion(Minion minion)
    {
        SetName(minion != null && minion.minionData != null ? minion.minionData.Title : "");
        ResetScroll();
    }

    void SetName(string title)
    {
        if (heroBadge == null)
        {
            Debug.LogWarning("[SlimeClassInfoPanel] heroBadge 연결 없음 (AllySettingPanel/Root/HeroBadge)");
            return;
        }
        heroBadge.gameObject.SetActive(true);
        heroBadge.alpha = 1f;
        if (heroText != null)
            heroText.text = title;
    }

    // "오크 : 버프 칸 미니언·슬라임: 공격력 +10%" / 아직 없으면 "종족 : Lv.1에 선택"
    static string GetLine(SlimeAbility ability, string emptyName, string emptyDesc)
    {
        if (ability == null || ability.data == null)
            return $"<color=#9AA0A6>{emptyName} : {emptyDesc}</color>";
        string desc = ability.data.GetDescription(ability.level);
        return $"<b>{ability.data.title}</b> : {desc}";
    }

    // 글씨 길이가 바뀌면 스크롤 내용 크기를 다시 계산하고 맨 위로 (패널이 켜진 뒤에 해야 해서 LateUpdate에서)
    bool needsScrollReset;
    void ResetScroll() => needsScrollReset = true;

    void LateUpdate()
    {
        if (!needsScrollReset)
            return;
        needsScrollReset = false;
        if (descScroll == null || descScroll.content == null)
            return;
        Canvas.ForceUpdateCanvases();
        LayoutRebuilder.ForceRebuildLayoutImmediate(descScroll.content);
        descScroll.verticalNormalizedPosition = 1f;
    }
}
