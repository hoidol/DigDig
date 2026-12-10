
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lobby
{
    public class MinionStatPanel : MonoBehaviour
    {
        // public MinionStatType statType;
        public TMP_Text titleText;
        public TMP_Text valueText;
        public Image thumImage;
        public void SetMinionStat(MinionStat minionStat, int mergeLv, float randomRatio = 0f)
        {
            if (thumImage != null)
                thumImage.sprite = minionStat.Thum;

            titleText.text = minionStat.Title;
            valueText.text = minionStat.GetValueToString(mergeLv, randomRatio);
        }

        // (2026-12-10 사용자) 미니언 표시 스탯 목록에 없는 값(치명률·치명력)을 StatData 형식으로 표시
        public void SetStat(StatType statType, float value)
        {
            if (thumImage != null)
                thumImage.sprite = StatData.GetThum(statType);
            titleText.text = StatData.GetTitle(statType);
            valueText.text = StatData.GetValueToString(statType, value);
        }
    }

}