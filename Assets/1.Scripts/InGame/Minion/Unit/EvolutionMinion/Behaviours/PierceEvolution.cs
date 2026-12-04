using UnityEngine;

// 뾰족이 (2026-11-26): 탄이 화면 끝에 닿으면 반사 (항상, (2026-12-03) 횟수 제한 없음 = maxScreenBounce 0, 반사마다 관통 횟수 1 소모 → 다 쓰면 사라짐)
// + 발동 스킬(자동, 쿨타임 skillCooldown): skillBulletCount방향 원형 관통탄 (2026-12-03 맞을 때마다 반경 skillExplodeRadius 폭발 = 공격력 × skillExplodeDamageMul) (첫 방향 = 가장 가까운 적, 적이 없어도 발동 = 위쪽부터)
// 수치 = MinionEvolutionSetting.pierce
public class PierceEvolution : ActiveSkillEvolution
{
    PierceEvolutionConfig Cfg => Config<PierceEvolutionConfig>();
    protected override float Cooldown => Cfg != null ? Cfg.skillCooldown : 10f;
    protected override float Duration => 0.2f; // 즉시 발사 (버튼이 잠깐 잠기는 시간)
    protected override Color SkillColor => new Color(0.75f, 0.95f, 1f); // 흰 하늘색

    public override void OnBulletFired(AllyBulletObject bullet)
    {
        PierceEvolutionConfig cfg = Cfg;
        if (cfg == null)
            return;
        bullet.screenBounceLeft = cfg.maxScreenBounce > 0 ? cfg.maxScreenBounce : int.MaxValue; // 0 = 제한 없음
        bullet.screenBounceConsumesPierce = cfg.bounceConsumesPierce;
        if (firingSkill && cfg.skillExplodeDamageMul > 0f) // (2026-12-03) 스킬 관통탄 = 맞을 때마다 폭발
            bullet.AddBehavior(new EvolutionSplashOnHit(minion, cfg.skillExplodeDamageMul, cfg.skillExplodeRadius, new Color(1f, 0.6f, 0.3f)));
    }

    bool firingSkill;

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
