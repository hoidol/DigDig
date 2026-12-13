using TMPro;
using UnityEngine;

// 유닛 정보(AllySettingPanel)에서 미니언을 골랐을 때: 이름·설명 + 스탯 칸
// (2026-12-11 사용자) 스탯 칸 = 한눈에 5개 고정: 공격력 · 공격 속도 · 사거리 · 치명타 확률 · 치명타 배율 (데이터 displayStatTypes 대신)
//   공격력·공격 속도·사거리 = 데이터 표시 형식(버프 반영 현재 값, 공격력 랜덤 범위) / 데이터에 없으면 그 칸 숨김
//   치명타 확률 = statDic CritChance(% 단위, 버프 반영) / 치명타 배율 = GameSetting.INIT_CRIT_POWER × (1 + 버프 %/100) (AllyUnitDamageData와 같음)
//   칸이 5개보다 적게 연결돼 있으면 앞에서부터 채움
public class MinionShortcutInfoPanel : MonoBehaviour
{
    public InGame.MinionStatPanel[] minionStatPanels;
    public TMP_Text nameText;
    public TMP_Text descText;

    public static readonly StatType[] DISPLAY_STAT_TYPES =
    {
        StatType.AttackPower,
        StatType.AttackSpeed,
        StatType.AttackRange,
        StatType.CritChance,
        StatType.CritPower,
    };

    public void SetMinion(Minion minion)
    {
        gameObject.SetActive(true);
        // (2026-12-11) 글씨 칸이 비어 있어도 에러 없이 (이전: descText가 빠져 있으면 예외 → 선택·드래그 전체가 멈춤)
        if (nameText != null)
            nameText.text = minion.minionData.Title;
        if (descText != null)
            descText.text = minion.Description;
        else
            Debug.LogWarning("[MinionShortcutInfoPanel] descText 연결 없음 (AllySettingPanel/Root/DescBg/DescText)");

        for (int i = 0; i < minionStatPanels.Length; i++)
        {
            InGame.MinionStatPanel panel = minionStatPanels[i];
            if (panel == null)
                continue;
            if (i >= DISPLAY_STAT_TYPES.Length)
            {
                panel.gameObject.SetActive(false);
                continue;
            }
            StatType type = DISPLAY_STAT_TYPES[i];
            panel.gameObject.SetActive(true);
            switch (type)
            {
                case StatType.CritChance:
                    panel.SetStat(type, minion.CritChance);
                    break;
                case StatType.CritPower:
                    panel.SetStat(type, GameSetting.INIT_CRIT_POWER * (1f + minion.CritPowerBonus / 100f));
                    break;
                default:
                    panel.SetMinionStat(minion, type); // 데이터에 없으면 스스로 숨김
                    break;
            }
        }
    }
}
