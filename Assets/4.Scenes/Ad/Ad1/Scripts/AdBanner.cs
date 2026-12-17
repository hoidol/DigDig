// (2026-12-17) 광고 전용: 씬에 붙는 스크립트는 Editor 폴더에 둘 수 없어서(Unity가 막음) 파일 전체를 UNITY_EDITOR로 감쌈 → 빌드(플레이어)에는 코드가 없음
#if UNITY_EDITOR
using System.Collections;
using DG.Tweening;
using TMPro;
using UnityEngine;

// (2026-12-17 사용자) 광고 녹화용 안내 띠 "강력한 적들이 몰려옵니다!": 가로로 펼쳐지며 등장 → 잠깐 → 접히며 사라짐
//   광고 전용 = UNITY_EDITOR (빌드에 안 들어감). 씬: Ad1 AdCanvas/Banner
public class AdBanner : MonoBehaviour
{
    public RectTransform band;     // 펼쳐질 띠 (가로 크기 0 → 1)
    public TMP_Text text;
    public CanvasGroup group;      // 비워도 됨 (알파)
    public float openTime = 0.25f;
    public float closeTime = 0.2f;
    public float textPunch = 0.15f;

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
        b.DOKill();
        b.localScale = new Vector3(0f, 1f, 1f);
        if (group != null)
            group.alpha = 1f;
        if (sfx.HasValue)
            SoundManager.Play(sfx.Value);
        yield return b.DOScaleX(1f, openTime).SetEase(Ease.OutBack).SetUpdate(true).WaitForCompletion();
        if (text != null && textPunch > 0f)
            text.rectTransform.DOPunchScale(Vector3.one * textPunch, 0.35f, 6).SetUpdate(true);
        yield return new WaitForSecondsRealtime(hold);
        yield return b.DOScaleX(0f, closeTime).SetEase(Ease.InBack).SetUpdate(true).WaitForCompletion();
        gameObject.SetActive(false);
        showing = false;
    }
}
#endif
