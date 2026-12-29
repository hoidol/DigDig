using System.Collections.Generic;
using UnityEngine;

// (2026-11-23) 네크로멘서: 정예병 칸 미니언 치명타 +5%. 에너지 = 어둠
// (2026-11-25) 개편
//   기본 공격 = 카오스 폭발탄 (HeroSplashProjectile): 타겟에게 날아가 폭발, 반경 splashRadius 안 적 전부 슬라임 공격력 × splashDamageMul (치명타·룬 적용)
//   1단계 "망령 소환" = ghostDuration초 동안 적 경로를 거꾸로 도는 망령(HeroGhost), 닿은 적에게 슬라임 공격력 × ghostDamageMul (같은 적 hitInterval초마다)
//   (2026-11-26) 개편: 피해 2배(200%/강화 400%) + 닿은 적 ghostSlowTime초 이동속도 ghostSlowRate 둔화 (FixedSlowEffect, 중첩 없음)
//   (2026-12-05 시트) 망령 둔화 50% → 30% (ghostSlowMul 0.7) → (2026-12-11 시트) 40% (0.6)
//   2단계 "저주" = (2026-12-02) 슬라임 공격 범위 안의 적 curseDuration초 동안 받는 피해 +curseDamageBonus(CurseEffect) + curseStun초 스턴
//                  (2026-12-05 시트) 엘리트·보스는 스턴 시간 절반 (이전: 그대로)
public class NecromancerHero : HeroSlimeAbility
{
    [Header("스킬 수치 프리팹 (2026-12-10, 3.Prefabs/Hero/Skill)")]
    [Tooltip("(2026-12-10) 1단계: 망령 소환 수치 프리팹 (3.Prefabs/Hero/Skill/Necromancer)")] public NecromancerGhostSkill ghostSkill;
    [Tooltip("(2026-12-10) 2단계: 저주 수치 프리팹 (3.Prefabs/Hero/Skill/Necromancer)")] public NecromancerCurseSkill curseSkill;

    [Header("기본 공격: 카오스 폭발탄 (스플래쉬)")]
    public float splashDamageMul = 1f;
    public float splashRadius = 1.5f;
    public int splashMaxHits = 4; // (2026-12-08 시트 Attack) 폭발 최대 4기 (폭발 중심에 가까운 적부터)
    public float splashSpeed = 8f;
    [Tooltip("최대 날아가는 거리 = 슬라임 공격 범위 + 이 값")]
    public float splashExtraDistance = 1f;
    public Color splashColor = new Color(0.75f, 0.45f, 1f, 0.95f);
    [Tooltip("(2026-12-11) 폭발탄 프리팹 (3.Prefabs/Hero/Projectile/Necromancer_Splash). 비우면 예전처럼 코드로 보라 고리를 그림")]
    public HeroSplashProjectile splashPrefab;
    [Tooltip("(2026-12-19 사용자) 폭발 이펙트 프리팹 (반경 1 기준, 폭발 반경만큼 키움). 고르기 = Tools/Hero/Use Necromancer Splash/N (후보 3.Prefabs/Effect/NecroSplash). 비우면 SmallExplosion")]
    public GameObject splashHitPrefab;
    const float SPLASH_HIT_FX_LIFE = 1.5f;
    const float CURSE_FX_LIFE = 2.5f;

    public HeroGhost ghostPrefab => ghostSkill.ghostPrefab; // 수치 = NecromancerGhostSkill 프리팹
    public float ghostDuration => ghostSkill.ghostDuration; // 수치 = NecromancerGhostSkill 프리팹
    public float ghostDamageMul => ghostSkill.ghostDamageMul; // 수치 = NecromancerGhostSkill 프리팹
    public float ghostSlowTime => ghostSkill.ghostSlowTime; // 수치 = NecromancerGhostSkill 프리팹
    public float ghostSlowMul => ghostSkill.ghostSlowMul; // 수치 = NecromancerGhostSkill 프리팹
    public float ghostSpeed => ghostSkill.ghostSpeed; // 수치 = NecromancerGhostSkill 프리팹
    public float ghostRadius => ghostSkill.ghostRadius; // 수치 = NecromancerGhostSkill 프리팹
    public float hitInterval => ghostSkill.hitInterval; // 수치 = NecromancerGhostSkill 프리팹

