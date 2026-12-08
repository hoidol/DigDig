using System.Collections;
using UnityEngine;

// (2026-12-08 사용자: 쇼크웨이브 때 살짝 멈춤 → 분석·최적화)
// 원인: 쇼크웨이브·히트플래시·폭발 이펙트를 "처음 쓰는 순간"에 준비하느라 한 프레임이 길어짐
//   - 셰이더 불러오기(Resources.Load) + 머티리얼 생성 + GPU가 셰이더를 처음 그릴 때 컴파일(파이프라인 생성)
//   - 쇼크웨이브 오브젝트 생성, 폭발·적중 이펙트 프리팹 Instantiate (EffectManager 풀이 비어 있음)
// → 게임 시작(페이드 중)에 미리 한 번씩 준비해 두고, 화면 가운데에 보이지 않게 2프레임 그려 셰이더를 컴파일시킴
public static class FeelWarmup
{
    static readonly EffectType[] PREWARM_EFFECTS =
    {
        EffectType.Explosion, EffectType.SmallExplosion, EffectType.Hit, EffectType.HitSpark, EffectType.HitGlow,
    };
    const int EFFECT_PREWARM_COUNT = 2;
    const int SHOCKWAVE_POOL = 3;

    public static void Run(MonoBehaviour host)
    {
        if (host == null || !Application.isPlaying)
            return;
        ShockWave.Prewarm(SHOCKWAVE_POOL);
        HitFlash.Prewarm();
        PrewarmEffects();
        host.StartCoroutine(DrawOnce());
    }

    // 이펙트 풀을 미리 채움 (꺼낸 뒤 바로 끔 = 풀에 남음)
    static void PrewarmEffects()
    {
        if (EffectManager.Instance == null)
            return;
        var made = new System.Collections.Generic.List<Effect>();
        foreach (EffectType type in PREWARM_EFFECTS)
        {
            made.Clear();
            for (int i = 0; i < EFFECT_PREWARM_COUNT; i++)
            {
                Effect e = EffectManager.Instance.GetEffect(type);
                if (e != null)
                    made.Add(e);
            }
            foreach (Effect e in made)
                e.gameObject.SetActive(false);
        }
    }

    // 셰이더를 GPU에서 한 번 그려 컴파일시킴: 쇼크웨이브(세기 0) + 히트플래시 재질 투명 사각형, 2프레임 뒤 정리
    static IEnumerator DrawOnce()
    {
        Camera cam = Camera.main;
        Vector2 center = cam != null ? (Vector2)cam.transform.position : Vector2.zero;
        ShockWave.Play(center, 0.01f, 0f, 0.1f);
        GameObject flash = HitFlash.CreateWarmupRenderer(center);
        yield return null;
        yield return null;
        if (flash != null)
            Object.Destroy(flash);
    }
}
