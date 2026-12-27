// (2026-12-17) 광고 전용: 씬에 붙는 스크립트는 Editor 폴더에 둘 수 없어서(Unity가 막음) 파일 전체를 UNITY_EDITOR로 감쌈 → 빌드(플레이어)에는 코드가 없음
#if UNITY_EDITOR
using System.Collections;
using DG.Tweening;
using TMPro;
using UnityEngine;

// (2026-12-17 사용자) 광고 녹화용 안내 띠 "강력한 적들이 몰려옵니다!": (2026-12-27 사용자: 깔끔하게) 살짝 밀려 들어오며 서서히 나타남 → 잠깐 → 서서히 사라짐
//   광고 전용 = UNITY_EDITOR (빌드에 안 들어감). 씬: Ad1 AdCanvas/Banner
public class AdBanner : MonoBehaviour
{
    public RectTransform band;     // 띠
    public TMP_Text text;
    public CanvasGroup group;      // 투명도 (서서히 나타남·사라짐)
    public float openTime = 0.25f;
    public float closeTime = 0.2f;
    public float slideX = 60f;     // 글씨가 오른쪽에서 밀려 들어오는 거리

    void Awake()
    {
        if (!showing)
            gameObject.SetActive(false);
    }

    bool showing;
    public bool IsShowing => showing;

    // 글씨를 띄우고 hold초 뒤 사라짐 (실제 시간). 끝나면 코루틴이 끝남
    public IEnumerator Show(string message, float hold, SFXType? sfx = null)
    {
        showing = true;
        gameObject.SetActive(true);
        if (text != null)
            text.text = message;
        RectTransform b = band != null ? band : (RectTransform)transform;
        b.localScale = Vector3.one;
        if (group == null && !TryGetComponent(out group))
            group = gameObject.AddComponent<CanvasGroup>();
        group.DOKill();
        group.alpha = 0f;
        if (sfx.HasValue)
            SoundManager.Play(sfx.Value);
        if (text != null)
        {
            RectTransform t = text.rectTransform;
            t.DOKill();
            t.anchoredPosition = new Vector2(slideX, t.anchoredPosition.y);
            t.DOAnchorPosX(0f, openTime).SetEase(Ease.OutCubic).SetUpdate(true);
        }
        yield return group.DOFade(1f, openTime).SetUpdate(true).WaitForCompletion();
        yield return AdTime.Wait(hold);
        yield return group.DOFade(0f, closeTime).SetUpdate(true).WaitForCompletion();
        gameObject.SetActive(false);
        showing = false;
    }
}
#endif
