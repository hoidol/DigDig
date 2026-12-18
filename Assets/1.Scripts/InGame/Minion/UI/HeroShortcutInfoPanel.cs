using UnityEngine;

// (2026-12-05) 슬라임(용사) 선택 시 스탯 칸: 현재 값 (용사 레벨·버프 반영). (2026-12-18) 미니언과 같은 5칸
// 이전 이름 SlimeShortcutInfoPanel (guid 유지, 씬 오브젝트 이름도 HeroShortcutInfoPanel)
public class HeroShortcutInfoPanel : MonoBehaviour
{
    public InGame.MinionStatPanel[] statPanels;

    // (2026-12-18 사용자) 미니언과 같은 5칸: 공격력 · 공격 속도 · 사거리 · 치명타 확률 · 치명타 배율. 메뉴 Tools/InGame/Hero Shortcut Stat Panels To 5
    static StatType[] DISPLAY_STAT_TYPES => MinionShortcutInfoPanel.DISPLAY_STAT_TYPES;

    public void SetCharacter(Slime character)
    {
        gameObject.SetActive(true);
        SlimeStatManager statMgr = character != null ? character.statMgr : null;

        for (int i = 0; i < statPanels.Length; i++)
        {
            if (statPanels[i] == null)
                continue;
            if (statMgr == null || i >= DISPLAY_STAT_TYPES.Length)
            {
                statPanels[i].gameObject.SetActive(false);
                continue;
            }
            StatType type = DISPLAY_STAT_TYPES[i];
            statPanels[i].gameObject.SetActive(true);
            statPanels[i].titleText.text = StatData.GetTitle(type);
            statPanels[i].valueText.text = FormatValue(type, statMgr.GetValue(type));
            if (statPanels[i].thumImage != null)
                statPanels[i].thumImage.sprite = StatData.GetThum(type);
        }
    }

    // 공격력은 용사 레벨 증가분(예 +6.2)으로 소수가 생겨 소수 1자리까지, 나머지는 공용 표시 (치명타 확률 "15.0%", 치명타 배율 "200.0%")
    static string FormatValue(StatType type, float value) =>
        type == StatType.AttackPower ? value.ToString("0.#") : StatData.GetValueToString(type, value);
}
