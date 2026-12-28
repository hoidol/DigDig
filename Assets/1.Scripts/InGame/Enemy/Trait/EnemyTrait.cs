using System.Collections.Generic;
using UnityEngine;

// (2026-12-28 사용자) 적 한 마리에 붙은 특성 효과 (EnemyTraitPlan이 정한 특성, Enemy.Spawn에서 Begin)
// - 질주·떼거리·거대: 이동 속도·체력·몸 크기 배율 (마리 수는 BattleWave가 EnemyTraitPlan.GetWaveCountMul로)
// - 재생: 초당 최대 체력의 RegenPerSec% 회복. 맞은 뒤 RegenPauseTime초 · 화상·출혈 등 지속 피해 중엔 멈춤
// - 보호막: 피격 ShieldHits번 무효 (피해 0, 쉴드 그림 = 강적 면역 쉴드 프리팹 재사용)
// - 은신: HideTime초 투명 ↔ ShowTime초 보임. 투명 중엔 겨냥(InGameUtil.FindTargets) 불가, 바닥·회전체·범위 공격엔 맞고 맞으면 RevealTime초 드러남
// - 냉기 저항: 냉기 슬로우 세기·빙결 시간 × FrostMul (StatusEffectHandler.Apply)
// - 화염 약점 등: WeakMinions 미니언(화상 지속 피해 포함, 출처 = 그 미니언)에게 받는 피해 × WeakMul (Enemy.TakeDamage, 약점 적중 연출도 같이)
// 색·투명도 같은 작은 표시는 코드 (그림 아이콘은 Resources/Icons/EnemyTrait/{특성})
public class EnemyTrait : MonoBehaviour
{
    const string SHIELD_PREFAB = "Effect/ImmuneShield";
    static readonly Color SHIELD_COLOR = new Color(0.55f, 0.95f, 0.75f);
    const float HIDDEN_ALPHA = 0.25f;

    Enemy enemy;
    readonly List<EnemyTraitData> traits = new List<EnemyTraitData>();
    public IReadOnlyList<EnemyTraitData> Traits => traits;

    float speedMul = 1f;
    float frostMul = 1f;
    float regenPerSec;
    float regenPauseTime;
    float regenPauseTimer;
    int shieldLeft;
    ImmuneShieldView shield;

    EnemyTraitData stealth;
    bool hidden;
    float stealthTimer;
    float revealTimer;
    SpriteRenderer[] renderers;
    Vector3 baseScale = Vector3.one;
    bool scaled;

    public bool Has(EnemyTraitType type)
    {
        foreach (EnemyTraitData d in traits)
            if (d.type == type) return true;
        return false;
    }

    #region 외부에서 부르는 곳
    // Enemy.Spawn (체력 계산 직후): 특성을 붙이고 체력 배율을 돌려줌. 특성이 없으면 1
    public static float Begin(Enemy e)
    {
        List<EnemyTraitType> types = EnemyTraitPlan.GetEnemyTraits(e);
        e.TryGetComponent(out EnemyTrait t);
        if (types.Count == 0)
        {
            if (t != null)
                t.Stop();
            return 1f;
        }
        if (t == null)
            t = e.gameObject.AddComponent<EnemyTrait>();
        return t.Setup(e, types);
    }

    public static void End(Enemy e)
    {
        if (e != null && e.TryGetComponent(out EnemyTrait t))
            t.Stop();
    }

    static EnemyTrait Get(Enemy e) => e != null && e.TryGetComponent(out EnemyTrait t) && t.enabled ? t : null;

    public static float GetSpeedMul(Enemy e) => Get(e)?.speedMul ?? 1f;

    // 투명 중 = 겨냥 불가
    public static bool IsHidden(Component c) => c != null && c.TryGetComponent(out EnemyTrait t) && t.enabled && t.hidden;

    // Enemy.TakeDamage 맨 앞: 보호막이 막았으면 true (피해 0). 맞으면 은신 드러남·재생 멈춤
    public static bool OnHit(Enemy e, DamageData damage, Vector2 hitPos)
    {
        EnemyTrait t = Get(e);
        if (t == null)
            return false;
        t.Reveal();
        t.regenPauseTimer = t.regenPauseTime;
        if (t.shieldLeft > 0 && damage != null && damage.damage > 0f)
        {
            t.shieldLeft--;
            t.OnShieldBlocked(hitPos);
            return true;
        }
        return false;
    }

    // Enemy.TakeDamage: 약점·내성 미니언 피해 배율 (해당 없으면 1)
    public static float GetDamageMul(Enemy e, DamageData damage)
    {
        EnemyTrait t = Get(e);
        if (t == null || damage == null || !(damage.Attacker is Minion m))
            return 1f;
        float mul = 1f;
        foreach (EnemyTraitData d in t.traits)
            if (d.weakMinions != null && System.Array.IndexOf(d.weakMinions, m.Key) >= 0)
                mul *= d.weakMul;
        return mul;
    }

    // StatusEffectHandler.Apply: 냉기 저항 = 냉기 슬로우 세기·빙결 시간 배율
    public static void ModifyStatus(Enemy e, StatusEffect effect)
    {
        EnemyTrait t = Get(e);
        if (t == null || t.frostMul >= 1f || effect == null)
            return;
        if (effect is FreezeEffect)
        {
            effect.duration *= t.frostMul;
            effect.remainingTimer = effect.duration;
        }
        else if (effect is ChillEffect chill)
            chill.slowRate = 1f - (1f - chill.slowRate) * t.frostMul; // 70% 감속 → 35%
    }
    #endregion

