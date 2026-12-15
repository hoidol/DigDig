using UnityEngine;

// (2026-12-07 사용자) 강적(엘리트·보스) 방어 스킬: 일정 간격마다 잠깐 면역 쉴드
// (2026-12-08 사용자) 면역 종류 = 피해 면역 / 상태 이상 면역 2개 (공격 타입별 면역 폐기), 발동마다 확률로 하나
// - 엘리트 = 피해 면역 20% · 상태 이상 면역 80% / 보스 = 피해 면역 25% · 상태 이상 면역 75% (2026-12-15 사용자)
// - 피해 면역 = (2026-12-15 사용자) 받는 피해 30%만(DAMAGE_TAKEN_RATE) + 쉴드 출렁(Enemy.TakeDamage). 이전: 모든 피해 0 + "[면역]"
// - 상태 이상 면역 = 켜지는 즉시 걸린 상태이상 모두 해제 + 쉴드 동안 새 상태이상 안 걸림(StatusEffectHandler.Apply가 막음)
// 쉴드 그림 = Resources/Effect/ImmuneShield 프리팹 (ImmuneShieldView), 머리 위 "OO 면역" = 큰 체력바 EnemyHpUI.immuneText
// 보너스 엘리트는 대상 아님 (버튼으로 부르는 보상 적)
public class StrongEnemyGuard : MonoBehaviour
{
    public enum GuardType { None, Damage, Debuff }

    public const float INTERVAL = 35f;        // (2026-12-15 사용자 25 → 35)        // 발동 간격 (게임 시간, 쉴드가 끝난 뒤가 아니라 발동 시점 기준)
    public const float FIRST_DELAY = INTERVAL; // (2026-12-12 사용자) 소환 뒤 첫 발동도 기본 쿨타임만큼 (이전 5초)
    public const float ELITE_DURATION = 3f;   // (2026-12-15 사용자 5 → 3) 엘리트 쉴드 시간
    public const float BOSS_DURATION = 5f;    // (2026-12-15 사용자 7 → 5) 보스 쉴드 시간
    public const float DAMAGE_TAKEN_RATE = 0.3f; // (2026-12-15 사용자 0.1 → 0.3) 피해 면역 중 받는 피해 비율
    public const float IMMUNE_TEXT_INTERVAL = 0.15f; // "[면역]" 글씨 간격 (한 프레임에 여러 발 맞아도 글씨는 조금만)
    const string SHIELD_PREFAB = "Effect/ImmuneShield";

    public static readonly GuardType[] TYPES = { GuardType.Damage, GuardType.Debuff };
    public const float ELITE_DAMAGE_CHANCE = 0.2f; // (2026-12-15 사용자 0.3 → 0.2) 엘리트 피해 면역 확률 (나머지 = 상태 이상 면역)
    public const float BOSS_DAMAGE_CHANCE = 0.25f; // (2026-12-15 사용자 0.4 → 0.25) 보스 피해 면역 확률

    public static bool disabledForTest; // 테스트(피해 측정 등) 전용: 켜면 방어 스킬 없음

    Enemy enemy;
    float timer;
    float cycleLength = FIRST_DELAY; // 지금 기다리는 구간 길이 (첫 발동 = FIRST_DELAY, 그 뒤 INTERVAL)
    float activeTimer;
    float immuneTextTimer;
    ImmuneShieldView shield;

    public GuardType Active { get; private set; }
    public bool IsActive => Active != GuardType.None;
    public float RemainTime => IsActive ? activeTimer : 0f;
    // (2026-12-07) 다음 발동까지 찬 정도 0~1 (체력바 아래 쿨타임 바, EnemyHpUI.guardCooltimeImage)
    public float ChargeProgress => cycleLength > 0f ? Mathf.Clamp01(1f - timer / cycleLength) : 1f;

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
        g.cycleLength = FIRST_DELAY;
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
            cycleLength = INTERVAL;
            Activate(PickType());
        }
    }

    void LateUpdate()
    {
        if (shield != null && shield.gameObject.activeSelf)
            shield.transform.position = Center;
    }

    public float DamageChance => enemy is Boss ? BOSS_DAMAGE_CHANCE : ELITE_DAMAGE_CHANCE;
    GuardType PickType() => PickType(DamageChance, Random.value);
    public static GuardType PickType(float damageChance, float roll) => roll < damageChance ? GuardType.Damage : GuardType.Debuff;

    // 테스트 전용: 지금 바로 발동 (종류는 실제 규칙대로)
    public void TriggerForTest() { timer = INTERVAL; cycleLength = INTERVAL; Activate(PickType()); }

    public void Activate(GuardType type)
    {
        if (type == GuardType.None)
            return;
        Active = type;
        activeTimer = enemy is Boss ? BOSS_DURATION : ELITE_DURATION;
        if (type == GuardType.Debuff && enemy.TryGetComponent(out StatusEffectHandler handler))
            handler.Reset(); // 걸려 있던 슬로우·스턴·화상 등 전부 해제
        ShowShield(true);
        SoundManager.Play(SoundManager.HasClip(SFXType.ImmuneShield) ? SFXType.ImmuneShield : SFXType.PowerUp); // (2026-12-11 사용자) 전용 소리, 비면 예전 PowerUp
        // (2026-12-07 사용자) 발동하면 머리 위에 "피해 면역" 글씨가 튀어나옴 (면역 색)
        Vector2 textPos = (Vector2)enemy.HpPoint.position + Vector2.up * 0.5f;
        EffectManager.PlayPopText(textPos, GetLabel(type), Color.Lerp(GetColor(type), Color.white, 0.2f));
    }

    public void Stop()
    {
        if (Active == GuardType.None)
            return;
        Active = GuardType.None;
        activeTimer = 0f;
        ShowShield(false);
    }

    // 피해 면역 = 받는 피해를 DAMAGE_TAKEN_RATE만 받음
    public bool ReducesDamage => Active == GuardType.Damage;

    // 피해 면역으로 줄였을 때: 쉴드 출렁 (피해 숫자는 줄어든 값으로 그대로 나옴)
    public void OnReduced()
    {
        if (shield != null)
            shield.Ripple();
    }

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

    // 머리 위 글씨 "피해 면역" / "상태 이상 면역"
    public static string GetLabel(GuardType type) => type == GuardType.None ? "" : TranslateManager.GetText($"Immune_{type}");

    public static Color GetColor(GuardType type)
    {
        if (type == GuardType.Debuff)
            return new Color(1f, 0.85f, 0.3f); // 상태 이상 면역 = 금색
        return new Color(0.45f, 0.8f, 1f);     // 피해 면역 = 하늘색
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
