using UnityEngine;

// (2026-12-11 사용자) 빛 형태 탄(레이·글린트) 그림 도우미 (탄 루트에 붙임, 그림 = 자식 "Visual", +x가 앞)
// - 매 프레임 진행 방향을 바라봄 (연쇄·반사로 방향이 바뀌어도)
// - 쏠 때(AllyBulletObject.Shoot) 꼬리(TrailRenderer·월드 파티클)를 지움 → 풀에서 다시 꺼내 다른 자리로 옮겨도 이전 자리에서 선이 그어지지 않음
public class BulletLightVisual : MonoBehaviour
{
    BulletObject bullet;
    TrailRenderer[] trails;
    ParticleSystem[] particles;

    void Awake()
    {
        bullet = GetComponent<BulletObject>();
        trails = GetComponentsInChildren<TrailRenderer>(true);
        particles = GetComponentsInChildren<ParticleSystem>(true);
    }

    public void OnShoot()
    {
        if (bullet == null)
            Awake();
        Face();
        foreach (var tr in trails)
            if (tr != null)
                tr.Clear();
        foreach (var ps in particles)
        {
            if (ps == null)
                continue;
            ps.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            ps.Play(false);
        }
    }

    void LateUpdate() => Face();

    void Face()
    {
        if (bullet != null && bullet.direction.sqrMagnitude > 0.0001f)
            transform.right = bullet.direction;
    }
}
