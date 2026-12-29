using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

// (2026-12-07) 강적 방어 스킬(StrongEnemyGuard)
// (2026-12-08 사용자) 면역 = 피해 면역 / 상태 이상 면역 2개. 엘리트 30% / 70%, 보스 40% / 60%
public class StrongEnemyGuardRuleTest
{
    [Test]
    public void PickType_ByChance()
    {
        Assert.AreEqual(StrongEnemyGuard.GuardType.Damage, StrongEnemyGuard.PickType(StrongEnemyGuard.ELITE_DAMAGE_CHANCE, 0.19f));
        Assert.AreEqual(StrongEnemyGuard.GuardType.Debuff, StrongEnemyGuard.PickType(StrongEnemyGuard.ELITE_DAMAGE_CHANCE, 0.21f));
        Assert.AreEqual(StrongEnemyGuard.GuardType.Damage, StrongEnemyGuard.PickType(StrongEnemyGuard.BOSS_DAMAGE_CHANCE, 0.24f));
        Assert.AreEqual(StrongEnemyGuard.GuardType.Debuff, StrongEnemyGuard.PickType(StrongEnemyGuard.BOSS_DAMAGE_CHANCE, 0.26f));
        Assert.AreEqual(0.2f, StrongEnemyGuard.ELITE_DAMAGE_CHANCE, 0.0001f);
        Assert.AreEqual(0.25f, StrongEnemyGuard.BOSS_DAMAGE_CHANCE, 0.0001f);
    }

    [Test]
    public void Translations()
    {
        foreach (StrongEnemyGuard.GuardType t in StrongEnemyGuard.TYPES)
            Assert.IsFalse(StrongEnemyGuard.GetLabel(t).StartsWith("*"), t.ToString());
        Assert.IsFalse(TranslateManager.GetText("DamageText_Immune").StartsWith("*"));
    }
}

public class StrongEnemyGuardPlayTest : InGamePlayTestBase
{
    const float DAMAGE = 100f;

    [UnityTest]
    public IEnumerator EliteAndBoss_Immunity()
    {
        if (!Application.isPlaying) { BeforeEnterPlayMode(); yield return new EnterPlayMode(); }
        yield return WaitGameStart();
        yield return Body();
        AssertNoErrors();
    }

    static DamageData Hit(AttackType type) => new DamageData { damage = DAMAGE, attackType = type };
    static DamageData Kill => new DamageData { damage = 1e9f, attackType = AttackType.Chaos };

    static void KillEnemy(Enemy e, StrongEnemyGuard g)
    {
        if (g != null) g.Stop();
        e.TakeDamage(Kill);
    }

