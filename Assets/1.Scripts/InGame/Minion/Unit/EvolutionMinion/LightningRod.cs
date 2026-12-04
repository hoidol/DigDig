using UnityEngine;

// (2026-12-02) 전도니(전디 진화) 피뢰침: 진화한 전디가 세우고 번개 선으로 연결 → 선에 닿은 적 피해
// 드래그로 옮김, 전디 공격 범위 안으로 제한 (2026-12-04 공용 부모 MinionDragHandle: 브레이크타임에만 드래그 · 머지 때 자리 이어받기)
// 프리팹 = 3.Prefabs/Minion/Evolution/LightningRod (메뉴 Tools/Minion/Create LightningRod Prefab)
//   Body  = 피뢰침 그림 (SpriteRenderer, 그림·크기는 프리팹에서 설정)
//   Point = 번개 선이 닿는 자리 (Transform, 프리팹에서 위치 조정. 비우면 피뢰침 위치)
//   rangeTr = 공격 범위 표시 (드래그 중에만, 전디 위치로 옮김)
public class LightningRod : MinionDragHandle
{
    [Tooltip("번개 선이 닿는 자리 (비우면 피뢰침 위치)")] public Transform point;

    public Vector2 PointPos => point != null ? (Vector2)point.position : (Vector2)transform.position;

    public void Init(Minion owner, int index) => InitHandle(owner, index);

    public void SetRangeRadius(float radius, Vector2 center)
    {
        if (rangeTr == null)
            return;
        rangeTr.position = center;
        rangeTr.localScale = Vector3.one * radius;
    }

    public override void EndHandleDrag()
    {
        base.EndHandleDrag();
        ShowRange(false);
    }
}
