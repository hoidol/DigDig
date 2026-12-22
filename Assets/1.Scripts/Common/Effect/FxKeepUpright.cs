using UnityEngine;

// (2026-12-22) 이펙트 루트가 길 방향 등으로 돌아가도 이 그림은 화면 기준 각도로 (가시 등 위아래가 있는 그림)
// - 가로(루트가 거의 안 돌아감) = 화면 기준 angle
// - (2026-12-22 사용자 "세로형 가로형일 때 고려") 세로(루트가 90° 가까이 돌아감)이고 useLocalWhenVertical = 돌아간 루트 기준 verticalLocalAngle
//   (플링 가시 분출: 가로 길 = 위로 찌름, 세로 길 = 길 양옆 바깥으로 번갈아 찌름 → 위로 겹쳐 기둥처럼 보이지 않게)
public class FxKeepUpright : MonoBehaviour
{
    [Tooltip("화면 기준 기울기(도)")] public float angle;
    [Tooltip("세로로 돌아간 이펙트에서는 부모 기준 각도를 씀")] public bool useLocalWhenVertical;
    [Tooltip("세로일 때 부모 기준 각도(도)")] public float verticalLocalAngle;

    void LateUpdate()
    {
        Transform parent = transform.parent;
        if (useLocalWhenVertical && parent != null && Mathf.Abs(Mathf.Sin(parent.eulerAngles.z * Mathf.Deg2Rad)) > 0.7f)
            transform.localRotation = Quaternion.Euler(0f, 0f, verticalLocalAngle);
        else
            transform.rotation = Quaternion.Euler(0f, 0f, angle);
    }
}
