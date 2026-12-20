using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-19) 창 뒤 어두운 배경(Dim)이 켜질 때 한 번에 까매지지 않고 스르륵 어두워짐. 실제 시간 기준.
// 붙이기 = 메뉴 Tools/UI/Juice/Apply To Open Scene (이름이 Dim인 이미지).
[DisallowMultipleComponent]
[RequireComponent(typeof(Graphic))]
public class UiDimFade : MonoBehaviour
{
    public float duration = 0.2f;

    Graphic graphic;
    float targetAlpha = -1f;
    Tween tween;

    void OnEnable()
    {
        if (graphic == null)
            graphic = GetComponent<Graphic>();
        if (targetAlpha < 0f)
            targetAlpha = graphic.color.a;
        tween?.Kill();
        Color c = graphic.color;
        c.a = 0f;
        graphic.color = c;
        tween = graphic.DOFade(targetAlpha, duration).SetEase(Ease.OutQuad).SetUpdate(true);
    }

    void OnDisable()
    {
        tween?.Kill();
        if (graphic != null && targetAlpha >= 0f)
        {
            Color c = graphic.color;
            c.a = targetAlpha;
            graphic.color = c;
        }
    }
}
