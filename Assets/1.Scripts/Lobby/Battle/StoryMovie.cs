using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

// (2026-12-26 사용자) 로비 [플레이] 버튼을 처음 눌렀을 때 1번 나오는 동영상 (Movie/comingevil.mp4) + 시간별 글씨
//   흐름 = BattleCanvas.OnClickedBtn: 화면 어두워짐 → PlayAsync(밝아지며 재생) → 끝나면 다시 어두워지고 InGame
//   글씨 = lines (동영상 시간 start~end초 동안 key 글씨, Translate.csv StoryMovie_*). [건너뛰기] = 바로 끝
//   동영상을 못 틀면(준비 실패·멈춤) 그냥 게임으로 넘어감
//   씬 오브젝트 = 메뉴 Tools/Lobby/Add Story Movie To Lobby Scene (StoryMovieBuilder). 위치·크기·글씨·시간은 씬에서 직접 수정
public class StoryMovie : MonoBehaviour
{
    [Serializable]
    public class Line
    {
        [Tooltip("나오는 시간(초)")] public float start;
        [Tooltip("사라지는 시간(초)")] public float end;
        [Tooltip("Translate.csv key")] public string key;
    }

    public const string SEEN_KEY = "StoryMovie_Seen";
    const float PREPARE_TIMEOUT = 5f; // 이 시간(초) 안에 준비가 안 되면 건너뜀
    const float STALL_TIMEOUT = 3f;   // 재생 시간이 이만큼(초) 안 움직이면 건너뜀

    public VideoPlayer player;
    public RawImage screen;
    public TMP_Text caption;
    public Button skipButton;
    public List<Line> lines = new List<Line>();
    [Tooltip("글씨 페이드 시간(초)")] public float captionFade = 0.2f;
    [Tooltip("동영상이 끝난 뒤 마지막 장면(+마지막 글씨)을 더 보여 주는 시간(초)")] public float endHold = 1.5f;
    [Tooltip("에디터에선 매번 보기 (끄면 처음 1번만)")] public bool playEveryTimeInEditor = false;

    bool skipped;
    bool finished;
    bool failed;
    RenderTexture texture;

    public static bool Seen => PlayerPrefs.GetInt(SEEN_KEY, 0) == 1;
    public bool ShouldPlay => player != null && player.clip != null && (!Seen || (Application.isEditor && playEveryTimeInEditor));

    void Awake()
    {
        if (skipButton != null)
            skipButton.onClick.AddListener(() => skipped = true);
        if (player != null)
        {
            player.loopPointReached += _ => finished = true;
            player.errorReceived += (_, message) =>
            {
                Debug.LogWarning($"[StoryMovie] 재생 오류: {message}");
                failed = true;
                finished = true;
            };
        }
    }

    void OnDestroy() => ReleaseTexture();

    // 앱을 나갔다 오면 멈춰 있는 기기가 있어 다시 재생
    void OnApplicationPause(bool paused)
    {
        if (!paused && player != null && player.isPrepared && !finished && !skipped)
            player.Play();
    }

    // 화면이 어두운(FadeCanvs) 상태에서 부름. 끝나도 마지막 장면이 남아 있음 → 부른 쪽이 어둡게 하고 씬을 바꿈
    public async UniTask PlayAsync(CancellationToken token)
    {
        gameObject.SetActive(true);
        skipped = finished = failed = false;
        SetCaption(null, 0f);

        VideoClip clip = player.clip;
        ReleaseTexture();
        texture = new RenderTexture((int)clip.width, (int)clip.height, 0);
        texture.Create();
        RenderTexture active = RenderTexture.active;
        RenderTexture.active = texture;
        GL.Clear(true, true, Color.black);
        RenderTexture.active = active;
        player.renderMode = VideoRenderMode.RenderTexture;
        player.targetTexture = texture;
        if (screen != null)
            screen.texture = texture;

        player.Prepare();
        float wait = 0f;
        while (!player.isPrepared && !finished && wait < PREPARE_TIMEOUT)
        {
            if (await UniTask.Yield(PlayerLoopTiming.Update, token).SuppressCancellationThrow())
                return;
            wait += Mathf.Min(Time.unscaledDeltaTime, 0.1f);
        }
        if (!player.isPrepared || finished)
        {
            Debug.LogWarning("[StoryMovie] 동영상을 준비하지 못해 건너뜀");
            return;
        }

        SoundManager.Instance?.StopBGM(); // 동영상 소리만 (InGame에 들어가면 InGame BGM)
        player.Play();
        FadeCanvs.Instance?.FadeIn();

        double lastTime = -1;
        float stall = 0f;
        while (!finished && !skipped)
        {
            double time = player.time;
            if (time != lastTime)
            {
                lastTime = time;
                stall = 0f;
            }
            else if ((stall += Mathf.Min(Time.unscaledDeltaTime, 0.1f)) >= STALL_TIMEOUT)
            {
                Debug.LogWarning("[StoryMovie] 재생이 멈춰 건너뜀");
                break;
            }
            UpdateCaption((float)time);
            if (await UniTask.Yield(PlayerLoopTiming.Update, token).SuppressCancellationThrow())
                return;
        }

        // 끝까지 봤으면 마지막 장면에서 잠깐 멈춤 (건너뛰기는 그대로 됨)
        for (float hold = 0f; finished && !failed && !skipped && hold < endHold; hold += Mathf.Min(Time.unscaledDeltaTime, 0.1f))
            if (await UniTask.Yield(PlayerLoopTiming.Update, token).SuppressCancellationThrow())
                return;

        player.Pause();
        PlayerPrefs.SetInt(SEEN_KEY, 1);
        PlayerPrefs.Save();
    }

    Line shownLine;

    void UpdateCaption(float time)
    {
        // 마지막 글씨는 사라지지 않고 화면이 어두워질 때까지 유지
        Line last = lines.Count > 0 ? lines[lines.Count - 1] : null;
        Line line = last != null && time >= last.start ? last : lines.Find(l => time >= l.start && time < l.end);
        float remain = line == null || line == last ? float.MaxValue : line.end - time;
        float alpha = line == null ? 0f : Mathf.Clamp01(Mathf.Min(time - line.start, remain) / Mathf.Max(0.01f, captionFade));
        SetCaption(line, alpha);
    }

    void SetCaption(Line line, float alpha)
    {
        if (caption == null)
            return;
        if (line != shownLine || line == null)
        {
            shownLine = line;
            caption.text = line == null ? "" : TranslateManager.GetText(line.key);
        }
        caption.alpha = alpha;
    }

    void ReleaseTexture()
    {
        if (texture == null)
            return;
        if (player != null)
            player.targetTexture = null;
        texture.Release();
        Destroy(texture);
        texture = null;
    }

    [ContextMenu("Reset Seen (다시 보기)")]
    void ResetSeen() => PlayerPrefs.DeleteKey(SEEN_KEY);
}
