using UnityEngine;

// (2026-12-09 사용자) 로비 비 효과: Lobby 씬 루트 Rain = Drops(떨어지는 빗줄기) · Splashes(땅에 튀는 물방울) · Ripples(바닥 물결) (+ Mist 물안개, 폭우 모양만)
// (2026-12-10 사용자) 비 내리는 범위를 직접 지정: area(사각형, Rain 기준 로컬) + 그 아래쪽 땅 띠 groundBand
//   - 빗줄기 = 사각형 윗변에서 생겨 아래로, 땅 띠 안 아무 높이에서 사라짐(바람으로 밀리는 만큼 시작 x를 미리 반대로 당김)
//   - 튀는 물방울·물결 = 땅 띠(사각형 아래쪽 groundBand 높이) 안
//   - 씬 뷰에서 Rain을 고르면 사각형·땅 띠를 끌어서 조절(LobbyRainEditor), 방출 수는 너비에 비례(밀도 = 1칸 너비당)
// 모양 후보 3개 = 3.Prefabs/Effect/LobbyRain (EffectMaker로 비교), 고르기 = Tools/Lobby/Use Lobby Rain/N
// 파티클 모양·색은 각 ParticleSystem에서 직접. 위치·범위·방출 수·수명·바람은 이 컴포넌트가 덮어씀
public class LobbyRain : MonoBehaviour
{
    [Header("양 · 바람")]
    [Range(0f, 2f)] public float amount = 1f;          // 0 = 그침, 1 = 기본, 2 = 폭우
    [Range(-6f, 6f)] public float wind = -1.5f;        // 빗줄기 가로 속도
    public float fallSpeed = 22f;                       // 빗줄기 떨어지는 속도

    [Header("범위 (Rain 기준 로컬, 씬 뷰에서 끌어서 조절)")]
    public Vector2 areaCenter = Vector2.zero;
    public Vector2 areaSize = new Vector2(24f, 26f);
    public float groundBand = 3f;                       // 사각형 아래에서 이 높이까지 = 땅 띠(튀김·물결·빗줄기가 끝나는 곳)
    [HideInInspector] public bool areaSet;              // 로비에서 범위를 정했음 → 다른 모양으로 바꿔도(Use Lobby Rain) 범위 유지

    [Header("밀도 (너비 1당 초당 개수, amount 1 기준)")]
    public float dropsPerUnit = 9f;
    public float splashesPerUnit = 3.2f;
    public float ripplesPerUnit = 1.3f;
    public float mistPerUnit = 0f;

    [Header("파티클 (모양·색은 각 파티클에서)")]
    public ParticleSystem drops;
    public ParticleSystem splashes;
    public ParticleSystem ripples;
    public ParticleSystem mist;                         // 선택(없어도 됨): 범위 전체에 흐린 물안개

    public float AreaTop => areaCenter.y + areaSize.y * 0.5f;
    public float AreaBottom => areaCenter.y - areaSize.y * 0.5f;
    public float GroundTop => AreaBottom + Mathf.Clamp(groundBand, 0f, areaSize.y);

    void OnEnable() => Apply();
    void OnValidate() => Apply();

    // (2026-12-11 사용자) 빗소리 루프 SFXType.RainLoop (Sound Picker에서 고름). 비가 그치면(amount 0) 소리 없음
    // 한 프레임 뒤에 켬 = SoundManager.Start(소리 목록 준비)보다 늦게
    System.Collections.IEnumerator Start()
    {
        yield return null;
        if (isActiveAndEnabled && amount > 0f)
            SoundManager.SetLoop(SFXType.RainLoop, this, true);
    }

    void OnDisable()
    {
        if (Application.isPlaying)
            SoundManager.SetLoop(SFXType.RainLoop, this, false);
    }

    public void Apply()
    {
        areaSize.x = Mathf.Max(0.1f, areaSize.x);
        areaSize.y = Mathf.Max(0.1f, areaSize.y);
        groundBand = Mathf.Clamp(groundBand, 0f, areaSize.y);
        float width = areaSize.x;
        float band = groundBand;
        float bandCenterY = AreaBottom + band * 0.5f;

        if (drops != null)
        {
            float speed = Mathf.Max(0.1f, fallSpeed);
            float minLife = Mathf.Max(0.05f, (areaSize.y - band) / speed);
            float maxLife = Mathf.Max(minLife, areaSize.y / speed);
            var main = drops.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(minLife, maxLife);
            main.maxParticles = Mathf.CeilToInt(dropsPerUnit * width * 2f * maxLife) + 50;
            float drift = wind * (minLife + maxLife) * 0.5f;
            drops.transform.localPosition = new Vector3(areaCenter.x - drift * 0.5f, AreaTop, 0f);
            var shape = drops.shape;
            shape.scale = new Vector3(width, 0.1f, 0f);
            var vel = drops.velocityOverLifetime;
            vel.x = new ParticleSystem.MinMaxCurve(wind * 0.9f, wind * 1.1f);
            vel.y = new ParticleSystem.MinMaxCurve(-speed * 0.9f, -speed * 1.1f);
            SetRate(drops, dropsPerUnit * width);
        }
        if (splashes != null)
        {
            splashes.transform.localPosition = new Vector3(areaCenter.x, bandCenterY, 0f);
            var shape = splashes.shape;
            shape.scale = new Vector3(width, 0f, Mathf.Max(0.01f, band)); // 박스가 -90도 돌아 있음: Z = 땅 띠 높이
            SetRate(splashes, splashesPerUnit * width);
        }
        if (ripples != null)
        {
            ripples.transform.localPosition = new Vector3(areaCenter.x, bandCenterY, 0f);
            var shape = ripples.shape;
            shape.scale = new Vector3(width, Mathf.Max(0.01f, band), 0f);
            SetRate(ripples, ripplesPerUnit * width);
        }
        if (mist != null)
        {
            mist.transform.localPosition = new Vector3(areaCenter.x, areaCenter.y, 0f);
            var shape = mist.shape;
            shape.scale = new Vector3(width, areaSize.y, 0f);
            SetRate(mist, mistPerUnit * width);
        }
    }

    void SetRate(ParticleSystem ps, float rate)
    {
        var emission = ps.emission;
        emission.rateOverTime = rate * amount;
    }
}
