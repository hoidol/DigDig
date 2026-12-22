using UnityEngine;

// (2026-12-22 사용자) 칼빛 셰이더(Slime/SpriteSlashSweep · SpriteSlashLine)의 _Progress·_Fade를 시간에 따라 넣음
//   delay 뒤 sweepTime 동안 _Progress 0 → endProgress, 그 뒤(또는 fadeDelay 뒤) fadeTime 동안 _Fade 1 → 0
//   같은 오브젝트의 SpriteRenderer에 MaterialPropertyBlock으로 넣음 (머티리얼 공유 그대로)
//   에디터(실행 안 함)에서는 머티리얼 값 그대로 보임
[RequireComponent(typeof(SpriteRenderer))]
public class FxSweep : MonoBehaviour
{
    static readonly int PROGRESS = Shader.PropertyToID("_Progress");
    static readonly int FADE = Shader.PropertyToID("_Fade");

    public float delay;
    public float sweepTime = 0.2f;
    [Tooltip("다 그었을 때 _Progress (꼬리가 다 사라지게 1보다 크게 두기도 함)")] public float endProgress = 1f;
    [Tooltip("그은 뒤 사라지기 시작할 때까지 (초)")] public float fadeDelay = 0.05f;
    public float fadeTime = 0.2f;
    [Tooltip("켜지면 처음부터 끝까지 빠르게 그어지다 끝에서 느려짐 (휘두르는 느낌)")] public bool easeOut = true;

    SpriteRenderer sr;
    MaterialPropertyBlock block;
    float time;

    void OnEnable()
    {
        sr = GetComponent<SpriteRenderer>();
        block ??= new MaterialPropertyBlock();
        time = 0f;
        Apply();
    }

    void Update()
    {
        time += Time.deltaTime;
        Apply();
    }

    void Apply()
    {
        float t = time - delay;
        float k = sweepTime > 0f ? Mathf.Clamp01(t / sweepTime) : (t >= 0f ? 1f : 0f);
        if (easeOut)
            k = 1f - (1f - k) * (1f - k);
        float fade = fadeTime > 0f ? 1f - Mathf.Clamp01((t - sweepTime - fadeDelay) / fadeTime) : 1f;
        sr.GetPropertyBlock(block);
        block.SetFloat(PROGRESS, t < 0f ? 0f : k * endProgress);
        block.SetFloat(FADE, t < 0f ? 0f : fade);
        sr.SetPropertyBlock(block);
    }
}
