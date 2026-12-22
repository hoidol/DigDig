using UnityEngine;

// (2026-11-25) 레인저 1단계 "화살비": 누른 곳 원 안에 duration초 동안 화살이 쏟아지고, tickInterval초마다 범위 피해 (발동 즉시 1번)
// 그림 = 바닥 원 + 비스듬히 떨어지는 짧은 선 (임시)
public class HeroArrowRain : MonoBehaviour
{
    // (2026-12-10) 수치 = 화살비 스킬 프리팹(RangerArrowRainSkill: 화살 간격·떨어지는 시간·색)
    Color RING_COLOR = new Color(0.45f, 1f, 0.55f, 0.6f);
    static readonly Color ARROW_COLOR = new Color(0.95f, 1f, 0.85f, 0.95f);
    float ARROW_SPAWN_INTERVAL = 0.05f;
    float ARROW_FALL_TIME = 0.18f;

    RangerHero owner;
    Vector2 center;
    float radius, timer, duration, tickInterval, tickTimer, arrowTimer;
    int ticksLeft;
    LineRenderer ring;

    public static HeroArrowRain Spawn(RangerHero owner, Vector2 pos, float radius, float duration, float tickInterval)
    {
        var go = new GameObject("HeroArrowRain");
        go.transform.position = pos;
        var r = go.AddComponent<HeroArrowRain>();
        r.owner = owner;
        r.center = pos;
        r.radius = radius;
        r.duration = duration;
        r.timer = duration;
        r.tickInterval = Mathf.Max(0.05f, tickInterval);
        r.ticksLeft = Mathf.Max(1, Mathf.RoundToInt(duration / r.tickInterval));
        RangerArrowRainSkill cfg = owner != null ? owner.arrowRainSkill : null;
        if (cfg != null)
        {
            r.RING_COLOR = cfg.ringColor;
            r.ARROW_SPAWN_INTERVAL = Mathf.Max(0.01f, cfg.arrowSpawnInterval);
            r.ARROW_FALL_TIME = Mathf.Max(0.02f, cfg.arrowFallTime);
        }
        r.ring = HeroSkillVisual.CreateLine("Ring", r.RING_COLOR, 0.07f, true, go.transform);
        HeroSkillVisual.SetCircle(r.ring, pos, radius);
        r.Tick(); // 발동 즉시 1번
        return r;
    }

    const float SLOW_INTERVAL = 0.2f;
    float slowTimer;

    // (2026-12-11 사용자) 화살비 소리 = RangerSkill1 (Sound Picker "레인저 스킬"). 루프로 저장했으면 화살비 동안 계속(게임 멈추면 같이 멈춤)
    // (2026-12-12 사용자) 루프가 아니면 화살비 동안 랜덤 간격으로 초당 5~6번 (발동 즉시 1번, 간격 = SOUND_INTERVAL_MIN~MAX초)
    //   볼륨 = SOUND_VOLUME_MIN~MAX 랜덤 (Sound Picker 볼륨 대신), 높낮이 = Sound Picker 값 ± SOUND_PITCH_RANDOM 더
    const float SOUND_INTERVAL_MIN = 1f / 6f, SOUND_INTERVAL_MAX = 1f / 5f;
    const float SOUND_VOLUME_MIN = 0.6f, SOUND_VOLUME_MAX = 0.7f, SOUND_PITCH_RANDOM = 0.05f;
    float soundTimer;
    bool loopOn;
    void SetLoopSound(bool on)
    {
        if (loopOn == on)
            return;
        loopOn = on;
        SoundManager.SetLoop(SFXType.RangerSkill1, this, on);
    }

    void OnDestroy() => SetLoopSound(false);

    void Tick()
    {
        if (ticksLeft <= 0)
            return;
        ticksLeft--;
        tickTimer = tickInterval;
        if (owner != null)
            owner.RainTick(center);
    }

