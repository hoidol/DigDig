using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

// (2026-11-26) 5성 진화: 진화하는 종마다 5성 소환 → 진화 선택 창(1장) → 눌러서 진화 → 동작 클래스 붙음
// (2026-11-30) 발동 스킬 = 쿨타임이 차면 자동 발동: 쿨타임을 채우면 다음 프레임에 발동되는지 (적이 없어도, 달그락만 깃발 범위에 적이 있어야)
//   눈송이·발비마 = 적 경로를 거꾸로 가다 8번 부딪히면 사라지는지. 그다음 멈춘 적 옆에서 싸워 피해·에러 확인. 수치 = MinionEvolutionSetting
public class MinionEvolutionPlayTest : InGamePlayTestBase
{
    const float TIME_SCALE = 3f;
    const float FIGHT_TIME = 5f; // 게임 시간(초)

    [UnityTest]
    public IEnumerator AllEvolutions_SelectAndFight_NoErrors()
    {
        if (!Application.isPlaying)
        {
            BeforeEnterPlayMode();
            DataTableImporter.ImportByName("MinionData");    // 진화 이름·설명 (EvolutionName/EvolutionDesc 열)
            DataTableImporter.ImportByName("TranslateData");
            yield return new EnterPlayMode();
        }
        yield return WaitGameStart();
        yield return Body();
        AssertNoErrors();
    }

