using UnityEngine;

// 뾰족이 (2026-11-26): 탄이 화면 끝에 닿으면 반사 (항상, (2026-12-03) 횟수 제한 없음 = maxScreenBounce 0, 반사마다 관통 횟수 1 소모 → 다 쓰면 사라짐)
// + 발동 스킬(자동, 쿨타임 skillCooldown): skillBulletCount방향 원형 관통탄 ((2026-12-08 사용자) 맞은 적 출혈 = skillBleedDuration초 동안 0.5초마다 공격력 × skillBleedDamageMul, 이전: 폭발) (첫 방향 = 가장 가까운 적, 적이 없어도 발동 = 위쪽부터)
// 수치 = MinionEvolutionSetting.pierce
public class PierceEvolution : ActiveSkillEvolution
{
    PierceEvolutionConfig Cfg => Config<PierceEvolutionConfig>();
    protected override float Cooldown => Cfg != null ? Cfg.skillCooldown : 10f;
    protected override float Duration => 0.2f; // 즉시 발사 (버튼이 잠깐 잠기는 시간)
    protected override Color SkillColor => new Color(0.75f, 0.95f, 1f); // 흰 하늘색
    public static readonly Color FX_COLOR = new Color(0.75f, 0.95f, 1f, 1f);
    public const float SCREEN_BOUNCE_FX_SCALE = 0.5f; // (2026-12-09 사용자) 화면 끝 반사 = 파동형 공용 하늘색 0.5 (AllyBulletObject.TryScreenBounce)
    public const float CAST_FX_SCALE = 2.5f;          // (2026-12-09 사용자) 스킬 발동 = 4갈래 별빛(RayCritFlare) 하늘색 2.5배, 미니언 몸통에서

    protected override void PlayCastEffect()
    {
        if (EffectManager.Instance == null || minion == null)
            return;
        if (EffectManager.Instance.HasEffect(EffectType.LanceCast)) // (2026-12-22 사용자) 랜스 전용
            EffectManager.Instance.Play(EffectType.LanceCast, minion.BodyCenter);
        else
            EffectManager.Instance.Play(EffectType.RayCritFlare, minion.BodyCenter, CAST_FX_SCALE, FX_COLOR);
    }

    public override void OnBulletFired(AllyBulletObject bullet)
    {
        PierceEvolutionConfig cfg = Cfg;
        if (cfg == null)
            return;
        bullet.screenBounceLeft = cfg.maxScreenBounce > 0 ? cfg.maxScreenBounce : int.MaxValue; // 0 = 제한 없음
        bullet.screenBounceConsumesPierce = cfg.bounceConsumesPierce;
        if (firingSkill && cfg.skillBleedDamageMul > 0f) // (2026-12-08 사용자) 스킬 관통탄 = 맞은 적 출혈
            bullet.AddBehavior(new BleedOnHit(minion, cfg.skillBleedDuration, minion.AttackPower * cfg.skillBleedDamageMul));
    }

    bool firingSkill;

    // 맞은 적마다 출혈 (BleedEffect: 1초마다(초당) tickDamage, 방어 무시, 최대 3중첩)
    class BleedOnHit : IBulletBehavior
    {
        readonly Minion owner;
        readonly float duration, tickDamage;
        public BleedOnHit(Minion owner, float duration, float tickDamage) { this.owner = owner; this.duration = duration; this.tickDamage = Mathf.Max(1f, Mathf.Ceil(tickDamage)); }
        public int ApplyOrder => 0;
        public bool OnHit(BulletObject bullet, IHittable hit, RaycastHit2D hit2D, Vector2 shootDir)
        {
            if (hit != null)
            {
                ApplyStatus(hit, new BleedEffect(duration, tickDamage, owner));
                if (EffectManager.Instance != null && EffectManager.Instance.HasEffect(EffectType.LanceBleedHit)) // (2026-12-22 사용자) 스킬 관통탄 = 출혈 베임
                    EffectManager.Instance.PlayDir(EffectType.LanceBleedHit, hit is Enemy e ? (Vector2)Enemy.GetHitPosition(e) : (Vector2)hit.Transform.position, shootDir);
            }
            return true;
        }
    }

    protected override bool TryStart()
    {
        PierceEvolutionConfig cfg = Cfg;
        if (cfg == null)
            return false;
        Transform target = minion.FindClosestTargetInRange();
        int count = Mathf.Max(1, cfg.skillBulletCount);
        firingSkill = true;
        try
        {
            if (target != null)
                minion.FireCircleAt(target, count);
            else
                minion.FireCircle(90f, count); // 적이 없으면 위쪽부터
        }
        finally { firingSkill = false; }
        return true;
    }
}
