using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

// 불똥이(부리) → 마그미 (2026-11-26): 탄이 맞은 자리에 마그마 스플래시 — 주변 적 피해(공격력 × splashDamageMul) + 화상, 맞은 적·스플래시 적마다 확률 스턴
// (2026-12-08 사용자) + 발동 스킬(자동, 쿨타임 = 시트 EvolutionCooltime 20초): (2026-12-17 사용자) 미니언 타겟이 있는 경로 지점(타겟 없으면 미니언과 가장 가까운 경로) 위에 roadDuration초 동안 마그마 길
//   (옛 지옥 미니언 InfernoMinion의 지옥불처럼) 길 = 경로를 따라 roadLength, 판정 폭 roadWidth → roadTickInterval(1, 2026-12-10 이전 0.5)초마다 길 위 적 전부 공격력 × roadDamageMul(10%)
//   그림·범위 (2026-12-08 사용자) = InGame 씬에 놓은 Hellfire(sceneTemplate)를 길 가운데에 복사, 길이 가로면 Hor·세로면 Ver(BoxCollider2D = 피해 범위)만 켬
//   (씬에 없으면 roadFirePrefab + 길 폭 판정) + 화염술사 불길 이펙트(FireMage zoneEffectPrefab)를 범위 긴 쪽을 따라 늘어놓음.
//   진화하면 기본 스킬(주변 화상)은 안 씀(FlameMinion)
// 수치 = MinionEvolutionSetting.flame
public class FlameEvolution : ActiveSkillEvolution
{
    FlameEvolutionConfig Cfg => Config<FlameEvolutionConfig>();
    static readonly Color MAGMA_COLOR = new Color(1f, 0.45f, 0.15f);

    protected override float Cooldown => Cfg != null ? Cfg.cooldown : 20f;
    protected override float Duration => Cfg != null ? Cfg.roadDuration : 8f;
    protected override bool UseSkillAura => true; // (2026-12-28 사용자) 발동 중 표시가 따로 없음 → 잔잔한 오로라
    protected override Color SkillColor => MAGMA_COLOR;
    const float SPLASH_FX_SCALE = 0.5f;
    const float SLAG_SPLASH_DESIGN_RADIUS = 1.1f; // SlagSplash 이펙트 크기 1 = 이 반경
    const float SLAG_ROAD_DESIGN_LENGTH = 3f;     // SlagRoad 이펙트 크기 1 = 이 길이

    // (2026-12-22 사용자) 발동 = 슬래그 전용 이펙트 (없으면 공용 원 두 개)
    protected override void PlayCastEffect()
    {
        if (EffectManager.Instance != null && EffectManager.Instance.HasEffect(EffectType.SlagCast))
            EffectManager.Instance.Play(EffectType.SlagCast, minion.transform.position);
        else
            base.PlayCastEffect();
    }

    readonly List<Vector2> road = new List<Vector2>();
    readonly List<GameObject> zoneFxs = new List<GameObject>();
    GameObject hellfire;
    BoxCollider2D hellfireBox; // 씬 Hellfire의 Hor/Ver 범위 (없으면 길 폭 판정)
    float tickTimer, roadTotal;

    public IReadOnlyList<Vector2> RoadPoints => road; // 테스트용

    public override void OnBulletFired(AllyBulletObject bullet)
    {
        bullet.AddBehavior(new MagmaSplash(this));
    }

    // ---------- 발동 스킬: 마그마 길 ----------
    protected override bool TryStart()
    {
        if (!SnapEvolution.BuildVine(SnapEvolution.SkillAnchor(minion), Cfg != null ? Cfg.roadLength : 3f, road)) // (2026-12-17 사용자) 타겟이 있는 경로 기준
            return false; // 경로가 없으면 찬 채로 대기
        CreateVisual();
        tickTimer = 0f;
        Tick();
        return true;
    }

    protected override void RunTick(float dt)
    {
        tickTimer -= dt;
        if (tickTimer <= 0f)
            Tick();
    }

