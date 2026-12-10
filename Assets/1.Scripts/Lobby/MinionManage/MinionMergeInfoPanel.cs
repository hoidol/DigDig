using System.Collections.Generic;
using TMPro;
using UnityEngine;

// 미니언 정보 창의 머지 레벨별 스탯 보기 (▲▼ 버튼으로 머지 레벨 바꿈)
// (2026-11-26) 머지 레벨 표시 = 별 이미지 대신 MergeLvText 글씨 (미니언 머리 위와 같은 숫자 = 머지 레벨 + 1, MinionGameStatePanel.GetMergeLevelText)
public class MinionMergeInfoPanel : MonoBehaviour
{
    public Lobby.MinionStatPanel[] statPanels;
    public GameObject mergeUpButton;
    public GameObject mergeDownButton;
    
    public TMP_Text mergeLvText; // 씬의 MergeLvText
    public int mergeLevel;
    UserMinion userMinion;
    MinionData minionData;
    public void SetMinionData(UserMinion userMinion, MinionData minionData)
    {
        this.userMinion = userMinion;
        this.minionData = minionData;

        mergeLevel = 0;
        
        

        UpdatePanel();
    }

    void UpdateMergeLevelText()
    {
        if (mergeLvText != null)
            mergeLvText.text = MinionGameStatePanel.GetMergeLevelText(mergeLevel);
    }

    public void UpdatePanel()
    {
        mergeUpButton.SetActive(false);
        mergeDownButton.SetActive(false);
        if (minionData.growth == 1)
        {
            if (mergeLevel < MinionData.MAX_MERGE_LEVEL)
                mergeUpButton.SetActive(true);

            if (mergeLevel > 0)
                mergeDownButton.SetActive(true);

            UpdateMergeLevelText();
        }
        List<MinionStat> minionStats = minionData.GetDisplayMinionStats();

        // (2026-12-10 사용자) 표시 스탯 뒤에 치명률·치명력 (표시 목록에 이미 있으면 다시 안 붙임)
        //   치명률 = MinionData.csv CritChance (머지 레벨 값, 없으면 0) / 치명력 = 미니언 공통 GameSetting.INIT_CRIT_POWER (AllyUnitDamageData.Init)
        var extra = new List<(StatType type, float value)>();
        if (!minionStats.Exists(s => s.statType == StatType.CritChance))
            extra.Add((StatType.CritChance, minionData.GetMinionStat(StatType.CritChance)?.GetValue<float>(mergeLevel) ?? 0f));
        if (!minionStats.Exists(s => s.statType == StatType.CritPower))
            extra.Add((StatType.CritPower, GameSetting.INIT_CRIT_POWER));

        for (int i = 0; i < statPanels.Length; i++)
        {
            if (i < minionStats.Count)
            {
                statPanels[i].SetMinionStat(minionStats[i], mergeLevel, minionData.GetRandomRatio(minionStats[i].statType));
                statPanels[i].gameObject.SetActive(true);
            }
            else if (i - minionStats.Count < extra.Count)
            {
                var e = extra[i - minionStats.Count];
                statPanels[i].SetStat(e.type, e.value);
                statPanels[i].gameObject.SetActive(true);
            }
            else
            {
                statPanels[i].gameObject.SetActive(false);
            }

        }
        if (minionStats.Count + extra.Count > statPanels.Length)
            Debug.LogWarning($"[MinionMergeInfoPanel] 스탯 칸 부족 ({statPanels.Length}칸, 필요 {minionStats.Count + extra.Count}) → 씬 Stat_Scroll/Contents에 StatPanel 추가 후 연결");
    }

    public void OnClickedMergeUp()
    {
        mergeLevel++;
        UpdatePanel();
    }
    public void OnClickedMergeDown()
    {
        mergeLevel--;
        UpdatePanel();
    }
}
