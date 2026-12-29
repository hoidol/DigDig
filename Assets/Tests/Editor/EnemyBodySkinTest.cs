using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.TestTools;

// (2026-11-30) 일반 적 몸 그림 = wave마다 교체 (Resources/Enemy/Normal/{방어 타입}/{시작 waveIdx}_{이름}, EnemyBodySkin)
public class EnemyBodySkinRuleTest
{
    static readonly DefenceType[] TYPES = { DefenceType.Normal, DefenceType.Armored, DefenceType.Ethereal, DefenceType.Light };

    [Test]
    public void Pick_ByStartWave()
    {
        Assert.IsTrue(EnemyBodySkin.TryParseStartWave("5_Wolf_Gray", out int s));
        Assert.AreEqual(5, s);
        Assert.IsFalse(EnemyBodySkin.TryParseStartWave("Wolf_Gray", out _));

        var list = EnemyBodySkin.GetEntries(DefenceType.Normal);
        Assert.AreEqual("0_Skeleton_Soldier", EnemyBodySkin.Pick(list, 0).name);
        Assert.AreEqual("0_Skeleton_Soldier", EnemyBodySkin.Pick(list, 4).name);
        Assert.AreEqual("5_Wolf_Gray", EnemyBodySkin.Pick(list, 5).name);
        Assert.AreEqual("5_Wolf_Gray", EnemyBodySkin.Pick(list, 9).name);
        Assert.AreEqual("10_HornRabbit_Demon", EnemyBodySkin.Pick(list, 10).name);
        Assert.AreEqual(list.Last().prefab, EnemyBodySkin.Pick(list, 999), "마지막 그림은 끝까지");
    }

    // (2026-12-15) 게임 중 그림 1개만 읽기(EnemyBodySkinIndex)가 폴더 전체(LoadAll)와 같은 그림을 고르는지 = 목록이 최신인지
    [Test]
    public void Index_PicksSameAsFolder()
    {
        var index = Resources.Load<EnemyBodySkinIndex>(EnemyBodySkin.INDEX_PATH);
        Assert.IsNotNull(index, $"Resources/{EnemyBodySkin.INDEX_PATH} 없음 → 메뉴 Tools/Enemy/Rebuild Enemy Body Skin Index");
        foreach (DefenceType type in TYPES)
        {
            for (int w = 0; w < GameSetting.LAST_WAVE; w++)
            {
                Assert.AreEqual(EnemyBodySkin.Pick(EnemyBodySkin.GetEntries(type), w), EnemyBodySkin.GetPrefab(type, w), $"일반 {type} wave {w}");
                Assert.AreEqual(EnemyBodySkin.Pick(EnemyBodySkin.GetEliteEntries(type), w), EnemyBodySkin.GetElitePrefab(type, w), $"엘리트 {type} wave {w}");
            }
        }
        for (int order = 0; order < 10; order++)
            Assert.AreEqual(EnemyBodySkin.Pick(EnemyBodySkin.GetBossEntries(), order), EnemyBodySkin.GetBossPrefab(order), $"보스 stage {order}");
    }

    // 방어 타입마다 wave 0부터 그림이 있고, 그림마다 Animator + Walk·Dead 상태 + 좌우 = 스케일 x 양수 (2026-12-03 그림은 모두 왼쪽을 보고, 오른쪽은 Enemy.UpdateFacing이 뒤집음)
    [Test]
    public void AllImages_HaveWalkDead_AndFacing()
    {
        foreach (DefenceType type in TYPES)
        {
            var list = EnemyBodySkin.GetEntries(type);
            Assert.IsNotEmpty(list, $"{type}: Resources/Enemy/Normal/{type} 그림 없음");
            Assert.AreEqual(0, list[0].startWave, $"{type}: wave 0 그림 없음");
            foreach (var e in list)
            {
                string label = $"{type}/{e.prefab.name}";
                Animator an = e.prefab.GetComponentInChildren<Animator>(true);
                Assert.IsNotNull(an, $"{label}: Animator 없음");
                var ac = an.runtimeAnimatorController as AnimatorController;
                Assert.IsNotNull(ac, $"{label}: AnimatorController 없음");
                string[] states = ac.layers[0].stateMachine.states.Select(x => x.state.name).ToArray();
                Assert.Contains("Walk", states, $"{label}: Walk 상태 없음");
                Assert.Contains("Dead", states, $"{label}: Dead 상태 없음");
                Assert.Greater(e.prefab.transform.localScale.x, 0f, $"{label}: 스케일 x가 음수 → 다른 적과 반대 방향을 봄 (양수로)");
            }
        }
    }
}

