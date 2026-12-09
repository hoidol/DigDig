using UnityEngine;

// (2026-12-09 사용자) 로비 비 효과: Lobby 씬 루트 Rain = Drops(떨어지는 빗줄기) · Splashes(땅에 튀는 물방울) · Ripples(바닥 물결)
// 만들기 = 메뉴 Tools/Lobby/Add Rain To Lobby Scene (다시 실행하면 지우고 새로). 파티클 모양·색은 각 ParticleSystem에서 직접 수정
// amount = 비 양(0 = 그침, 1 = 기본, 2 = 폭우) → 세 파티클의 방출 수에 곱함, wind = 기울기(빗줄기 가로 속도)
public class LobbyRain : MonoBehaviour
{
    [Range(0f, 2f)] public float amount = 1f;
    [Range(-6f, 6f)] public float wind = -1.5f;

    public ParticleSystem drops;
    public ParticleSystem splashes;
    public ParticleSystem ripples;

    // 빌더가 넣은 amount 1 기준 방출 수 (여기에 amount를 곱함)
    public float dropsRate = 220f;
    public float splashesRate = 45f;
    public float ripplesRate = 18f;

    void OnEnable() => Apply();
    void OnValidate() => Apply();

    public void Apply()
    {
        SetRate(drops, dropsRate);
        SetRate(splashes, splashesRate);
        SetRate(ripples, ripplesRate);
        if (drops != null)
        {
            var vel = drops.velocityOverLifetime;
            vel.x = new ParticleSystem.MinMaxCurve(wind * 0.9f, wind * 1.1f);
        }
    }

    void SetRate(ParticleSystem ps, float rate)
    {
        if (ps == null)
            return;
        var emission = ps.emission;
        emission.rateOverTime = rate * amount;
    }
}
