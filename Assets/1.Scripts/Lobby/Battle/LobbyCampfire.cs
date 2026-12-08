using UnityEngine;
using UnityEngine.Rendering.Universal;

// (2026-12-07 사용자) 로비 = 슬라임이 모닥불 옆에서 쉬는 모습 (보스 처치 연출 대신)
// 씬 구성(메뉴 Tools/Lobby/Add Campfire To Lobby Scene): Campfire(이 컴포넌트) 하위에
//   Logs(장작 SpriteRenderer, 그림은 직접 넣음) · FireParticle(불 ParticleSystem을 넣을 자리) · FireLight(넓은 Light2D) · CoreGlow(작고 밝은 Light2D)
//   + 씬 루트 GlobalLight2D(전체를 살짝 어둡게 = 불빛이 보이게)
// 불빛: 두 Light2D의 밝기·반경·색·위치를 노이즈로 흔들어 일렁이게 (값은 인스펙터, 실행 중 바로 반영)
// 슬라임: 몸(Body)이 숨 쉬듯 천천히 납작↔통통 (발바닥 자리는 그대로)
// (2026-12-08 사용자) 숨쉬기를 눈에 띄게: 들이쉼 = 위로 부풀며 살짝 홀쭉(빠르게) → 내쉼 = 천천히 내려앉으며 납작 → 잠깐 멈춤
//   + 들이쉴 때 몸이 아주 살짝 위로 기울어 오르는 느낌(위아래 늘어남만, 발바닥 고정). 값은 인스펙터
public class LobbyCampfire : MonoBehaviour
{
    [Header("불빛 - 넓은 빛 (슬라임·바닥을 비춤)")]
    public Light2D fireLight;
    public float fireIntensityMin = 2f;          // 밝기가 이 값 ~ fireIntensityMax 사이를 오감
    public float fireIntensityMax = 3f;
    public float fireRadius = 5f;
    public float fireRadiusFlicker = 0.3f;       // 바깥 반경 흔들림 (±)
    public Color fireColorA = new Color(1f, 0.55f, 0.2f);
    public Color fireColorB = new Color(1f, 0.72f, 0.35f);

    [Header("불빛 - 가운데 빛 (불 바로 주변)")]
    public Light2D coreGlow;
    public float coreIntensity = 1.6f;
    public float coreIntensityFlicker = 0.5f;
    public float coreRadius = 1.4f;
    public float coreRadiusFlicker = 0.15f;

    [Header("불빛 - 흔들림")]
    public float flickerSpeed = 3f;              // 클수록 빠르게 일렁임
    public float jitter = 0.05f;                 // 빛 위치 흔들림 (월드 단위)
    [Range(0f, 1f)] public float spikeChance = 0.02f; // 프레임마다 확 밝아질 확률 (장작 튀는 느낌)
    public float spikeAmount = 0.35f;

    [Header("쉬는 슬라임 (비우면 숨쉬기 없음)")]
    public Transform slimeBody;
    public float breathePeriod = 2.6f;           // 한 번 숨 쉬는 시간 (초)
    public float breatheAmount = 0.035f;         // 내쉴 때 납작해지는 정도 (y -, x +)
    [Tooltip("(2026-12-08) 들이쉴 때 위로 부푸는 정도 (y +, x -)")]
    public float breatheStretch = 0.06f;
    [Tooltip("한 번 숨 중 들이쉬는 비율 (나머지 = 내쉼 + 멈춤)")]
    [Range(0.1f, 0.8f)] public float inhaleRatio = 0.35f;
    [Tooltip("내쉰 뒤 멈춰 있는 비율")]
    [Range(0f, 0.5f)] public float restRatio = 0.2f;

    Vector3 fireHome, coreHome, bodyHomePos, bodyHomeScale;
    float bodyBottom;  // Body 로컬 기준 그림 아래 끝 (크기를 바꿔도 발바닥 자리 유지)
    float seed, spike;

    void Awake()
    {
        seed = Random.value * 100f;
        if (fireLight != null) fireHome = fireLight.transform.localPosition;
        if (coreGlow != null) coreHome = coreGlow.transform.localPosition;
        if (slimeBody != null)
        {
            bodyHomePos = slimeBody.localPosition;
            bodyHomeScale = slimeBody.localScale;
            var sr = slimeBody.GetComponent<SpriteRenderer>();
            bodyBottom = sr != null && sr.sprite != null ? sr.sprite.bounds.min.y : 0f;
        }
    }