    IEnumerator Body()
    {
        if (GameManager.Instance.isBreakTime)
            GameManager.Instance.EndBreakTime();
        Time.timeScale = TIME_SCALE;
        var setting = MinionEvolutionSetting.Instance;
        Assert.IsNotNull(setting.ice.hailPrefab, "눈송이 진화 눈 프리팹 (Resources/MinionEvolutionSetting ice.hailPrefab)");

        foreach (string key in MinionEvolutionSetting.EVOLVING_KEYS)
        {
            current = key;
            Slime.Instance.health.curHp = Slime.Instance.MaxHp;
            if (!MinionManager.Instance.minionDataDic.ContainsKey(key))
            {
                Debug.LogWarning($"[EvolutionTest] {key} 데이터 없음 → 건너뜀");
                continue;
            }
            GameTestUtil.ClearFieldMinions();
            ClearEnemies();
            yield return WaitFrames(2);

            Tile tile = GetCenterFreeTile();
            Assert.IsNotNull(tile, "빈 타일 없음");
            Minion minion = SpawnMinion(key, tile, MinionData.MAX_MERGE_LEVEL);
            yield return WaitFrames(3);

            // 진화 선택 창: 1장, 누르면 진화 (요청은 한 프레임 뒤에 처리 → 최대 1초 기다림)
            var canvas = MinionEvolutionCanvas.Instance;
            for (double end = UnityEditor.EditorApplication.timeSinceStartup + 1.0; UnityEditor.EditorApplication.timeSinceStartup < end && !canvas.panel.activeInHierarchy;)
                yield return null;
            Assert.IsTrue(canvas.panel.activeInHierarchy, $"{key}: 진화 선택 창이 안 뜸 (lv {minion.mergeLevel}, CanEvolve {minion.CanEvolve}, isEvolved {minion.isEvolved}, active {minion.gameObject.activeInHierarchy}, 갈래 {minion.minionData.GetEvolutions().Count}, 타입 {minion.GetType().Name}, 진화 동작 {minion.EvolutionAbility})");
            var shown = canvas.options.Where(o => o.gameObject.activeSelf).ToArray();
            Assert.AreEqual(1, shown.Length, $"{key}: 진화 선택지 1장");
            StringAssert.DoesNotContain("{", shown[0].descText.text, $"{key}: 설명 수치 자리 남음");
            Assert.IsNotEmpty(shown[0].descText.text, $"{key}: 진화 설명 (MinionData.csv EvolutionDesc)");
            shown[0].button.onClick.Invoke();
            yield return WaitFrames(2);
            yield return WaitRealtime(0.1f);
            Assert.IsTrue(minion.isEvolved, $"{key}: 눌렀는데 진화 안 됨");
            Assert.IsNotNull(minion.EvolutionAbility, $"{key}: 진화 동작 없음");
            Assert.AreEqual(setting.Get(key).BehaviourType, minion.EvolutionAbility.GetType(), $"{key}: 진화 동작 클래스");
            Assert.IsFalse(canvas.panel.activeInHierarchy, $"{key}: 진화 후 창이 안 닫힘");

            // (2026-11-30) 발동 스킬 = 쿨타임이 차면 자동 발동
            ActiveSkillEvolution active = minion.EvolutionAbility as ActiveSkillEvolution;
            if (active != null)
            {
                if (GameManager.Instance.isBreakTime)
                    GameManager.Instance.EndBreakTime();
                Assert.IsTrue(active.HasActiveSkill);
                if (key == "Ice" || key == "Mine")
                {
                    yield return ReverseRouteSkill(key, active);
                    // (2026-12-03) 그 단계에서 깔린 지뢰가 남아 지뢰 수 상한이 차면 아래 전투에서 새로 못 던짐 → 치움
                    foreach (Mine mine in Object.FindObjectsByType<Mine>(FindObjectsSortMode.None))
                        mine.SendMessage("Release", SendMessageOptions.DontRequireReceiver);
                    // (2026-12-03) 출발 지점까지 다 가는 동안 wave 소환이 끝나 적을 치우면 브레이크타임이 됨 → 다시 wave로
                    yield return WaitFrames(2);
                    if (GameManager.Instance.isBreakTime)
                        GameManager.Instance.EndBreakTime();
                }
                else
                {
                    active.FillCooldownForTest();
                    yield return WaitRealtime(0.1f); // 게임 프레임이 돌도록 (EditMode의 yield null은 게임 프레임 보장 X)
                    if (key == "Rob") // 깃발 범위에 적이 없으면 대기 (적을 놓은 뒤 아래에서 확인)
                        Assert.IsTrue(!active.IsActiveSkillRunning && active.ActiveSkillProgress >= 1f, "달그락: 깃발 범위에 적이 없는데 발동");
                    else
                        Assert.IsTrue(active.IsActiveSkillRunning || active.ActiveSkillProgress < 1f, $"{key}: 쿨타임이 찼는데 자동 발동 안 됨 (적이 없어도 발동) — 진행 {active.ActiveSkillProgress}, 브레이크 {GameManager.Instance.isBreakTime}, playing {GameManager.Instance.isPlaying}, 드래그 {minion.IsBeingDragged}, enabled {active.enabled}/{active.gameObject.activeInHierarchy}");
                }
            }

            // 멈춘 적을 미니언 옆에 (피해는 적을 놓기 전부터 셈: 세서 금방 다 잡을 수 있음)
            double before = DamageMeterSystem.GetDamage(key); // 피해 집계 (회전체 적중 등 모든 경로)
            SpawnFrozenEnemiesNear(minion, 6);
            yield return WaitRealtime(0.2f); // 옮긴 위치가 물리에 반영되도록
            if (key == "Rob" && active != null)
                Assert.IsTrue(active.IsActiveSkillRunning || active.ActiveSkillProgress < 1f, "달그락: 깃발 범위에 적이 오면 자동 발동");

            yield return WaitRealtime(FIGHT_TIME / TIME_SCALE);
            Assert.Greater(DamageMeterSystem.GetDamage(key), before, $"{key}: 진화 후 피해 없음");
            if (minion.EvolutionAbility is SnapEvolution ve) // (2026-12-02) 잎새목 = 가까운 경로 위 덩굴
                Assert.GreaterOrEqual(ve.VinePoints.Count, 2, "잎새목: 발동하면 경로 위 덩굴");
            if (minion.EvolutionAbility is LightningEvolution le) // (2026-12-02) 전도니 = 피뢰침 2개와 번개 선, 피뢰침은 공격 범위 안
            {
                Assert.AreEqual(2, le.Rods.Count, "전도니: 피뢰침 2개");
                foreach (LightningRod rod in le.Rods)
                    Assert.LessOrEqual(Vector2.Distance(rod.transform.position, minion.transform.position), minion.AttackRange + 0.01f, "전도니: 피뢰침은 공격 범위 안");
                // (2026-12-29) 기획 2026-12-12 피뢰침끼리도 선 + 2026-12-22 선마다 흰 심(LineRenderer 2개) → (피뢰침 수 + 피뢰침 사이 수) × 2 (이전: 피뢰침마다 1개)
                int segs = le.Rods.Count + Mathf.Max(0, le.Rods.Count - 1);
                Assert.AreEqual(segs * 2, minion.EvolutionAbility.GetComponentsInChildren<LineRenderer>().Count(l => l.gameObject.activeSelf), "전도니: 피뢰침마다 + 피뢰침끼리 번개 선 (선 + 흰 심)");
            }
        }
        GameTestUtil.ClearFieldMinions();
        ClearEnemies();
        Enemy.ClearFreezeAll();
        Time.timeScale = 1f;
    }

