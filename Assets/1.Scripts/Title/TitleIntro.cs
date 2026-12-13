using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.Playables;

// (2026-12-13 사용자) Title 씬 인트로 = Timeline (TitleIntroCanvas의 PlayableDirector)
//   슬라임이 제자리에서 작았다가 커짐 → 다 커지면 바로 용사들(Heros)이 "짠" 커지며 등장 → 타이틀 글씨 → (끝) 접속·로그인
//   각 단계 UI 이펙트 = 씬 Fx_* 오브젝트(UIEffect playOnEnable)를 Timeline Activation 트랙이 켬
//   타이밍·크기 수정 = Timeline 창(Assets/5.Animation/Title/TitleIntro.playable). 다시 만들기 = 메뉴 Tools/Title/Build Title Intro Timeline
//   TitleManager가 PlayAsync를 기다린 뒤 접속·로그인 진행. 화면을 누르면 끝으로 건너뜀(skipOnTap)
public class TitleIntro : MonoBehaviour
{
    public PlayableDirector director;
    [Tooltip("화면을 누르면 인트로 끝 장면으로 건너뜀")]
    public bool skipOnTap = true;
    [Tooltip("시작 후 이 시간(초)이 지나야 건너뛰기 가능 (씬 진입 직전 터치가 바로 건너뛰지 않게)")]
    public float skipLockTime = 0.3f;

    bool done;
    public bool IsDone => done;

    void Awake()
    {
        if (director == null)
            director = GetComponent<PlayableDirector>();
        if (director == null || director.playableAsset == null)
            return;
        // 첫 장면(슬라임·용사·타이틀 크기 0)으로 맞춰 둠 → 재생 전 한 프레임 다 보이는 것 방지
        director.playOnAwake = false;
        director.extrapolationMode = DirectorWrapMode.Hold;
        director.time = 0;
        director.Evaluate();
    }

    public async UniTask PlayAsync(CancellationToken token)
    {
        if (done)
            return;
        if (director == null || director.playableAsset == null)
        {
            Debug.LogWarning("[TitleIntro] PlayableDirector/Timeline 없음 — 메뉴 Tools/Title/Build Title Intro Timeline");
            done = true;
            return;
        }
        director.extrapolationMode = DirectorWrapMode.Hold;
        director.time = 0;
        director.Play();

        float elapsed = 0f;
        while (!token.IsCancellationRequested)
        {
            if (director.time >= director.duration - 0.001 || director.state != PlayState.Playing)
                break;
            elapsed += Time.unscaledDeltaTime;
            if (skipOnTap && elapsed >= skipLockTime && Input.GetMouseButtonDown(0))
            {
                Skip();
                break;
            }
            if (await UniTask.Yield(PlayerLoopTiming.Update, token).SuppressCancellationThrow())
                return;
        }
        done = true;
    }

    // 끝 장면으로 (이펙트는 건너뜀)
    public void Skip()
    {
        if (director == null)
            return;
        director.time = director.duration;
        director.Evaluate();
    }
}
