using UnityEngine;

// (2026-11-30) 적 경로를 거꾸로(도착 지점 → 출발 지점) 가는 진화 스킬 오브젝트용 (눈송이 큰 눈·발비마 굴러가는 폭탄)
// 경로 = 주 경로(EnemyFieldController.MainRoute, 0번). 고리가 아니라 열린 선: 0 = 도착 지점, Length = 출발 지점
public class ReverseRoute
{
    readonly Vector2[] points; // 도착 → 출발 순서
    public float Length { get; }
    public bool IsValid => points != null && points.Length >= 2 && Length > 0f;

    ReverseRoute(Vector2[] points)
    {
        this.points = points;
        float total = 0f;
        for (int i = 0; i + 1 < points.Length; i++)
            total += Vector2.Distance(points[i], points[i + 1]);
        Length = total;
    }

    // 주 경로를 뒤집어 만듦 (경로가 없으면 null)
    public static ReverseRoute FromMainRoute()
    {
        EnemyFieldController field = EnemyFieldController.Instance;
        Transform[] route = field != null ? field.MainRoute : null;
        if (route == null)
            return null;
        var list = new System.Collections.Generic.List<Vector2>();
        for (int i = route.Length - 1; i >= 0; i--)
            if (route[i] != null)
                list.Add(route[i].position);
        var result = new ReverseRoute(list.ToArray());
        return result.IsValid ? result : null;
    }

    // 도착 지점부터 distance만큼 거꾸로 간 위치 (0 이하 = 도착 지점, Length 이상 = 출발 지점)
    public Vector2 GetPoint(float distance)
    {
        if (distance <= 0f)
            return points[0];
        for (int i = 0; i + 1 < points.Length; i++)
        {
            float len = Vector2.Distance(points[i], points[i + 1]);
            if (distance <= len && len > 0f)
                return Vector2.Lerp(points[i], points[i + 1], distance / len);
            distance -= len;
        }
        return points[points.Length - 1];
    }
}
