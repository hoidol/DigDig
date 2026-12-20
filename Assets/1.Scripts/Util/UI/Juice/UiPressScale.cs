using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// (2026-12-19) 버튼 눌림 반응: 누르면 살짝 눌리고(pressScale) 놓으면 통통 튀며 돌아옴.
// 못 누르는 상태(interactable 꺼짐)에서 누르면 좌우로 흔들림.
// 붙이기 = 메뉴 Tools/UI/Juice/Apply To Open Scene (씬의 버튼 전부). 수치는 인스펙터에서 조정, 빼고 싶으면 컴포넌트 삭제.
// 다른 코드가 이 오브젝트 크기를 트윈 중이면(카드 등장 등) 끼어들지 않음.
[DisallowMultipleComponent]
public class UiPressScale : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerClickHandler
{
    [Tooltip("비우면 같은 오브젝트의 Button/Selectable")]
    public Selectable target;
    [Range(0.6f, 1f)] public float pressScale = 0.92f;
    [Tooltip("놓을 때 튀어 오르는 크기 (1 = 튀지 않음)")]
    public float releaseOvershoot = 1.06f;
    public float pressTime = 0.07f;
    public float releaseTime = 0.25f;
    [Tooltip("못 누르는 상태에서 누르면 좌우로 흔들기")]
    public bool shakeWhenDisabled = true;
    public float shakeStrength = 12f;

    Vector3 baseScale = Vector3.one;
    bool pressed;
    Tween scaleTween;
    Tween shakeTween;
    UiBreathe breathe;

    // UiBreathe가 이 동안엔 멈춤
    public bool IsBusy => pressed || (scaleTween != null && scaleTween.IsActive());

    void Awake()
    {
        if (target == null)
            target = GetComponent<Selectable>();
        breathe = GetComponent<UiBreathe>();
    }

    bool CanPress => target == null || target.IsInteractable();

    public void OnPointerDown(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left || !CanPress)
            return;
        bool ours = scaleTween != null && scaleTween.IsActive();
        if (!ours)
        {
            // 다른 트윈(등장 연출 등)이 크기를 바꾸는 중이면 건드리지 않음
            if (DOTween.IsTweening(transform))
                return;
            baseScale = breathe != null ? breathe.BaseScale : transform.localScale;
            if (baseScale.sqrMagnitude < 0.0001f)
                return;
        }
        pressed = true;
        scaleTween?.Kill();
        scaleTween = transform.DOScale(baseScale * pressScale, pressTime).SetEase(Ease.OutQuad).SetUpdate(true);
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (!pressed)
            return;
        pressed = false;
        scaleTween?.Kill();
        if (releaseOvershoot > 1.001f)
        {
            Sequence s = DOTween.Sequence().SetUpdate(true);
            s.Append(transform.DOScale(baseScale * releaseOvershoot, releaseTime * 0.4f).SetEase(Ease.OutQuad));
            s.Append(transform.DOScale(baseScale, releaseTime * 0.6f).SetEase(Ease.OutBack));
            scaleTween = s;
        }
        else
            scaleTween = transform.DOScale(baseScale, releaseTime).SetEase(Ease.OutBack).SetUpdate(true);
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (!shakeWhenDisabled || CanPress || target == null || !target.gameObject.activeInHierarchy)
            return;
        if (shakeTween != null && shakeTween.IsActive())
            return;
        RectTransform rt = transform as RectTransform;
        if (rt == null)
            return;
        shakeTween = rt.DOPunchAnchorPos(new Vector2(shakeStrength, 0f), 0.3f, 14, 0.6f).SetUpdate(true);
    }

    void OnDisable()
    {
        if (scaleTween != null && scaleTween.IsActive())
        {
            scaleTween.Kill();
            transform.localScale = baseScale;
        }
        if (shakeTween != null && shakeTween.IsActive())
            shakeTween.Complete();
        pressed = false;
    }
}
