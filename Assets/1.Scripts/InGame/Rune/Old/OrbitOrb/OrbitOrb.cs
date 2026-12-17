using UnityEngine;
using System.Collections.Generic;

// 회전 오브젝트 베이스: 회전은 OrbitItemBase의 컨테이너가 담당, 여기선 피해 처리만
public class OrbitOrb : MonoBehaviour
{
    public float damage;

    public List<HitCooldown> hitCooldowns = new();
    protected const float HIT_COOLDOWN = 0.5f;
    public LayerMask layerMask;
    public List<IBulletBehavior> bulletBehaviors = new List<IBulletBehavior>();
    // (2026-12-11 사용자) 도나 기본 스킬(슬로우) 발동 중에만 켜는 작은 슬로우 아이콘 (프리팹 자식, 평소 꺼둠)
    public GameObject slowSkillIcon;
    [Tooltip("(2026-12-12 사용자) 스킬 발동 중 꼬리처럼 따라오는 보라 파티클 (프리팹 자식 SkillTrail, 월드 기준으로 남음). 메뉴 Tools/Minion/Add Orbit Skill Trail To OrbitOrb Prefab")]
    public ParticleSystem skillTrail;
    // (2026-12-12 사용자) 이클립스(진화) 스킬 발동 중이면 적에 닿을 때 이 소리 (= Orbit 데이터 evolvedAttackSfx, OrbitEvolution이 매 프레임 넣음). 비면 SFXType.OrbitHit
    [System.NonSerialized] public SFXData hitSfxOverride;
    // (2026-12-12 사용자) OrbitHit 볼륨에 더할 값 (이클립스 평소 = +0.1, OrbitEvolutionConfig.hitVolumeAdd)
    [System.NonSerialized] public float hitVolumeAdd;
    // (2026-12-17 사용자) 이클립스: 회전체 하나의 공격 간격 (> 0이면 한 번 맞힌 뒤 이 시간 동안 어떤 적도 안 맞힘, 같은 적 쿨타임 대신).
    //   간격이 끝났을 때 이미 겹쳐 있는 적도 맞도록 Stay에서도 판정. 0 = 기존(같은 적만 HIT_COOLDOWN, 닿을 때만). OrbitEvolution이 매 프레임 넣음
    [System.NonSerialized] public float orbHitInterval;
    float orbHitTimer;

    public class HitCooldown
    {
        public IHittable hittable;
        public float cooltime;
    }
    protected OrbitMachine orbitMachine;
    public void Spawn(OrbitMachine orbitMachine)
    {
        this.orbitMachine = orbitMachine;
        bulletBehaviors.Clear();
    }
    public void AddBulletBehaviour(IBulletBehavior bulletBehavior)
    {
        bulletBehaviors.Add(bulletBehavior);
    }
    public virtual void Update()
    {
        if (orbHitTimer > 0f)
            orbHitTimer -= Time.deltaTime;
        for (int i = hitCooldowns.Count - 1; i >= 0; i--)
        {
            hitCooldowns[i].cooltime -= Time.deltaTime;
            if (hitCooldowns[i].cooltime <= 0)
                hitCooldowns.RemoveAt(i);
        }
    }

    // ── (2026-12-11 사용자) 스킬 발동 중 모양 = 기존 색보다 어둡게(× SKILL_DARKEN) + 슬로우 아이콘 + 15% 크게
    //    (2026-12-12 사용자) 도나 기본 스킬 = 회전체 1개, 진화(이클립스) 스킬 = 모든 회전체 (OrbitMinion·OrbitEvolution이 부름)
    const float SKILL_DARKEN = 0.65f;
    const float SKILL_SCALE = 1.15f;
    bool skillLook;
    SpriteRenderer skillLookRenderer;
    Color skillLookBaseColor;
    Vector3 skillLookBaseScale;
    public bool HasSkillLook => skillLook;

