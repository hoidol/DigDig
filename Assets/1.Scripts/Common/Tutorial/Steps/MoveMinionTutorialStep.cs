using UnityEngine;

// (2026-12-26 사용자) 미니언 이동 블록: 필드의 minionKey 미니언을 지정한 칸으로 드래그하면 다음 단계 (브레이크타임에 둘 것)
// 놓을 때까지 손가락 드래그 연출이 계속 나온다 (DragTutorialStep)
public class MoveMinionTutorialStep : DragTutorialStep
{
    [Header("옮길 미니언 key (필드에 있는 첫 번째)")]
    public string minionKey = "Ice";

    [Header("옮길 칸. 전체 6*6 기준 (x: 왼쪽 0 → 오른쪽 5, y: 맨 위 0 → 맨 아래 5). 다른 미니언이 있으면 랜덤 빈 칸")]
    public Vector2Int targetTileIndex = new Vector2Int(1, 2);

    public override void Prepare()
    {
        base.Prepare();
        Tutorial.ReserveTile(targetTileIndex);
    }

    protected override void OnEnter()
    {
        Minion minion = null;
        foreach (Tile t in TileManager.Instance.tiles)
        {
            if (t != null && t.tileObject is Minion m && m.key == minionKey)
            {
                minion = m;
                break;
            }
        }
        Tile target = TileManager.Instance.GetTile(targetTileIndex);
        if (minion != null && target != null && target.tileObject == (ITileObject)minion)
        {
            Complete(); // 이미 그 칸에 있음
            return;
        }
        if (target == null || target.tileObject is Minion)
            target = TileManager.Instance.GetRandomEmptyTile();
        if (minion == null || target == null)
        {
            Debug.LogError($"MoveMinionTutorialStep 필드에 {minionKey} 미니언이 없거나 옮길 칸 없음");
            Complete();
            return;
        }
        BeginGuide(minion, target);
    }

    protected override bool IsDropDone() => targetTile.tileObject == dragObject;

    // 튜토리얼 창의 자동 진행·테스트: 플레이어 대신 놓기
    public void DropForTest()
    {
        if (IsActive && dragObject != null && !IsDropDone())
            MinionFieldController.Instance.DropOnTile(dragObject, targetTile);
    }
}
