using UnityEngine;

// (2026-12-07 사용자) 강적(엘리트·보스) 방어 스킬: 일정 간격마다 잠깐 면역 쉴드
// - 엘리트 = 자기 방어 타입의 역상성(내성) 공격 타입 면역: 중갑 → 마법, 중장갑 → 물리, 영체 → 마법, 경갑 → 진동 (DefenceInfo 표에서 가장 낮은 배율)
// - 보스 = 발동할 때마다 랜덤 하나: 물리 면역 · 마법 면역 · 진동 면역 · 너프 면역(걸린 상태이상 모두 해제 + 새 상태이상 안 걸림)
// 면역 중엔 그 공격 피해 0 + 맞은 자리에 작은 "[면역]"(Enemy.TakeDamage), 너프 면역은 StatusEffectHandler.Apply가 막음
// 쉴드 그림 = Resources/Effect/ImmuneShield 프리팹 (ImmuneShieldView), 머리 위 "OO 면역" = 큰 체력바 EnemyHpUI.immuneText
// 보너스 엘리트는 대상 아님 (버튼으로 부르는 보상 적)
public class StrongEnemyGuard : MonoBehaviour
{
    public enum GuardType { None, Physic, Magic, Vibration, Debuff }

    public const float INTERVAL = 20f;        // 발동 간격 (게임 시간, 쉴드가 끝난 뒤가 아니라 발동 시점 기준)
    public const float FIRST_DELAY = 5f;      // 소환 뒤 첫 발동까지 (일찍 한 번 보여 줌)
    public const float ELITE_DURATION = 4f;   // 엘리트 쉴드 시간
    public const float BOSS_DURATION = 3f;    // 보스 쉴드 시간
    public const float IMMUNE_TEXT_INTERVAL = 0.15f; // "[면역]" 글씨 간격 (한 프레임에 여러 발 맞아도 글씨는 조금만)
    const string SHIELD_PREFAB = "Effect/ImmuneShield";

    public static readonly GuardType[] BOSS_TYPES = { GuardType.Physic, GuardType.Magic, GuardType.Vibration, GuardType.Debuff };

    public static bool disabledForTest; // 테스트(피해 측정 등) 전용: 켜면 방어 스킬 없음

    Enemy enemy;
    float timer;
    float activeTimer;
    float immuneTextTimer;
    GuardType lastBossType = GuardType.None;
    ImmuneShieldView shield;

    public GuardType Active { get; private set; }
    public bool IsActive => Active != GuardType.None;
    public float RemainTime => IsActive ? activeTimer : 0f;

    public static bool IsGuardEnemy(Enemy e) => e != null && (e.enemyType == EnemyType.Elite || e is Boss);

    // Enemy.Spawn: 강적이면 붙여서 시작
    public static void Begin(Enemy e)
    {
        if (!IsGuardEnemy(e))
            return;
        if (!e.TryGetComponent(out StrongEnemyGuard g))
            g = e.gameObject.AddComponent<StrongEnemyGuard>();
        g.enemy = e;
        g.Stop();
        g.timer = FIRST_DELAY;
        g.enabled = true;
    }

    // 처치·경로 끝 도착: 쉴드를 내림 (Dead 애니메이션 중엔 면역 없음)
    public static void End(Enemy e)
    {
        if (e != null && e.TryGetComponent(out StrongEnemyGuard g))
        {
            g.Stop();
            g.enabled = false;
        }
    }

    public static StrongEnemyGuard Get(Enemy e) => e != null && e.TryGetComponent(out StrongEnemyGuard g) && g.enabled ? g : null;

    void OnDisable() => Stop();

    void Update()
    {
        if (enemy == null || enemy.IsDying || enemy.CurHp <= 0 || disabledForTest)
            return;
        if (IsActive)
        {
            activeTimer -= Time.deltaTime;
            if (activeTimer <= 0f)
                Stop();
        }
        immuneTextTimer -= Time.deltaTime;
        timer -= Time.deltaTime;
        if (timer <= 0f)
        {
            timer = INTERVAL;
            Activate(PickType());
        }
    }

    void LateUpdate()
    {
        if (shield != null && shield.gameObject.activeSelf)
            shield.transform.position = Center;
    }

    GuardType PickType()
    {
        if (enemy is Boss)
        {
            // 같은 면역이 두 번 연속 나오지 않게
            GuardType t;
            do t = BOSS_TYPES[Random.Range(0, BOSS_TYPES.Length)];
            while (t == lastBossType && BOSS_TYPES.Length > 1);
            lastBossType = t;
            return t;
        }
        return FromAttackType(GetResistAttackType(enemy.DefenceType));
    }

