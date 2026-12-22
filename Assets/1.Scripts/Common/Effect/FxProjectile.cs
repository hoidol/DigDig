using UnityEngine;

// (2026-12-22 사용자) 날아가는 이펙트 프리팹 (EffectMaker SpawnTarget.Projectile과 같은 구조)을 게임에서 쓰는 공용 부품
//   프리팹 = +x가 앞(날아가는 방향), 꺼 둔(또는 켜 둔) 자식 "Impact" = 닿았을 때 켜지는 적중 이펙트
//   Attach: 탄 오브젝트 밑에 붙임 (Impact는 끔) / Arrive: 그 자리에 떼어 두고 탄 그림은 끄고 꼬리 방출만 멈춘 뒤 Impact를 켜고 life초 뒤 삭제
//   Fall: 혼자 from → to로 time초 동안 날아간 뒤 Arrive (화살비 화살)
// 쓰는 곳: 레인저 매의 눈 화살(RangerHawkEyeSkill.eyeArrowFxPrefab) · 화살비 화살(RangerArrowRainSkill.fallArrowFxPrefab)
public static class FxProjectile
{
    public const string IMPACT_CHILD = "Impact";
    public const float ARRIVE_LIFE = 0.6f; // 닿은 뒤 꼬리·Impact가 사라질 시간 (EffectMaker PROJECTILE_FADE와 같게)

    public static GameObject Attach(GameObject prefab, Transform parent)
    {
        if (prefab == null || parent == null)
            return null;
        GameObject go = Object.Instantiate(prefab, parent, false);
        Transform impact = go.transform.Find(IMPACT_CHILD);
        if (impact != null)
            impact.gameObject.SetActive(false);
        return go;
    }

    // 닿음: 반환 = Impact를 켰는지 (Impact 자식이 없거나 playImpact false면 false)
    public static bool Arrive(GameObject fx, Vector3 pos, bool playImpact, float life = ARRIVE_LIFE)
    {
        if (fx == null)
            return false;
        Transform root = fx.transform;
        root.SetParent(null, true);
        root.position = pos;
        Transform impact = root.Find(IMPACT_CHILD);
        foreach (SpriteRenderer sr in root.GetComponentsInChildren<SpriteRenderer>(true))
            if (impact == null || !sr.transform.IsChildOf(impact))
                sr.enabled = false;
        foreach (ParticleSystem ps in root.GetComponentsInChildren<ParticleSystem>(true))
            if (impact == null || !ps.transform.IsChildOf(impact))
                ps.Stop(false, ParticleSystemStopBehavior.StopEmitting);
        foreach (TrailRenderer tr in root.GetComponentsInChildren<TrailRenderer>(true))
            tr.emitting = false;
        bool played = playImpact && impact != null;
        if (played)
            impact.gameObject.SetActive(true);
        Object.Destroy(fx, life);
        return played;
    }

    // 혼자 날아가는 이펙트 (월드에 만들어 from → to, time초, 닿으면 Arrive)
    public static GameObject Fall(GameObject prefab, Vector2 from, Vector2 to, float time, float scale = 1f)
    {
        if (prefab == null)
            return null;
        Vector2 dir = to - from;
        GameObject go = Object.Instantiate(prefab, from, Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg));
        if (scale != 1f)
            go.transform.localScale *= scale;
        Transform impact = go.transform.Find(IMPACT_CHILD);
        if (impact != null)
            impact.gameObject.SetActive(false);
        var mover = go.AddComponent<FxProjectileMover>();
        mover.from = from;
        mover.to = to;
        mover.time = Mathf.Max(0.01f, time);
        return go;
    }
}
