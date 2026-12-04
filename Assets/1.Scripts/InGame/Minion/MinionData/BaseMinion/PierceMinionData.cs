using UnityEngine;


[CreateAssetMenu(fileName ="Pierce",menuName = "MinionData/C/Pierce")]
public class PierceMinionData : MinionData
{
    public int[] pierceCount = {3,3,4,4,5};

    public override string GetDescription(int level =0)
    {
        return string.Format(TranslateManager.GetText("Minion.Pierce.Desc"), pierceCount[level]);
    }

}