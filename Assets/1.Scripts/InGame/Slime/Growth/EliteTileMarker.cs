using UnityEngine;
using UnityEngine.UI;

// (2026-12-19) 정예 칸 표시 마커: 프리팹 Resources/Prefabs/EliteTileMarker (만들기 = Tools/UI/Create Elite Tile Marker Prefab)
// - EliteArea가 정예 칸마다 복사해서 그 타일의 자식으로 붙임 (타일 크기에 맞게 늘림, 룬 그림보다 아래)
// - tintTargets에 넣은 그래픽만 용사 색(HeroSlimeAbility.tileColor)으로 칠함. 비우면 프리팹 색 그대로
// - 터치는 막지 않음 (자식 그래픽 포함 raycastTarget을 실행 때 끔)
public class EliteTileMarker : MonoBehaviour
{
    public Graphic[] tintTargets;

    public void SetColor(Color color)
    {
        if (tintTargets == null)
            return;
        foreach (Graphic g in tintTargets)
            if (g != null)
                g.color = color;
    }

    void Awake()
    {
        foreach (Graphic g in GetComponentsInChildren<Graphic>(true))
            g.raycastTarget = false;
    }
}
