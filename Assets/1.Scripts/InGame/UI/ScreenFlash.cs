using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-11 사용자) 화면 전체 번쩍임 (용사 스킬3 "용사가 될거야!" 발동 순간)
// 씬 오브젝트 = InGame 씬 루트 ScreenFlashCanvas (메뉴 Tools/InGame/Add ScreenFlash To Scene), 색·세기·시간은 씬에서 수정
// 정렬 -2 = 필드 위, 다른 UI 아래 (버튼은 안 가림). 터치는 막지 않음 (raycastTarget 끔). 실제 시간 기준 (배속과 상관없이)
public class ScreenFlash : MonoBehaviour
{
    [Tooltip("화면 가득 흰 그림 (투명도 0으로 시작)")]
    public Image flashImage;
    [Tooltip("기본 세기(시작 투명도)")]
    [Range(0f, 1f)] public float defaultAlpha = 0.35f;
    [Tooltip("기본 시간(초, 실제 시간)")]
    public float defaultDuration = 0.25f;

    static ScreenFlash instance;

    void Awake()
    {
        instance = this;
        if (flashImage != null)
        {
            Color c = flashImage.color;
            c.a = 0f;
            flashImage.color = c;
            flashImage.raycastTarget = false;
        }
    }

    void OnDestroy()
    {
        if (instance == this)
            instance = null;
    }

    // color = 번쩍이는 색 (알파 무시), alpha·duration <= 0이면 씬 기본값
    public static void Play(Color color, float alpha = -1f, float duration = -1f)
    {
        if (instance == null)
            instance = FindFirstObjectByType<ScreenFlash>(FindObjectsInactive.Include);
        if (instance == null || instance.flashImage == null)
        {
            Debug.LogWarning("[ScreenFlash] 씬에 ScreenFlashCanvas(flashImage)가 없음 → Tools/InGame/Add ScreenFlash To Scene");
            return;
        }
        instance.PlayInternal(color, alpha > 0f ? alpha : instance.defaultAlpha, duration > 0f ? duration : instance.defaultDuration);
    }

    void PlayInternal(Color color, float alpha, float duration)
    {
        if (!gameObject.activeSelf)
            gameObject.SetActive(true);
        flashImage.DOKill();
        color.a = alpha;
        flashImage.color = color;
        flashImage.DOFade(0f, duration).SetEase(Ease.OutQuad).SetUpdate(true).SetLink(gameObject);
    }
}
