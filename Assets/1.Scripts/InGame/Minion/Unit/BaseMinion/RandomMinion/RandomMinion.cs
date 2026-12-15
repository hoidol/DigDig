using UnityEngine;

// 공격력 랜덤 폭: 데이터에는 중간값만 (MinionData.attackPowerRandomRatio)
// 스킬(쿨타임, MinionData.hasSkill, 2026-11-15): SKILL_COOLTIME초마다 SKILL_DURATION초 동안 공속 × SKILL_ATTACK_SPEED_MUL
//   쿨타임이 차면 적이 없어도 바로 발동. 버프가 끝나면 쿨타임 다시 참 (이전: 10초마다 5방향 원형 발사)
// (2026-11-26) 진화 = MinionEvolutionSetting + EvolutionMinion/Behaviours (예전 [각성] 효과 삭제)
public class RandomMinion : Minion
{
    public override HitFxStyle HitFxStyle => HitFxStyle.Spark; // (2026-12-05 사용자) 적중 이펙트 = 스파크만 (불똥이 스파크를 2배 빠르게)
    public const float SKILL_COOLTIME = 15f; // 시트 SkillCoolTime이 비었을 때 (2026-12-05 쿨타임 = 시트 SkillCoolTime, 지속·공속 배율 = SkillValues)
    float SkillCooltime => randomMinionData != null ? randomMinionData.GetSkillCooltime(SKILL_COOLTIME) : SKILL_COOLTIME;
    float SkillDuration => randomMinionData != null ? randomMinionData.skillDuration : 4f;
    float SkillAttackSpeedMul => randomMinionData != null ? randomMinionData.skillAttackSpeedMul : 2f;

    public RandomMinionData randomMinionData;
    AllyBulletSpec allyBulletSpec;
    int attackCount;
    float skillTimer;
    // 스킬 공속 버프 (AddBuff로 걸고 skillBuffTimer가 끝나면 RemoveBuff)
    Buff skillBuff;
    float skillBuffTimer;
    FxEffect frenzyFx;
    public const float FRENZY_FX_OFFSET_Y = 0.27f; // (2026-12-12 사용자) 스킬 버프 표시(RandomFrenzy)를 미니언 위치보다 y로 0.27 위에

    void StopFrenzyFx()
    {
        // 이미 끝나서 다른 미니언이 재사용 중이면 건드리지 않음
        if (frenzyFx != null && frenzyFx.FollowTarget == transform)
            frenzyFx.StopFollow();
        frenzyFx = null;
    }
    public bool IsSkillBuffActive => skillBuffTimer > 0f;

    public override float SkillProgress => IsSkillBuffActive ? 0f : Mathf.Clamp01(skillTimer / SkillCooltime);
    public override bool IsSkillRunning => IsSkillBuffActive; // 버프 중엔 쿨타임 멈춤 + 쿨타임 바 숨김
    public override void FillSkillForTest() { skillTimer = SkillCooltime; }

    public override void Spawn(Vector2 pos, int lv)
    {
        randomMinionData = MinionManager.Instance.GetMinionData(key) as RandomMinionData;
        if (skillBuff != null) // 풀링 재사용: 이전 스킬 버프 제거
            activeBuffs.Remove(skillBuff);
        skillBuff = null;
        skillBuffTimer = 0f;
        StopFrenzyFx();
        base.Spawn(pos, lv);
    }

    public override void InitMinion()
    {
        allyBulletSpec = new AllyBulletSpec { key = this.key }; // (2026-12-05) 탄 프리팹 = BulletObject/Minion/{key} (미니언마다 그림 따로)
        attackCount = 0;
        skillTimer = 0;
        base.InitMinion();
    }

    public override void Update()
    {
        base.Update();
        if (UpdateSkillBuff())
            return; // 버프 중엔 쿨타임 멈춤
        if (EvolutionAbility is RandomEvolution) // (2026-12-02) 진화하면 진화 스킬(부채꼴 3발)이 대신함
            return;
        if (IsBeingDragged) // 드래그 중엔 스킬 발동 안 함
            return;
        if (skillTimer < SkillCooltime)
        {
            skillTimer += SkillDeltaTime;
            return;
        }
        NotifySkillUsed(); // (2026-12-15) 상점 아이템 (정예 스킬 → 용사 쿨 충전 등)
        skillTimer = 0; // 쿨타임이 차면 적이 없어도 바로 발동 (대기 없음)
        // (2026-12-09 사용자) 빠르게 공격하는 스킬 표시 = 털뭉치와 같은 RandomFrenzy(빠른 빛 줄), 버프 동안 따라다님
        skillBuff = new Buff(StatType.AttackSpeed, SkillAttackSpeedMul, StatOpType.Multiply);
        skillBuffTimer = SkillDuration;
        AddBuff(skillBuff);
        // (2026-12-12 사용자) 데이터 skillSfx(Sound Picker "뭉치 기본 스킬")가 있으면 그 소리만, 없으면 스킬 버프 공용 소리 (이전: 둘 다 겹쳐 남)
        if (!SoundManager.PlayData(minionData != null ? minionData.skillSfx : null))
            PlaySkillBuffSound();
        StopFrenzyFx();
        frenzyFx = EffectManager.Instance != null ? EffectManager.Instance.GetEffect(EffectType.RandomFrenzy) as FxEffect : null;
        if (frenzyFx != null)
            frenzyFx.PlayFollow(transform, SkillDuration, new Vector3(0f, FRENZY_FX_OFFSET_Y, 0f));
        PlaySkillAnim();
    }

    // 스킬 버프 시간 처리 (끝나면 RemoveBuff). 버프 중이면 true
    bool UpdateSkillBuff()
    {
        if (skillBuffTimer <= 0f)
            return false;
        skillBuffTimer -= Time.deltaTime;
        if (skillBuffTimer > 0f)
            return true;
        skillBuffTimer = 0f;
        RemoveBuff(skillBuff);
        StopFrenzyFx();
        skillBuff = null;
        return false;
    }

    public override void Fire(Vector2 dir)
    {
        if (dir == Vector2.zero)
            return;
        base.Fire(dir);
        if (attackTimer == 0) // 발사에 성공했을 때만 횟수 증가
            attackCount++;
    }

    public override AllyBulletObject GetBullet()
    {
        allyBulletSpec.damage = AttackPower;

        allyBulletSpec.StartBulletSpec();
        return allyBulletSpec.Instantiate(this);
    }
}