public class EnemyBodySkinEliteRuleTest
{
    // (2026-11-30) 엘리트 그림 = Resources/Enemy/Elite/{방어 타입}/{시작 waveIdx}_{이름} + 방어 타입마다 엘리트 적 프리팹이 스테이지에 등록
    [Test]
    public void EliteImages_AndPrefabs()
    {
        foreach (DefenceType type in new[] { DefenceType.Normal, DefenceType.Armored, DefenceType.Ethereal, DefenceType.Light })
        {
            var list = EnemyBodySkin.GetEliteEntries(type);
            Assert.IsNotEmpty(list, $"Elite/{type}: 그림 없음");
            Assert.AreEqual(0, list[0].startWave, $"Elite/{type}: wave 0 그림 없음");
            foreach (var e in list)
            {
                string label = $"Elite/{type}/{e.prefab.name}";
                Animator an = e.prefab.GetComponentInChildren<Animator>(true);
                Assert.IsNotNull(an, $"{label}: Animator 없음");
                string[] states = ((AnimatorController)an.runtimeAnimatorController).layers[0].stateMachine.states.Select(x => x.state.name).ToArray();
                Assert.Contains("Walk", states, $"{label}: Walk 상태 없음");
                Assert.Contains("Dead", states, $"{label}: Dead 상태 없음");
                Assert.Greater(e.prefab.transform.localScale.x, 0f, $"{label}: 스케일 x가 음수 → 다른 적과 반대 방향을 봄 (양수로)");
            }
            string path = $"Assets/3.Prefabs/Stage/0/Enemy/EliteEnemy/{type}EliteEnemy.prefab";
            var go = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Assert.IsNotNull(go, $"{path} 없음");
            Enemy enemy = go.GetComponent<Enemy>();
            Assert.AreEqual(EnemyType.Elite, enemy.enemyType, path);
            Assert.AreEqual(type, enemy.defenceType, path);
            Assert.AreEqual(EnemyDefence.GetDefenceClass(type), go.GetComponent<EnemyDefence>().GetType(), path);
        }
    }
}

public class EnemyBodySkinBossRuleTest
{
    // 보스 그림 = Resources/Enemy/Boss/{스테이지 order}_{이름}: 스테이지 1(order 0)부터 있고 Walk·Dead, 보스 EnemyBody·그림 모두 스케일 x 양수
    [Test]
    public void BossImages_ByStage()
    {
        var list = EnemyBodySkin.GetBossEntries();
        Assert.IsNotEmpty(list, "Resources/Enemy/Boss 그림 없음");
        Assert.AreEqual(0, list[0].startWave, "스테이지 1(order 0) 보스 그림 없음");
        Assert.AreEqual("0_Reaper_Blood", EnemyBodySkin.GetBossPrefab(0).name);
        Assert.AreEqual(list.Last().prefab, EnemyBodySkin.GetBossPrefab(99), "번호가 없는 스테이지 = 그보다 작은 번호 중 가장 큰 것");
        foreach (var e in list)
        {
            Animator an = e.prefab.GetComponentInChildren<Animator>(true);
            Assert.IsNotNull(an, $"Boss/{e.prefab.name}: Animator 없음");
            string[] states = ((AnimatorController)an.runtimeAnimatorController).layers[0].stateMachine.states.Select(x => x.state.name).ToArray();
            Assert.Contains("Walk", states, $"Boss/{e.prefab.name}: Walk 상태 없음");
            Assert.Contains("Dead", states, $"Boss/{e.prefab.name}: Dead 상태 없음");
        }
    }
}

public class EnemyBodySkinPlayTest : InGamePlayTestBase
{
    static readonly DamageData KILL = new DamageData { damage = 1e12f, attackType = AttackType.Chaos };

