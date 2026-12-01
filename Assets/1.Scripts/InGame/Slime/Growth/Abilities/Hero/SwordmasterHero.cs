using System.Collections.Generic;
using UnityEngine;

// (2026-11-28) 제일검: 고려시대 최고의 검사, 검술의 달인. 에너지 = 검기(하늘). 정예 버프 = (2026-11-30) 공격 시 확률로 출혈 (StatType.BleedOnHitChance → EliteHitEffect, 이전: 치명타 피해 +%)
//   기본 공격 = 물리 근거리 범위 공격 (기사처럼 부채꼴 휘두르기, 슬라임 칸 룬 적용). (2026-11-30) 기본 공격 출혈 삭제 (시트 Attack 열)
//   출혈 = BleedEffect (4초 동안 1초마다 올림(용사 레벨 / 2) 고정 피해, 최대 3중첩) — 정예 버프와 같은 출혈
//   1단계 "검기 질주" (2026-11-30) = 적을 골라(위치 지정 → 누른 곳과 가장 가까운 적) 그 적 자리로 이동해 {0}초 동안 그 적의 경로를 거꾸로(적이 오는 쪽) 달리며
//                      닿은 적에게 슬라임 공격력 {1}% + 50% 확률로 출혈 + {2}초 동안 이동속도 50% 감소 (같은 적 0.5초마다)
//                      적 경로의 시작 위치에 닿으면 끝. 용사 그림은 경로 위 오브젝트(HeroPathAvatar), 칸의 슬라임은 그대로 (정예 버프 유지, 몸은 숨김, 기본 공격 안 함)
//   2단계 "검성의 자세" (2026-11-30) = {0}초 동안 출혈이 있는 적을 공격하면 100% 치명타 + 공격 범위 +{1} (이전: 모든 공격 치명타)
public class SwordmasterHero : HeroSlimeAbility
{
    [Header("기본 공격: 근거리 휘두르기")]
    public float swingAngle = 170f; // (2026-12-01) 150 → 170
    [Tooltip("(2026-12-01) 타격 판정 반경 = 그림 반경 + 이 값. 타겟은 적 충돌 범위(몸통)까지 쳐서 찾는데 판정은 적 중심이라 끝에 있는 적이 빗나가던 것 보정")]
    public float swingHitPadding = 0.6f;
    public float swingDamageMul = 1f;
    public Color swingColor = new Color(0.6f, 0.85f, 1f, 0.9f);

    [Header("1단계: 검기 질주")]
    public float dashDuration = 3f;
    public float dashDamageMul = 1.5f;
    public float dashSpeed = 4.5f;
    public float dashRadius = 0.7f;
    public float dashHitInterval = 0.5f;
    [Tooltip("닿은 적에게 출혈을 걸 확률 (0.5 = 50%)")]
    public float dashBleedChance = 0.5f;
    public float dashSlowTime = 4f;
    public float dashSlowRate = 0.5f;
    [Tooltip("적 고르기: 누른 곳에서 이 거리 안의 가장 가까운 적")]
    public float selectRadius = 1.5f;

    [Header("2단계: 검성의 자세")]
    public float stanceDuration = 5f;
    public float stanceRangeAdd = 0.5f;

    float DashDuration => SkillValue(0, 0, dashDuration);
    float DashDamage => SkillValue(0, 1, dashDamageMul);
    float DashSlowTime => SkillValue(0, 2, dashSlowTime);
    float StanceDuration => SkillValue(1, 0, stanceDuration);
    float StanceRangeAdd => SkillValue(1, 1, stanceRangeAdd);

    HeroPathAvatar dash;
    readonly Dictionary<Enemy, float> dashLastHit = new Dictionary<Enemy, float>();
    float stanceTimer;
    readonly List<Buff> stanceBuffs = new List<Buff>();
    public bool IsDashing => dash != null;
    public Vector2? DashPosition => dash != null ? dash.Position : (Vector2?)null;
    public bool IsStanceActive => stanceTimer > 0f;
    public int DashHitCount { get; private set; } // 테스트용

    protected override string GetAttackFormText() => TranslateManager.GetText("HeroForm.Swordmaster");

    protected override string GetSkillText(int idx) => idx == 0
        ? $"고른 적에게 이동해 {Num(DashDuration)}초 동안 적 경로를 거꾸로 달리며 닿은 적에게 슬라임 공격력 {Num(DashDamage * 100f)}% + {Num(dashBleedChance * 100f)}% 확률로 출혈 + {Num(DashSlowTime)}초 동안 이동속도 50% 감소"
        : $"{Num(StanceDuration)}초 동안 출혈이 있는 적 공격 시 100% 치명타 + 공격 범위 +{Num(StanceRangeAdd)}";

    public override bool NeedsTargetPosition(int idx) => idx == 0;
    public override string GetTargetPickTextKey(int idx) => idx == 0 ? "HeroHud_TapEnemy" : base.GetTargetPickTextKey(idx); // 검기 질주 = 적을 고름
    public override float GetTargetRadius(int idx) => idx == 0 ? selectRadius : 0f;

    static bool HasBleed(Enemy e) => e != null && e.statusEffectHandler != null && e.statusEffectHandler.HasEffect(BleedEffect.EFFECT_KEY);
    // 검성의 자세: 출혈이 있는 적이면 이 타격 치명타 확정
    float StanceCrit(Enemy e) => IsStanceActive && HasBleed(e) ? 100f : 0f;

