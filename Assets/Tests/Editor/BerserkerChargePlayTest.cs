using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

// (2026-12-04) 할키(Berserker) Wave 1 점검: 공격이 되는지, 처치 중첩(머리 위 바)이 잘 차는지
// 할키 1마리(Lv.1)를 적 경로에서 가까운 칸들에 두고 Wave 1을 끝까지 돌림 (슬라임 공격 끔)
public class BerserkerChargePlayTest : InGamePlayTestBase
{
    const string KEY = "Berserker";
    const int TILE_COUNT = 2; // 경로에서 가까운 칸 몇 개를 재 볼지
    static readonly string[] RANGES = { "1.8", "2.5", "3" }; // 비교할 공격 범위 (측정 뒤 원래 값으로 되돌림)

    [UnityTest]
    public IEnumerator Wave1_AttackAndStack()
    {
        if (!Application.isPlaying)
        {
            BeforeEnterPlayMode();
            yield return new EnterPlayMode();
        }
        yield return WaitGameStart();
        yield return Body();
    }

    class Result
    {
        public Vector2Int tile;
        public float routeDist, range;
        public int attacks, killsInRange, killsAll, maxStack, stackSum;
        public double damage;
        public int enemiesEntered;
    }

    IEnumerator Body()
    {
        Slime.Instance.enabled = false;
        var results = new List<Result>();
        List<List<Vector2>> routes = EnemyFieldController.Instance.GetRoutes();
        var tiles = TileManager.Instance.tiles
            .Where(t => t.IsEmpty)
            .OrderBy(t => RouteDist(t.transform.position, routes))
            .Take(TILE_COUNT).ToList();

        MinionStat rangeStat = MinionManager.Instance.GetMinionData(KEY).GetBaseStat(StatType.AttackRange);
        string[] origRange = rangeStat.values;
        try
        {
        foreach (string rangeValue in RANGES)
        foreach (Tile tile in tiles)
        {
            rangeStat.values = new[] { rangeValue };
            GameManager.Instance.GoToBreakTimeForTest(0);
            yield return WaitRealtime(0.2f);
            foreach (Minion m in Slime.Instance.minionInventory.curMinions.ToList())
                MinionFieldController.Instance.RemoveFieldMinion(m);
            yield return WaitFrames(2);

            current = $"Berserker @ {tile.index}";
            BerserkerMinion minion = (BerserkerMinion)SpawnMinion(KEY, tile, 0);
            var r = new Result { tile = tile.index, routeDist = RouteDist(minion.transform.position, routes), range = minion.AttackRange };
            DamageMeterSystem.Clear();

            void OnDead(EnemyDeadEvent e)
            {
                if (e.enemy.CurHp > 0)
                    return;
                r.killsAll++;
                if (((Vector2)minion.transform.position - e.position).sqrMagnitude <= minion.AttackRange * minion.AttackRange)
                    r.killsInRange++;
            }
            GameEventBus.Subscribe<EnemyDeadEvent>(OnDead);
            var entered = new HashSet<Enemy>();

            GameManager.Instance.EndBreakTime();
            Time.timeScale = 4f;
            int prevStack = 0;
            float prevTimer = 0f;
            double end = UnityEditor.EditorApplication.timeSinceStartup + 120;
            while (!GameManager.Instance.isBreakTime && UnityEditor.EditorApplication.timeSinceStartup < end)
            {
                yield return WaitRealtime(0f);
                if (minion == null || !minion.gameObject.activeInHierarchy)
                    break;
                foreach (Enemy e in EnemyFieldController.Instance.activeEnemies)
                    if (Vector2.Distance(minion.transform.position, e.ClosestBodyPoint(minion.transform.position)) <= minion.AttackRange)
                        entered.Add(e);
                if (minion.attackTimer < prevTimer)
                    r.attacks++;
                prevTimer = minion.attackTimer;
                if (minion.stack > prevStack)
                    r.stackSum += minion.stack - prevStack;
                prevStack = minion.stack;
                r.maxStack = Mathf.Max(r.maxStack, minion.stack);
            }
            Time.timeScale = 1f;
            GameEventBus.Unsubscribe<EnemyDeadEvent>(OnDead);
            r.damage = DamageMeterSystem.GetDamage(KEY);
            r.enemiesEntered = entered.Count;
            results.Add(r);
        }
        }
        finally { rangeStat.values = origRange; }

        var sb = new StringBuilder("[Berserker Wave1]\n");
        foreach (var r in results)
            sb.AppendLine($"칸 {r.tile} 경로거리 {r.routeDist:0.00} 사거리 {r.range:0.00} | 범위 들어온 적 {r.enemiesEntered} · 공격 {r.attacks} · 피해 {r.damage:0} · 처치(전체 {r.killsAll}, 범위 안 {r.killsInRange}) · 중첩 얻음 {r.stackSum} · 최대 중첩 {r.maxStack}");
        Debug.Log(sb.ToString());
        System.IO.File.WriteAllText("Temp/BerserkerWave1.txt", sb.ToString());
        AssertNoErrors();
    }

    static float RouteDist(Vector2 p, List<List<Vector2>> routes)
    {
        float best = float.MaxValue;
        foreach (var route in routes)
            for (int i = 0; i + 1 < route.Count; i++)
            {
                Vector2 a = route[i], b = route[i + 1], ab = b - a;
                float t = ab.sqrMagnitude > 0 ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude) : 0;
                best = Mathf.Min(best, Vector2.Distance(p, a + ab * t));
            }
        return best;
    }
}