    IEnumerator Body()
    {
        GameManager gm = GameManager.Instance;
        EnemyFieldController field = EnemyFieldController.Instance;

        // ---- 엘리트: 피해 면역 = (2026-12-12) 모든 공격 타입 받는 피해 10%
        current = "엘리트 피해 면역";
        Enemy elite = field.Instantiate(gm.stageData.GetEnemyPrefab(EnemyType.Elite, DefenceType.Normal));
        elite.Spawn(field.GetSpawnPosition(), 4);
        elite.maxHp = elite.curHp = DAMAGE * 100f;
        yield return WaitFrames(2);
        StrongEnemyGuard guard = StrongEnemyGuard.Get(elite);
        Assert.IsNotNull(guard, "엘리트에 방어 스킬이 없음");
        Assert.IsFalse(guard.IsActive, "소환 직후엔 쉴드 없음");
        Assert.AreEqual(StrongEnemyGuard.ELITE_DAMAGE_CHANCE, guard.DamageChance, 0.0001f);

        float hp = elite.curHp;
        elite.TakeDamage(Hit(AttackType.Physic));
        float normalLoss = hp - elite.curHp;
        guard.Activate(StrongEnemyGuard.GuardType.Damage);
        Assert.AreEqual(StrongEnemyGuard.ELITE_DURATION, guard.RemainTime, 0.01f);
        hp = elite.curHp;
        elite.TakeDamage(Hit(AttackType.Physic));
        Assert.AreEqual(normalLoss * StrongEnemyGuard.DAMAGE_TAKEN_RATE, hp - elite.curHp, normalLoss * 0.01f + 0.001f, "피해 면역 중 받는 피해가 30%가 아님");
        foreach (AttackType a in System.Enum.GetValues(typeof(AttackType)))
        {
            hp = elite.curHp;
            elite.TakeDamage(Hit(a));
            Assert.Less(hp - elite.curHp, normalLoss * 0.5f, $"피해 면역인데 {a} 피해가 줄지 않음");
        }
        Transform shield = elite.transform.Find("ImmuneShield(Clone)");
        Assert.IsNotNull(shield, "쉴드 이펙트 없음");
        Assert.IsTrue(shield.gameObject.activeSelf);

        yield return WaitFrames(2);
        EnemyHpUI hpUI = FindHpUI(elite);
        Assert.IsNotNull(hpUI, "엘리트 체력바 없음");
        Assert.IsNotNull(hpUI.immuneText, "큰 체력바에 ImmuneText 연결 없음");
        Assert.IsTrue(hpUI.immuneText.gameObject.activeInHierarchy, "면역 글씨가 안 보임");
        Assert.AreEqual(StrongEnemyGuard.GetLabel(StrongEnemyGuard.GuardType.Damage), hpUI.immuneText.text);
        if (hpUI.guardCooltimeImage != null)
        {
            Assert.AreEqual(1f, hpUI.guardCooltimeImage.fillAmount, 0.001f, "쉴드 중 쿨타임 바가 가득이 아님");
            Assert.AreEqual((Color)new Color32(0x79, 0x41, 0xF8, 0xFF), hpUI.guardCooltimeImage.color, "쿨타임 바 색이 #7941F8이 아님");
        }

        // 시간이 지나면 풀림 → 피해 들어감
        Time.timeScale = 4f;
        yield return WaitRealtime(StrongEnemyGuard.ELITE_DURATION / 4f + 0.3f);
        Time.timeScale = 1f;
        Assert.IsFalse(guard.IsActive, "지속 시간이 지나도 쉴드가 남음");
        hp = elite.curHp;
        elite.TakeDamage(Hit(AttackType.Magic));
        Assert.Less(elite.curHp, hp, "쉴드가 끝났는데 피해가 막힘");
        yield return WaitFrames(2);
        Assert.IsFalse(hpUI.immuneText.gameObject.activeInHierarchy, "쉴드가 끝났는데 면역 글씨가 남음");

        // ---- 엘리트: 상태 이상 면역 = 걸린 상태이상 즉시 해제 + 새로 안 걸림, 피해는 들어감
        current = "엘리트 상태 이상 면역";
        StatusEffectHandler eh = elite.statusEffectHandler;
        elite.ApplyStatusEffect(new SlowEffect(5f));
        Assert.Greater(eh.Effects.Count, 0, "슬로우가 안 걸림");
        guard.Activate(StrongEnemyGuard.GuardType.Debuff);
        Assert.AreEqual(0, eh.Effects.Count, "상태 이상 면역인데 걸린 상태이상이 남음");
        elite.ApplyStatusEffect(new StunEffect(2f));
        Assert.AreEqual(0, eh.Effects.Count, "상태 이상 면역인데 스턴이 걸림");
        hp = elite.curHp;
        elite.TakeDamage(Hit(AttackType.Physic));
        Assert.Less(elite.curHp, hp, "상태 이상 면역은 피해를 막지 않음");

        // 자동 발동: 소환 FIRST_DELAY 뒤, 두 종류 중 하나
        current = "자동 발동";
        Enemy elite2 = field.Instantiate(gm.stageData.GetEnemyPrefab(EnemyType.Elite, DefenceType.Armored));
        elite2.Spawn(field.GetSpawnPosition(), 4);
        elite2.maxHp = elite2.curHp = DAMAGE * 100f;
        StrongEnemyGuard guard2 = StrongEnemyGuard.Get(elite2);
        // (2026-12-29) 첫 발동 5초 → 35초(2026-12-12·15 사용자)라 그동안 걸어가면 경로 끝에 도착해 쉴드가 꺼짐(End) → 오래 스턴으로 제자리
        elite2.ApplyStatusEffect(new StunEffect(9999f));
        Time.timeScale = 5f;
        float t = 0f;
        while (!guard2.IsActive && t < StrongEnemyGuard.FIRST_DELAY / 5f + 1.5f)
        {
            t += Time.unscaledDeltaTime;
            yield return null;
        }
        Time.timeScale = 1f;
        Assert.IsTrue(guard2.IsActive, "첫 발동이 안 됨");
        CollectionAssert.Contains(StrongEnemyGuard.TYPES, guard2.Active);
        KillEnemy(elite, guard);
        KillEnemy(elite2, guard2);

        // ---- 보스: 확률 40/60, 두 종류만 나옴
        current = "보스";
        Boss boss = Object.Instantiate(gm.stageData.boss);
        boss.Spawn(field.GetSpawnPosition(), 4);
        boss.maxHp = boss.curHp = DAMAGE * 100f;
        yield return WaitFrames(2);
        StrongEnemyGuard bossGuard = StrongEnemyGuard.Get(boss);
        Assert.IsNotNull(bossGuard, "보스에 방어 스킬이 없음");
        Assert.AreEqual(StrongEnemyGuard.BOSS_DAMAGE_CHANCE, bossGuard.DamageChance, 0.0001f);
        int damageCount = 0;
        const int N = 400;
        for (int i = 0; i < N; i++)
        {
            bossGuard.TriggerForTest();
            CollectionAssert.Contains(StrongEnemyGuard.TYPES, bossGuard.Active);
            if (bossGuard.Active == StrongEnemyGuard.GuardType.Damage) damageCount++;
        }
        float ratio = damageCount / (float)N;
        Debug.Log($"[StrongEnemyGuardTest] 보스 피해 면역 비율 {ratio:P0} (기대 40%)");
        Assert.That(ratio, Is.InRange(0.3f, 0.5f), "보스 피해 면역 비율이 40% 근처가 아님");

        // 처치되면 쉴드 내림
        KillEnemy(boss, bossGuard);
        Assert.IsFalse(StrongEnemyGuard.Get(boss) != null && StrongEnemyGuard.Get(boss).IsActive, "처치됐는데 쉴드가 남음");
        yield return WaitFrames(2);

        // 일반 적엔 없음
        current = "일반 적";
        Enemy normal = field.Instantiate(gm.stageData.GetEnemyPrefab(EnemyType.Normal, DefenceType.Normal));
        normal.Spawn(field.GetSpawnPosition(), 4);
        Assert.IsNull(StrongEnemyGuard.Get(normal), "일반 적에 방어 스킬이 붙음");
        normal.TakeDamage(Kill);
    }

    static EnemyHpUI FindHpUI(Enemy enemy)
    {
        foreach (EnemyHpUI ui in Object.FindObjectsByType<EnemyHpUI>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            if (ui.Target == enemy)
                return ui;
        return null;
    }
}