    [UnityTest]
    public IEnumerator Spawn_SwapsBodyByWave_WalkThenDead()
    {
        if (!Application.isPlaying) { BeforeEnterPlayMode(); yield return new EnterPlayMode(); }
        yield return WaitGameStart();
        yield return Body();
        yield return EliteBody();
        yield return BossBody();
        yield return GalleryBody();
        AssertNoErrors();
    }

    // (2026-12-03) 풀링 찌그러짐: Dead 재생 중 꺼진 적의 그림 뼈(크기·회전·위치)가 처음 모습(그림 프리팹)으로 돌아왔는지 + 좌우 방향
    [UnityTest]
    public IEnumerator Pool_ResetsPoseAfterDead_AndFacing()
    {
        if (!Application.isPlaying) { BeforeEnterPlayMode(); yield return new EnterPlayMode(); }
        yield return WaitGameStart();
        yield return PoolPoseBody();
        AssertNoErrors();
    }

    IEnumerator PoolPoseBody()
    {
        current = "풀링 자세";
        Assert.AreEqual(1, GameTestUtil.SpawnEnemies(EnemyType.Normal, DefenceType.Normal, 1), "소환 실패");
        Enemy enemy = EnemyFieldController.Instance.activeEnemies.LastOrDefault(x => x != null && x.enemyType == EnemyType.Normal);
        Assert.IsNotNull(enemy);
        foreach (var e in EnemyBodySkin.GetEntries(DefenceType.Normal))
        {
            current = "풀링 자세 " + e.prefab.name;
            enemy.Spawn(enemy.transform.position, e.startWave);
            yield return WaitRealtime(0.2f);
            Assert.AreEqual(e.prefab.name, enemy.BodySkinName);

            // 그림은 왼쪽을 봄 → 오른쪽으로 가면 뒤집힘 (프리팹 크기는 양수)
            enemy.UpdateFacing(Vector2.right);
            Assert.Less(enemy.animator.transform.lossyScale.x, 0f, $"{e.prefab.name}: 오른쪽으로 갈 때 안 뒤집힘");
            enemy.UpdateFacing(Vector2.left);
            Assert.Greater(enemy.animator.transform.lossyScale.x, 0f, $"{e.prefab.name}: 왼쪽으로 갈 때 뒤집힘");

            enemy.TakeDamage(KILL);
            float wait = 0f;
            while (enemy.gameObject.activeSelf && wait < 5f)
            {
                yield return null;
                wait += Time.unscaledDeltaTime;
            }
            // (2026-12-29) 원인 확인용 정보 추가 (체력·Dying·timeScale·애니 상태)
            Assert.IsFalse(enemy.gameObject.activeSelf, $"{e.prefab.name}: Dead 뒤 안 꺼짐 (hp {enemy.CurHp}, IsDying {enemy.IsDying}, timeScale {Time.timeScale}, Dead 상태 {(enemy.animator != null && enemy.animator.GetCurrentAnimatorStateInfo(0).shortNameHash == Enemy.DEAD_ANIM_HASH)}, playing {GameManager.Instance.isPlaying})");
            AssertSamePose(e.prefab.transform, enemy.animator.transform, e.prefab.name);
        }
    }

    // 그림 프리팹과 지금 그림의 자식 뼈를 경로로 짝지어 크기·회전·위치 비교 (루트는 제외)
    static void AssertSamePose(Transform expectRoot, Transform actualRoot, string label)
    {
        foreach (Transform exp in expectRoot.GetComponentsInChildren<Transform>(true))
        {
            if (exp == expectRoot)
                continue;
            string path = AnimationUtility.CalculateTransformPath(exp, expectRoot);
            Transform act = actualRoot.Find(path);
            Assert.IsNotNull(act, $"{label}: {path} 없음");
            Assert.Less(Vector3.Distance(exp.localScale, act.localScale), 0.01f, $"{label}: {path} 크기 {act.localScale} (처음 {exp.localScale}) → 찌그러진 채 남음");
            Assert.Less(Quaternion.Angle(exp.localRotation, act.localRotation), 0.5f, $"{label}: {path} 회전이 처음과 다름");
            Assert.Less(Vector3.Distance(exp.localPosition, act.localPosition), 0.01f, $"{label}: {path} 위치가 처음과 다름");
        }
    }

