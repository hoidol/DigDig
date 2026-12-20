using DG.Tweening;
using UnityEngine;

// (2026-12-19) 창(상자)이 켜질 때 작게 시작해 통 튀어나오며 나타남. 같은 오브젝트에 CanvasGroup이 있으면 투명→불투명도 같이.
// 여러 개를 순서대로 띄우려면 delay를 다르게. 실제 시간 기준.
// 붙이기 = 메뉴 Tools/UI/Juice/Apply To Open Scene (창 상자 목록). 빼고 싶으면 컴포넌트 삭제.
[DisallowMultipleComponent]
public class UiPopIn : MonoBehaviour
{
    [Range(0f, 1f)] public float startScale = 0.85f;
    public float duration = 0.3f;
    public float delay;
    [Tooltip("아래에서 올라오는 거리(px), 0 = 제자리")]
    public float riseFrom = 0f;

    Vector3 baseScale = Vector3.one;
    Vector2 basePos;
    bool saved;
    CanvasGroup group;
    Sequence seq;
    bool rising;

    void Save()
    {
        if (saved)
            return;
        saved = true;
        baseScale = transform.localScale;
        if (baseScale.sqrMagnitude < 0.0001f)
            baseScale = Vector3.one;
        if (transform is RectTransform rt)
            basePos = rt.anchoredPosition;
        group = GetComponent<CanvasGroup>();
    }

    void OnEnable()
    {
        Save();
        seq?.Kill();
        transform.localScale = baseScale * startScale;
        seq = DOTween.Sequence().SetUpdate(true);
        if (delay > 0f)
            seq.AppendInterval(delay);
        seq.Append(transform.DOScale(baseScale, duration).SetEase(Ease.OutBack));
        RectTransform rt = transform as RectTransform;
        // 레이아웃 그룹 안이면 위치는 레이아웃이 정하므로 올라오기 생략 (크기만)
        rising = riseFrom != 0f && rt != null && (rt.parent == null || rt.parent.GetComponent<UnityEngine.UI.LayoutGroup>() == null);
        if (rising)
        {
            rt.anchoredPosition = basePos - new Vector2(0f, riseFrom);
            seq.Join(rt.DOAnchorPos(basePos, duration).SetEase(Ease.OutCubic));
        }
        if (group != null)
        {
            group.alpha = 0f;
            seq.Join(group.DOFade(1f, duration * 0.6f));
        }
    }

    void OnDisable()
    {
        if (seq != null && seq.IsActive())
            seq.Kill();
        transform.localScale = baseScale;
        if (rising && transform is RectTransform rt)
            rt.anchoredPosition = basePos;
        rising = false;
        if (group != null)
            group.alpha = 1f;
    }
}
