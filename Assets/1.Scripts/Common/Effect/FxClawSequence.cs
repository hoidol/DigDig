using System.Collections;
using UnityEngine;

// (2026-12-09 사용자) EffectMaker 확인용: 할퀴기(ClawEffect)를 게임과 같은 타이밍으로 여러 번 띄움
// - 켜지면 interval초마다 반경 radius 안 아무 곳에 count개 (크기 scale), repeat번 또는 duration초 동안
// - 게임 코드 BerserkerMinion.PlayClawBurst / BerserkerEvolution.PlayFrenzy와 같은 규칙 (값은 빌더가 게임 상수로 채움)
// 게임에서는 안 씀 (MinionReview 프리팹에만 붙음)
public class FxClawSequence : MonoBehaviour
{
    public ClawEffect clawPrefab;
    public int count = 8;
    public float radius = 1f;
    public float scale = 0.85f;
    public float interval = 0.2f;
    [Tooltip("반복 횟수 (0이면 duration 동안)")] public int repeat = 2;
    [Tooltip("repeat 0일 때 이어지는 시간(초)")] public float duration = 2f;

    void OnEnable()
    {
        if (clawPrefab != null)
            StartCoroutine(Run());
    }

    IEnumerator Run()
    {
        float t = 0f;
        int n = 0;
        while (repeat > 0 ? n < repeat : t < duration)
        {
            for (int i = 0; i < count; i++)
            {
                ClawEffect claw = Instantiate(clawPrefab, transform);
                Vector2 p = (Vector2)transform.position + Mathf.Sqrt(Random.value) * radius * Random.insideUnitCircle.normalized;
                claw.PlayClaw(p, Random.insideUnitCircle, Random.value < 0.5f, false, scale);
                Destroy(claw.gameObject, 1f);
            }
            n++;
            yield return new WaitForSeconds(interval);
            t += interval;
        }
    }
}