    // 테스트 도구 "그림 전부 보기": 그림 수만큼 적이 서고, 적마다 그 그림
    IEnumerator GalleryBody()
    {
        foreach (var (type, def) in new[] { (EnemyType.Normal, DefenceType.Armored), (EnemyType.Elite, DefenceType.Light), (EnemyType.Boss, DefenceType.Normal) })
        {
            current = $"그림 전부 보기 {type} {def}";
            EnemyFieldController.Instance.ClearAllForTest();
            foreach (Boss b in Object.FindObjectsByType<Boss>(FindObjectsSortMode.None))
                Object.Destroy(b.gameObject);
            yield return WaitRealtime(0.2f);
            var entries = type == EnemyType.Boss ? EnemyBodySkin.GetBossEntries()
                : type == EnemyType.Elite ? EnemyBodySkin.GetEliteEntries(def) : EnemyBodySkin.GetEntries(def);
            var list = GameTestUtil.SpawnSkinGallery(type, def);
            Assert.AreEqual(entries.Count, list.Count, $"{type} {def}: 세운 수");
            yield return WaitRealtime(0.3f);
            var skins = Object.FindObjectsByType<Enemy>(FindObjectsSortMode.None)
                .Where(x => x.gameObject.activeInHierarchy && x.enemyType == type).Select(x => x.BodySkinName).ToList();
            foreach (var e in entries)
                CollectionAssert.Contains(skins, e.prefab.name, $"{type} {def}: {e.prefab.name} 안 보임");
        }
        Enemy.ClearFreezeAll();
        EnemyFieldController.Instance.ClearAllForTest();
        foreach (Boss b in Object.FindObjectsByType<Boss>(FindObjectsSortMode.None))
            Object.Destroy(b.gameObject);
    }

    // 엘리트: 방어 타입마다 그 방어 타입 엘리트 프리팹 + 그림이 wave별로 바뀌고 Walk → 처치 Dead
    IEnumerator EliteBody()
    {
        foreach (DefenceType type in new[] { DefenceType.Normal, DefenceType.Armored, DefenceType.Ethereal, DefenceType.Light })
        {
            current = "Elite " + type;
            Assert.AreEqual(1, GameTestUtil.SpawnEnemies(EnemyType.Elite, type, 1), $"엘리트 {type}: 소환 실패");
            Enemy elite = EnemyFieldController.Instance.activeEnemies.LastOrDefault(x => x != null && x.enemyType == EnemyType.Elite);
            Assert.IsNotNull(elite, $"엘리트 {type}: 없음");
            Assert.AreEqual(type, elite.DefenceType, $"엘리트 {type}: 방어 타입");
            Enemy.FreezeAll(9999f);
            foreach (var e in EnemyBodySkin.GetEliteEntries(type))
            {
                elite.Spawn(elite.transform.position, e.startWave);
                yield return WaitRealtime(0.25f);
                Transform bodyRoot = elite.GetComponentsInChildren<Transform>(true).First(t => t.name == "EnemyBody");
                var shown = bodyRoot.Cast<Transform>().Where(t => t.gameObject.activeSelf).Select(t => t.name).ToArray();
                Assert.AreEqual(new[] { e.prefab.name }, shown, $"엘리트 {type} wave {e.startWave}: 켜진 그림");
                Assert.AreEqual(Enemy.WALK_ANIM_HASH, elite.animator.GetCurrentAnimatorStateInfo(0).shortNameHash, $"엘리트 {type}/{e.prefab.name}: Walk가 아님");
            }
            elite.TakeDamage(KILL);
            yield return WaitRealtime(0.1f);
            Assert.AreEqual(Enemy.DEAD_ANIM_HASH, elite.animator.GetCurrentAnimatorStateInfo(0).shortNameHash, $"엘리트 {type}: 처치 뒤 Dead가 아님");
            Enemy.ClearFreezeAll();
            yield return WaitRealtime(0.5f);
        }
    }

