using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

// (2026-12-04) 발비(Mine) 지뢰 설치 규칙
//   1. 브레이크타임엔 지뢰를 던지지 않음 (wave 중에만)
//   2. 설치 자리 = 공격 범위(원) 안에 들어오는 적 이동 경로(모든 경로) 위, 범위 안에 경로가 없으면 안 던짐
public class MineMinionPlayTest : InGamePlayTestBase
{
    const float TIME_SCALE = 3f;

    [UnityTest]
    public IEnumerator Mine_NoThrowInBreak_LandsOnPathInRange()
    {
        if (!Application.isPlaying)
        {
            BeforeEnterPlayMode();
            yield return new EnterPlayMode();
        }
        yield return WaitGameStart();
        yield return Body();
        AssertNoErrors();
    }

    IEnumerator Body()
    {
        Assert.IsTrue(GameManager.Instance.isBreakTime, "게임 시작 = 브레이크타임이어야 함");
        Time.timeScale = TIME_SCALE;
        GameTestUtil.ClearFieldMinions();
        yield return WaitFrames(2);

        // 공격 범위 안에 경로가 있는 칸 / 없는 칸 찾기 (칸마다 소환해 보고 확인)
        MineMinion onPath = null, offPath = null;
        foreach (Tile t in TileManager.Instance.tiles.Where(t => t.IsEmpty && t.CanAddTileRune).ToList())
        {
            if (onPath != null && offPath != null)
                break;
            var m = SpawnMinion("Mine", t, MinionData.MAX_MERGE_LEVEL - 1) as MineMinion;
            Assert.IsNotNull(m, "Mine 미니언 소환 실패");
            bool hasPath = m.PathInRangeLength > 0f;
            if (hasPath && onPath == null)
                onPath = m;
            else if (!hasPath && offPath == null)
                offPath = m;
            else
                MinionFieldController.Instance.RemoveFieldMinion(m);
            yield return null;
        }
        Assert.IsNotNull(onPath, "공격 범위 안에 경로가 있는 칸이 없음");
        Debug.Log($"[MineTest] 경로 칸 사거리 {onPath.AttackRange}, 범위 안 경로 길이 {onPath.PathInRangeLength:0.00} / 경로 없는 칸 {(offPath != null ? "있음" : "없음(맵에 없음 → 그 검사 건너뜀)")}");

        // 1. 브레이크타임: 공격 주기가 여러 번 지나도 안 던짐
        yield return WaitRealtime(2.5f);
        Assert.AreEqual(0, onPath.ThrowCount, "브레이크타임에 지뢰를 던짐");

        // 2. wave 중: 던지고, 떨어진 자리 = 공격 범위 안 + 경로 위
        GameManager.Instance.EndBreakTime();
        double end = EditorApplication.timeSinceStartup + 10.0;
        while (onPath.ThrowCount < 3 && EditorApplication.timeSinceStartup < end)
            yield return null;
        Assert.Greater(onPath.ThrowCount, 0, "wave 중인데 지뢰를 안 던짐");

        Vector2 c = onPath.transform.position;
        var mines = Object.FindObjectsByType<Mine>(FindObjectsSortMode.None).Where(m => m.gameObject.activeSelf && ReferenceEquals(m.Owner, onPath)).ToList();
        foreach (Mine mine in mines)
        {
            Vector2 p = mine.LandPos;
            Assert.LessOrEqual(Vector2.Distance(p, c), onPath.AttackRange + 0.01f, $"지뢰가 공격 범위 밖 {p} (중심 {c}, 범위 {onPath.AttackRange})");
            Assert.Less(DistanceToRoutes(p), 0.02f, $"지뢰가 경로 위가 아님 {p}");
        }
        if (offPath != null)
            Assert.AreEqual(0, offPath.ThrowCount, "공격 범위 안에 경로가 없는데 지뢰를 던짐");

        // 3. 다시 브레이크타임 → 더 안 던짐
        Assert.IsTrue(GameManager.Instance.StopWaveForTest(), "wave 정지 실패");
        yield return WaitFrames(3);
        Assert.IsTrue(GameManager.Instance.isBreakTime, "정지 후 브레이크타임이 아님");
        int before = onPath.ThrowCount;
        yield return WaitRealtime(2.5f);
        Assert.AreEqual(before, onPath.ThrowCount, "두 번째 브레이크타임에 지뢰를 던짐");
        Debug.Log($"[MineTest] wave 중 던진 지뢰 {before}개 (확인한 지뢰 {mines.Count}개 모두 범위 안 경로 위)");
    }

    static float DistanceToRoutes(Vector2 p)
    {
        float best = float.MaxValue;
        foreach (Transform[] route in EnemyFieldController.Instance.Routes)
            for (int i = 0; route != null && i < route.Length - 1; i++)
                if (route[i] != null && route[i + 1] != null)
                    best = Mathf.Min(best, DistanceToSegment(p, route[i].position, route[i + 1].position));
        return best;
    }

    static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 d = b - a;
        float t = d.sqrMagnitude < 1e-6f ? 0f : Mathf.Clamp01(Vector2.Dot(p - a, d) / d.sqrMagnitude);
        return Vector2.Distance(p, a + d * t);
    }
}
