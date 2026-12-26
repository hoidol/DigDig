using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-25 사용자) 게임 소개 툰 (Title 씬, 처음 실행할 때 1번: 앱을 켜자마자 툰 → 타이틀 인트로 → 접속·로그인)
//   컷(Cut) = cuts 목록 순서대로. 컷 안의 그림(자식, CanvasGroup)이 차례로 페이드 인 + 살짝 줌 아웃, 이전 컷은 페이드 아웃
//   글씨 = caption 하나를 같이 씀. 컷의 captionKey(Translate.csv)가 바뀔 때만 글씨가 바뀜 (같은 key면 그대로 유지)
//   다음 컷 = 화면 누르기(tapArea) 또는 autoNextTime초 뒤 자동. 그림이 나오는 중에 누르면 먼저 다 보여 줌. [건너뛰기] = 바로 끝
//   씬 오브젝트 = 메뉴 Tools/Title/Build Intro Toon (IntroToonBuilder, 그림 = 2.Sprites/Title/Intro). 위치·크기·글씨는 씬에서 직접 수정
public class IntroToon : MonoBehaviour
{
    [Serializable]
    public class Cut
    {
        public RectTransform root;     // 자식 = 그림들 (CanvasGroup). 바로 앞 컷과 같은 root = 그림은 그대로 두고 글씨만 바뀜
        public string captionKey;      // Translate.csv key
        [Tooltip("이 컷의 속도 배율 (페이드·줌·자동 다음까지 모두, 1.5 = 1.5배 빠르게)")] public float speed = 1f;
    }

    public const string SEEN_KEY = "IntroToon_Seen";

    public CanvasGroup group;
    public List<Cut> cuts = new List<Cut>();
    public TMP_Text caption;
    public Button tapArea;
    public Button skipButton;

    [Tooltip("그림·컷 페이드 시간(초)")] public float fadeTime = 0.17f;
    [Tooltip("한 컷에 그림이 여러 장일 때 다음 그림이 나오기까지(초, 0 = 동시에)")] public float imageStagger = 0f;
    [Tooltip("그림이 줌 아웃하는 시작 크기 (1 = 줌 없음)")] public float zoomFrom = 1.06f;
    [Tooltip("줌 아웃 시간(초)")] public float zoomTime = 1f;
    [Tooltip("글씨 페이드 시간(초)")] public float captionFade = 0.12f;
    [Tooltip("그림이 다 나온 뒤 이 시간(초)이 지나면 다음 컷 (0 = 눌러야만)")] public float autoNextTime = 1.2f;
    [Tooltip("컷이 시작되고 이 시간(초) 동안은 눌러도 무시 (연타로 넘어가지 않게)")] public float tapLockTime = 0.1f;
    [Tooltip("(2026-12-25 사용자) 툰 동안 BGM (끝나면 TitleManager가 Title BGM으로)")] public BGMType bgm = BGMType.Lobby;
    [Tooltip("에디터에선 매번 보기 (끄면 처음 1번만)")] public bool playEveryTimeInEditor = false;

    bool tapped;
    bool skipped;

    public static bool Seen => PlayerPrefs.GetInt(SEEN_KEY, 0) == 1;
    public bool ShouldPlay => cuts.Count > 0 && (!Seen || (Application.isEditor && playEveryTimeInEditor));

    void Awake()
    {
        if (tapArea != null)
            tapArea.onClick.AddListener(() => tapped = true);
        if (skipButton != null)
            skipButton.onClick.AddListener(() => skipped = true);
    }

    public async UniTask PlayAsync(CancellationToken token)
    {
        if (group == null || cuts.Count == 0)
        {
            Debug.LogWarning("[IntroToon] group/cuts 없음 — 메뉴 Tools/Title/Build Intro Toon");
            return;
        }
        gameObject.SetActive(true);
        foreach (Cut c in cuts)
            if (c.root != null)
                c.root.gameObject.SetActive(false);
        SetCaptionAlpha(0f);
        group.alpha = 0f;
        group.blocksRaycasts = true;
        tapped = skipped = false;

        if (await Fade(group, 0f, 1f, fadeTime, token))
            return;

        string shownKey = null;
        Cut prev = null;
        for (int i = 0; i < cuts.Count && !skipped; i++)
        {
            Cut cut = cuts[i];
            if (cut.root == null)
                continue;
            if (await PlayCut(cut, prev, shownKey, token))
                return;
            shownKey = cut.captionKey;
            prev = cut;
        }

        PlayerPrefs.SetInt(SEEN_KEY, 1);
        PlayerPrefs.Save();
        group.blocksRaycasts = false;
        if (await Fade(group, group.alpha, 0f, fadeTime, token))
            return;
        gameObject.SetActive(false);
    }