    float Setup(Enemy e, List<EnemyTraitType> types)
    {
        enemy = e;
        traits.Clear();
        speedMul = 1f;
        frostMul = 1f;
        regenPerSec = 0f;
        regenPauseTime = 0f;
        regenPauseTimer = 0f;
        shieldLeft = 0;
        stealth = null;
        float hpMul = 1f, scale = 1f;
        foreach (EnemyTraitType type in types)
        {
            EnemyTraitData d = EnemyTraitDataTable.Get(type);
            if (d == null)
            {
                Debug.LogWarning($"[EnemyTrait] {type} 데이터 없음 → 메뉴 Tools/Data/Import EnemyTraitData");
                continue;
            }
            traits.Add(d);
            speedMul *= d.speedMul;
            hpMul *= d.hpMul;
            scale *= d.scale;
            frostMul *= d.frostMul;
            regenPerSec = Mathf.Max(regenPerSec, d.regenPerSec);
            regenPauseTime = Mathf.Max(regenPauseTime, d.regenPauseTime);
            shieldLeft += d.shieldHits;
            if (d.hideTime > 0f)
                stealth = d;
        }
        enabled = true;
        ApplyScale(e.IsEliteOrBoss ? 1f : scale); // 강적은 크기 그대로 (큰 체력바·충돌 크기 유지)
        hidden = false;
        revealTimer = 0f;
        stealthTimer = stealth != null ? stealth.showTime : 0f; // 처음엔 보이는 채로 등장
        renderers = null;
        ShowShield(shieldLeft > 0);
        return hpMul;
    }

    void Stop()
    {
        traits.Clear();
        speedMul = 1f;
        frostMul = 1f;
        shieldLeft = 0;
        stealth = null;
        SetHidden(false);
        ShowShield(false);
        ApplyScale(1f);
        enabled = false;
    }

    // 몸 크기 = Root(그림) 기준. Enemy.Apear가 transform 크기를 0 → 1로 키우므로 transform은 건드리지 않음
    void ApplyScale(float scale)
    {
        Transform body = FindBody();
        if (body == null)
            return;
        if (!scaled)
        {
            baseScale = body.localScale;
            scaled = true;
        }
        body.localScale = new Vector3(baseScale.x * scale, baseScale.y * scale, baseScale.z);
    }

    Transform FindBody()
    {
        foreach (Transform t in GetComponentsInChildren<Transform>(true))
            if (t.name == "EnemyBody")
                return t;
        return null;
    }

    void Update()
    {
        if (enemy == null || enemy.IsDying || enemy.CurHp <= 0 || GameManager.Instance == null || !GameManager.Instance.isPlaying)
            return;
        UpdateRegen();
        UpdateStealth();
    }

    void UpdateRegen()
    {
        if (regenPerSec <= 0f)
            return;
        if (regenPauseTimer > 0f)
        {
            regenPauseTimer -= Time.deltaTime;
            return;
        }
        if (enemy.statusEffectHandler != null && enemy.statusEffectHandler.HasDotEffect())
            return; // 화상·출혈 등 지속 피해 중엔 회복 안 함
        if (enemy.curHp >= enemy.maxHp)
            return;
        enemy.Heal(enemy.maxHp * regenPerSec * 0.01f * Time.deltaTime);
    }

    void UpdateStealth()
    {
        if (stealth == null)
            return;
        if (revealTimer > 0f)
        {
            revealTimer -= Time.deltaTime;
            SetHidden(false);
            return;
        }
        stealthTimer -= Time.deltaTime;
        if (stealthTimer <= 0f)
        {
            SetHidden(!hidden);
            stealthTimer = hidden ? stealth.hideTime : stealth.showTime;
        }
    }

    void Reveal()
    {
        if (stealth == null)
            return;
        revealTimer = Mathf.Max(revealTimer, stealth.revealTime);
        if (hidden)
        {
            SetHidden(false);
            stealthTimer = stealth.showTime;
        }
    }

    void SetHidden(bool on)
    {
        hidden = on;
        ApplyAlpha(on ? HIDDEN_ALPHA : 1f);
    }

    // 상태이상 색(SpriteForStatusEffect)이 색을 바꿔도 알파는 다시 맞춤
    void LateUpdate()
    {
        if (hidden)
            ApplyAlpha(HIDDEN_ALPHA);
    }

    void ApplyAlpha(float a)
    {
        if (renderers == null || renderers.Length == 0)
            renderers = GetComponentsInChildren<SpriteRenderer>(false);
        foreach (SpriteRenderer r in renderers)
        {
            if (r == null) continue;
            Color c = r.color;
            if (!Mathf.Approximately(c.a, a))
            {
                c.a = a;
                r.color = c;
            }
        }
    }

    void OnShieldBlocked(Vector2 pos)
    {
        if (shield != null)
            shield.Ripple();
        DamageText.SetText(pos, TranslateManager.GetTextOr("DamageText_Block", "[막음]"), StrongEnemyGuard.IMMUNE_TEXT_SIZE, DamageTextType.Resist);
        if (shieldLeft <= 0)
            ShowShield(false);
    }

    void ShowShield(bool on)
    {
        if (on && shield == null)
        {
            ImmuneShieldView prefab = Resources.Load<ImmuneShieldView>(SHIELD_PREFAB);
            if (prefab == null)
                return;
            shield = Instantiate(prefab, transform);
        }
        if (shield == null)
            return;
        if (on)
        {
            Collider2D col = GetComponent<Collider2D>();
            float r = col != null ? Mathf.Max(col.bounds.extents.x, col.bounds.extents.y) : 0.5f;
            shield.Show(SHIELD_COLOR, Mathf.Max(0.45f, r * 1.2f));
        }
        else
            shield.Hide();
    }
}
