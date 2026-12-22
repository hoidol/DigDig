using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// (2026-11-28) 총잡이 보안관: 서부 최고의 총잡이. 에너지 = 탄창(금색). 정예 버프 = 치명타 확률 +% (HeroData.csv InitBuffValue·AddBuffValue)
//   기본 공격 = 진동 원거리 단일, (2026-12-04) 탄 없이 즉시 적중 (총구 → 적 선 + Hit, 슬라임 칸 룬 적용: 다중 타겟·연발·적중 효과)
//              슬라임 치명타 확률·배율 높음 = HeroData.csv CritChance·CritPower
//   1단계 "속사" = {0}초 동안 공격 속도 +{1}% + 탄을 쏠 때마다 같은 탄 한 발 더 (연발 간격),
//                  그동안 슬라임이 적을 처치하면(마지막 타격) 다음 탄은 확정 치명타
//   2단계 "난사" = (2026-12-05 시트) 슬라임 공격 범위 + {0} 안의 모든 적에게 슬라임 공격력 50%(barrageHitDamage)로 {1}번 타격 (barrageHitInterval 0.5초 간격,
//                  타격마다 그때 범위 안의 적) + (2026-12-08) 타격마다 {2} 확률로 {3}초 스턴 (엘리트·보스는 스턴 절반). 범위 안에 적이 없으면 발동 안 함
//                  (이전: 한 번에 {1}% 피해)
//   수치 = HeroData.csv Skill1Value(지속 시간, 공속 증가 비율) · Skill2Value(추가 범위, 타격 수, 스턴 확률, 스턴 시간), 표에 없으면 아래 프리팹 값
public class GunslingerHero : HeroSlimeAbility
{
    [Header("스킬 수치 프리팹 (2026-12-10, 3.Prefabs/Hero/Skill)")]
    [Tooltip("(2026-12-10) 1단계: 짜릿한 속사 수치 프리팹 (3.Prefabs/Hero/Skill/Gunslinger)")] public GunslingerRapidSkill rapidSkill;
    [Tooltip("(2026-12-10) 2단계: 난사 수치 프리팹 (3.Prefabs/Hero/Skill/Gunslinger)")] public GunslingerBarrageSkill barrageSkill;

    public float rapidDuration => rapidSkill.rapidDuration; // 수치 = GunslingerRapidSkill 프리팹
    public float rapidAttackSpeed => rapidSkill.rapidAttackSpeed; // 수치 = GunslingerRapidSkill 프리팹

    public float barrageExtraRange => barrageSkill.barrageExtraRange; // 수치 = GunslingerBarrageSkill 프리팹
    public int barrageHitCount => barrageSkill.barrageHitCount; // 수치 = GunslingerBarrageSkill 프리팹
    public float barrageHitDamage => barrageSkill.barrageHitDamage; // 수치 = GunslingerBarrageSkill 프리팹
    public float barrageHitInterval => barrageSkill.barrageHitInterval; // 수치 = GunslingerBarrageSkill 프리팹
    public float barrageStunChance => barrageSkill.barrageStunChance; // 수치 = GunslingerBarrageSkill 프리팹
    public float barrageStunTime => barrageSkill.barrageStunTime; // 수치 = GunslingerBarrageSkill 프리팹
    public Color shotColor = new Color(1f, 0.85f, 0.35f, 0.95f);

    float RapidDuration => SkillValue(0, 0, rapidDuration);
    float RapidAttackSpeed => rapidAttackSpeed; // (2026-12-12) 프리팹 값 (시트 {1}은 탄 피해)
    float RapidShotDamage => SkillValue(0, 1, rapidSkill.rapidShotDamageMul); // (2026-12-12 사용자 시트) 속사 중 탄 1발 = 공격력 × {1}
    float BarrageExtraRange => SkillValue(1, 0, barrageExtraRange);
    int BarrageHitCount => Mathf.Max(1, Mathf.RoundToInt(SkillValue(1, 1, barrageHitCount)));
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
        ? $"{Num(RapidDuration)}초 동안 공속 +{Num(RapidAttackSpeed * 100f)}% + 사격마다 슬라임 공격력 {Num(RapidShotDamage * 100f)}% 탄 2발, 처치하면 다음 사격 확정 치명타"
        : $"공격 범위 +{Num(BarrageExtraRange)} 안의 모든 적에게 슬라임 공격력 {Num(barrageHitDamage * 100f)}%로 {BarrageHitCount}번 타격 + {Num(BarrageStunChance * 100f)}% 확률로 {Num(BarrageStunTime)}초 스턴";