    public float curseDuration => curseSkill.curseDuration; // 수치 = NecromancerCurseSkill 프리팹
    public float curseDamageBonus => curseSkill.curseDamageBonus; // 수치 = NecromancerCurseSkill 프리팹
    public float curseStun => curseSkill.curseStun; // 수치 = NecromancerCurseSkill 프리팹

    protected override string GetAttackFormText() => string.Format(TranslateManager.GetText("HeroForm.Necromancer"), Num(splashRadius), splashMaxHits);

    // (2026-11-25) 수치 = HeroData.csv (Skill1Value: 지속 시간, 피해, 둔화 시간(2026-11-26) / Skill2Value: 지속 시간, 받는 피해 증가 비율, 스턴), 스킬 강화 카드 = 강화 값
    float GhostDuration => SkillValue(0, 0, ghostDuration);
    float GhostDamage => SkillValue(0, 1, ghostDamageMul);
    float GhostSlowTime => SkillValue(0, 2, ghostSlowTime);
    float GhostSlowRate => ghostSlowMul; // 프리팹 값
    float CurseDuration => SkillValue(1, 0, curseDuration);
    float CurseDamageBonus => SkillValue(1, 1, curseDamageBonus);
    float CurseStun => SkillValue(1, 2, curseStun);

    protected override string GetSkillText(int idx) => idx == 0
        ? $"적 경로 끝에서 망령이 나와 경로를 거슬러 오르며({Num(GhostDuration)}초) 닿은 적에게 슬라임 공격력 {Num(GhostDamage * 100f)}% 피해 + {Num(GhostSlowTime)}초간 이동속도 {Num((1f - GhostSlowRate) * 100f)}% 감소"
        : $"공격 범위의 {Num(curseSkill.curseRangeMul)}배 안의 모든 적에게 {Num(CurseDuration)}초간 받는 피해 +{Num(CurseDamageBonus * 100f)}% + {Num(CurseStun)}초 스턴 (엘리트·보스는 스턴 절반)";

    // (2026-11-25) 기본 공격 = 카오스 폭발탄 (탄 취급: 슬라임 칸 룬 전부 적용 — 다중 타겟 = 서로 다른 적에게 한 발씩, 연발 = 다시 발사, 적중 효과는 폭발에 맞은 적마다)
    public override bool TryAttack(Vector2 dir)
    {
        if (slime == null || slime.statMgr == null)
            return false;
        List<Vector2> dirs = GetMultiTargetDirs(dir);
        List<Transform> targets = GetMultiTargets(dirs.Count);
        Fire(dirs, targets);
        RunRuneBurst(() => Fire(dirs, targets));
        return true;
    }

    void Fire(List<Vector2> dirs, List<Transform> targets)
    {
        float distance = slime.statMgr.AttackRange + splashExtraDistance;
        Vector2 from = slime.attackPoint != null ? (Vector2)slime.attackPoint.position : (Vector2)slime.transform.position;
        for (int i = 0; i < dirs.Count; i++)
            HeroSplashProjectile.Spawn(this, splashPrefab, from, i < targets.Count ? targets[i] : null, dirs[i], splashSpeed, distance, splashRadius, splashColor);
    }

    // 폭발 (HeroSplashProjectile): 반경 안 적 전부
    // attackId = 쏠 때의 기본 공격 번호 (Weapon.CurrentAttackId, 일곱 번째 일격)
    public void SplashExplode(Vector2 pos, float radius, Vector2 dir, int attackId = 0)
    {
        PlaySplashHitFx(pos, radius); // (2026-12-19 사용자) 얇은 선 원(PlayRing) 뺌 → EffectMaker에서 고른 폭발 이펙트
        attackIdOverride = attackId;
        try
        {
            foreach (Enemy e in LimitClosest(EnemiesInRange(pos, radius), pos, splashMaxHits))
                DamageEnemy(e, SlimeAttackPower * splashDamageMul, true, true, dir);
        }
        finally { attackIdOverride = 0; }
    }

