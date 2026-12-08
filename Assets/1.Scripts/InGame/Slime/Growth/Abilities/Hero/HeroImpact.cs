using UnityEngine;

// (2026-12-04) 용사 스킬 타격감: 히트스톱 · 화면 흔들림 · 쇼크웨이브를 스킬 무게에 맞춰 한 번에.
//   어울리는 스킬에만, 타격 순간(착탄·폭발·베기)에 부름. 수치는 여기 프리셋 한 곳에서 조정
//   - Heavy  = 한 방이 센 스킬 (심판의 대검, 드래곤 슬래시, 화염 폭발): 히트스톱 + 흔들림 + 쇼크웨이브
//   - Burst  = 범위로 퍼지는 발동 (저주, 난사, 용사가 될거야!): 짧은 흔들림 + 쇼크웨이브 (히트스톱 없음)
//   - Strike = 짧고 날카로운 단일 타격 (비검): 짧은 히트스톱만
//   - Slam   = 묵직하게 내려찍기 (방패 돌진 시작): 짧은 흔들림만
//   - SoftSlam = (2026-12-07) 약한 흔들림 + 약한 쇼크웨이브 (가디언 쉴드 방패 벽 내려찍기)
//   - Bump = (2026-12-08) 아주 작은 흔들림 + 작은 쇼크웨이브 (가디언 쉴드 방패 돌진이 적에 부딪힐 때마다, 자주 나와서 가장 약하게)
// 여러 번 겹쳐도 히트스톱은 끝 시각만 늦추고(최대 0.2초), 흔들림은 센 쪽, 쇼크웨이브만 여러 개
public static class HeroImpact
{
    public enum Kind { Heavy, Burst, Strike, Slam, SoftSlam, Bump }

    public struct Preset
    {
        public float hitStop;          // 실제 시간(초), 0 = 없음
        public float shake;            // 흔들림 세기(월드 단위), 0 = 없음
        public float shakeTime;        // 실제 시간(초)
        public float shakeFrequency;   // 흔들리는 동안 노이즈 주파수 배율
        public float waveStrength;     // 쇼크웨이브 밀어내는 정도 (화면 높이 비율), 0 = 없음
        public float waveTime;         // 실제 시간(초)
    }

    public static readonly Preset HEAVY = new Preset { hitStop = 0.09f, shake = 0.32f, shakeTime = 0.28f, shakeFrequency = 6f, waveStrength = 0.04f, waveTime = 0.45f };
    public static readonly Preset BURST = new Preset { hitStop = 0f, shake = 0.16f, shakeTime = 0.2f, shakeFrequency = 6f, waveStrength = 0.03f, waveTime = 0.5f };
    public static readonly Preset STRIKE = new Preset { hitStop = 0.05f, shake = 0f, shakeTime = 0f, shakeFrequency = 0f, waveStrength = 0f, waveTime = 0f };
    public static readonly Preset SLAM = new Preset { hitStop = 0f, shake = 0.14f, shakeTime = 0.16f, shakeFrequency = 6f, waveStrength = 0f, waveTime = 0f };

    public static readonly Preset SOFT_SLAM = new Preset { hitStop = 0f, shake = 0.08f, shakeTime = 0.14f, shakeFrequency = 6f, waveStrength = 0.015f, waveTime = 0.4f };

    public static readonly Preset BUMP = new Preset { hitStop = 0f, shake = 0.05f, shakeTime = 0.1f, shakeFrequency = 8f, waveStrength = 0.012f, waveTime = 0.3f };

    public static Preset Get(Kind kind) => kind switch
    {
        Kind.Bump => BUMP,
        Kind.SoftSlam => SOFT_SLAM,
        Kind.Heavy => HEAVY,
        Kind.Burst => BURST,
        Kind.Strike => STRIKE,
        _ => SLAM,
    };

    // pos = 쇼크웨이브 중심, radius = 쇼크웨이브 최대 반경(월드) = 보통 스킬 범위, tint = 고리를 살짝 물들이는 색
    public static void Play(Kind kind, Vector2 pos, float radius, Color? tint = null)
    {
        if (!Application.isPlaying)
            return;
        Preset p = Get(kind);
        if (p.hitStop > 0f)
            HitStop.Play(p.hitStop);
        if (p.shake > 0f && CameraManager.Instance != null)
            CameraManager.Instance.Shake(p.shake, p.shakeTime, p.shakeFrequency);
        if (p.waveStrength > 0f && radius > 0f)
            ShockWave.Play(pos, radius, p.waveStrength, p.waveTime, tint);
    }
}
