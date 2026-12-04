using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-01) 마지막 보스 wave(50) 시작 연출 "경고! 경고!"
// (2026-12-04) 모든 보스 wave(25·50)에서 재생, 부제만 다름: 마지막 = "최종 보스가 나타났습니다!"(BossWarning_Sub), 그 밖 = "보스가 나타났습니다!"(BossWarning_SubBoss)
// 씬 오브젝트 = InGame 씬 루트 BossWarningCanvas (메뉴 Tools/InGame/Add BossWarningCanvas To Scene), 모양·색·위치는 씬에서 수정
// 이 오브젝트는 켜 둔 채(이벤트 구독), 연출은 하위 root를 켰다 끔
// 구성: 화면 빨간 깜빡임(flashImage) · 위/아래 띠(topBand·bottomBand, 안의 글씨가 좌우로 흐름) · 가운데 제목·부제
// 연출은 실제 시간(배속과 무관), 게임은 멈추지 않음
public class BossWarningCanvas : MonoBehaviour
{
    [Tooltip("연출 전체 묶음 (평소 꺼 둠)")]
    public GameObject root;
    [Tooltip("화면 전체 빨간 깜빡임")]
    public Image flashImage;
    [Tooltip("위·아래 띠 (화면 밖에서 들어옴)")]
    public RectTransform topBand;
    public RectTransform bottomBand;
    [Tooltip("띠 안에서 흐르는 글씨 (위 = 왼쪽으로, 아래 = 오른쪽으로)")]
    public RectTransform topBandText;
    public RectTransform bottomBandText;
    [Tooltip("가운데 제목 (경고! 경고!) · 부제 (최종 보스 등장)")]
    public TMP_Text titleText;
    public TMP_Text subText;

    [Header("연출")]
    [Tooltip("마지막 보스 wave에서만 (끄면 모든 보스 wave)")]
    public bool onlyLastBossWave = true;
    public float duration = 3.2f;
    public float flashAlpha = 0.35f;
    public int flashCount = 4;
    public float bandScrollSpeed = 300f;

    Sequence seq;
    Vector2 topBandPos, bottomBandPos;
    Vector2 topTextPos, bottomTextPos;
    bool cached;

    void Awake()
    {
        if (root != null)
            root.SetActive(false);
        GameEventBus.Subscribe<WaveStartEvent>(OnWaveStart);
    }

    void OnDestroy()
    {
        GameEventBus.Unsubscribe<WaveStartEvent>(OnWaveStart);
        seq?.Kill();
    }

    void OnWaveStart(WaveStartEvent e)
    {
        if (e.waveType != WaveType.Boss)
            return;
        bool isLast = GameManager.IsLastWave(e.waveIdx);
        if (onlyLastBossWave && !isLast)
            return;
        Play(isLast);
    }

    void CachePositions()
    {
        if (cached)
            return;
        cached = true;
        if (topBand != null) topBandPos = topBand.anchoredPosition;
        if (bottomBand != null) bottomBandPos = bottomBand.anchoredPosition;
        if (topBandText != null) topTextPos = topBandText.anchoredPosition;
        if (bottomBandText != null) bottomTextPos = bottomBandText.anchoredPosition;
    }

    public void Play() => Play(true);

    public void Play(bool isLastBoss)
    {
        if (root == null)
        {
            Debug.LogWarning("[BossWarningCanvas] root 연결 없음 (메뉴 Tools/InGame/Add BossWarningCanvas To Scene)");
            return;
        }
        CachePositions();
        seq?.Kill();
        root.SetActive(true);
        SetSubText(isLastBoss ? "BossWarning_Sub" : "BossWarning_SubBoss");
        SoundManager.Play(SFXType.BossAppear);
        Vibration.Vibrate(2);

        seq = DOTween.Sequence().SetUpdate(true);
        float half = duration * 0.5f;

        // 화면 빨간 깜빡임
        if (flashImage != null)
        {
            SetAlpha(flashImage, 0f);
            float blink = duration / Mathf.Max(1, flashCount) * 0.5f;
            seq.Insert(0f, flashImage.DOFade(flashAlpha, blink).SetLoops(flashCount * 2, LoopType.Yoyo).SetEase(Ease.InOutSine));
        }

        // 띠: 위는 위에서, 아래는 아래에서 들어옴 → 안의 글씨가 흐름 → 끝에 나감
        InsertBand(topBand, topBandPos, 1f);
        InsertBand(bottomBand, bottomBandPos, -1f);
        if (topBandText != null)
        {
            topBandText.anchoredPosition = topTextPos;
            seq.Insert(0f, topBandText.DOAnchorPosX(topTextPos.x - bandScrollSpeed * duration, duration).SetEase(Ease.Linear));
        }
        if (bottomBandText != null)
        {
            bottomBandText.anchoredPosition = bottomTextPos;
            seq.Insert(0f, bottomBandText.DOAnchorPosX(bottomTextPos.x + bandScrollSpeed * duration, duration).SetEase(Ease.Linear));
        }

        // 가운데 글씨: 크게 튀어나옴 → 깜빡 → 사라짐
        if (titleText != null)
        {
            Transform t = titleText.transform;
            t.localScale = Vector3.one * 2.2f;
            titleText.alpha = 0f;
            seq.Insert(0.1f, t.DOScale(1f, 0.3f).SetEase(Ease.OutBack));
            seq.Insert(0.1f, titleText.DOFade(1f, 0.15f));
            seq.Insert(0.45f, t.DOPunchScale(Vector3.one * 0.12f, 0.5f, 6, 0.5f));
            seq.Insert(half, titleText.DOFade(0.35f, 0.15f).SetLoops(4, LoopType.Yoyo));
            seq.Insert(duration - 0.3f, titleText.DOFade(0f, 0.3f));
        }
        if (subText != null)
        {
            subText.alpha = 0f;
            seq.Insert(0.4f, subText.DOFade(1f, 0.25f));
            seq.Insert(duration - 0.3f, subText.DOFade(0f, 0.3f));
        }

        seq.OnComplete(() => root.SetActive(false));
    }

    void InsertBand(RectTransform band, Vector2 pos, float dir)
    {
        if (band == null)
            return;
        float h = band.rect.height + 20f;
        Vector2 outPos = pos + new Vector2(0f, h * dir);
        band.anchoredPosition = outPos;
        seq.Insert(0f, band.DOAnchorPos(pos, 0.25f).SetEase(Ease.OutQuad));
        seq.Insert(duration - 0.3f, band.DOAnchorPos(outPos, 0.3f).SetEase(Ease.InQuad));
    }

    // 부제 글씨 (TranslateText가 붙어 있으면 key도 바꿔 언어 변경 때 유지)
    void SetSubText(string key)
    {
        if (subText == null)
            return;
        var tt = subText.GetComponent<TranslateText>();
        if (tt != null)
            tt.key = key;
        subText.text = TranslateManager.GetText(key);
    }

    static void SetAlpha(Graphic g, float a)
    {
        Color c = g.color;
        c.a = a;
        g.color = c;
    }
}