    protected override void End()
    {
        float fade = Cfg != null ? Cfg.fadeOutTime : 0.8f;
        if (hellfire != null)
            Destroy(hellfire);
        hellfire = null;
        hellfireBox = null;
        // 화염 이펙트: 방출을 멈추고 남은 불꽃이 사라진 뒤 삭제 (HeroFireZone과 같은 방식)
        foreach (GameObject fx in zoneFxs)
        {
            if (fx == null)
                continue;
            foreach (var ps in fx.GetComponentsInChildren<ParticleSystem>())
                ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            foreach (var sr in fx.GetComponentsInChildren<SpriteRenderer>())
                sr.enabled = false;
            Destroy(fx, fade);
        }
        zoneFxs.Clear();
        road.Clear();
        roadTotal = 0f;
    }

    protected override void OnDestroy() { base.OnDestroy(); End(); } // (2026-12-11) base = 진화 스킬 루프 소리 끔

    void Tick()
    {
        FlameEvolutionConfig cfg = Cfg;
        tickTimer = cfg != null ? Mathf.Max(0.05f, cfg.roadTickInterval) : 1f;
        if (cfg == null || minion == null || road.Count < 2 || EnemyFieldController.Instance == null)
            return;
        float half = cfg.roadWidth * 0.5f;
        float damage = minion.AttackPower * cfg.roadDamageMul;
        foreach (Enemy e in EnemyFieldController.Instance.GetTargetEnemies())
        {
            if (e == null || e.CurHp <= 0)
                continue;
            if (hellfireBox != null ? !InBox(e) : SnapEvolution.DistanceToPolyline(e.transform.position, road) > half)
                continue;
            DealDamage(minion, e, damage, AttackType.Magic);
        }
    }

    // (2026-12-08 사용자) 그림 = 지옥불 Hellfire 프리팹 그대로 하나 + 화염술사 불길 이펙트를 길을 따라
    void CreateVisual()
    {
        FlameEvolutionConfig cfg = Cfg;
        roadTotal = 0f;
        for (int i = 0; i + 1 < road.Count; i++)
            roadTotal += Vector2.Distance(road[i], road[i + 1]);
        if (cfg == null)
            return;

        // (2026-12-08 사용자) 그림·범위 = InGame 씬에 놓은 Hellfire(템플릿) 복사, 길 방향으로 Hor/Ver 중 하나만 켬
        GetPointOnRoad(roadTotal * 0.5f, out Vector2 center, out Vector2 dir);
        bool vertical = Mathf.Abs(dir.y) > Mathf.Abs(dir.x);
        Hellfire template = Hellfire.SceneTemplate;
        GameObject source = template != null ? template.gameObject : cfg.roadFirePrefab;
        if (source != null)
        {
            hellfire = Instantiate(source, center, Quaternion.identity);
            if (hellfire.TryGetComponent(out Hellfire hf))
            {
                hf.sceneTemplate = false;
                if (!hf.UseAxis(vertical, out hellfireBox)) // Hor/Ver가 없는 예전 프리팹만 세로면 90° 돌림 (Hor/Ver가 있으면 그 그림 그대로)
                    hellfire.transform.rotation = Quaternion.Euler(0, 0, vertical ? 90f : 0f);
            }
            hellfire.SetActive(true);
        }

        // (2026-12-22 사용자) 길이 생기는 순간 분출 (길 방향, 길이에 맞춰 크기)
        if (EffectManager.Instance != null)
        {
            float burstLen = hellfireBox != null ? (vertical ? hellfireBox.bounds.size.y : hellfireBox.bounds.size.x) : roadTotal;
            Vector2 burstAt = hellfireBox != null ? (Vector2)hellfireBox.bounds.center : center;
            EffectManager.Instance.PlayDir(EffectType.SlagRoad, burstAt, vertical ? Vector2.up : Vector2.right, Mathf.Max(0.3f, burstLen / SLAG_ROAD_DESIGN_LENGTH));
        }

        if (cfg.roadZoneEffectPrefab != null && roadTotal > 0f)
        {
            float len = hellfireBox != null ? (vertical ? hellfireBox.bounds.size.y : hellfireBox.bounds.size.x) : roadTotal;
            int count = Mathf.Max(1, Mathf.RoundToInt(len / Mathf.Max(0.2f, cfg.roadZoneSpacing)) + 1);
            for (int n = 0; n < count; n++)
            {
                float at = count == 1 ? roadTotal * 0.5f : roadTotal * n / (count - 1);
                GetPointOnRoad(at, out Vector2 pos, out _);
                if (hellfireBox != null) // 범위 상자의 긴 쪽을 따라
                {
                    Bounds bb = hellfireBox.bounds;
                    float t = count == 1 ? 0.5f : (float)n / (count - 1);
                    pos = vertical ? new Vector2(bb.center.x, Mathf.Lerp(bb.min.y, bb.max.y, t)) : new Vector2(Mathf.Lerp(bb.min.x, bb.max.x, t), bb.center.y);
                }
                GameObject fx = Instantiate(cfg.roadZoneEffectPrefab, pos, Quaternion.identity);
                fx.transform.localScale = cfg.roadZoneEffectPrefab.transform.localScale * cfg.roadZoneScale;
                zoneFxs.Add(fx);
            }
        }
    }