    void PlaySplashHitFx(Vector2 pos, float radius)
    {
        if (splashHitPrefab == null)
        {
            Fx(EffectType.SmallExplosion, pos);
            return;
        }
        GameObject go = Instantiate(splashHitPrefab, pos, Quaternion.identity);
        go.transform.localScale = splashHitPrefab.transform.localScale * radius;
        Destroy(go, SPLASH_HIT_FX_LIFE);
    }

    // (2026-12-13 사용자) 망령은 남아 있어도 쿨타임만 끝나면 또 소환 → 발동 중 잠금 없음 (예전: 망령이 도는 동안 GhostDuration)
    protected override float GetSkillRunTime(int idx) => 0f;

    protected override bool CastSkill(int idx)
    {
        if (AliveEnemies().Count == 0)
            return false;
        if (idx == 0)
        {
            // (2026-12-15 사용자) 망령 = 적 경로 끝(주 경로 마지막 지점)에서 나와 경로를 거꾸로 거슬러 오름. 필드에 적이 있으면 발동 (사거리 무관)
            //   (이전 2026-12-13: 공격 범위 안에서 가장 먼저 태어난 적에게 다가간 뒤 거슬러 오름, 범위에 적이 없으면 발동 안 함)
            Transform[] route = EnemyFieldController.Instance != null ? EnemyFieldController.Instance.MainRoute : null;
            HeroGhost ghost = HeroGhost.Spawn(slime, this, route, GhostDuration, ghostSpeed, ghostRadius, hitInterval, ghostPrefab);
            if (ghost == null)
                return false;
            Fx(EffectType.Stigma, ghost.transform.position);
            if (!SoundManager.IsLoop(SFXType.NecromancerSkill1)) // 루프면 HeroGhost가 도는 동안 켬
                SoundManager.Play(SFXType.NecromancerSkill1); // (2026-12-11 사용자) 망령 소환 소리
            return true;
        }
        // (2026-12-02) 저주 = 슬라임 공격 범위 안의 적만 (이전: 필드 전체), 범위에 적이 없으면 발동 안 함
        // (2026-12-29 시트) 공격 범위 × curseRangeMul(1.5)
        Vector2 center = slime.transform.position;
        float range = slime.statMgr.AttackRange * curseSkill.curseRangeMul * SkillRangeMul; // (2026-12-19) 각인 범위
        List<Enemy> targets = EnemiesInRange(center, range);
        if (targets.Count == 0)
            return false;
        if (curseSkill.castFxPrefab != null)
        {
            // (2026-12-22 사용자) 검은 보라 해골 마법진 (반경 castFxDesignRadius 기준 → 저주 범위만큼)
            GameObject cast = Instantiate(curseSkill.castFxPrefab, center, Quaternion.identity);
            cast.transform.localScale = curseSkill.castFxPrefab.transform.localScale * (range / Mathf.Max(0.01f, curseSkill.castFxDesignRadius));
            Destroy(cast, CURSE_FX_LIFE);
        }
        else
            HeroSkillVisual.PlayRing(center, range, splashColor, 0.35f);
        HeroImpact.Play(HeroImpact.Kind.Burst, center, range, splashColor); // (2026-12-04) 저주가 퍼지는 쇼크웨이브 + 짧은 흔들림
        SoundManager.Play(SFXType.NecromancerSkill2); // (2026-12-11 사용자) 저주 거는 소리
        foreach (Enemy e in targets)
        {
            ApplyStatus(e, new CurseEffect(CurseDuration, CurseDamageBonus));
            if (curseSkill.curseMarkFxPrefab != null)
                Destroy(Instantiate(curseSkill.curseMarkFxPrefab, Enemy.GetHitPosition(e), Quaternion.identity), CURSE_FX_LIFE);
            else
                Fx(EffectType.Stigma, e.transform.position);
            ApplyStatus(e, new StunEffect(CurseStun)); // (2026-12-05) 엘리트·보스 절반 (StunEffect 기본)
        }
        return true;
    }

    // 망령 한 번 타격 (HeroGhost에서 호출)
    public void GhostHit(Enemy enemy)
    {
        DamageEnemy(enemy, SlimeAttackPower * GhostDamage, false, false, default, TAG_SKILL1);
        if (GhostSlowTime > 0f)
            ApplyStatus(enemy, new FixedSlowEffect(GhostSlowTime, GhostSlowRate));
        Fx(EffectType.Hit, enemy.transform.position);
    }
}
