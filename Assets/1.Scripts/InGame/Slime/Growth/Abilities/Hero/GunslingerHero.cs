using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// (2026-11-28) 총잡이 보안관: 서부 최고의 총잡이. 에너지 = 탄창(금색). 정예 버프 = 치명타 확률 +% (HeroData.csv InitBuffValue·AddBuffValue)
//   기본 공격 = 진동 원거리 단일, (2026-12-04) 탄 없이 즉시 적중 (총구 → 적 선 + Hit, 슬라임 칸 룬 적용: 다중 타겟·연발·적중 효과)
//              슬라임 치명타 확률·배율 높음 = HeroData.csv CritChance·CritPower
//   1단계 "속사" = {0}초 동안 공격 속도 +{1}% + 탄을 쏠 때마다 같은 탄 한 발 더 (연발 간격),
//                  그동안 슬라임이 적을 처치하면(마지막 타격) 다음 탄은 확정 치명타
//   2단계 "난사" = 슬라임 공격 범위 + {0} 안의 모든 적에게 슬라임 공격력 {1}% 피해 + {2} 확률로 {3}초 스턴 (엘리트·보스는 스턴 절반). 범위 안에 적이 없으면 발동 안 함
//   수치 = HeroData.csv Skill1Value(지속 시간, 공속 증가 비율) · Skill2Value(추가 범위, 피해, 스턴 확률, 스턴 시간), 표에 없으면 아래 프리팹 값
public class GunslingerHero : HeroSlimeAbility
{
    [Header("1단계: 속사")]
    public float rapidDuration = 6f;
    [Tooltip("공속 증가 비율 (0.3 = +30%)")]
    public float rapidAttackSpeed = 0.3f;

    [Header("2단계: 난사")]
    public float barrageExtraRange = 0.5f;
    public float barrageDamageMul = 3f;
    [Tooltip("스턴 확률 (0.5 = 50%)")]
    public float barrageStunChance = 0.5f;
    public float barrageStunTime = 1.5f;
    public Color shotColor = new Color(1f, 0.85f, 0.35f, 0.95f);

    float RapidDuration => SkillValue(0, 0, rapidDuration);
    float RapidAttackSpeed => SkillValue(0, 1, rapidAttackSpeed);
    float BarrageExtraRange => SkillValue(1, 0, barrageExtraRange);
    protected override bool IsRangeParam(int idx, int n) => idx == 1 && n == 0;
    float BarrageDamage => SkillValue(1, 1, barrageDamageMul);
    float BarrageStunChance => SkillValue(1, 2, barrageStunChance);
    float BarrageStunTime => SkillValue(1, 3, barrageStunTime);

    float rapidTimer;
    Buff rapidBuff;
    bool nextShotCrit; // 속사 중 처치 → 다음 탄 확정 치명타
    public bool IsRapidActive => rapidTimer > 0f;
    public bool HasNextShotCrit => nextShotCrit;
    public int RapidExtraShotCount { get; private set; } // 테스트용

    protected override string GetAttackFormText() => TranslateManager.GetText("HeroForm.Gunslinger");

    protected override string GetSkillText(int idx) => idx == 0
        ? $"{Num(RapidDuration)}초 동안 공속 +{Num(RapidAttackSpeed * 100f)}% + 사격마다 한 발 더, 처치하면 다음 사격 확정 치명타"
        : $"공격 범위 +{Num(BarrageExtraRange)} 안의 모든 적에게 슬라임 공격력 {Num(BarrageDamage * 100f)}% 피해 + {Num(BarrageStunChance * 100f)}% 확률로 {Num(BarrageStunTime)}초 스턴";

    void OnEnable() => GameEventBus.Subscribe<EnemyDeadEvent>(OnEnemyDead);
    void OnDisable() => GameEventBus.Unsubscribe<EnemyDeadEvent>(OnEnemyDead);

    protected override void OnHeroUnequip() => EndRapid();

    protected override void Update()
    {
        base.Update();
        if (rapidTimer > 0f)
        {
            rapidTimer -= Time.deltaTime;
            if (rapidTimer <= 0f)
                EndRapid();
        }
    }

    protected override bool CastSkill(int idx)
    {
        if (idx == 0)
        {
            EndRapid();
            rapidTimer = RapidDuration;
            rapidBuff = new Buff(StatType.AttackSpeed, 1f + RapidAttackSpeed, StatOpType.Multiply) { effectType = EffectType.AttackSpeedUp };
            slime.AddBuff(rapidBuff);
            Fx(EffectType.Hit, slime.transform.position); // 임시 이펙트
            HeroSkillVisual.PlayRing(slime.transform.position, 0.9f, shotColor);
            return true;
        }
        return CastBarrage();
    }