    public override bool TrySlimeAttack(Vector2 dir)
    {
        if (slime == null || slime.statMgr == null)
            return false;
        Swing(dir);
        RunRuneBurst(() => Swing(dir));
        return true;
    }

    void Swing(Vector2 dir)
    {
        Vector2 center = slime.transform.position;
        float radius = slime.statMgr.AttackRange + 0.3f; // 그림 반경 (무기 타겟 탐색 범위와 같음)
        float cos = Mathf.Cos(swingAngle * 0.5f * Mathf.Deg2Rad);
        foreach (Enemy e in EnemiesInRange(center, radius + swingHitPadding))
        {
            Vector2 to = (Vector2)e.transform.position - center;
            if (to.sqrMagnitude > 0.0001f && Vector2.Dot(to.normalized, dir) < cos)
                continue;
            DamageEnemy(e, SlimeAttackPower * swingDamageMul, true, true, dir, null, StanceCrit(e));
            Fx(EffectType.Hit, e.transform.position);
        }
        HeroSkillVisual.PlaySwing(center, dir, radius, swingAngle, swingColor);
    }

    public void Bleed(Enemy e)
    {
        if (e != null && e.CurHp > 0 && slime != null)
            ApplyStatus(e, BleedEffect.Create(slime));
    }

    protected override bool CastSkill(int idx) => idx == 0 ? false : StartStance(); // 1단계는 적을 골라야 함 (CastSkillAt)
    protected override bool CastSkillAt(int idx, Vector2 pos) => idx == 0 ? StartDash(pos) : StartStance();

    // 누른 곳과 가장 가까운 적 (selectRadius 안)
    Enemy PickEnemy(Vector2 pos)
    {
        Enemy best = null;
        float bestD = selectRadius * selectRadius;
        foreach (Enemy e in EnemiesInRange(pos, selectRadius))
        {
            float d = ((Vector2)e.transform.position - pos).sqrMagnitude;
            if (d <= bestD)
            {
                bestD = d;
                best = e;
            }
        }
        return best;
    }

    bool StartDash(Vector2 pos)
    {
        Enemy target = PickEnemy(pos);
        if (target == null)
        {
            ToastCanvas.Toast(TranslateManager.GetText("Hero_SelectEnemy"));
            return false; // 에너지 그대로
        }
        if (dash != null)
            Destroy(dash.gameObject);
        dashLastHit.Clear();
        dash = HeroPathAvatar.Spawn(this, target.transform.position, DashDuration, dashSpeed, DashTick);
        if (dash == null)
            return false;
        dash.LockToEnemyRoute(target, true); // 고른 적 자리에서 그 적의 경로(pathIdx 기준)를 거꾸로
        Fx(EffectType.SmallExplosion, dash.Position); // 임시 이펙트
        return true;
    }

    // 검기 질주 매 프레임 (HeroPathAvatar): 닿은 적 (같은 적 dashHitInterval초마다)
    void DashTick(Vector2 pos)
    {
        float now = Time.time;
        foreach (Enemy e in EnemiesInRange(pos, dashRadius))
        {
            if (dashLastHit.TryGetValue(e, out float t) && now - t < dashHitInterval)
                continue;
            dashLastHit[e] = now;
            if (dash != null)
                dash.LockToEnemyRoute(e); // (이미 고정됐으면 무시)
            DamageEnemy(e, SlimeAttackPower * DashDamage, true, false, default, TAG_SKILL1, StanceCrit(e));
            if (e != null && e.CurHp > 0)
            {
                if (Random.value < dashBleedChance)
                    Bleed(e);
                ApplyStatus(e, new FixedSlowEffect(DashSlowTime, dashSlowRate));
            }
            Fx(EffectType.Hit, e.transform.position);
            DashHitCount++;
        }
    }

    bool StartStance()
    {
        EndStance();
        stanceTimer = StanceDuration;
        // (2026-11-30) 자세 동안 슬라임에 노란 빛 (치명타 버프 표시, 자세가 끝나면 같이 꺼짐)
        stanceBuffs.Add(new Buff(StatType.AttackRange, StanceRangeAdd, StatOpType.Add) { effectType = EffectType.CritChanceUp });
        foreach (Buff b in stanceBuffs)
            slime.AddBuff(b);
        HeroSkillVisual.PlayRing(slime.transform.position, slime.statMgr.AttackRange, swingColor, 0.4f, 0.08f);
        HeroSkillVisual.PlayRing(slime.transform.position, 0.8f, swingColor, 0.3f, 0.1f);
        Fx(EffectType.Hit, slime.transform.position);
        return true;
    }

    void EndStance()
    {
        stanceTimer = 0f;
        if (slime != null)
            foreach (Buff b in stanceBuffs)
                slime.RemoveBuff(b);
        stanceBuffs.Clear();
    }

    protected override void Update()
    {
        base.Update();
        if (stanceTimer > 0f)
        {
            stanceTimer -= Time.deltaTime;
            if (stanceTimer <= 0f)
                EndStance();
        }
    }

    protected override void OnHeroUnequip()
    {
        EndStance();
        if (dash != null)
            Destroy(dash.gameObject);
        dash = null;
    }
}
