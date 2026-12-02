using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

// (2026-12-01) 근거리 휘두르기 용사(기사·제일검·드래곤 슬라이어): 무기가 타겟으로 잡은 적은 범위 끝에 있어도 칼이 닿아야 함
// 이전 버그: 타겟 탐색은 적 충돌 범위(몸통) 기준, 칼 판정은 적 중심 기준 → 몸통 끝만 걸친 적(특히 엘리트·보스)이 빗나감
public class HeroSwingHitPlayTest : InGamePlayTestBase
{
    static readonly DamageData KILL = new DamageData { damage = 1e12f, attackType = AttackType.Chaos };

    [UnityTest]
    public IEnumerator MeleeSwing_HitsTargetAtRangeEdge()
    {
        if (!Application.isPlaying) { BeforeEnterPlayMode(); yield return new EnterPlayMode(); }
        yield return WaitGameStart();
        yield return Body();
        AssertNoErrors();
    }

    IEnumerator Body()
    {
        Slime slime = Slime.Instance;
        foreach (AbilityData heroData in GameTestUtil.Heroes().Where(h => h.prefab is KnightHero || h.prefab is SwordmasterHero || h.prefab is DragonSlayerHero))
        {
            HeroSlimeAbility hero = GameTestUtil.EquipHero(heroData, 1, false);
            Assert.IsNotNull(hero, heroData.name);
            yield return WaitFrames(3);
            foreach (EnemyType type in new[] { EnemyType.Normal, EnemyType.Elite, EnemyType.Boss })
            {
                Assert.AreEqual(1, GameTestUtil.SpawnEnemies(type, DefenceType.Normal, 1), $"{type} 소환 실패");
                Enemy enemy = EnemyFieldController.Instance.GetTargetEnemies().Last(e => e != null && e.enemyType == type);
                Enemy.FreezeAll(9999f);
                yield return WaitRealtime(0.4f); // 등장 연출(0.15초) 동안은 충돌 범위가 꺼져 있음

                // 슬라임 → 화면 가운데 방향으로, 무기가 이 적을 타겟으로 잡는 가장 먼 자리에 둠
                Vector2 center = slime.transform.position;
                Vector2 dirOut = ((Vector2)Camera.main.transform.position - center);
                dirOut = dirOut.sqrMagnitude < 0.01f ? Vector2.right : dirOut.normalized;
                float far = 0f;
                for (float d = 0.2f; d < 8f; d += 0.05f)
                {
                    enemy.transform.position = center + dirOut * d;
                    Physics2D.SyncTransforms();
                    if (slime.weapon.FindTarget() == enemy.transform)
                        far = d;
                }
                Assert.Greater(far, 0f, $"{hero.GetType().Name}/{type}: 무기가 타겟을 못 찾음");
                enemy.transform.position = center + dirOut * (far - 0.02f);
                Physics2D.SyncTransforms();
                Assert.AreEqual(enemy.transform, slime.weapon.FindTarget(), $"{hero.GetType().Name}/{type}: 타겟");

                float before = enemy.CurHp;
                Assert.IsTrue(hero.TryAttack(slime.weapon.GetAttackDirection()));
                yield return WaitFrames(1);
                Assert.Less(enemy.CurHp, before, $"{hero.GetType().Name}/{type}: 범위 끝({far:0.00}) 타겟에 칼이 안 닿음");

                Enemy.ClearFreezeAll();
                enemy.TakeDamage(KILL);
                yield return WaitRealtime(0.3f);
            }
        }
    }
}