    void OnDisable()
    {
        if (slimeBody != null)
        {
            slimeBody.localPosition = bodyHomePos;
            slimeBody.localScale = bodyHomeScale;
        }
    }

    void Update()
    {
        float t = Time.unscaledTime;
        float dt = Time.unscaledDeltaTime;

        // 가끔 확 밝아졌다 빠르게 줄어듦
        if (Random.value < spikeChance)
            spike = spikeAmount;
        spike = Mathf.MoveTowards(spike, 0f, dt * 2f);

        // 노이즈 두 개를 섞어 불규칙하게 (0~1 → -1~1)
        float n1 = Noise(t * flickerSpeed, 0f);
        float n2 = Noise(t * flickerSpeed * 2.3f, 10f) * 0.5f;
        float n = Mathf.Clamp((n1 + n2) / 1.5f, -1f, 1f);

        if (fireLight != null)
        {
            // 노이즈는 끝값까지 잘 안 가므로 키워서 최소~최대를 실제로 오가게, 확 밝아짐은 최대에서 멈춤
            float k = Mathf.Clamp01(n / 0.6f * 0.5f + 0.5f + spike);
            fireLight.intensity = Mathf.Lerp(fireIntensityMin, fireIntensityMax, k);
            fireLight.pointLightOuterRadius = Mathf.Max(0.1f, fireRadius + n * fireRadiusFlicker);
            fireLight.color = Color.Lerp(fireColorA, fireColorB, Noise(t * flickerSpeed * 0.7f, 20f) * 0.5f + 0.5f);
            fireLight.transform.localPosition = fireHome + Jitter(t, 30f);
        }
        if (coreGlow != null)
        {
            float c = Noise(t * flickerSpeed * 1.6f, 40f);
            coreGlow.intensity = Mathf.Max(0f, coreIntensity + c * coreIntensityFlicker + spike * 1.5f);
            coreGlow.pointLightOuterRadius = Mathf.Max(0.1f, coreRadius + c * coreRadiusFlicker);
            coreGlow.transform.localPosition = coreHome + Jitter(t, 50f) * 0.5f;
        }

        if (slimeBody != null && breathePeriod > 0f)
        {
            // 한 번 숨 = 들이쉼(빠르게 부풂) → 내쉼(천천히 납작해짐) → 멈춤. v = +1 가장 부풂 … -1 가장 납작
            float phase = Mathf.Repeat(t / breathePeriod, 1f);
            float exhaleEnd = Mathf.Clamp01(1f - restRatio);
            float v;
            if (phase < inhaleRatio)
                v = Mathf.Lerp(-1f, 1f, Ease(phase / inhaleRatio));
            else if (phase < exhaleEnd)
                v = Mathf.Lerp(1f, -1f, Ease((phase - inhaleRatio) / Mathf.Max(0.001f, exhaleEnd - inhaleRatio)));
            else
                v = -1f;
            float sy = v >= 0f ? 1f + breatheStretch * v : 1f + breatheAmount * v;
            float sx = v >= 0f ? 1f - breatheStretch * 0.6f * v : 1f - breatheAmount * v;
            slimeBody.localScale = new Vector3(bodyHomeScale.x * sx, bodyHomeScale.y * sy, bodyHomeScale.z);
            // 피봇이 발바닥이 아니면 납작해질 때 떠 보이므로 아래 끝을 제자리에
            float drop = bodyBottom * bodyHomeScale.y * (1f - sy);
            slimeBody.localPosition = bodyHomePos + new Vector3(0f, drop, 0f);
        }
    }

    static float Ease(float x) => x * x * (3f - 2f * x); // 부드럽게 시작·끝

    Vector3 Jitter(float t, float offset)
    {
        if (jitter <= 0f)
            return Vector3.zero;
        return new Vector3(Noise(t * flickerSpeed, offset), Noise(t * flickerSpeed, offset + 5f), 0f) * jitter;
    }

    // -1 ~ 1
    float Noise(float x, float offset) => Mathf.PerlinNoise(x + seed + offset, seed * 0.37f + offset) * 2f - 1f;
}