    void EndRapid()
    {
        rapidTimer = 0f;
        nextShotCrit = false;
        if (rapidBuff != null && slime != null)
            slime.RemoveBuff(rapidBuff);
        rapidBuff = null;
    }

    // (2026-12-04) 기본 공격 = 즉시 적중 (탄 없음). 다중 타겟 룬 = 서로 다른 적에게 한 발씩, 연발 룬 = 다시 쏨
    //   속사 중 = 같은 적에게 한 발 더 (연발 간격) + 처치 후 다음 사격 확정 치명타
    public override bool TryAttack(Vector2 dir)
    {
        if (slime == null || slime.statMgr == null)
            return false;
        int count = 1 + (slime.shotModifier != null ? slime.shotModifier.bonusShootCount : 0);
        List<Transform> targets = GetMultiTargets(count);
        if (targets.Count == 0)
            return true;
        bool sureCrit = IsRapidActive && nextShotCrit;
        if (sureCrit)
            nextShotCrit = false;
        Fire(targets, sureCrit);
        RunRuneBurst(() => Fire(targets, false));
        if (IsRapidActive)
            StartCoroutine(ExtraShot(targets));
        return true;
    }

    void Fire(List<Transform> targets, bool sureCrit)
    {
        if (slime == null)
            return;
        Vector2 from = slime.attackPoint != null ? (Vector2)slime.attackPoint.position : (Vector2)slime.transform.position;
        foreach (Transform t in targets)
        {
            if (t == null || !t.gameObject.activeInHierarchy)
                continue;
            Enemy e = t.GetComponentInParent<Enemy>();
            if (e == null || e.CurHp <= 0)
                continue;
            Vector2 to = e.transform.position;
            PlayShotLine(from, to);
            Fx(EffectType.Hit, to);
            DamageEnemy(e, SlimeAttackPower, true, true, (to - from).normalized, TAG_BASIC, sureCrit ? 100f : 0f);
        }
    }

    // 속사 추가 사격 (추가 사격은 다시 추가 사격을 만들지 않음)
    IEnumerator ExtraShot(List<Transform> targets)
    {
        yield return new WaitForSeconds(Slime.COMBO_ATTACK_INTERVAL_MS / 1000f);
        if (slime == null || GameManager.Instance == null || !GameManager.Instance.isPlaying)
            yield break;
        Fire(targets, false);
        RapidExtraShotCount++;
    }

    void OnEnemyDead(EnemyDeadEvent e)
    {
        if (!IsRapidActive || e.enemy == null || e.enemy.CurHp > 0 || slime == null)
            return;
        if (!ReferenceEquals(e.enemy.LastAttacker, slime))
            return;
        if (!nextShotCrit)
            EffectManager.PlayPopText((Vector2)slime.transform.position + Vector2.up * 0.9f, TranslateManager.GetText("PopText_SureCrit"), shotColor);
        nextShotCrit = true;
    }

    // 난사: 슬라임 주변 모든 적에게 총알 (그림 = 슬라임 → 적 선)
    bool CastBarrage()
    {
        float radius = slime.statMgr.AttackRange + BarrageExtraRange;
        Vector2 from = slime.transform.position;
        List<Enemy> targets = EnemiesInRange(from, radius);
        if (targets.Count == 0)
            return false;
        HeroSkillVisual.PlayRing(from, radius, shotColor, 0.3f, 0.06f);
        HeroImpact.Play(HeroImpact.Kind.Burst, from, radius, shotColor); // (2026-12-04) 난사: 쇼크웨이브 + 짧은 흔들림
        float damage = SlimeAttackPower * BarrageDamage;
        foreach (Enemy e in targets)
        {
            Vector2 to = e.transform.position;
            PlayShotLine(from, to);
            Fx(EffectType.Hit, to);
            DamageEnemy(e, damage, true, false, (to - from).normalized, TAG_SKILL2);
            if (e != null && e.CurHp > 0 && Random.value < BarrageStunChance)
                ApplyStatus(e, new StunEffect(BarrageStunTime));
        }
        return true;
    }

    void PlayShotLine(Vector2 from, Vector2 to)
    {
        LineRenderer lr = HeroSkillVisual.CreateLine("GunShot", shotColor, 0.06f);
        lr.positionCount = 2;
        lr.SetPosition(0, from);
        lr.SetPosition(1, to);
        HeroSkillVisual.Run(lr.gameObject, 0.15f, t => HeroSkillVisual.SetAlpha(lr, shotColor, 1f - t));
    }
}
