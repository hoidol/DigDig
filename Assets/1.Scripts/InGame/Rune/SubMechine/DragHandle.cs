using System.Collections.Generic;
using UnityEngine;

// 필드에서 끌어 옮길 수 있는 손잡이 공용 (폭격 슬라임 깃발 등)
// - 입력은 MinionFieldController 한 곳에서 처리: 누른 위치에서 grabRadius 안의 손잡이를 찾아 드래그
// - 소유 유닛이 선택돼 있으면 그 손잡이가 슬라임/캐릭터보다 우선, 아니면 유닛이 없는 자리에서만 잡힘
// - 위치 제한은 하위 클래스의 ClampPosition에서
// (2026-12-08 사용자) 잡는 범위 = 프리팹의 Collider2D(Trigger, grabCollider) → 범위는 프리팹에서 콜라이더로 조정
//   콜라이더 안을 누르면 다른 유닛보다 우선(IsDirectHit). 콜라이더가 없으면 예전처럼 grabRadius 원
//   메뉴 Tools/Minion/Add Grab Collider To Drag Handles (grabRadius × 1.2 원, Trigger)
public abstract class DragHandle : MonoBehaviour
{
    static readonly List<DragHandle> actives = new List<DragHandle>();

    [Tooltip("콜라이더(grabCollider)가 없을 때만 쓰는 잡는 반지름")] public float grabRadius = 0.5f;
    [Tooltip("잡는 범위 (Trigger). 비우면 자기 Collider2D")] public Collider2D grabCollider;
    public abstract IAllyUnit Owner { get; }
    public bool IsDragging { get; private set; }
    public virtual bool CanDragNow => true; // (2026-12-04) false면 잡히지 않음 (미니언 손잡이 = 브레이크타임에만)

    protected virtual void Awake()
    {
        if (grabCollider == null)
            grabCollider = GetComponent<Collider2D>();
        if (grabCollider != null)
            grabCollider.isTrigger = true;
    }

    protected virtual void OnEnable()
    {
        if (!actives.Contains(this))
            actives.Add(this);
    }

    protected virtual void OnDisable()
    {
        actives.Remove(this);
        IsDragging = false;
    }

    // 누른 곳이 잡는 콜라이더 안인지
    public bool IsDirectHit(Vector2 pos) => grabCollider != null && grabCollider.enabled && grabCollider.OverlapPoint(pos);

    // 잡는 범위 안이면 거리(가까울수록 우선), 아니면 -1. 콜라이더면 그 중심 기준
    float GrabDistance(Vector2 pos)
    {
        if (grabCollider != null && grabCollider.enabled)
            return grabCollider.OverlapPoint(pos) ? Vector2.Distance(pos, grabCollider.bounds.center) : -1f;
        float dist = Vector2.Distance(pos, transform.position);
        return dist <= grabRadius ? dist : -1f;
    }

    // pos에서 잡히는 손잡이 (preferOwner의 손잡이가 범위 안이면 그것, 아니면 가장 가까운 것)
    public static DragHandle FindAt(Vector2 pos, IAllyUnit preferOwner)
    {
        DragHandle closest = null;
        float minDist = float.MaxValue;
        foreach (DragHandle handle in actives)
        {
            if (!handle.CanDragNow)
                continue;
            float dist = handle.GrabDistance(pos);
            if (dist < 0f)
                continue;
            if (preferOwner != null && handle.Owner == preferOwner)
                return handle;
            if (dist < minDist)
            {
                minDist = dist;
                closest = handle;
            }
        }
        return closest;
    }

    public virtual Vector2 ClampPosition(Vector2 pos) => pos;

    public virtual void BeginHandleDrag()
    {
        IsDragging = true;
    }

    public virtual void DragTo(Vector2 pos)
    {
        transform.position = ClampPosition(pos);
    }

    public virtual void EndHandleDrag()
    {
        IsDragging = false;
    }
}