    // 방어 타입이 내성인 공격 타입 = 표에서 가장 낮은 배율 (카오스 제외, 1 미만이 없으면 마법)
    public static AttackType GetResistAttackType(DefenceType defence)
    {
        AttackType best = AttackType.Magic;
        float min = 1f;
        foreach (AttackType a in System.Enum.GetValues(typeof(AttackType)))
        {
            if (a == AttackType.Chaos)
                continue;
            float m = DefenceInfo.Get(a, defence);
            if (m < min)
            {
                min = m;
                best = a;
            }
        }
        return best;
    }

    public static GuardType FromAttackType(AttackType a) => a switch
    {
        AttackType.Physic => GuardType.Physic,
        AttackType.Magic => GuardType.Magic,
        AttackType.Vibration => GuardType.Vibration,
        _ => GuardType.None,
    };

    // 테스트 전용: 지금 바로 발동 (종류는 실제 규칙대로)
    public void TriggerForTest() { timer = INTERVAL; Activate(PickType()); }

    public void Activate(GuardType type)
    {
        if (type == GuardType.None)
            return;
        Active = type;
        activeTimer = enemy is Boss ? BOSS_DURATION : ELITE_DURATION;
        if (type == GuardType.Debuff && enemy.TryGetComponent(out StatusEffectHandler handler))
            handler.Reset(); // 걸려 있던 슬로우·스턴·화상 등 전부 해제
        ShowShield(true);
        SoundManager.Play(SFXType.PowerUp);
    }

    public void Stop()
    {
        if (Active == GuardType.None)
            return;
        Active = GuardType.None;
        activeTimer = 0f;
        ShowShield(false);
    }

    // 이 공격 타입 피해를 막는지 (카오스는 못 막음)
    public bool BlocksAttack(AttackType attackType) => Active switch
    {
        GuardType.Physic => attackType == AttackType.Physic,
        GuardType.Magic => attackType == AttackType.Magic,
        GuardType.Vibration => attackType == AttackType.Vibration,
        _ => false,
    };

    public bool BlocksDebuff => Active == GuardType.Debuff;

    // 막았을 때: 맞은 자리에 작은 "[면역]" + 쉴드 출렁
    public void OnBlocked(Vector2 pos)
    {
        if (shield != null)
            shield.Ripple();
        if (immuneTextTimer > 0f)
            return;
        immuneTextTimer = IMMUNE_TEXT_INTERVAL;
        DamageText.SetText(pos, TranslateManager.GetText("DamageText_Immune"), IMMUNE_TEXT_SIZE, DamageTextType.Resist);
    }
    public const float IMMUNE_TEXT_SIZE = 0.75f;

    // 머리 위 글씨 "마법 면역"
    public static string GetLabel(GuardType type) => type == GuardType.None ? "" : TranslateManager.GetText($"Immune_{type}");

    public static Color GetColor(GuardType type)
    {
        if (type == GuardType.Debuff)
            return new Color(1f, 0.85f, 0.3f);
        AttackType a = type == GuardType.Physic ? AttackType.Physic : type == GuardType.Magic ? AttackType.Magic : AttackType.Vibration;
        return ColorUtility.TryParseHtmlString(MinionOfferCardInfo.GetAttackTypeColor(a), out Color c) ? c : Color.white;
    }

    void ShowShield(bool on)
    {
        if (on && shield == null)
        {
            ImmuneShieldView prefab = Resources.Load<ImmuneShieldView>(SHIELD_PREFAB);
            if (prefab == null)
            {
                Debug.LogWarning("[StrongEnemyGuard] Resources/Effect/ImmuneShield 없음 → 메뉴 Tools/Enemy/Create Immune Shield Effect 실행");
                return;
            }
            shield = Instantiate(prefab, transform);
        }
        if (shield == null)
            return;
        if (on)
            shield.Show(GetColor(Active), GetShieldRadius());
        else
            shield.Hide();
    }

    // 쉴드 크기 = 몸 충돌 범위 기준 (보스·엘리트마다 크기가 달라서)
    float GetShieldRadius()
    {
        Collider2D col = enemy.GetComponent<Collider2D>();
        float r = col != null ? Mathf.Max(col.bounds.extents.x, col.bounds.extents.y) : 0.6f;
        return Mathf.Max(0.6f, r * 1.25f);
    }

    // 쉴드 중심 = 몸 가운데 (발 위치가 아니라)
    public Vector3 Center
    {
        get
        {
            Collider2D col = enemy.GetComponent<Collider2D>();
            return col != null ? col.bounds.center : transform.position;
        }
    }
}
