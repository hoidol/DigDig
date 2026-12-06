using System.Collections;
using UnityEngine;

// 카드 드래그 블록 (2026-11-30): 하단 카드 줄의 minionKey 카드(머지 0)를 필드로 드래그하면 다음 단계
// - 빈 칸 소환: targetTileIndex 칸에 놓아야 함
// - 합성(mergeWithField): 필드에 있는 같은 종·머지 0 미니언 위에 놓아야 함 (카드 합성)
// 카드만 터치할 수 있고(포커스, 다른 UI·필드 막음), 카드 → 목표 칸으로 손 드래그 연출을 놓을 때까지 반복
// 카드가 손에 없으면 첫 칸을 그 카드로 바꾸고, 주사위 코인이 모자라면 모자란 만큼 채워 줌
public class PlaceOfferCardTutorialStep : TutorialStep
{
    [Header("드래그할 카드 미니언 key")]
    public string minionKey = "Orbit";

    [Header("true = 필드의 같은 종·머지 0 미니언 위로 (합성), false = targetTileIndex 빈 칸에 소환")]
    public bool mergeWithField;

    [Header("소환할 칸. 전체 6*6 기준 (x: 왼쪽 0 → 오른쪽 5, y: 맨 위 0 → 맨 아래 5). 비어 있지 않으면 가까운 빈 칸")]
    public Vector2Int targetTileIndex = new Vector2Int(1, 2);

    [Header("포커스 어두운 정도 (2026-12-06 진하게: 1 = focusDimColor 그대로). 카드와 놓을 칸 두 곳이 밝게 보임")]
    [Range(0f, 1.4f)] public float focusDim = 1f;

    int handIdx = -1;
    Tile targetTile;
    bool isGuiding;
    bool wasDragging;

    public override void Prepare()
    {
        if (!mergeWithField)
            Tutorial.ReserveTile(targetTileIndex);
    }

    protected override void OnEnter()
    {
        MinionOfferSystem system = MinionOfferSystem.Instance;
        if (system == null || MinionManager.Instance.GetMinionData(minionKey) == null)
        {
            Debug.LogError($"PlaceOfferCardTutorialStep 카드 시스템 없음 또는 없는 미니언 key {minionKey}");
            Complete();
            return;
        }

        targetTile = FindTargetTile();
        if (targetTile == null)
        {
            Debug.LogError($"PlaceOfferCardTutorialStep 놓을 칸 없음 ({minionKey}, 합성 {mergeWithField})");
            Complete();
            return;
        }

        handIdx = system.FindHandIdx(minionKey);
        if (handIdx < 0)
            handIdx = system.ForceCardForTutorial(0, minionKey);

        int lack = system.hand[handIdx].Price - Slime.Instance.diceCoin;
        if (lack > 0)
            Slime.Instance.AddDiceCoin(lack);

        isGuiding = true;
        wasDragging = false;
        system.cardDragFilter = idx => idx == handIdx;
        system.cardDropFilter = (idx, tile) => idx == handIdx && tile == targetTile;
        MinionFieldController.Instance.dragFilter = _ => false; // 필드 유닛은 못 잡게
        SetBlock(false);
        MinionOfferCard card = system.GetCardObject(handIdx);
        if (Canvas != null && card != null)
            Canvas.ShowFocus(card.transform, focusDim, targetTile.transform); // (2026-12-06) 카드 + 놓을 칸
        PlayFinger();
    }

    Tile FindTargetTile()
    {
        if (mergeWithField)
        {
            foreach (Tile tile in TileManager.Instance.tiles)
            {
                if (tile != null && tile.tileObject is Minion m && m.key == minionKey && m.mergeLevel == 0)
                    return tile;
            }
            return null;
        }
        Tile target = TileManager.Instance.GetTile(targetTileIndex);
        if (target != null && target.IsEmpty)
            return target;
        return TileManager.Instance.GetRandomEmptyTile();
    }

    void Update()
    {
        if (!IsActive || !isGuiding)
            return;
        MinionOfferSystem system = MinionOfferSystem.Instance;
        if (system == null)
            return;

        // 카드를 놓았음 (TryPlace 성공 → 그 칸이 비거나, 다 써서 새 카드가 나옴)
        if (handIdx >= system.hand.Count || system.hand[handIdx] == null || system.hand[handIdx].key != minionKey)
        {
            StartCoroutine(CoComplete());
            return;
        }

        bool dragging = system.IsCardDragging;
        if (dragging && !wasDragging && Canvas != null)
            Canvas.HideFinger();
        else if (!dragging && wasDragging)
            PlayFinger(); // 목표 칸에 놓지 못했으면 다시 안내
        wasDragging = dragging;
    }

    void PlayFinger()
    {
        MinionOfferCard card = MinionOfferSystem.Instance != null ? MinionOfferSystem.Instance.GetCardObject(handIdx) : null;
        if (Canvas != null && card != null && targetTile != null)
            Canvas.PlayFingerDrag(card.transform, targetTile.transform);
    }

    IEnumerator CoComplete()
    {
        EndGuide();
        yield return null;
        MinionFieldController.Instance.DeselectTile();
        Complete();
    }

    protected override void OnExit()
    {
        StopAllCoroutines();
        EndGuide();
    }

    void EndGuide()
    {
        if (!isGuiding)
            return;
        isGuiding = false;

        SetBlock(true);
        MinionOfferSystem system = MinionOfferSystem.Instance;
        if (system != null)
        {
            system.cardDragFilter = null;
            system.cardDropFilter = null;
        }
        if (MinionFieldController.Instance != null)
            MinionFieldController.Instance.dragFilter = null;
        if (Canvas != null)
        {
            Canvas.HideFinger();
            Canvas.HideFocus();
        }
    }
}
