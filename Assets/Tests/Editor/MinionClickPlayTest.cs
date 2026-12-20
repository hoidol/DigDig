using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;

// (2026-12-11 사용자) 미니언을 누르면 정보(AllySettingPanel)가 뜨는지 + 미니언 화면 위치를 UI가 가리고 있지 않은지(가리면 드래그·선택이 안 됨)
// + (2026-12-19 사용자) 미니언 드래그는 브레이크타임·wave 중 모두 가능(MinionFieldController.IsMinionDragBlockedNow·IsMinionPositionLockedNow = false)
public class MinionClickPlayTest : InGamePlayTestBase
{
    [UnityTest, Timeout(300000)]
    public IEnumerator ClickMinion_ShowsInfo_NotBlockedByUI()
    {
        if (!Application.isPlaying) { BeforeEnterPlayMode(); yield return new EnterPlayMode(); }
        yield return WaitGameStart();
        yield return WaitFrames(5);

        Assert.IsTrue(GameManager.Instance.isBreakTime, "시작은 브레이크타임이어야 함");
        Assert.IsFalse(MinionFieldController.IsMinionDragBlockedNow, "브레이크타임엔 미니언 드래그 가능");

        Tile tile = GetFreeTile();
        Minion minion = SpawnMinion("Flame", tile);
        yield return WaitFrames(3);

        // 미니언 화면 위치의 UI 레이캐스트 (닿으면 MinionFieldController가 UI 클릭으로 보고 무시함)
        Vector2 screen = Camera.main.WorldToScreenPoint(minion.transform.position);
        var data = new PointerEventData(EventSystem.current) { position = screen };
        var hits = new List<RaycastResult>();
        EventSystem.current.RaycastAll(data, hits);
        string blockers = string.Join(", ", hits.Select(h => Path(h.gameObject.transform)));
        Debug.Log($"[MinionClick] 미니언 화면 위치 {screen} UI: {(hits.Count == 0 ? "없음" : blockers)}");

        // 선택 → 정보 창
        var select = typeof(MinionFieldController).GetMethod("SelectTile", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        select.Invoke(MinionFieldController.Instance, new object[] { tile });
        yield return WaitFrames(3);
        var panel = Object.FindFirstObjectByType<AllySettingPanel>(FindObjectsInactive.Include);
        Assert.IsNotNull(panel, "AllySettingPanel 없음");
        bool shown = panel.obj != null && panel.obj.activeInHierarchy;
        Debug.Log($"[MinionClick] 정보 창 표시 = {shown}, 미니언 정보 = {panel.minionShortcutInfoPanel != null && panel.minionShortcutInfoPanel.gameObject.activeInHierarchy}");

        AssertNoErrors("선택 중 에러");
        Assert.IsEmpty(blockers, $"미니언 위를 UI가 가림: {blockers}");
        Assert.IsTrue(shown, "미니언을 눌러도 정보 창이 안 뜸");

        // (2026-12-19 사용자) wave 중에도 드래그·자리 이동 가능
        GameManager.Instance.isBreakTime = false;
        Assert.IsFalse(MinionFieldController.IsMinionDragBlockedNow, "wave 중에도 미니언 드래그 가능");
        Assert.IsFalse(MinionFieldController.IsMinionPositionLockedNow, "wave 중에도 미니언 자리 이동 가능");
        GameManager.Instance.isBreakTime = true;
    }

    static string Path(Transform t)
    {
        string p = t.name;
        while (t.parent != null) { t = t.parent; p = t.name + "/" + p; }
        return p;
    }
}
