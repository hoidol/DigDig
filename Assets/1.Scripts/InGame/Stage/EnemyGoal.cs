using UnityEngine;

// (2026-12-13 사용자) 적 도착 지점 표시 (스테이지 맵 Stage{N} 아래, 경로 도착 지점에 하나). 그림 없이 이펙트만
// - 프리팹 3.Prefabs/Stage/EnemyGoal.prefab: 루트(이 컴포넌트) → Fx(고른 이펙트). 크기 = 타일 1칸 = 1
// - 정렬 = UnderDefault 20~30 (맵 판 -500 · 경로 선 10 위, 적 아래)
// - 만들기·배치 = 메뉴 Tools/Effect/Goal/… · Tools/Stage/Goal/… (CommonFxBuilder.Goal.cs)
public class EnemyGoal : MonoBehaviour
{
    public Transform fx;
}