    void OnEnable() => GameEventBus.Subscribe<EnemyDeadEvent>(OnEnemyDead);
    void OnDisable() => GameEventBus.Unsubscribe<EnemyDeadEvent>(OnEnemyDead);

    protected override void OnHeroUnequip()
    {
        EndRapid();
        if (barrageRoutine != null)
            StopCoroutine(barrageRoutine);
        barrageRoutine = null;
    }

    Coroutine barrageRoutine;
    public int LastBarrageHitCount { get; private set; } // 테스트용: 마지막 난사의 총 타격 수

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

    public override bool IsSkillRunning(int idx) => (idx == 0 && IsRapidActive) || (idx == 1 && barrageRoutine != null) || base.IsSkillRunning(idx); // (2026-12-06) 속사·난사 중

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
        int count = 1 + (slime.shotModifier != null ? slime.shotModifier.RollBonusShootCount() : 0);
        List<Transform> targets = GetMultiTargets(count);
        if (targets.Count == 0)
            return true;
        bool sureCrit = IsRapidActive && nextShotCrit;
        if (sureCrit)
            nextShotCrit = false;
        Fire(targets, sureCrit);
        RunRuneBurst(() => Fire(targets, false));
        if (IsRapidActive)
        {
            SoundManager.Play(SFXType.GunslingerSkill1); // (2026-12-21 사용자) 속사 중 사격 소리 = 속사 전용 (기본 공격 소리 대신, PlaysWeaponSound)
            PlayRapidFireFx(targets); // (2026-12-21 사용자) 첫 발(쏘는 타이밍)마다 총구 이펙트
            StartCoroutine(ExtraShot(targets));
        }
        return true;
    }

    // (2026-12-21 사용자) 속사 중엔 무기 기본 소리 대신 GunslingerSkill1
    public override bool PlaysWeaponSound => !IsRapidActive;

    bool Fire(List<Transform> targets, bool sureCrit)
    {
        if (slime == null)
            return false;
        Vector2 from = slime.attackPoint != null ? (Vector2)slime.attackPoint.position : (Vector2)slime.transform.position;
        bool fired = false;
        float damage = IsRapidActive ? SlimeAttackPower * RapidShotDamage : SlimeAttackPower; // (2026-12-12 사용자 시트) 속사 중 탄 피해 = 공격력 × {1}
        foreach (Transform t in targets)
        {
            if (t == null || !t.gameObject.activeInHierarchy)
                continue;
            Enemy e = t.GetComponentInParent<Enemy>();
            if (e == null || e.CurHp <= 0)
                continue;
            Vector2 to = e.transform.position;
            PlayShotLine(from, to, IsRapidActive && rapidSkill != null ? rapidSkill.rapidRayFxPrefab : null); // (2026-12-22 사용자) 속사 중엔 레이 이펙트
            Fx(EffectType.Hit, to);
            DamageEnemy(e, damage, true, true, (to - from).normalized, TAG_BASIC, sureCrit ? 100f : 0f);
            fired = true;
        }
        if (fired && IsRapidActive && rapidSkill != null && rapidSkill.shotWaveStrength > 0f)
            ShockWave.Play(slime.transform.position, rapidSkill.shotWaveRadius, rapidSkill.shotWaveStrength, rapidSkill.shotWaveTime, shotColor); // (2026-12-12 사용자) 속사 사격마다 작은 쇼크웨이브
        return fired;
    }

    // 속사 추가 사격 (추가 사격은 다시 추가 사격을 만들지 않음)
    IEnumerator ExtraShot(List<Transform> targets)
    {
        yield return new WaitForSeconds(Slime.COMBO_ATTACK_INTERVAL_MS / 1000f);
        if (slime == null || GameManager.Instance == null || !GameManager.Instance.isPlaying)
            yield break;
        if (Fire(targets, false))
            SoundManager.Play(SFXType.GunslingerSkill1); // (2026-12-21 사용자) 속사 추가 사격 소리 = 속사 전용 (2026-12-12엔 기본 공격 소리)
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

    // 난사: 슬라임 주변 모든 적에게 총알 BarrageHitCount번 (그림 = 슬라임 → 적 선). 범위 안에 적이 없으면 발동 안 함
    bool CastBarrage()
    {
        float radius = slime.statMgr.AttackRange + BarrageExtraRange;
        if (EnemiesInRange(slime.transform.position, radius).Count == 0)
            return false;
        if (barrageRoutine != null)
            StopCoroutine(barrageRoutine);
        LastBarrageHitCount = 0;
        barrageRoutine = StartCoroutine(BarrageRoutine(BarrageHitCount, BarrageStunChance, BarrageStunTime));
        return true;
    }

    IEnumerator BarrageRoutine(int hits, float stunChance, float stunTime)
    {
        for (int i = 0; i < hits; i++)
        {
            if (i > 0)
                yield return new WaitForSeconds(barrageHitInterval);
            if (slime == null || slime.statMgr == null || GameManager.Instance == null || !GameManager.Instance.isPlaying)
                break;
            float radius = slime.statMgr.AttackRange + BarrageExtraRange;
            Vector2 from = slime.transform.position;
            HeroSkillVisual.PlayRing(from, radius, shotColor, 0.2f, 0.05f);
            SoundManager.Play(SFXType.GunslingerSkill2); // (2026-12-11 사용자) 난사 타격마다 소리
            if (barrageSkill != null && barrageSkill.barrageFireFxPrefab != null) // (2026-12-21 사용자) 난사 타격마다 용사 자리 이펙트
                Destroy(Instantiate(barrageSkill.barrageFireFxPrefab, from, Quaternion.Euler(0f, 0f, Random.Range(0f, 360f))), barrageSkill.barrageFireFxLife); // 타격마다 방향 무작위
            if (i == 0)
                HeroImpact.Play(HeroImpact.Kind.Burst, from, radius, shotColor); // (2026-12-04) 난사: 쇼크웨이브 + 짧은 흔들림 (첫 타격만)
            float damage = SlimeAttackPower * barrageHitDamage;
            foreach (Enemy e in EnemiesInRange(from, radius))
            {
                Vector2 to = e.transform.position;
                PlayShotLine(from, to, barrageSkill != null ? barrageSkill.barrageRayFxPrefab : null); // (2026-12-22 사용자) 난사 레이 이펙트
                Fx(EffectType.Hit, to);
                DamageEnemy(e, damage, true, false, (to - from).normalized, TAG_SKILL2);
                LastBarrageHitCount++;
                if (e != null && e.CurHp > 0 && Random.value < stunChance) // (2026-12-08 사용자) 타격마다 스턴 판정
                    ApplyStatus(e, new StunEffect(stunTime));
            }
        }
        barrageRoutine = null;
    }

    // (2026-12-21 사용자) 속사 총구 이펙트: 총구 자리, 첫 대상 쪽으로 돌림 (프리팹은 오른쪽 기준)
    void PlayRapidFireFx(List<Transform> targets)
    {
        if (rapidSkill == null || rapidSkill.rapidFireFxPrefab == null || slime == null)
            return;
        Vector2 from = slime.attackPoint != null ? (Vector2)slime.attackPoint.position : (Vector2)slime.transform.position;
        Vector2 dir = Vector2.right;
        foreach (Transform t in targets)
            if (t != null) { dir = (Vector2)t.position - from; break; }
        float ang = dir.sqrMagnitude > 0.0001f ? Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg : 0f;
        Destroy(Instantiate(rapidSkill.rapidFireFxPrefab, from, Quaternion.Euler(0f, 0f, ang)), rapidSkill.rapidFireFxLife);
    }

    const float RAY_FX_LIFE = 0.6f;

    void PlayShotLine(Vector2 from, Vector2 to, GameObject rayFx = null)
    {
        if (rayFx != null) // (2026-12-22 사용자) 스킬 레이 = FxBeam 프리팹 (총구 → 적, 길이 맞춤)
        {
            Vector2 d = to - from;
            GameObject go = Instantiate(rayFx, from, Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg));
            FxBeam beam = go.GetComponent<FxBeam>();
            if (beam != null)
                beam.SetLength(d.magnitude);
            Destroy(go, RAY_FX_LIFE);
            return;
        }
        LineRenderer lr = HeroSkillVisual.CreateLine("GunShot", shotColor, 0.06f);
        lr.positionCount = 2;
        lr.SetPosition(0, from);
        lr.SetPosition(1, to);
        HeroSkillVisual.Run(lr.gameObject, 0.15f, t => HeroSkillVisual.SetAlpha(lr, shotColor, 1f - t));
    }
}
