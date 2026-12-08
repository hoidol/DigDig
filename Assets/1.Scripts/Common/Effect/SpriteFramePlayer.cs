using UnityEngine;

// (2026-12-08) 같은 SpriteRenderer에 그림 여러 장을 차례로 보여 줌 (스프라이트 시트 애니메이션, Animator 없이)
// - frames가 비어 있으면 아무것도 안 함 (SpriteRenderer에 넣은 그림 한 장 그대로)
// - 켜질 때(OnEnable)마다 첫 장부터. loop 끄면 마지막 장에서 멈추고 hideOnEnd면 그림을 숨김
// 쓰는 곳: 발비마 진화 스킬 폭발(Resources/Effect/MineRollExplosion/Image) · 굴러가는 폭탄(3.Prefabs/Minion/Parts/RollingBomb/Body)
[RequireComponent(typeof(SpriteRenderer))]
public class SpriteFramePlayer : MonoBehaviour
{
    [Tooltip("차례로 보여 줄 그림 (비우면 SpriteRenderer 그림 그대로)")] public Sprite[] frames;
    [Tooltip("초당 장 수")] public float fps = 16f;
    [Tooltip("반복")] public bool loop;
    [Tooltip("반복이 아닐 때 마지막 장 다음에 그림 숨김")] public bool hideOnEnd = true;
    [Tooltip("배속과 상관없이 실제 시간으로")] public bool unscaledTime;

    SpriteRenderer sr;
    float time;

    void Awake() => sr = GetComponent<SpriteRenderer>();

    void OnEnable()
    {
        time = 0f;
        if (sr == null)
            sr = GetComponent<SpriteRenderer>();
        if (frames != null && frames.Length > 0)
        {
            sr.enabled = true;
            sr.sprite = frames[0];
        }
    }

    void Update()
    {
        if (frames == null || frames.Length == 0 || fps <= 0f)
            return;
        time += unscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
        int idx = Mathf.FloorToInt(time * fps);
        if (loop)
            idx %= frames.Length;
        else if (idx >= frames.Length)
        {
            if (hideOnEnd)
                sr.enabled = false;
            return;
        }
        sr.sprite = frames[idx];
    }

    // 반복 없이 한 번 다 보여 주는 시간
    public float Length => frames != null && fps > 0f ? frames.Length / fps : 0f;
}
