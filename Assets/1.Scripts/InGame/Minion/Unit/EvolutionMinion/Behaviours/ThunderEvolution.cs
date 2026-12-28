using System.Collections.Generic;
using UnityEngine;

// 둥둥이 (2026-11-26) 발동 스킬(자동, 쿨타임 cooldown): duration초 동안 구름 cloudCount개가 미니언 주변(orbitRadius)을 돌며
// 구름마다 strikeInterval초마다 구름 아래로 번개 → 반경 strikeRadius 안 적 전부 공격력 × damageMul + stunDuration초 스턴 (구름끼리 번개 시점을 엇갈림)
// 적이 없어도 발동. 구름 = cloudPrefab (없으면 경고 후 번개만). 수치 = MinionEvolutionSetting.thunder
public class ThunderEvolution : ActiveSkillEvolution
{
    ThunderEvolutionConfig Cfg => Config<ThunderEvolutionConfig>();
    protected override float Cooldown => Cfg != null ? Cfg.cooldown : 10f;
    protected override float Duration => Cfg != null ? Cfg.duration : 5f;
    protected override Color SkillColor => new Color(0.35f, 0.65f, 1f); // (2026-12-28) 파랑 = 아크 테마(파란 번개·시전 이펙트). 이전 = 기본 노랑
    protected override bool UseSkillAura => true; // (2026-12-28 사용자) 발동 중 표시가 따로 없음 → 잔잔한 오로라

    class Cloud
    {
        public GameObject go;
        public float strikeTimer;
    }
    readonly List<Cloud> clouds = new List<Cloud>();
    readonly List<GameObject> pool = new List<GameObject>();
    float angle;

    // (2026-12-08 사용자) 패시브: 기본 공격(낙뢰)에 맞은 적 확률 스턴
    public override void OnBulletFired(AllyBulletObject bullet)
    {
        ThunderEvolutionConfig cfg = Cfg;
        if (cfg != null && cfg.passiveStunChance > 0f && cfg.passiveStunDuration > 0f)
            bullet.AddBehavior(new StunOnHitBehavior(cfg.passiveStunDuration, cfg.passiveStunChance));
    }

    protected override bool TryStart()
    {
        ThunderEvolutionConfig cfg = Cfg;
        if (cfg == null)
            return false;
        if (cfg.cloudPrefab == null)
            Debug.LogWarning("[ThunderEvolution] 구름 프리팹 연결 없음 (MinionEvolutionSetting.thunder.cloudPrefab) → 번개만");
        ClearClouds();
        int count = Mathf.Max(1, cfg.cloudCount);
        float interval = Mathf.Max(0.1f, cfg.strikeInterval);
        for (int i = 0; i < count; i++)
            clouds.Add(new Cloud { go = GetCloud(cfg), strikeTimer = interval * i / count }); // 번개 시점을 엇갈림
        angle = 0f;
        Place(cfg);
        PuffClouds();
        minion.PlayPowerUpEffect(Duration, false); // (2026-12-12 사용자) 발동 "삥~" 소리 뺌 → 스킬 도는 동안 구름 움직이는 루프 소리(evolutionSkillSfx, loop)만
        return true;
    }

    static bool Has(EffectType t) => EffectManager.Instance != null && EffectManager.Instance.HasEffect(t);

    // (2026-12-22 사용자) 발동 = 아크 전용 이펙트 (없으면 공용 원 두 개)
    protected override void PlayCastEffect()
    {
        if (Has(EffectType.ArcCast))
            EffectManager.Instance.Play(EffectType.ArcCast, minion.transform.position);
        else
            base.PlayCastEffect();
    }

    // (2026-12-22 사용자) 구름이 나타날 때·사라질 때 구름 자리에
    void PuffClouds()
    {
        if (!Has(EffectType.ArcCloud))
            return;
        foreach (Cloud c in clouds)
            if (c.go != null && c.go.activeInHierarchy)
                EffectManager.Instance.Play(EffectType.ArcCloud, c.go.transform.position);
    }

    GameObject GetCloud(ThunderEvolutionConfig cfg)
    {
        if (cfg.cloudPrefab == null)
            return null;
        GameObject go = pool.Find(g => g != null && !g.activeSelf);
        if (go == null)
        {
            go = Instantiate(cfg.cloudPrefab, transform);
            pool.Add(go);
        }
        go.SetActive(true);
        return go;
    }

    protected override void RunTick(float dt)
    {
        ThunderEvolutionConfig cfg = Cfg;
        if (cfg == null)
            return;
        bool dragging = minion.IsBeingDragged;
        foreach (Cloud c in clouds)
            if (c.go != null && c.go.activeSelf == dragging)
                c.go.SetActive(!dragging);
        if (dragging)
            return;
        angle += cfg.orbitSpeed * dt;
        Place(cfg);
        float interval = Mathf.Max(0.1f, cfg.strikeInterval);
        for (int i = 0; i < clouds.Count; i++)
        {
            clouds[i].strikeTimer -= dt;
            if (clouds[i].strikeTimer > 0f)
                continue;
            clouds[i].strikeTimer += interval;
            Strike(GroundPos(cfg, i), cfg);
        }
    }

    // i번째 구름이 번개를 떨어뜨리는 땅 자리 (미니언 둘레, 같은 간격)
    Vector2 GroundPos(ThunderEvolutionConfig cfg, int i)
    {
        float a = (angle + 360f * i / Mathf.Max(1, clouds.Count)) * Mathf.Deg2Rad;
        return (Vector2)minion.transform.position + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * cfg.orbitRadius;
    }

    void Place(ThunderEvolutionConfig cfg)
    {
        for (int i = 0; i < clouds.Count; i++)
            if (clouds[i].go != null)
                clouds[i].go.transform.position = GroundPos(cfg, i) + Vector2.up * cfg.cloudHeight;
    }

    const float SPLASH_FX_SCALE = 0.7f;

    void Strike(Vector2 pos, ThunderEvolutionConfig cfg)
    {
        if (EffectManager.Instance != null)
        {
            EffectManager.Instance.Play(EffectType.ThunderBlue, pos); // (2026-12-09 사용자) 구름 번개 = 파란 번개 (이전 노란 Thunder)
            if (EffectManager.Instance.HasEffect(EffectType.ArcStrike)) // (2026-12-22 사용자) 아크 전용 (반경 0.7 = 크기 1)
                EffectManager.Instance.Play(EffectType.ArcStrike, pos, cfg.strikeRadius / 0.7f);
            else // (2026-12-09 사용자) 번개 떨어지는 자리 = 공용 폭발형 스플래시 파란색 크기 0.7
                EffectManager.Instance.Play(EffectType.CommonSplash, pos, SPLASH_FX_SCALE, ThunderBulletObject.SPLASH_FX_COLOR);
        }
        SoundManager.Play(SFXType.ThunderCloudStrike); // (2026-12-12 사용자) 구름 번개 칠 때마다 (Sound Picker에서 고름, 비면 무음)
        float damage = minion.AttackPower * cfg.damageMul;
        foreach (IHittable e in FindEnemies(minion, pos, cfg.strikeRadius))
        {
            DealDamage(minion, e, damage);
            if (cfg.stunDuration > 0f)
                ApplyStatus(e, new StunEffect(cfg.stunDuration));
        }
    }

    protected override void End()
    {
        PuffClouds();
        ClearClouds();
        if (minion != null)
            minion.StopPowerUpEffect();
    }

    void ClearClouds()
    {
        foreach (Cloud c in clouds)
            if (c.go != null)
                c.go.SetActive(false);
        clouds.Clear();
    }
}