    void Update()
    {
        if (GameManager.Instance == null || !GameManager.Instance.isPlaying)
        {
            SetLoopSound(false);
            return;
        }
        float dt = Time.deltaTime;
        timer -= dt;
        SetLoopSound(timer > 0f && SoundManager.IsLoop(SFXType.RangerSkill1));
        if (timer > 0f && !SoundManager.IsLoop(SFXType.RangerSkill1))
        {
            soundTimer -= dt;
            if (soundTimer <= 0f)
            {
                soundTimer = Random.Range(SOUND_INTERVAL_MIN, SOUND_INTERVAL_MAX);
                SoundManager.Play(SFXType.RangerSkill1, Random.Range(SOUND_VOLUME_MIN, SOUND_VOLUME_MAX), SOUND_PITCH_RANDOM);
            }
        }
        if (owner == null || (timer <= 0f && ticksLeft <= 0))
        {
            Destroy(gameObject);
            return;
        }
        tickTimer -= dt;
        if (tickTimer <= 0f)
            Tick();
        if (timer > 0f) // (2026-12-11 사용자) 화살비 안 적 감속
        {
            slowTimer -= dt;
            if (slowTimer <= 0f)
            {
                slowTimer = SLOW_INTERVAL;
                if (owner != null)
                    owner.RainSlow(center);
            }
        }

        HeroSkillVisual.SetAlpha(ring, RING_COLOR, timer < 0.4f ? Mathf.Max(0f, timer) / 0.4f : 1f);
        if (timer <= 0f)
            return;
        arrowTimer -= dt;
        while (arrowTimer <= 0f)
        {
            arrowTimer += ARROW_SPAWN_INTERVAL;
            SpawnArrow();
        }
    }

    // 원 안 랜덤 지점으로 위에서 비스듬히 떨어지는 화살
    // (2026-12-08 사용자) 그림 = RangerHero.arrowSprite (가로 그림·피봇 = 오른쪽 화살촉 → 오른쪽이 날아가는 방향), 없으면 예전 짧은 선
    void SpawnArrow()
    {
        Vector2 hit = center + Random.insideUnitCircle * radius;
        Vector2 from = hit + new Vector2(-0.6f, 2.2f);
        RangerArrowRainSkill cfg = owner != null ? owner.arrowRainSkill : null;
        GameObject fx = cfg != null ? cfg.PickFallArrowFx() : null;
        if (fx != null) // (2026-12-22 사용자) 날카로운 초록빛 화살 이펙트 (EffectMaker에서 고름, 여러 개면 화살마다 랜덤)
        {
            FxProjectile.Fall(fx, from, hit, ARROW_FALL_TIME, cfg.fallArrowFxScale);
            return;
        }
        Sprite arrow = owner != null ? owner.arrowSprite : null;
        if (arrow != null)
        {
            SpriteRenderer sr = HeroSkillVisual.CreateSprite("Arrow", arrow, Color.white);
            sr.transform.right = (hit - from).normalized;
            sr.transform.position = from;
            HeroSkillVisual.Run(sr.gameObject, ARROW_FALL_TIME, t =>
            {
                sr.transform.position = Vector2.Lerp(from, hit, t); // 피봇 = 화살촉
                sr.color = new Color(1f, 1f, 1f, t > 0.85f ? (1f - t) / 0.15f : 1f);
            });
            return;
        }
        LineRenderer lr = HeroSkillVisual.CreateLine("Arrow", ARROW_COLOR, 0.05f);
        lr.widthCurve = new AnimationCurve(new Keyframe(0f, 0.4f), new Keyframe(1f, 1f));
        lr.positionCount = 2;
        HeroSkillVisual.Run(lr.gameObject, ARROW_FALL_TIME, t =>
        {
            Vector2 head = Vector2.Lerp(from, hit, t);
            Vector2 tail = head + (from - hit).normalized * 0.45f;
            lr.SetPosition(0, tail);
            lr.SetPosition(1, head);
        });
    }
}
