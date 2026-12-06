using UnityEngine;


// [B] 격노: 기본 탄 발사 + 같은 TileGroup 안 십자 4칸 슬라임에게 [공격력 증가] 버프 (CrossBuffMinion)
[CreateAssetMenu(fileName = "Rage", menuName = "MinionData/B/Rage")]
public class RageMinionData : CrossBuffMinionData
{
    protected override float[] DefaultBuffValues => new[] { 1.1f, 1.15f, 1.2f, 1.25f, 1.3f };

    public override string GetBaseDescription(int mergeLv = 0)
    {
        return string.Format(TranslateManager.GetText("Minion.Rage.Desc"), GetBuffPercent(mergeLv));
    }
}
