using System.Collections.Generic;
using UnityEngine;

// 눈송이 (2026-11-30) 발동 스킬(쿨타임이 차면 자동): 큰 눈(HailStone) hailCount개가 적 경로 도착 지점 → 출발 지점으로 거꾸로 굴러감 (주 경로, ReverseRoute)
// 닿은 적 = 공격력 × hailDamageMul 피해 + iceChance 확률 빙결(눈송이 감속률, 1 = 100%) + stunChance 확률 스턴. (2026-12-08 사용자) 같은 적도 rehitInterval(0.5)초마다 다시 때림 (이전: 한 번만)
// (2026-12-03 사용자) 부딪힌 수 제한 없이 출발 지점에 닿으면 사라짐 (maxHits > 0이면 그 수에서 사라짐). 눈이 모두 사라질 때까지 발동 중 = 쿨타임 안 참. 경로가 없으면 발동 안 함
// 수치 = MinionEvolutionSetting.ice (눈 프리팹 = ice.hailPrefab, 빙석 미니언 눈 재사용). 눈이 여럿이면 hailSpacing 간격으로 뒤따라 나옴
// (이전 2026-11-26: hailDuration초 동안 내 칸 묶음 주변 경로를 돎)
public class IceEvolution : ActiveSkillEvolution
{
    IceEvolutionConfig Cfg => Config<IceEvolutionConfig>();
    protected override float Cooldown => Cfg != null ? Cfg.cooldown : 10f;
    protected override float Duration => runDuration;

    class ActiveHail
    {
        public HailStone stone;
        public float travel; // 도착 지점부터 거꾸로 간 거리 (0 미만 = 아직 안 나옴)
        public int hits;
        public bool done;
        public FxEffect trail; // (2026-12-22) 굴러가는 동안 따라다니는 이펙트 (YetiTrail)
    }
    readonly List<ActiveHail> hails = new List<ActiveHail>();
    readonly List<HailStone> pool = new List<HailStone>();
    ReverseRoute route;
    float runDuration = 1f;
    protected override Color SkillColor => new Color(0.6f, 0.9f, 1f); // 하늘색

    protected override bool IsRunFinished => hails.TrueForAll(h => h.done);

    protected override bool TryStart()
    {
        IceEvolutionConfig cfg = Cfg;
        route = ReverseRoute.FromMainRoute();
        if (cfg == null || cfg.hailPrefab == null || route == null || cfg.hailSpeed <= 0f)
            return false;
        ClearHails();
        int count = Mathf.Max(1, cfg.hailCount);
        for (int i = 0; i < count; i++)
            hails.Add(new ActiveHail { stone = GetStone(cfg), travel = -cfg.hailSpacing * i });
        // 안전 시간 = 마지막 눈이 출발 지점까지 가는 시간 (그 전에 다 사라지면 IsRunFinished)
        runDuration = (route.Length + cfg.hailSpacing * (count - 1)) / cfg.hailSpeed + 0.5f;
        if (Has(EffectType.YetiSpawn)) // (2026-12-22 사용자) 눈덩이가 나타나는 자리
            EffectManager.Instance.Play(EffectType.YetiSpawn, route.GetPoint(0f));
        else
            HeroSkillVisual.PlayRing(route.GetPoint(0f), 0.6f, SkillColor, 0.4f, 0.08f); // 눈이 나타나는 자리
        ShowCasterAura(cfg);
        return true;
    }

    static bool Has(EffectType t) => EffectManager.Instance != null && EffectManager.Instance.HasEffect(t);

    // (2026-12-22 사용자) 발동 = 빅예티 전용 이펙트 (없으면 공용 원 두 개)
    protected override void PlayCastEffect()
    {
        if (Has(EffectType.YetiCast))
            EffectManager.Instance.Play(EffectType.YetiCast, minion.transform.position);
        else
            base.PlayCastEffect();
    }

    void StopTrail(ActiveHail h)
    {
        if (h.trail != null && h.stone != null && h.trail.FollowTarget == h.stone.transform)
            h.trail.StopFollow();
        h.trail = null;
    }

