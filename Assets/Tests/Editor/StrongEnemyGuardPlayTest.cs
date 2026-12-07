using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

// (2026-12-07) 강적 방어 스킬(StrongEnemyGuard): 엘리트 = 내성 공격 타입 면역, 보스 = 물리·마법·진동·너프 면역 중 랜덤
public class StrongEnemyGuardRuleTest
{
    // 엘리트 면역 = 방어 타입의 내성(가장 낮은 배율) 공격 타입
    [TestCase(DefenceType.Normal, AttackType.Magic)]
    [TestCase(DefenceType.Armored, AttackType.Physic)]
    [TestCase(DefenceType.Ethereal, AttackType.Magic)]
    [TestCase(DefenceType.Light, AttackType.Vibration)]
    public void EliteImmune_IsResistType(DefenceType defence, AttackType expected)
    {
        Assert.AreEqual(expected, StrongEnemyGuard.GetResistAttackType(defence));
    }

    [Test]
    public void Translations()
    {
        foreach (StrongEnemyGuard.GuardType t in StrongEnemyGuard.BOSS_TYPES)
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

    IEnumerator Body()
    {
        GameManager gm = GameManager.Instance;
        EnemyFieldController field = EnemyFieldController.Instance;

        // ---- 엘리트 (중갑 = 마법 면역)
        current = "엘리트";
        Enemy elite = field.Instantiate(gm.stageData.GetEnemyPrefab(EnemyType.Elite, DefenceType.Normal));
        elite.Spawn(field.GetSpawnPosition(), 4);
        elite.maxHp = elite.curHp = DAMAGE * 100f;
        yield return WaitFrames(2);
        StrongEnemyGuard guard = StrongEnemyGuard.Get(elite);
        Assert.IsNotNull(guard, "엘리트에 방어 스킬이 없음");
        Assert.IsFalse(guard.IsActive, "소환 직후엔 쉴드 없음");

        guard.TriggerForTest();
        Assert.AreEqual(StrongEnemyGuard.GuardType.Magic, guard.Active, "중갑 엘리트 = 마법 면역");
        Assert.AreEqual(StrongEnemyGuard.ELITE_DURATION, guard.RemainTime, 0.01f);
        float hp = elite.curHp;
        elite.TakeDamage(Hit(AttackType.Magic));
        Assert.AreEqual(hp, elite.curHp, 0.001f, "마법 피해가 들어감");
        elite.TakeDamage(Hit(AttackType.Physic));
        Assert.Less(elite.curHp, hp, "물리 피해는 들어가야 함");
        hp = elite.curHp;
        elite.TakeDamage(Hit(AttackType.Chaos));
        Assert.Less(elite.curHp, hp, "카오스는 막지 않음");
        Transform shield = elite.transform.Find("ImmuneShield(Clone)");
        Assert.IsNotNull(shield, "쉴드 이펙트 없음");
        Assert.IsTrue(shield.gameObject.activeSelf);

        // 머리 위 "마법 면역"
        yield return WaitFrames(2);
        EnemyHpUI hpUI = FindHpUI(elite);
        Assert.IsNotNull(hpUI, "엘리트 체력바 없음");
        Assert.IsNotNull(hpUI.immuneText, "큰 체력바에 ImmuneText 연결 없음");
        Assert.IsTrue(hpUI.immuneText.gameObject.activeInHierarchy, "면역 글씨가 안 보임");
        Assert.AreEqual(StrongEnemyGuard.GetLabel(StrongEnemyGuard.GuardType.Magic), hpUI.immuneText.text);

        // 시간이 지나면 풀림 → 마법 피해 들어감, 글씨 숨김
        Time.timeScale = 4f;
        yield return WaitRealtime(StrongEnemyGuard.ELITE_DURATION / 4f + 0.3f);
        Time.timeScale = 1f;
        Assert.IsFalse(guard.IsActive, "지속 시간이 지나도 쉴드가 남음");
        hp = elite.curHp;
        elite.TakeDamage(Hit(AttackType.Magic));
        Assert.Less(elite.curHp, hp, "쉴드가 끝났는데 마법 피해가 막힘");
        yield return WaitFrames(2);
        Assert.IsFalse(hpUI.immuneText.gameObject.activeInHierarchy, "쉴드가 끝났는데 면역 글씨가 남음");

        // 자동 발동: 소환 FIRST_DELAY 뒤
        current = "자동 발동";
        Enemy elite2 = field.Instantiate(gm.stageData.GetEnemyPrefab(EnemyType.Elite, DefenceType.Armored));
        elite2.Spawn(field.GetSpawnPosition(), 4);
        elite2.maxHp = elite2.curHp = DAMAGE * 100f;
        StrongEnemyGuard guard2 = StrongEnemyGuard.Get(elite2);
        Time.timeScale = 5f;
        float t = 0f;
        while (!guard2.IsActive && t < StrongEnemyGuard.FIRST_DELAY / 5f + 1.5f)
        {
            t += Time.unscaledDeltaTime;
            yield return null;
        }
        Time.timeScale = 1f;
        Assert.IsTrue(guard2.IsActive, "첫 발동이 안 됨");
        Assert.AreEqual(StrongEnemyGuard.GuardType.Physic, guard2.Active, "중장갑 엘리트 = 물리 면역");
        elite.TakeDamage(KILL);
        elite2.TakeDamage(KILL);

        // ---- 보스: 너프 면역 = 걸린 상태이상 해제 + 새로 안 걸림
        current = "보스";
        Boss boss = Object.Instantiate(gm.stageData.boss);
        boss.Spawn(field.GetSpawnPosition(), 4);
        boss.maxHp = boss.curHp = DAMAGE * 100f;
        yield return WaitFrames(2);
        StrongEnemyGuard bossGuard = StrongEnemyGuard.Get(boss);
        Assert.IsNotNull(bossGuard, "보스에 방어 스킬이 없음");
        StatusEffectHandler handler = boss.GetComponent<StatusEffectHandler>() ?? boss.gameObject.AddComponent<StatusEffectHandler>();
        boss.ApplyStatusEffect(new SlowEffect(5f));
        Assert.Greater(handler.Effects.Count, 0, "슬로우가 안 걸림");
        bossGuard.Activate(StrongEnemyGuard.GuardType.Debuff);
        Assert.AreEqual(0, handler.Effects.Count, "너프 면역인데 걸린 상태이상이 남음");
        boss.ApplyStatusEffect(new StunEffect(2f));
        Assert.AreEqual(0, handler.Effects.Count, "너프 면역인데 스턴이 걸림");
        Assert.IsFalse(handler.IsStunned);
        hp = boss.curHp;
        boss.TakeDamage(Hit(AttackType.Magic));
        Assert.Less(boss.curHp, hp, "너프 면역은 피해를 막지 않음");
        // 보스 면역 종류는 4가지 중 랜덤, 연속으로 같지 않음
        var prev = bossGuard.Active;
        for (int i = 0; i < 12; i++)
        {
            bossGuard.TriggerForTest();
            CollectionAssert.Contains(StrongEnemyGuard.BOSS_TYPES, bossGuard.Active);
            Assert.AreNotEqual(prev, bossGuard.Active, "같은 면역이 연속으로 나옴");
            prev = bossGuard.Active;
        }
        // 처치되면 쉴드 내림
        boss.TakeDamage(KILL);
        boss.curHp = 0;
        Assert.IsFalse(bossGuard.IsActive || (StrongEnemyGuard.Get(boss) != null && StrongEnemyGuard.Get(boss).IsActive), "처치됐는데 쉴드가 남음");
        yield return WaitFrames(2);

        // 일반 적엔 없음
        current = "일반 적";
        Enemy normal = field.Instantiate(gm.stageData.GetEnemyPrefab(EnemyType.Normal, DefenceType.Normal));
        normal.Spawn(field.GetSpawnPosition(), 4);
        Assert.IsNull(StrongEnemyGuard.Get(normal), "일반 적에 방어 스킬이 붙음");
        normal.TakeDamage(KILL);
    }

    static EnemyHpUI FindHpUI(Enemy enemy)
    {
        foreach (EnemyHpUI ui in Object.FindObjectsByType<EnemyHpUI>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            if (ui.Target == enemy)
                return ui;
        return null;
    }
}
