using Coffee.UIExtensions;
using UnityEngine;

// (2026-12-10 사용자) UI(캔버스) 안에서 보이는 이펙트. 캔버스가 Screen Space - Overlay라 일반 파티클은 UI 위에 안 그려짐
//   → 패키지 UIParticle(com.coffee.ui-particle)이 하위 ParticleSystem을 UI로 그림 (UI 순서·Mask 그대로 따름)
// 프리팹 = Resources/UIEffect/{이름} : 루트(RectTransform + UIParticle + UIEffect) 아래 파티클
//   만들기 = 파티클 프리팹 선택 → 메뉴 Tools/Effect/Make UI Effect From Selected Particle Prefab
// 쓰는 법
//   1) 코드: UIEffectSystem.Play(UIEffectType.X, 대상 RectTransform) → 대상 위(맨 앞 자식)에 재생, 끝나면 꺼져서 풀로
//   2) 씬: 프리팹을 UI 아래에 직접 놓고 컴포넌트 필드에 연결 → Play()/Stop(). playOnEnable이면 켜질 때 자동 재생
// 크기 = UIParticle Scale (월드 이펙트 1 = 100 정도부터 조절), 색·모양은 하위 파티클에서 직접
[RequireComponent(typeof(RectTransform))]
public class UIEffect : MonoBehaviour
{
    public UIEffectType effectType;
    [Tooltip("0 = 파티클이 다 사라지면 끝. 0보다 크면 그 시간(초) 뒤 끝 (반복 파티클은 꼭 지정하거나 Stop 호출)")]
    public float duration;
    [Tooltip("켜질 때 자동 재생 (씬에 직접 놓은 이펙트용)")]
    public bool playOnEnable;
    [Tooltip("끝나면 오브젝트를 끔 (풀 이펙트는 켜 둠. 씬에 놓고 계속 켜 둘 것이면 끔)")]
    public bool disableOnEnd = true;
    public bool unscaledTime = true; // UI는 일시정지(timeScale 0) 중에도 보이게

    public UIParticle uiParticle;

    float time;
    bool playing;
    bool stopping;

    public bool IsPlaying => playing;

    void Awake()
    {
        if (uiParticle == null)
            uiParticle = GetComponent<UIParticle>();
    }

    void OnEnable()
    {
        if (playOnEnable)
            Play();
    }

    public void Play()
    {
        gameObject.SetActive(true);
        if (uiParticle == null)
            uiParticle = GetComponent<UIParticle>();
        time = 0f;
        playing = true;
        stopping = false;
        if (uiParticle != null)
        {
            uiParticle.timeScaleMultiplier = 1f;
            uiParticle.Clear();
            uiParticle.Play();
        }
    }

    // 방출만 멈추고 남은 입자가 사라지면 끝 (immediate = 바로 끝)
    public void Stop(bool immediate = false)
    {
        if (!playing)
            return;
        if (immediate || uiParticle == null)
        {
            End();
            return;
        }
        stopping = true;
        uiParticle.StopEmission();
    }

    void Update()
    {
        if (!playing)
            return;
        time += unscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
        if (duration > 0f && time >= duration && !stopping)
            Stop();
        // 첫 프레임은 아직 입자가 없을 수 있어서 조금 지난 뒤부터 끝 판정
        if (time > 0.1f && (uiParticle == null || !uiParticle.isPlaying))
            End();
    }

    void End()
    {
        playing = false;
        stopping = false;
        if (uiParticle != null)
        {
            uiParticle.Stop();
            uiParticle.Clear();
        }
        if (disableOnEnd)
            gameObject.SetActive(false);
    }
}

// UIEffectSystem.Play 종류 = 프리팹 UIEffect.effectType. 프리팹에 번호로 저장 → 항상 맨 뒤에만 추가
public enum UIEffectType
{
    None,
    // (2026-12-20 사용자) 룬·코어 보상 연출 (RewardIntroCanvas · RewardCardFx). 프리팹 = 메뉴 Tools/Effect/Make Reward UI Effects
    RewardChestOpen,  // 룬 상자가 열릴 때 (OpenBox_FX_1)
    RewardCoreAwaken, // 코어가 깨어날 때 (Magic_Circle_FX_1)
    RewardCardAppear, // 카드가 나타날 때 (Appear_FX_1)
    RewardCardPick,   // 카드를 골랐을 때 (Open_GiftBox_FX_1)
}
