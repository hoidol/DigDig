using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-19) 눌러야 할 버튼(다음 wave·부활·준비 등)이 천천히 커졌다 작아졌다 하는 "숨쉬기".
// 못 누르는 상태면 멈춤(onlyWhenInteractable). 실제 시간 기준(일시정지 중에도 움직임).
// 붙이기 = 메뉴 Tools/UI/Juice/Apply To Open Scene (이름으로 고른 버튼). 빼고 싶으면 컴포넌트 삭제.
[DisallowMultipleComponent]
public class UiBreathe : MonoBehaviour
{
    [Tooltip("커지는 정도 (0.04 = 4%)")]
    public float amount = 0.04f;
    [Tooltip("한 번 커졌다 작아지는 시간(초)")]
    public float period = 1.4f;
    public bool onlyWhenInteractable = true;
    [Tooltip("비우면 같은 오브젝트의 Selectable")]
    public Selectable target;

    Vector3 baseScale = Vector3.one;
    UiPressScale press;
    bool applied;
    float startTime;

    public Vector3 BaseScale => baseScale;

    void Awake()
    {
        baseScale = transform.localScale;
        if (baseScale.sqrMagnitude < 0.0001f)
            baseScale = Vector3.one;
        if (target == null)
            target = GetComponent<Selectable>();
        press = GetComponent<UiPressScale>();
    }

    void OnEnable()
    {
        startTime = Time.unscaledTime;
    }

    void Update()
    {
        if (press != null && press.IsBusy)
        {
            applied = false;
            return;
        }
        // 다른 트윈(등장 연출 등)이 크기를 바꾸는 중이면 끝날 때까지 기다림
        if (DOTween.IsTweening(transform))
        {
            applied = false;
            return;
        }
        bool on = !onlyWhenInteractable || target == null || target.IsInteractable();
        if (!on)
        {
            if (applied)
            {
                transform.localScale = baseScale;
                applied = false;
            }
            return;
        }
        float t = (Time.unscaledTime - startTime) / Mathf.Max(0.1f, period);
        float k = 0.5f - 0.5f * Mathf.Cos(t * Mathf.PI * 2f);
        transform.localScale = baseScale * (1f + amount * k);
        applied = true;
    }

    void OnDisable()
    {
        if (applied)
            transform.localScale = baseScale;
        applied = false;
    }
}
