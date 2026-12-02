using UnityEngine;

// (2026-12-02) 전도니(전디 진화) 피뢰침: 진화한 전디가 2개를 세우고 둘 다와 번개 선으로 연결 → 선에 닿은 적 피해
// 드래그로 옮김 (쏘나 깃발과 같은 DragHandle), 전디 공격 범위 안으로 제한
// 프리팹 = 3.Prefabs/Minion/Evolution/LightningRod (메뉴 Tools/Minion/Create LightningRod Prefab)
//   Body  = 피뢰침 그림 (SpriteRenderer, 그림·크기는 프리팹에서 설정)
//   Point = 번개 선이 닿는 자리 (Transform, 프리팹에서 위치 조정. 비우면 피뢰침 위치)
public class LightningRod : DragHandle
{
    [Tooltip("번개 선이 닿는 자리 (비우면 피뢰침 위치)")] public Transform point;
    [Tooltip("공격 범위 표시 (선택·드래그 중에만, scale = 반지름, 비워도 됨)")] public Transform rangeTr;

    Minion owner;
    System.Func<Vector2, Vector2> clamp;
    public override IAllyUnit Owner => owner;
    public Vector2 PointPos => point != null ? (Vector2)point.position : (Vector2)transform.position;

    public void Init(Minion owner, System.Func<Vector2, Vector2> clamp)
    {
        this.owner = owner;
        this.clamp = clamp;
        ShowRange(false);
    }

    public void ShowRange(bool show)
    {
        if (rangeTr != null)
            rangeTr.gameObject.SetActive(show);
    }

    public void SetRangeRadius(float radius, Vector2 center)
    {
        if (rangeTr == null)
            return;
        rangeTr.position = center;
        rangeTr.localScale = Vector3.one * radius;
    }

    public override Vector2 ClampPosition(Vector2 pos) => clamp != null ? clamp(pos) : pos;

    public override void BeginHandleDrag()
    {
        base.BeginHandleDrag();
        ShowRange(true);
    }

    public override void EndHandleDrag()
    {
        base.EndHandleDrag();
        ShowRange(false);
    }
}