    // 눈송이·발비마: 적 경로 도착 지점부터 멈춘 적을 줄지어 놓고 쿨타임을 채움 → 자동 발동 → 8번 부딪히면 출발 지점에 닿기 전에 사라짐
    IEnumerator ReverseRouteSkill(string key, ActiveSkillEvolution active)
    {
        ReverseRoute route = ReverseRoute.FromMainRoute();
        Assert.IsNotNull(route, "주 경로 없음");
        const int COUNT = 12;
        const float SPACING = 1.5f; // 발비마 폭발 범위(1.1)보다 넓게 → 적마다 한 번씩 터짐
        MinionTestWindow.SpawnEnemies(EnemyType.Normal, DefenceType.Normal, COUNT);
        Enemy.FreezeAll(9999f);
        int i = 0;
        foreach (Enemy e in EnemyFieldController.Instance.activeEnemies.ToList())
        {
            e.transform.position = route.GetPoint(SPACING * (++i));
            e.maxHp = e.curHp = 1e9f; // (2026-12-03) 미니언 기본 공격이 먼저 잡아 8번을 못 채우지 않게 (송송 Lv.5 공격력 272)
        }
        yield return WaitRealtime(0.2f);

        active.FillCooldownForTest();
        yield return WaitRealtime(0.1f);
        Assert.IsTrue(active.IsActiveSkillRunning, $"{key}: 쿨타임이 찼는데 자동 발동 안 됨");
        float speed = key == "Ice" ? MinionEvolutionSetting.Instance.ice.hailSpeed : MinionEvolutionSetting.Instance.mine.rollSpeed;
        float fullTime = route.Length / speed;              // 출발 지점까지 다 가는 시간
        float hitTime = SPACING * (COUNT + 1) / speed + 1f; // 놓은 적을 다 지나는 시간
        Assert.Less(hitTime, fullTime, "경로가 너무 짧아 시험 불가");
        float progressAtStart = active.ActiveSkillProgress;
        double end = UnityEditor.EditorApplication.timeSinceStartup + hitTime / TIME_SCALE;
        while (UnityEditor.EditorApplication.timeSinceStartup < end && active.IsActiveSkillRunning)
        {
            Assert.AreEqual(progressAtStart, active.ActiveSkillProgress, 0.0001f, $"{key}: 발동 중인데 쿨타임이 참");
            yield return null;
        }
        if (key == "Ice" || key == "Mine")
        {
            // (2026-12-03) 송송 큰 눈·발비마 폭탄 = 횟수 제한 없음 → 적을 다 지나도 남아 있다가 출발 지점에서 사라짐
            Assert.IsTrue(active.IsActiveSkillRunning, $"{key}: 적 {COUNT}마리에 부딪힌 뒤 출발 지점 전에 사라짐");
            end = UnityEditor.EditorApplication.timeSinceStartup + (fullTime - hitTime + 2f) / TIME_SCALE;
            while (UnityEditor.EditorApplication.timeSinceStartup < end && active.IsActiveSkillRunning)
                yield return null;
            Assert.IsFalse(active.IsActiveSkillRunning, $"{key}: 출발 지점까지 갔는데 안 사라짐 ({fullTime:0.#}초)");
        }
        else
            Assert.IsFalse(active.IsActiveSkillRunning, $"{key}: 8번 부딪혔는데 안 사라짐 (출발 지점까지 {fullTime:0.#}초)");
        ClearEnemies();
        yield return WaitFrames(2);
    }

    // 6*6 가운데 쪽 빈 칸 (경로가 그룹 둘레라 어느 칸이든 근처에 경로)
    static Tile GetCenterFreeTile()
    {
        foreach (var idx in new[] { new Vector2Int(2, 2), new Vector2Int(1, 1), new Vector2Int(2, 1), new Vector2Int(1, 2) })
        {
            Tile t = TileManager.Instance.GetTile(idx);
            if (t == null)
                continue;
            if (t.isBlocked)
                t.Unblock();
            if (t.IsEmpty)
                return t;
        }
        return GetFreeTile();
    }

    static void SpawnFrozenEnemiesNear(Minion minion, int count)
    {
        MinionTestWindow.SpawnEnemies(EnemyType.Normal, DefenceType.Normal, count);
        Enemy.FreezeAll(9999f);
        // 미니언이 때릴 수 있는 자리: 박격포 = 깃발 둘레, 회전체 = 회전 반경, 그 외 = 공격 사거리 절반
        Vector2 center = minion is RobMinion rob ? rob.FlagPos : (Vector2)minion.transform.position;
        float radius = minion is RobMinion m2 ? m2.boomRange * 0.5f
            : minion is OrbitMinion orbit ? orbit.orbitMachine.radius
            : Mathf.Min(0.9f, minion.AttackRange * 0.5f);
        int i = 0;
        foreach (Enemy e in EnemyFieldController.Instance.activeEnemies.ToList())
        {
            float angle = i * Mathf.PI * 2f / count;
            e.transform.position = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
            i++;
        }
    }

    static void ClearEnemies()
    {
        foreach (Enemy e in EnemyFieldController.Instance.activeEnemies.ToList())
            if (e != null)
                e.TakeDamage(KILL);
    }
}