    // 보스: 지금 스테이지 번호의 그림으로 바뀌고 Walk → 처치 Dead → 비활성화
    IEnumerator BossBody()
    {
        current = "Boss";
        Assert.AreEqual(1, GameTestUtil.SpawnEnemies(EnemyType.Boss, DefenceType.Normal, 1), "보스 소환 실패");
        yield return WaitRealtime(0.3f);
        Boss boss = Object.FindObjectsByType<Boss>(FindObjectsSortMode.None).FirstOrDefault(b => b.gameObject.activeInHierarchy);
        Assert.IsNotNull(boss, "보스 없음");
        GameObject expect = EnemyBodySkin.GetBossPrefab(GameManager.Instance.stageData.order);
        Transform bodyRoot = boss.GetComponentsInChildren<Transform>(true).First(t => t.name == "EnemyBody");
        var shown = bodyRoot.Cast<Transform>().Where(t => t.gameObject.activeSelf).Select(t => t.name).ToArray();
        Assert.AreEqual(new[] { expect.name }, shown, "보스 그림");
        Assert.IsFalse(bodyRoot.GetComponent<SpriteRenderer>().enabled, "예전 보스 한 장 그림이 켜져 있음");
        Assert.Greater(bodyRoot.localScale.x * expect.transform.localScale.x, 0f, "보스 좌우가 다른 적과 반대 (EnemyBody·그림 모두 양수)");
        Assert.AreEqual(expect.name, boss.animator.gameObject.name);
        Assert.AreEqual(Enemy.WALK_ANIM_HASH, boss.animator.GetCurrentAnimatorStateInfo(0).shortNameHash, "보스가 Walk가 아님");
        boss.TakeDamage(KILL);
        yield return WaitRealtime(0.1f);
        Assert.AreEqual(Enemy.DEAD_ANIM_HASH, boss.animator.GetCurrentAnimatorStateInfo(0).shortNameHash, "보스 처치 뒤 Dead가 아님");
        double end = UnityEditor.EditorApplication.timeSinceStartup + (Enemy.DEAD_ANIM_MAX_TIME + 1f) / Mathf.Max(0.1f, Time.timeScale);
        while (boss.gameObject.activeSelf && UnityEditor.EditorApplication.timeSinceStartup < end)
            yield return WaitRealtime(0f);
        Assert.IsFalse(boss.gameObject.activeSelf, "보스 Dead 뒤 비활성화 안 됨");
    }

    IEnumerator Body()
    {
        foreach (DefenceType type in new[] { DefenceType.Normal, DefenceType.Armored, DefenceType.Ethereal, DefenceType.Light })
        {
            current = type.ToString();
            Assert.AreEqual(1, GameTestUtil.SpawnEnemies(EnemyType.Normal, type, 1), $"{type}: 적 소환 실패");
            Enemy enemy = EnemyFieldController.Instance.activeEnemies.LastOrDefault(x => x != null && x.DefenceType == type && x.enemyType == EnemyType.Normal);
            Assert.IsNotNull(enemy, $"{type}: 소환한 적 없음");
            Enemy.FreezeAll(9999f);

            // 그림마다 그 시작 wave로 다시 소환 (같은 적 재사용 = 풀링과 같음) → 그 그림만 켜지고 Walk
            foreach (var e in EnemyBodySkin.GetEntries(type))
            {
                enemy.Spawn(enemy.transform.position, e.startWave);
                yield return WaitRealtime(0.25f);
                Transform bodyRoot = enemy.GetComponentsInChildren<Transform>(true).First(t => t.name == "EnemyBody");
                var shown = bodyRoot.Cast<Transform>().Where(t => t.gameObject.activeSelf).Select(t => t.name).ToArray();
                Assert.AreEqual(new[] { e.prefab.name }, shown, $"{type} wave {e.startWave}: 켜진 그림");
                Assert.IsNotNull(enemy.animator);
                Assert.AreEqual(e.prefab.name, enemy.animator.gameObject.name, $"{type} wave {e.startWave}: Animator가 새 그림 것이 아님");
                Assert.AreEqual(Enemy.WALK_ANIM_HASH, enemy.animator.GetCurrentAnimatorStateInfo(0).shortNameHash, $"{type}/{e.prefab.name}: 소환 뒤 Walk가 아님");
            }

            // 처치 → Dead 재생 (마지막 그림)
            enemy.TakeDamage(KILL);
            yield return WaitRealtime(0.1f);
            Assert.AreEqual(Enemy.DEAD_ANIM_HASH, enemy.animator.GetCurrentAnimatorStateInfo(0).shortNameHash, $"{type}: 처치 뒤 Dead가 아님");
            Enemy.ClearFreezeAll();
            yield return WaitRealtime(0.5f);
        }
    }
}