    // 적 몸통(충돌 범위)이 범위 상자와 겹치면 true
    bool InBox(Enemy e)
    {
        Vector2 p = e.transform.position;
        if (hellfireBox.OverlapPoint(p))
            return true;
        Vector2 c = hellfireBox.ClosestPoint(p);
        return (e.ClosestBodyPoint(c) - c).sqrMagnitude < 0.0001f;
    }

    void GetPointOnRoad(float distance, out Vector2 pos, out Vector2 dir)
    {
        pos = road[0];
        dir = road.Count > 1 ? (road[1] - road[0]).normalized : Vector2.right;
        float along = 0f;
        for (int i = 0; i + 1 < road.Count; i++)
        {
            Vector2 a = road[i], b = road[i + 1];
            float len = Vector2.Distance(a, b);
            if (len <= 0f)
                continue;
            dir = (b - a) / len;
            if (along + len >= distance)
            {
                pos = Vector2.Lerp(a, b, (distance - along) / len);
                return;
            }
            along += len;
            pos = b;
        }
    }

    // ---------- 패시브: 마그마 스플래시 ----------
    void Splash(IHittable hit)
    {
        FlameEvolutionConfig cfg = Cfg;
        if (cfg == null || minion == null || hit == null)
            return;
        Vector2 center = hit.Transform.position;
        if (EffectManager.Instance != null)
        {
            if (EffectManager.Instance.HasEffect(EffectType.SlagSplash)) // (2026-12-22 사용자) 슬래그 전용 폭발 (스플래시 반경 1.1 = 크기 1)
                EffectManager.Instance.Play(EffectType.SlagSplash, hit is Enemy he ? (Vector2)he.HitPosition : center, cfg.splashRadius / SLAG_SPLASH_DESIGN_RADIUS);
            else
                EffectManager.Instance.Play(EffectType.Flame, center, SPLASH_FX_SCALE); // (2026-12-09 사용자) 마그마 스플래시 = 부리 기본 스킬 불꽃(FlameEffect) 크기 0.5
        }
        SoundManager.Play(SFXType.MagmaSplash); // (2026-12-12 사용자) 맞아 터질 때 약한 폭발 소리 (겹침 간격 = SoundManager 프리팹 칸 minInterval)
        TryStun(hit, cfg.stunChance, cfg.stunDuration);
        FlameMinion flame = minion as FlameMinion;
        float damage = minion.AttackPower * cfg.splashDamageMul;
        int hitCount = 0;
        foreach (IHittable e in FindEnemies(minion, center, cfg.splashRadius)) // 가까운 순
        {
            if (e == hit)
                continue;
            if (cfg.splashMaxHit > 0 && hitCount >= cfg.splashMaxHit)
                break; // (2026-12-10 사용자) 최대 3기
            hitCount++;
            DealDamage(minion, e, damage, AttackType.Magic);
            if (cfg.splashBurn && flame != null)
                ApplyStatus(e, new FlameEffect(flame.burnDuration, flame.burnDPS, minion));
            TryStun(e, cfg.stunChance, cfg.stunDuration);
        }
    }

    class MagmaSplash : IBulletBehavior
    {
        readonly FlameEvolution owner;
        public MagmaSplash(FlameEvolution owner) { this.owner = owner; }
        public int ApplyOrder => 0;
        public bool OnHit(BulletObject bullet, IHittable hit, RaycastHit2D hit2D, Vector2 shootDir)
        {
            if (owner != null)
                owner.Splash(hit);
            return true;
        }
    }
}
