using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

// (2026-12-08 사용자) 출혈 표시: 적 공용 StatusEffect.prefab의 "Bleed" 오브젝트가 출혈이 걸리면 켜지고 파티클이 재생되는지,
//   끝나면 꺼지는지, 다시 걸면 다시 재생되는지 (일반 4종 방어 타입 · 엘리트 · 보스)
public class BleedViewPlayTest : InGamePlayTestBase
{
    [UnityTest]
    public IEnumerator Bleed_ActivatesAndPlaysParticles()
    {
        if (!Application.isPlaying) { BeforeEnterPlayMode(); yield return new EnterPlayMode(); }
        yield return WaitGameStart();
        yield return Body();
        AssertNoErrors();
    }

    IEnumerator Body()
    {
        GameManager gm = GameManager.Instance;
        EnemyFieldController field = EnemyFieldController.Instance;
        Time.timeScale = 1f;

        var targets = new List<(string name, Enemy enemy)>();
        foreach (DefenceType d in new[] { DefenceType.Normal, DefenceType.Armored, DefenceType.Ethereal, DefenceType.Light })
        {
            Enemy e = field.Instantiate(gm.stageData.GetEnemyPrefab(EnemyType.Normal, d));
            Transform[] route = field.NextNormalRoute();
            e.Spawn(route[0].position, 0);
            e.SetRoute(route);
            targets.Add(($"일반 {d}", e));
        }
        Enemy elite = field.Instantiate(gm.stageData.GetEnemyPrefab(EnemyType.Elite, DefenceType.Normal));
        elite.Spawn(field.GetSpawnPosition(), 4);
        targets.Add(("엘리트", elite));
        Boss boss = Object.Instantiate(gm.stageData.boss);
        boss.Spawn(field.GetSpawnPosition(), 0);
        targets.Add(("보스", boss));

        foreach (var t in targets)
        {
            t.enemy.maxHp = t.enemy.curHp = 1000000f;
            var guard = StrongEnemyGuard.Get(t.enemy);
            if (guard != null) guard.enabled = false; // 너프 면역이 출혈을 막지 않게
        }
        yield return WaitFrames(2);

        // 표시 오브젝트 확인 (프리팹 "Bleed" = BleedDropsView가 아닌 것)
        var views = new Dictionary<Enemy, StatusEffectView>();
        foreach (var t in targets)
        {
            current = t.name;
            StatusEffectView view = null;
            foreach (var v in t.enemy.GetComponentsInChildren<StatusEffectView>(true))
                if (v.effectKey == BleedEffect.EFFECT_KEY) { view = v; break; }
            Assert.IsNotNull(view, $"{t.name}: Bleed 표시 없음");
            Assert.IsFalse(view is BleedDropsView, $"{t.name}: 프리팹 Bleed가 아니라 코드 핏방울(BleedDropsView)을 씀");
            Assert.IsNotNull(view.GetComponentInChildren<ParticleSystem>(true), $"{t.name}: Bleed 아래 파티클 없음");
            Assert.IsFalse(view.gameObject.activeSelf, $"{t.name}: 출혈 전인데 Bleed가 켜져 있음");
            views[t.enemy] = view;
        }

        // 1회차: 걸기 → 켜짐 + 파티클 재생
        for (int round = 1; round <= 2; round++)
        {
            foreach (var t in targets)
                t.enemy.statusEffectHandler.Apply(new BleedEffect(BleedEffect.DURATION, 1f));
            yield return WaitRealtime(0.4f);
            foreach (var t in targets)
            {
                current = $"{t.name} {round}회차";
                StatusEffectView view = views[t.enemy];
                Assert.IsTrue(t.enemy.statusEffectHandler.HasEffect(BleedEffect.EFFECT_KEY), $"{current}: 출혈이 안 걸림");
                Assert.IsTrue(view.gameObject.activeInHierarchy, $"{current}: Bleed 오브젝트가 안 켜짐");
                foreach (var ps in view.GetComponentsInChildren<ParticleSystem>(true))
                {
                    Assert.IsTrue(ps.isPlaying, $"{current}: 파티클 {ps.name} 재생 안 됨");
                    Assert.Greater(ps.particleCount, 0, $"{current}: 파티클 {ps.name} 입자 0개");
                }
                Debug.Log($"[BleedViewTest] {current}: 켜짐 · 파티클 {view.GetComponentInChildren<ParticleSystem>().particleCount}개 · 크기 {view.transform.localScale}");
            }

            // 중첩 (켜져 있는 동안 또 걸기) → 계속 재생
            foreach (var t in targets)
                t.enemy.statusEffectHandler.Apply(new BleedEffect(BleedEffect.DURATION, 2f));
            yield return WaitRealtime(0.2f);
            foreach (var t in targets)
                foreach (var ps in views[t.enemy].GetComponentsInChildren<ParticleSystem>(true))
                    Assert.IsTrue(ps.isPlaying, $"{t.name} {round}회차 중첩: 파티클 멈춤");

            // 끝나면 꺼짐
            yield return WaitRealtime(BleedEffect.DURATION + 0.3f);
            foreach (var t in targets)
            {
                current = $"{t.name} {round}회차 종료";
                Assert.IsFalse(t.enemy.statusEffectHandler.HasEffect(BleedEffect.EFFECT_KEY), $"{current}: 출혈이 안 끝남");
                Assert.IsFalse(views[t.enemy].gameObject.activeSelf, $"{current}: Bleed 오브젝트가 안 꺼짐");
            }
        }

    }
}
