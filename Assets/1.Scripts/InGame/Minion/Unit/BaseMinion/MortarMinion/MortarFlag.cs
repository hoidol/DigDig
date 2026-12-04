using UnityEngine;

// 폭격 슬라임의 깃발: 폭탄이 떨어지는 지점. 드래그로 옮김 (슬라임 사거리 안으로 제한)
// 슬라임의 자식이 아니라 월드에 따로 둠 → 슬라임을 다른 칸으로 옮겨도 깃발 자리는 유지 (사거리 밖이면 당겨짐)
// 프리팹: 깃발 스프라이트 + rangeTr(폭발 범위 원, 슬라임 사거리 rangeTr와 같은 규칙: scale = 반지름)
// (2026-12-04) 공용 부모 MinionDragHandle: 브레이크타임에만 드래그 · 꽂은 자리/범위 제한 · 머지 때 자리 이어받기
public class MortarFlag : MinionDragHandle
{
    public void Init(MortarMinion owner) => InitHandle(owner, 0);

    public void SetRangeRadius(float radius)
    {
        if (rangeTr != null)
            rangeTr.localScale = Vector3.one * radius;
    }
}