    // 취소되면 true
    async UniTask<bool> PlayCut(Cut cut, Cut prev, string shownKey, CancellationToken token)
    {
        bool sameImage = prev != null && prev.root == cut.root;
        if (sameImage)
            prev = null; // 앞 컷 끄기·페이드 없음
        var images = new List<CanvasGroup>(); // 같은 그림이면 비움 (다시 나오는 연출 없음)
        foreach (Transform child in cut.root)
        {
            if (sameImage)
                break;
            var cg = child.GetComponent<CanvasGroup>();
            if (cg == null)
                cg = child.gameObject.AddComponent<CanvasGroup>();
            cg.alpha = 0f;
            child.localScale = Vector3.one * zoomFrom;
            images.Add(cg);
        }
        var cutGroup = cut.root.GetComponent<CanvasGroup>();
        if (cutGroup != null)
            cutGroup.alpha = 1f;
        cut.root.gameObject.SetActive(true);
        cut.root.SetAsLastSibling();
        CanvasGroup prevGroup = prev != null && prev.root != null ? prev.root.GetComponent<CanvasGroup>() : null;

        bool captionChanges = cut.captionKey != shownKey;
        float captionInStart = captionChanges ? Mathf.Max(captionFade, fadeTime * 0.6f) : 0f;
        bool captionSet = !captionChanges;
        float revealEnd = Mathf.Max(imageStagger * (images.Count - 1) + fadeTime, captionInStart + captionFade);

        float t = 0f;
        tapped = false;
        bool revealed = false;
        float revealedAt = 0f;
        while (true)
        {
            if (skipped)
                break;
            if (tapped)
            {
                tapped = false;
                if (t >= tapLockTime)
                {
                    if (revealed)
                        break;
                    t = Mathf.Max(t, revealEnd); // 나오는 중 → 다 보여 줌
                }
            }

            // 그림
            for (int j = 0; j < images.Count; j++)
            {
                float local = t - j * imageStagger;
                images[j].alpha = Mathf.Clamp01(local / fadeTime);
                float z = EaseOut(Mathf.Clamp01(local / Mathf.Max(0.01f, zoomTime)));
                images[j].transform.localScale = Vector3.one * Mathf.LerpUnclamped(zoomFrom, 1f, z);
            }
            // 이전 컷
            if (prev != null && prev.root != null && prev.root.gameObject.activeSelf)
            {
                if (t >= fadeTime)
                    prev.root.gameObject.SetActive(false);
                else if (prevGroup != null)
                    prevGroup.alpha = 1f - t / fadeTime;
            }
            // 글씨
            if (captionChanges)
            {
                if (t < captionFade && shownKey != null)
                    SetCaptionAlpha(Mathf.Min(CaptionAlpha, 1f - t / captionFade));
                else if (t < captionInStart)
                    SetCaptionAlpha(0f);
                else
                {
                    if (!captionSet)
                    {
                        captionSet = true;
                        if (caption != null)
                            caption.text = string.IsNullOrEmpty(cut.captionKey) ? "" : TranslateManager.GetText(cut.captionKey);
                    }
                    SetCaptionAlpha(Mathf.Clamp01((t - captionInStart) / captionFade));
                }
            }

            if (!revealed && t >= revealEnd)
            {
                revealed = true;
                revealedAt = t;
            }
            if (revealed && autoNextTime > 0f && t - revealedAt >= autoNextTime)
                break;

            if (await UniTask.Yield(PlayerLoopTiming.Update, token).SuppressCancellationThrow())
                return true;
            t += Time.unscaledDeltaTime * (cut.speed > 0f ? cut.speed : 1f);
        }

        // 다음 컷이 바로 이어받을 수 있게 지금 컷은 다 보인 상태로
        foreach (CanvasGroup cg in images)
            cg.alpha = 1f;
        if (prev != null && prev.root != null)
            prev.root.gameObject.SetActive(false);
        if (!captionSet && caption != null)
            caption.text = string.IsNullOrEmpty(cut.captionKey) ? "" : TranslateManager.GetText(cut.captionKey);
        return false;
    }

    float CaptionAlpha => caption != null ? caption.alpha : 0f;

    void SetCaptionAlpha(float a)
    {
        if (caption != null)
            caption.alpha = a;
    }

    static float EaseOut(float x) => 1f - (1f - x) * (1f - x) * (1f - x);

    // 취소되면 true
    async UniTask<bool> Fade(CanvasGroup cg, float from, float to, float time, CancellationToken token)
    {
        float t = 0f;
        while (t < time)
        {
            cg.alpha = Mathf.Lerp(from, to, t / time);
            if (await UniTask.Yield(PlayerLoopTiming.Update, token).SuppressCancellationThrow())
                return true;
            t += Time.unscaledDeltaTime;
        }
        cg.alpha = to;
        return false;
    }

    [ContextMenu("Reset Seen (다시 보기)")]
    void ResetSeen() => PlayerPrefs.DeleteKey(SEEN_KEY);
}
