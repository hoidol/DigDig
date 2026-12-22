using UnityEngine;

// (2026-12-22) 부모가 돌아도 그림은 항상 똑바로 서 있게 (도는 영혼불 등)
public class FxUpright : MonoBehaviour
{
    void LateUpdate() => transform.rotation = Quaternion.identity;
}
