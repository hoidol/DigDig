using UnityEngine;


// [B] 산들바람: 기본 탄 발사 + 같은 TileGroup 안 십자 4칸 슬라임에게 [공격속도 증가] 버프 (CrossBuffMinion)
[CreateAssetMenu(fileName = "Breeze", menuName = "MinionData/B/Breeze")]
public class BreezeMinionData : CrossBuffMinionData
{
    protected override float[] DefaultBuffValues => new[] { 1.2f, 1.3f, 1.4f, 1.5f, 1.6f };

    public override string GetBaseDescription(int mergeLv = 0)
    {
        return string.Format(TranslateManager.GetText("Minion.Breeze.Desc"), GetBuffPercent(mergeLv));
    }
}