    // (2026-12-22 사용자) 눈덩이를 휘감은 이펙트를 스킬 쓰는 동안 빅예티에게도 (눈이 모두 사라지면 꺼짐)
    GameObject casterAura;
    void ShowCasterAura(IceEvolutionConfig cfg)
    {
        HideCasterAura();
        if (cfg.casterAuraScale <= 0f || minion == null)
            return;
        ParticleSystem src = cfg.hailPrefab.GetComponentInChildren<ParticleSystem>(true);
        if (src == null)
            return;
        casterAura = Instantiate(src.gameObject, minion.transform);
        casterAura.name = "YetiAura";
        casterAura.transform.localPosition = new Vector3(0f, cfg.casterAuraOffsetY, 0f);
        casterAura.transform.localRotation = Quaternion.identity;
        Vector3 want = Vector3.Scale(cfg.hailPrefab.transform.localScale, src.transform.localScale) * cfg.casterAuraScale;
        Vector3 parent = minion.transform.lossyScale;
        casterAura.transform.localScale = new Vector3(want.x / Mathf.Max(0.001f, Mathf.Abs(parent.x)), want.y / Mathf.Max(0.001f, Mathf.Abs(parent.y)), 1f);
        casterAura.SetActive(true);
        foreach (ParticleSystem ps in casterAura.GetComponentsInChildren<ParticleSystem>(true))
        {
            var main = ps.main;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        }
        casterAura.GetComponent<ParticleSystem>().Play(true);
    }

    void HideCasterAura()
    {
        if (casterAura == null)
            return;
        foreach (ParticleSystem ps in casterAura.GetComponentsInChildren<ParticleSystem>())
            ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        Destroy(casterAura, 1f);
        casterAura = null;
    }

    HailStone GetStone(IceEvolutionConfig cfg)
    {
        HailStone stone = pool.Find(s => s != null && !s.gameObject.activeSelf && !hails.Exists(h => h.stone == s));
        if (stone == null)
        {
            stone = Instantiate(cfg.hailPrefab, transform);
            pool.Add(stone);
        }
        stone.Init(minion, Mathf.Max(0.05f, cfg.rehitInterval)); // 같은 적 다시 때리는 간격
        stone.iceChance = cfg.iceChance * 100f;
        stone.iceDuration = cfg.iceDuration;
        stone.iceSlowRate = minion is IceMinion ice ? ice.iceSlowRate : ChillEffect.DEFAULT_SLOW_RATE;
        stone.stunChance = cfg.stunChance;
        stone.stunDuration = cfg.stunDuration;
        stone.stunWithIce = cfg.stunWithIce;
        stone.onHit = OnStoneHit;
        stone.gameObject.SetActive(false); // 나올 차례가 되면 켬
        return stone;
    }

    void OnStoneHit(HailStone stone, IHittable hit)
    {
        IceEvolutionConfig cfg = Cfg;
        ActiveHail h = hails.Find(x => x.stone == stone);
        if (h == null || h.done || cfg == null)
            return;
        h.hits++;
        if (cfg.maxHits > 0 && h.hits >= cfg.maxHits) // 0 = 제한 없음 (출발 지점까지)
            Finish(h);
    }

    void Finish(ActiveHail h)
    {
        h.done = true;
        if (h.stone != null)
        {
            if (h.stone.gameObject.activeSelf && EffectManager.Instance != null)
                EffectManager.Instance.Play(Has(EffectType.YetiBreak) ? EffectType.YetiBreak : EffectType.Hit, h.stone.transform.position); // (2026-12-22) 부서짐
            StopTrail(h);
            h.stone.gameObject.SetActive(false);
        }
    }

    protected override void RunTick(float dt)
    {
        IceEvolutionConfig cfg = Cfg;
        if (cfg == null || route == null)
            return;
        bool dragging = minion.IsBeingDragged;
        bool playing = GameManager.Instance == null || GameManager.Instance.isPlaying;
        float step = !dragging && playing ? cfg.hailSpeed * dt : 0f;
        foreach (ActiveHail h in hails)
        {
            if (h.done || h.stone == null)
                continue;
            h.travel += step;
            if (h.travel >= route.Length)
            {
                Finish(h); // 출발 지점 도착
                continue;
            }
            bool show = !dragging && h.travel >= 0f;
            if (h.stone.gameObject.activeSelf != show)
                h.stone.gameObject.SetActive(show);
            if (!show)
            {
                StopTrail(h);
                continue;
            }
            if (step > 0f)
                h.stone.Spin(RotationDirection.Clockwise, dt);
            h.stone.damage = minion.AttackPower * cfg.hailDamageMul;
            h.stone.transform.position = route.GetPoint(h.travel);
            if (h.trail == null && Has(EffectType.YetiTrail) && EffectManager.Instance.GetEffect(EffectType.YetiTrail) is FxEffect trail)
            {
                h.trail = trail; // (2026-12-22 사용자) 굴러가는 동안 따라다님
                trail.PlayFollow(h.stone.transform, 0f);
            }
        }
    }

    protected override void End()
    {
        ClearHails();
        HideCasterAura();
    }

    void ClearHails()
    {
        foreach (ActiveHail h in hails)
            if (h.stone != null)
            {
                StopTrail(h);
                h.stone.onHit = null;
                h.stone.gameObject.SetActive(false);
            }
        hails.Clear();
    }
}
