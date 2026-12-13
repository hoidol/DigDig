using UnityEngine;

// (2026-12-04) 미니언이 필드에 세우는 드래그 손잡이 공용 부모 (쏘나 깃발 MortarFlag · 전도니 피뢰침 LightningRod)
// - 브레이크타임에만 드래그 (CanDragNow, wave 중엔 잡히지 않고 드래그 중 wave가 시작되면 놓음)
// - 꽂은 자리(Anchor)를 기억하고 보이는 위치는 매 프레임 주인 미니언 공격 범위 안으로 (UpdatePosition)
//   → 미니언을 옮기는 중엔 범위 끝을 따라오고, 범위가 다시 닿으면 꽂은 자리로 복귀
// - 머지·카드 합성 결과 미니언은 놓인 칸(타일 위) 미니언의 손잡이 자리를 이어받음
//   (MinionFieldController: Minion.CaptureHandleAnchors → 새 미니언 InheritHandleAnchors → 자리를 정할 때 TakeInheritedAnchor(Index))
// 새 손잡이도 이걸 상속 → InitHandle(주인, 번호) + 자리를 정할 때 Place, 매 프레임 UpdatePosition
public abstract class MinionDragHandle : DragHandle
{
    [Tooltip("범위 표시 (scale = 반지름, 비워도 됨)")] public Transform rangeTr;

    protected Minion minion;
    public override IAllyUnit Owner => minion;
    public int Index { get; private set; }     // 같은 미니언의 몇 번째 손잡이 (머지 때 자리를 이어받는 기준)
    public Vector2 Anchor { get; set; }        // 꽂은 자리
    public bool IsPlaced { get; private set; } // 자리를 정했는지 (정하기 전엔 이어받을 자리 없음)

    public static bool IsBreakTimeNow => GameManager.Instance == null || GameManager.Instance.isBreakTime || MultiGame.IsRuleActive; // (2026-12-13) 멀티 = 항상
    public override bool CanDragNow => IsBreakTimeNow;

    public void InitHandle(Minion owner, int index)
    {
        if (minion != null && minion != owner)
            minion.UnregisterDragHandle(this);
        minion = owner;
        Index = index;
        IsPlaced = false;
        owner?.RegisterDragHandle(this);
        ShowRange(false);
    }

    public void Place(Vector2 anchor)
    {
        Anchor = anchor;
        IsPlaced = true;
    }

    // 자리 다시 정하기 전 (풀 재사용 등)
    public void ResetPlacement() => IsPlaced = false;

    // 드래그 중이면 손잡이 자리를 꽂은 자리로, 보이는 위치는 범위 안으로
    public void UpdatePosition()
    {
        if (IsDragging)
            Anchor = transform.position; // DragTo에서 이미 범위 안으로 제한됨
        transform.position = ClampPosition(Anchor);
    }

    public override Vector2 ClampPosition(Vector2 pos)
    {
        if (minion == null)
            return pos;
        Vector2 center = minion.transform.position;
        Vector2 offset = pos - center;
        float range = minion.AttackRange;
        if (offset.magnitude > range)
            offset = offset.normalized * range;
        return center + offset;
    }

    public void ShowRange(bool show)
    {
        if (rangeTr != null)
            rangeTr.gameObject.SetActive(show);
    }

    public override void BeginHandleDrag()
    {
        base.BeginHandleDrag();
        ShowRange(true);
    }

    protected virtual void OnDestroy()
    {
        if (minion != null)
            minion.UnregisterDragHandle(this);
    }
}
