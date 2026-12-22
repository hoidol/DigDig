using UnityEngine;

// (2026-12-22) FxProjectile.Fall이 붙이는 이동 부품: from → to를 time초 동안, 닿으면 FxProjectile.Arrive
public class FxProjectileMover : MonoBehaviour
{
    public Vector2 from, to;
    public float time;
    float age;
    bool arrived;

    void Update()
    {
        if (arrived)
            return;
        age += Time.deltaTime;
        float t = Mathf.Clamp01(age / time);
        transform.position = Vector2.Lerp(from, to, t);
        if (t >= 1f)
        {
            arrived = true;
            FxProjectile.Arrive(gameObject, to, true);
        }
    }
}
