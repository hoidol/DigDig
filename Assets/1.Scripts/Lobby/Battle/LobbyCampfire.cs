using UnityEngine;
using UnityEngine.Rendering.Universal;

// (2026-12-07 사용자) 로비 = 슬라임이 모닥불 옆에서 쉬는 모습 (보스 처치 연출 대신)
// 씬 구성(메뉴 Tools/Lobby/Add Campfire To Lobby Scene): Campfire(이 컴포넌트) 하위에
//   Logs(장작 SpriteRenderer, 그림은 직접 넣음) · FireParticle(불 ParticleSystem을 넣을 자리) · FireLight(넓은 Light2D) · CoreGlow(작고 밝은 Light2D)
//   + 씬 루트 GlobalLight2D(전체를 살짝 어둡게 = 불빛이 보이게)
// 불빛: 두 Light2D의 밝기·반경·색·위치를 노이즈로 흔들어 일렁이게 (값은 인스펙터, 실행 중 바로 반영)
// 슬라임: 몸(Body)이 숨 쉬듯 천천히 납작↔통통 (발바닥 자리는 그대로)
public class LobbyCampfire : MonoBehaviour
{
    [Header("불빛 - 넓은 빛 (슬라임·바닥을 비춤)")]
    public Light2D fireLight;
    public float fireIntensity = 1.3f;
    public float fireIntensityFlicker = 0.25f;   // 밝기 흔들림 (±)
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
    public float breatheAmount = 0.035f;         // 납작해지는 정도 (y -, x +)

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
            fireLight.intensity = Mathf.Max(0f, fireIntensity + n * fireIntensityFlicker + spike);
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
            // 0 → 1 → 0 (sin을 0~1로): 숨을 내쉬며 납작
            float b = (1f - Mathf.Cos(t / breathePeriod * Mathf.PI * 2f)) * 0.5f;
            float sy = 1f - breatheAmount * b;
            float sx = 1f + breatheAmount * b;
            slimeBody.localScale = new Vector3(bodyHomeScale.x * sx, bodyHomeScale.y * sy, bodyHomeScale.z);
            // 피봇이 발바닥이 아니면 납작해질 때 떠 보이므로 아래 끝을 제자리에
            float drop = bodyBottom * bodyHomeScale.y * (1f - sy);
            slimeBody.localPosition = bodyHomePos + new Vector3(0f, drop, 0f);
        }
    }

    Vector3 Jitter(float t, float offset)
    {
        if (jitter <= 0f)
            return Vector3.zero;
        return new Vector3(Noise(t * flickerSpeed, offset), Noise(t * flickerSpeed, offset + 5f), 0f) * jitter;
    }

    // -1 ~ 1
    float Noise(float x, float offset) => Mathf.PerlinNoise(x + seed + offset, seed * 0.37f + offset) * 2f - 1f;
}
