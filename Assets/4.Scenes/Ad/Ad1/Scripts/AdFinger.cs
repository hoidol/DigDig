// (2026-12-17) 광고 전용: 씬에 붙는 스크립트는 Editor 폴더에 둘 수 없어서(Unity가 막음) 파일 전체를 UNITY_EDITOR로 감쌈 → 빌드(플레이어)에는 코드가 없음
#if UNITY_EDITOR
using System.Collections;
using UnityEngine;

// (2026-12-17 사용자) 광고 녹화용 손가락: 대상 UI 위에서 눌렀다 떼는 모양을 Hide 할 때까지 반복
//   광고 전용 = 파일 전체 UNITY_EDITOR → 빌드에 안 들어감. 씬: Ad1 AdCanvas/Finger (메뉴 Tools/Ad/Ad1/2. Add Ad UI To Ad1 Scene)
//   손가락 그림 끝(누르는 점)이 피벗 → 피벗을 대상 가운데에 맞춤. 모양·크기는 씬에서 직접 수정
public class AdFinger : MonoBehaviour
{
    public RectTransform body;              // 움직일 그림 (비우면 자기 자신)
    public Vector2 offset = new Vector2(30f, -30f); // 대상 가운데 기준 위치 (Canvas 단위)
    public float pressScale = 0.85f;
    public float pressTime = 0.18f;
    public float holdTime = 0.35f;
    public float moveTime = 0.35f;          // 다른 대상으로 옮겨 갈 때

    RectTransform target;
    Coroutine routine;
    bool tapped;                            // 이번 누름 연출이 한 번 끝났는지 (자동 진행이 기다림)

    RectTransform Body => body != null ? body : (RectTransform)transform;
    public bool HasTappedOnce => tapped;

    void Awake()
    {
        if (target == null)
            gameObject.SetActive(false);
    }

    public void Tap(RectTransform newTarget)
    {
        bool wasVisible = gameObject.activeSelf && target != null;
        target = newTarget;
        tapped = false;
        if (target == null)
        {
            Hide();
            return;
        }
        gameObject.SetActive(true);
        if (routine != null)
            StopCoroutine(routine);
        routine = StartCoroutine(CoTap(wasVisible));
    }

    public void Hide()
    {
        target = null;
        if (routine != null)
            StopCoroutine(routine);
        routine = null;
        gameObject.SetActive(false);
    }

    Vector3 TargetWorldPos()
    {
        // 대상 가운데 (피벗이 아니라 사각형 가운데) + offset (Canvas 단위 → 월드)
        Vector3 center = target.TransformPoint(target.rect.center);
        float scale = ((RectTransform)transform.parent).lossyScale.x;
        return center + (Vector3)(offset * scale);
    }

    IEnumerator CoTap(bool moveFromCurrent)
    {
        RectTransform b = Body;
        b.localScale = Vector3.one;
        if (moveFromCurrent)
        {
            Vector3 from = b.position;
            for (float t = 0f; t < moveTime; t += Time.unscaledDeltaTime)
            {
                if (target == null)
                    yield break;
                b.position = Vector3.Lerp(from, TargetWorldPos(), Mathf.SmoothStep(0f, 1f, t / moveTime));
                yield return null;
            }
        }
        while (target != null)
        {
            // 누르기 → 떼기 → 잠깐 쉼 (대상이 움직여도 따라감)
            for (float t = 0f; t < pressTime; t += Time.unscaledDeltaTime)
            {
                b.position = TargetWorldPos();
                b.localScale = Vector3.one * Mathf.Lerp(1f, pressScale, t / pressTime);
                yield return null;
            }
            for (float t = 0f; t < pressTime; t += Time.unscaledDeltaTime)
            {
                b.position = TargetWorldPos();
                b.localScale = Vector3.one * Mathf.Lerp(pressScale, 1f, t / pressTime);
                yield return null;
            }
            b.localScale = Vector3.one;
            tapped = true;
            for (float t = 0f; t < holdTime; t += Time.unscaledDeltaTime)
            {
                if (target == null)
                    yield break;
                b.position = TargetWorldPos();
                yield return null;
            }
        }
    }
}
#endif
