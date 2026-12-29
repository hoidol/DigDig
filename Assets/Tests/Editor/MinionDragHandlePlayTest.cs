using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

// (2026-12-04) 미니언 손잡이(MinionDragHandle: 쏘나 깃발·전도니 피뢰침)
// - 브레이크타임에만 잡힘 (wave 중엔 DragHandle.FindAt이 안 찾음)
// - 머지 = 놓인 칸(target) 미니언의 깃발 자리를 이어받음, 카드 합성(ReplaceMinion)도 그 칸 미니언 자리 유지
public class MinionDragHandlePlayTest : InGamePlayTestBase
{
    static readonly MethodInfo DROP_AT = typeof(MinionFieldController).GetMethod("DropAt",
        BindingFlags.NonPublic | BindingFlags.Instance);

    [UnityTest]
    public IEnumerator Flag_BreakTimeOnly_AndInheritOnMerge()
    {
        if (!Application.isPlaying) { BeforeEnterPlayMode(); yield return new EnterPlayMode(); }
        yield return WaitGameStart();
        yield return Body();
        AssertNoErrors();
    }

    static RobFlag GetFlag(Minion owner)
    {
        foreach (RobFlag f in Object.FindObjectsByType<RobFlag>(FindObjectsSortMode.None))
            if (ReferenceEquals(f.Owner, owner))
                return f;
        return null;
    }

    IEnumerator Body()
    {
        Assert.IsNotNull(DROP_AT, "MinionFieldController.DropAt 없음");
        Assert.IsTrue(GameManager.Instance.isBreakTime, "게임 시작 = 브레이크타임");
        Tile a = GetFreeTile(), b = GetFreeTile(a);
        Minion source = SpawnMinion("Rob", a, 0);
        Minion target = SpawnMinion("Rob", b, 0);
        yield return WaitFrames(3);
        RobFlag sourceFlag = GetFlag(source), targetFlag = GetFlag(target);
        Assert.IsNotNull(sourceFlag, "끌어온 쏘나 깃발");
        Assert.IsNotNull(targetFlag, "놓인 쏘나 깃발");
        Assert.IsTrue(targetFlag.IsPlaced, "깃발 자리 정해짐");

        // 브레이크타임 = 잡힘
        Assert.IsTrue(targetFlag.CanDragNow, "브레이크타임엔 드래그 가능");
        Assert.AreSame(targetFlag, DragHandle.FindAt(targetFlag.transform.position, target), "브레이크타임 깃발 잡힘");

        // 놓인 칸 깃발을 옮겨 둠 (사거리 안 다른 자리)
        Vector2 center = target.transform.position;
        Vector2 moved = center + Vector2.left * target.AttackRange * 0.6f;
        targetFlag.Anchor = moved;
        Vector2 sourceAnchor = center + Vector2.right * target.AttackRange * 0.6f;
        sourceFlag.Anchor = sourceAnchor; // 끌어온 쪽 자리는 따르면 안 됨
        yield return WaitFrames(2);

        // 머지 (source → target 칸)
        int mergeCount = MinionFieldController.Instance.mergeCount;
        Vector3 origin = source.transform.position;
        source.StartDrag();
        source.transform.position = b.transform.position;
        DROP_AT.Invoke(MinionFieldController.Instance, new object[] { source, b.transform.position, origin });
        yield return WaitFrames(5);
        Assert.AreEqual(mergeCount + 1, MinionFieldController.Instance.mergeCount, "합성됨");
        Minion merged = b.tileObject as Minion;
        Assert.IsNotNull(merged, "합성 결과 = 놓인 칸");
        RobFlag mergedFlag = GetFlag(merged);
        Assert.IsNotNull(mergedFlag, "합성 결과 깃발");
        Assert.IsTrue(mergedFlag.IsPlaced, "합성 결과 깃발 자리 정해짐");
        Assert.Less(Vector2.Distance(moved, mergedFlag.Anchor), 0.01f, "놓인 칸 미니언의 깃발 자리 이어받음");

        // 카드 합성 = ReplaceMinion (그 칸 미니언 깃발 자리 유지)
        Vector2 moved2 = center + Vector2.down * merged.AttackRange * 0.5f;
        mergedFlag.Anchor = moved2;
        Minion replaced = MinionFieldController.Instance.ReplaceMinion(merged, "Rob", merged.mergeLevel + 1);
        yield return WaitFrames(3);
        RobFlag replacedFlag = GetFlag(replaced);
        // (2026-12-29) 원인 확인용 정보 추가 (교체 결과·칸·꺼진 깃발 포함 수)
        Assert.IsNotNull(replacedFlag, $"카드 합성 결과 깃발 (replaced {(replaced != null ? replaced.key + " Lv" + replaced.mergeLevel + " active " + replaced.gameObject.activeInHierarchy : "null")}, "
            + $"칸 {(replaced != null && TileManager.Instance.GetTile(replaced) != null)}, 꺼진 깃발 포함 "
            + $"{System.Linq.Enumerable.Count(Object.FindObjectsByType<RobFlag>(FindObjectsInactive.Include, FindObjectsSortMode.None), f => ReferenceEquals(f.Owner, replaced))}개)");
        Assert.Less(Vector2.Distance(moved2, replacedFlag.Anchor), 0.01f, "카드 합성도 깃발 자리 유지");

        // (2026-12-21) wave 중에도 잡힘
        GameManager.Instance.EndBreakTime();
        yield return WaitFrames(2);
        Assert.IsFalse(GameManager.Instance.isBreakTime);
        Assert.IsTrue(replacedFlag.CanDragNow, "wave 중에도 드래그 가능");
        Assert.IsNotNull(DragHandle.FindAt(replacedFlag.transform.position, replaced), "wave 중에도 깃발 잡힘");

        MinionFieldController.Instance.RemoveFieldMinion(replaced);
        yield return WaitFrames(2);
    }
}
