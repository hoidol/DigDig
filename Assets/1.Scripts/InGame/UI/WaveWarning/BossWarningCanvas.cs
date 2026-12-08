using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-01) 마지막 보스 wave(50) 시작 연출 "경고! 경고!"
// (2026-12-04) 모든 보스 wave(25·50)에서 재생, 부제만 다름: 마지막 = "최종 보스가 나타났습니다!"(BossWarning_Sub), 그 밖 = "보스가 나타났습니다!"(BossWarning_SubBoss)
// 씬 오브젝트 = InGame 씬 루트 BossWarningCanvas (메뉴 Tools/InGame/Add BossWarningCanvas To Scene), 모양·색·위치는 씬에서 수정
// (2026-12-08 사용자) 켜고 끄기 = 이 오브젝트(캔버스) 자체 → 평소엔 Canvas가 꺼져 있음 (root는 항상 켜 둠)
//   (2026-12-08) 이벤트 구독 대신 Boss.Spawn이 NotifyBossSpawn을 직접 부름 → 씬에 꺼진 채 저장돼 있어도 찾아서 켬
// 구성: 화면 빨간 깜빡임(flashImage) · 위/아래 띠(topBand·bottomBand, 안의 글씨가 좌우로 흐름) · 가운데 제목·부제
// 연출은 실제 시간(배속과 무관), 게임은 멈추지 않음
// (2026-12-08 사용자) 재생 시점 = 보스가 소환될 때(BossSpawnEvent) — 이전엔 wave 시작(WaveStartEvent)이라 테스트 키·패널로 소환한 보스엔 안 나왔음
//   onlyLastBossWave(켬) = 마지막 wave(50)에 소환된 보스일 때만 재생 (다른 wave에 테스트로 소환한 보스는 안 나옴 → 테스트 패널 [보스 연출] 버튼으로 확인)
// (2026-12-08 사용자) + 화면 테두리 Glow·Edge (스킬 테두리 SkillScreenBorder와 같은 그림, 빨강) 사이렌처럼 깜빡임 (메뉴 Tools/InGame/Add Glow·Edge To BossWarningCanvas)
public class BossWarningCanvas : MonoBehaviour
{
    [Tooltip("연출 전체 묶음 (항상 켜 둠, 켜고 끄기는 캔버스 자체)")]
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
    [Tooltip("(2026-12-08) 화면 가장자리 빨간 빛 (Sliced, 가운데 비움) · 가장자리 선")]
    public Image glowImage;
    public Image edgeImage;

    [Header("연출")]
    [Tooltip("마지막 보스 wave에서만 (끄면 모든 보스 wave)")]
    public bool onlyLastBossWave = true;
    public float duration = 3.2f;
    public float flashAlpha = 0.35f;
    public int flashCount = 4;
    public float bandScrollSpeed = 300f;
    [Tooltip("테두리 깜빡임 횟수 (연출 동안)")]
    public int borderBlinkCount = 7;
    [Tooltip("테두리가 가장 어두울 때 투명도 (0~1)")]
    [Range(0f, 1f)] public float borderMinAlpha = 0.2f;

    Sequence seq;
    Vector2 topBandPos, bottomBandPos;
    Vector2 topTextPos, bottomTextPos;
    bool cached;

    void Awake()
    {
        if (root != null)
            root.SetActive(true);
        if (!activatingForPlay) // 꺼진 채 저장돼 Play로 처음 켜지는 경우엔 끄지 않음
            gameObject.SetActive(false); // 구독한 뒤 캔버스째 끔
    }

    bool activatingForPlay;

    void OnDestroy()
    {
        if (instance == this)
            instance = null;
        seq?.Kill();
    }

    static BossWarningCanvas instance;

    // 보스가 소환될 때 Boss.Spawn이 부름. 지금 씬의 연출(꺼져 있어도)을 찾아 재생 여부 판단
    public static void NotifyBossSpawn()
    {
        if (instance == null)
            instance = FindFirstObjectByType<BossWarningCanvas>(FindObjectsInactive.Include);
        if (instance != null)
            instance.OnBossSpawn();
    }

    void OnBossSpawn()
    {
        int waveIdx = GameManager.Instance != null ? GameManager.Instance.waveIdx : 0;
        bool isLast = GameManager.IsLastWave(waveIdx);
        if (onlyLastBossWave && !isLast) // (2026-12-08 사용자) 최종 보스(wave 50)일 때만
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
        activatingForPlay = true;
        gameObject.SetActive(true);
        activatingForPlay = false;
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

        // (2026-12-08) 화면 테두리: 사이렌처럼 깜빡이다 끝에 사라짐
        InsertBorder(glowImage);
        InsertBorder(edgeImage);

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

        seq.OnComplete(() => { if (this != null) gameObject.SetActive(false); });
    }

    void InsertBorder(Image img)
    {
        if (img == null)
            return;
        Color c = img.color;
        float full = c.a > 0.01f ? c.a : 1f;
        if (!borderAlphas.ContainsKey(img))
            borderAlphas[img] = full;
        full = borderAlphas[img];
        SetAlpha(img, 0f);
        int blinks = Mathf.Max(1, borderBlinkCount);
        float step = (duration - 0.3f) / (blinks * 2);
        seq.Insert(0f, img.DOFade(full, 0.1f));
        for (int i = 0; i < blinks; i++)
        {
            float t = 0.1f + i * step * 2f;
            seq.Insert(t, img.DOFade(full * borderMinAlpha, step).SetEase(Ease.InSine));
            seq.Insert(t + step, img.DOFade(full, step).SetEase(Ease.OutSine));
        }
        seq.Insert(duration - 0.3f, img.DOFade(0f, 0.3f));
    }

    readonly System.Collections.Generic.Dictionary<Image, float> borderAlphas = new();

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