    public void SetSkillLook(bool on)
    {
        if (skillLook == on)
            return;
        skillLook = on;
        if (on)
        {
            skillLookRenderer = GetComponentInChildren<SpriteRenderer>();
            if (skillLookRenderer != null)
            {
                skillLookBaseColor = skillLookRenderer.color;
                Color c = skillLookBaseColor * SKILL_DARKEN;
                c.a = skillLookBaseColor.a;
                skillLookRenderer.color = c;
            }
            skillLookBaseScale = transform.localScale;
            transform.localScale = skillLookBaseScale * SKILL_SCALE;
        }
        else
        {
            if (skillLookRenderer != null)
                skillLookRenderer.color = skillLookBaseColor;
            transform.localScale = skillLookBaseScale;
            skillLookRenderer = null;
        }
        if (slowSkillIcon != null)
            slowSkillIcon.SetActive(on);
        else if (on)
            Debug.LogWarning("OrbitOrb.slowSkillIcon 연결 안 됨 (OrbitOrb 프리팹)");
        if (skillTrail != null) // 끌 때는 새로 안 뿌리고 남은 꼬리는 자연스럽게 사라짐
        {
            if (on) skillTrail.Play(true);
            else skillTrail.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }
        else if (on)
            Debug.LogWarning("OrbitOrb.skillTrail 연결 안 됨 (메뉴 Tools/Minion/Add Orbit Skill Trail To OrbitOrb Prefab)");
    }

    protected virtual void OnDisable() // 풀 반납 때 원래 모양으로
    {
        orbHitTimer = 0f;
        SetSkillLook(false);
        if (skillTrail != null)
            skillTrail.Clear(true);
    }

    public virtual void OnTriggerEnter2D(Collider2D other) => TryHit(other, false);

    protected virtual void OnTriggerStay2D(Collider2D other)
    {
        if (orbHitInterval > 0f) // 회전체 간격 방식만 (기존 오빗은 닿을 때만)
            TryHit(other, true);
    }

    void TryHit(Collider2D other, bool stay)
    {
        if (orbHitInterval > 0f && orbHitTimer > 0f) return;
        if (((1 << other.gameObject.layer) & layerMask.value) == 0) return;
        if (!other.TryGetComponent(out IHittable hittable)) return;
        if (orbHitInterval > 0f)
        {
            if (hittable is Enemy enemy && enemy.CurHp <= 0) return;
            orbHitTimer = orbHitInterval;
        }
        else
        {
            if (hitCooldowns.Exists(h => h.hittable == hittable)) return;
            hitCooldowns.Add(new HitCooldown { hittable = hittable, cooltime = HIT_COOLDOWN });
        }
        if (SoundManager.PlayData(hitSfxOverride)) { } // (2026-12-12 사용자) 이클립스 스킬 중 = 진화 공격 소리
        else if (hitVolumeAdd != 0f)
            SoundManager.Play(SFXType.OrbitHit, Mathf.Clamp01(SoundManager.GetVolume(SFXType.OrbitHit) + hitVolumeAdd), 0f);
        else
            SoundManager.Play(SFXType.OrbitHit); // 닿을 때 1번 (진흙 스플래시 대상마다 X)
        OnHit(other, hittable);
    }

    public virtual void OnHit(Collider2D other, IHittable hittable)
    {
        Vector2 dir = transform.position - orbitMachine.transform.position;
        bulletBehaviors.ForEach(e=>e.OnHit(null,hittable,new RaycastHit2D(),dir));

        // 탄을 쏘지 않으므로 타일 아이템 효과를 적중마다 직접 적용
        TileRune tileRune = orbitMachine.owner is IShotModifiable m ? m.ShotModifier.tileRune : null;
        AllyUnitDamageData damageData = new AllyUnitDamageData();
        damageData.Init(orbitMachine.owner); // 슬라임 치명타 확률(설의 버프 등) 반영
        damageData.damage = damage;
        damageData.attackType = orbitMachine.attackType;
        // (2026-12-05) 적중 이펙트 = 미니언 HitFxStyle (도나 = 파편 Debris, EnemyHitFx)
        if (tileRune != null)
            tileRune.ModifyDamageData(damageData);
        hittable.TakeDamage(damageData);
        IBulletBehavior hitBehavior = tileRune != null ? tileRune.HitBehavior : null; // 확률형은 읽을 때 판정하므로 한 번만 읽음
        if (hitBehavior != null)
            hitBehavior.OnHit(null, hittable, new RaycastHit2D(), dir);
    }
}
