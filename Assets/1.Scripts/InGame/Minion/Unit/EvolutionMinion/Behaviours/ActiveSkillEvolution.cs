using UnityEngine;

// (2026-11-26) 진화 발동 스킬 공용 (눈송이·빙빙이·늑돌이 등)
// (2026-11-30) 버튼 없음 → 쿨타임(Cooldown)이 차면 자동 발동(TryStart). TryStart가 false(눈송이·발비마 = 경로 없음, 달그락 = 깃발 범위에 적 없음)면
//   쿨타임이 찬 채로 다음 프레임에 다시 시도. 그 밖의 종은 적이 없어도 발동(허공에 써도 됨, 사용자 확정)
// 발동 = Duration초 동안 RunTick → End. IsRunFinished가 true면 Duration 전에 끝 (눈송이·발비마 = 눈·폭탄이 사라지면)
// 쿨타임은 발동이 끝난 뒤부터 다시 참 (스킬 충전 속도·드래그·브레이크타임 중 멈춤 = Minion.SkillDeltaTime)
public abstract class ActiveSkillEvolution : MinionEvolution
{
    protected abstract float Cooldown { get; }
    protected abstract float Duration { get; }

    float cooldownTimer;
    protected float runTimer;

    public override bool HasActiveSkill => true;
    public override float ActiveSkillProgress => Cooldown > 0f ? Mathf.Clamp01(cooldownTimer / Cooldown) : 1f;
    public override bool IsActiveSkillRunning => runTimer > 0f;
    public override float ActiveSkillCooldown => Cooldown;

    public override bool UseActiveSkill()
    {
        if (!IsActiveSkillReady || !CanAct)
            return false;
        if (!TryStart())
            return false;
        cooldownTimer = 0f;
        runTimer = Mathf.Max(0.01f, Duration);
        minion.PlaySkillAnim();
        minion.NotifySkillUsed(); // (2026-12-15) 상점 아이템 (정예 스킬 → 용사 쿨 충전 등)
        PlayCastEffect();
        StartSkillAura();
        if (PlaySkillSfxOnCast && SkillSfx != null && !SkillSfx.loop)
            SoundManager.PlayData(SkillSfx); // (2026-12-11 사용자) 진화 스킬 소리 (루프면 Update에서 도는 동안)
        return true;
    }

    // (2026-12-11 사용자) false면 진화 스킬 소리를 발동 때·루프로 내지 않고 종이 정한 타이밍에 PlaySkillSfx (잭팟 = 부채꼴 발사마다, 피스트 = 0.5초마다)
    protected virtual bool PlaySkillSfxOnCast => true;
    protected bool HasSkillSfx => SkillSfx != null && SkillSfx.audioClip != null;
    protected bool SkillSfxLoops => HasSkillSfx && SkillSfx.loop; // (2026-12-12) 진화 스킬 소리가 루프 = 스킬 도는 동안 계속
    protected void PlaySkillSfx() => SoundManager.PlayData(SkillSfx);

    // (2026-12-11 사용자) 진화 스킬 소리 = MinionData.evolutionSkillSfx (Sound Picker 미니언 칸)
    SFXData SkillSfx => minion != null && minion.minionData != null ? minion.minionData.evolutionSkillSfx : null;
    bool skillLoopOn;
    void SetSkillLoop(bool on)
    {
        if (skillLoopOn == on)
            return;
        skillLoopOn = on;
        SoundManager.SetLoopData(SkillSfx, this, on);
    }

    protected virtual void OnDestroy()
    {
        SetSkillLoop(false);
        StopSkillAura();
    }

    // (2026-12-28 사용자) 발동 중 잔잔한 오로라: 빅예티처럼 발동 중 표시가 따로 없는 종만 true (아크·이클립스·폴아웃·플링·슬래그)
    //   흰 오로라(Resources/Effect/MinionSkillAuraEffect)에 SkillColor를 입혀 미니언을 따라다니다 발동이 끝나면 사라짐. 프리팹이 없으면 없음
    protected virtual bool UseSkillAura => false;
    FxEffect skillAura;

    void StartSkillAura()
    {
        StopSkillAura();
        if (!UseSkillAura || minion == null || EffectManager.Instance == null || !EffectManager.Instance.HasEffect(EffectType.MinionSkillAura))
            return;
        if (EffectManager.Instance.GetEffect(EffectType.MinionSkillAura) is FxEffect fx)
        {
            fx.PlayFollow(minion.transform, 0f);
            fx.SetColor(SkillColor);
            skillAura = fx;
        }
    }

    void StopSkillAura()
    {
        // 풀에서 다른 미니언이 다시 쓰고 있으면 건드리지 않음
        if (skillAura != null && minion != null && skillAura.FollowTarget == minion.transform)
            skillAura.Stop();
        skillAura = null;
    }

    // (2026-11-26) 발동 연출 (임시, 공용 이펙트 재사용): 미니언 자리에 종 색 원 두 개가 퍼짐 + 반짝
    // 색 = SkillColor (종마다 재정의), 더 꾸미려면 PlayCastEffect 재정의
    protected virtual Color SkillColor => new Color(1f, 0.9f, 0.4f);
    protected virtual void PlayCastEffect()
    {
        Vector2 pos = minion.transform.position;
        HeroSkillVisual.PlayRing(pos, 0.7f, SkillColor, 0.3f, 0.1f);
        HeroSkillVisual.PlayRing(pos, 1.3f, SkillColor, 0.5f, 0.06f);
        if (EffectManager.Instance != null)
            EffectManager.Instance.Play(EffectType.Hit, pos);
    }

    protected virtual void Update()
    {
        SetSkillLoop(runTimer > 0f && PlaySkillSfxOnCast && minion != null && SkillSfx != null && SkillSfx.loop
            && (GameManager.Instance == null || GameManager.Instance.isPlaying));
        if (minion == null)
            return;
        if (runTimer > 0f)
        {
            runTimer -= Time.deltaTime;
            RunTick(Time.deltaTime);
            if (runTimer <= 0f || IsRunFinished)
            {
                runTimer = 0f;
                End();
                StopSkillAura();
            }
            return;
        }
        if (UsesTimeCooldown && cooldownTimer < Cooldown)
            cooldownTimer += minion.SkillDeltaTime;
        // (2026-11-30) 쿨타임이 차면 자동 발동 (wave 중에만: 브레이크타임엔 쿨타임도 멈춰 있음)
        if (cooldownTimer >= Cooldown && CanAutoUse)
            UseActiveSkill();
    }

    bool CanAutoUse => GameManager.Instance == null || !GameManager.Instance.isBreakTime;

    // (2026-12-08) false면 시간으로 안 참 → AddCharge로만 참 (지금 쓰는 종 없음, 2026-12-11 할키니도 시간 쿨타임으로 바뀜)
    protected virtual bool UsesTimeCooldown => true;
    public void AddCharge(float amount)
    {
        if (runTimer > 0f)
            return; // 발동 중엔 안 셈
        cooldownTimer = Mathf.Min(Cooldown, cooldownTimer + amount);
    }

    // 발동 중 일찍 끝낼지 (기본 = Duration까지)
    protected virtual bool IsRunFinished => false;

    public override void OnUnequip()
    {
        SetSkillLoop(false);
        if (runTimer > 0f)
        {
            runTimer = 0f;
            End();
        }
        StopSkillAura();
    }

    // 테스트·도구용: 쿨타임 바로 채움 (다음 프레임에 자동 발동)
    public void FillCooldownForTest() => cooldownTimer = Cooldown;

    protected abstract bool TryStart();
    protected virtual void RunTick(float dt) { }
    protected virtual void End() { }
}
