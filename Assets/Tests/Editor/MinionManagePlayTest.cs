using System.Collections;
using System.Linq;
using Lobby;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

// (2026-11-28) 로비 미니언 관리 화면(MinionManageCanvas) · 장착 창(MinionEquipCanvas) 동작
// - 화면 구성: 장착 슬롯 = 장착 미니언, 미니언 칸 = 게임에서 쓰는 미니언 전부(보유 → 구매 가능 → 잠김 순), 상태별 오브젝트
// - 프리셋 버튼: 번호 0·1·2 각각 다름, 누르면 그 프리셋 선택 + 번호 글씨 색(선택 = 주황), 프리셋마다 장착 조합이 따로 저장·복원
// - 장착: 보유·미장착 미니언 칸 → 정보 창(장착 버튼) → 장착 창(슬롯 5칸) → 슬롯 누름 → 그 칸에 장착, 창 닫힘, 관리 화면 갱신
// - 장착 슬롯을 누르면 정보 창(장착 버튼 숨김), 잠김 미니언 칸은 정보 창
// - (2026-11-28) 정보 창 버튼: 보유·미장착 = [장착하기] / 장착 중 = [사용중] / 미보유 = 둘 다 숨김, 장착하고 돌아오면 [사용중]
public class MinionManagePlayTest : InGamePlayTestBase
{
    [UnityTest]
    public IEnumerator ManageAndEquip()
    {
        if (!Application.isPlaying) { BeforeEnterPlayMode(LOBBY_SCENE_PATH); yield return new EnterPlayMode(); }
        yield return WaitLobbyStart();
        yield return Body();
        AssertNoErrors();
    }

    static UserMinionManager Mgr => UserDataManager.Instance.userMinionManager;
    static string[] EquippedKeys() => Mgr.userMinionData.equiptedMinions.Select(m => m?.key).ToArray();

    IEnumerator Body()
    {
        // 장착 후보가 생기게 게임에서 쓰는 미니언을 전부 보유로 (저장 파일은 테스트 후 복원됨)
        foreach (UserMinion um in Mgr.userMinionData.userMinions.Where(u => GameSetting.IsUsedMinion(u.key)))
            um.own = true;

        LobbyManager.Instance.OpenCanvas(LobbyState.Minion);
        yield return WaitFrames(3);
        var canvas = Object.FindFirstObjectByType<MinionManageCanvas>(FindObjectsInactive.Include);
        Assert.IsTrue(canvas != null && canvas.gameObject.activeInHierarchy, "MinionManageCanvas가 안 열림");

        // ---- 장착 슬롯 = 장착 미니언
        string[] equipped = EquippedKeys();
        Assert.AreEqual(5, equipped.Length, "장착 5칸");
        Assert.IsTrue(equipped.All(k => !string.IsNullOrEmpty(k)), "장착 칸이 비어 있음");
        Assert.AreEqual(equipped.Distinct().Count(), equipped.Length, "같은 미니언 중복 장착");
        Assert.GreaterOrEqual(canvas.equipedSlotPanels.Length, equipped.Length, "장착 슬롯 UI 수");
        for (int i = 0; i < equipped.Length; i++)
        {
            var slot = canvas.equipedSlotPanels[i];
            Assert.AreEqual(i, slot.idx);
            if (slot.titleText != null)
                Assert.AreEqual(MinionManager.Instance.GetMinionData(equipped[i]).Title, slot.titleText.text, $"장착 슬롯 {i} 이름");
        }

        // ---- 미니언 칸 = 게임에서 쓰는 미니언 전부, 보유 → 구매 가능 → 잠김 순
        var entries = canvas.ownContainer.GetComponentsInChildren<MinionEntryPanel>()
            .Where(p => p.gameObject.activeSelf && p.minionData != null).ToArray();
        int usedCount = MinionManager.Instance.allMinionDatas.Count(d => GameSetting.IsUsedMinion(d.key));
        Assert.AreEqual(usedCount, entries.Length, "미니언 칸 수 = 게임에서 쓰는 미니언 수");
        Assert.AreEqual(usedCount, entries.Select(p => p.minionData.key).Distinct().Count(), "같은 미니언 칸 중복");
        for (int i = 1; i < entries.Length; i++)
            Assert.LessOrEqual(entries[i - 1].SortGroup, entries[i].SortGroup, "정렬: 보유 → 레벨 잠김 → 유료");
        foreach (var p in entries)
        {
            if (p.ownedObject != null) Assert.AreEqual(p.BuyState == MinionBuyState.Owned, p.ownedObject.activeSelf, $"{p.minionData.key} 보유 표시");
            if (p.lockedObject != null) Assert.AreEqual(p.BuyState != MinionBuyState.Owned, p.lockedObject.activeSelf, $"{p.minionData.key} 잠김 표시 (미보유 = 유료 포함)");
            if (p.buyableObject != null) Assert.IsFalse(p.buyableObject.activeSelf, $"{p.minionData.key} 관리 화면엔 구매 표시 없음");
            if (p.minionPanel.thumImge != null) Assert.AreEqual(p.BuyState == MinionBuyState.Owned ? Color.white : Color.black, p.minionPanel.thumImge.color, $"{p.minionData.key} 미보유 = 검은 그림");
        }

        // ---- 프리셋 버튼
        var presets = canvas.presetButtons.Where(b => b != null).OrderBy(b => b.presetIdx).ToArray();
        Assert.GreaterOrEqual(presets.Length, 2, "프리셋 버튼");
        Assert.AreEqual(presets.Length, presets.Select(b => b.presetIdx).Distinct().Count(), "프리셋 번호가 겹침 (모두 같은 프리셋을 부름)");
        Assert.IsTrue(presets.All(b => b.presetIdx >= 0 && b.presetIdx < UserMinionManager.PRESET_COUNT));
        foreach (var b in presets)
        {
            b.button.onClick.Invoke();
            yield return WaitFrames(2);
            Assert.AreEqual(b.presetIdx, Mgr.SelectedPresetIdx, $"프리셋 {b.presetIdx + 1} 선택");
            foreach (var other in presets)
            {
                Assert.IsNotNull(other.numberTmp, $"{other.name} 번호 글씨 연결");
                Assert.AreEqual((other.presetIdx + 1).ToString(), other.numberTmp.text);
                Color want = other == b ? other.selectedTextColor : other.normalTextColor;
                Assert.AreEqual(want, other.numberTmp.color, $"프리셋 {b.presetIdx + 1} 선택 중 {other.presetIdx + 1}번 글씨 색");
            }
        }

        // 프리셋마다 조합 따로: A에서 장착을 바꿈 → B로 갔다가 A로 돌아오면 A의 바뀐 조합 그대로
        var presetA = presets[0];
        var presetB = presets[1];
        presetA.button.onClick.Invoke();
        yield return WaitFrames(2);
        UserMinion spare = Mgr.userMinionData.userMinions.FirstOrDefault(u => u.own && !u.Equiping && GameSetting.IsUsedMinion(u.key));
        Assert.IsNotNull(spare, "장착 안 된 보유 미니언이 없음 (장착 테스트 불가)");
        Mgr.EquiptUserMinion(spare, 0);
        string[] comboA = EquippedKeys();
        Assert.AreEqual(spare.key, comboA[0]);
        presetB.button.onClick.Invoke();
        yield return WaitFrames(2);
        presetA.button.onClick.Invoke();
        yield return WaitFrames(2);
        CollectionAssert.AreEqual(comboA, EquippedKeys(), "프리셋 A로 돌아오면 바꾼 조합 복원");

        // ---- 장착 흐름: 보유·미장착 미니언 칸 → 정보 창 → 장착 창 → 슬롯 2
        canvas.UpdateCanvas();
        yield return WaitFrames(2);
        UserMinion target = Mgr.userMinionData.userMinions.First(u => u.own && !u.Equiping && GameSetting.IsUsedMinion(u.key));
        MinionEntryPanel entry = canvas.ownContainer.GetComponentsInChildren<MinionEntryPanel>().First(p => p.minionData != null && p.minionData.key == target.key);
        entry.OnClickedPanel();
        yield return WaitFrames(2);
        var info = MinionInfoCanvas.Instance;
        Assert.IsTrue(info.gameObject.activeInHierarchy, "미니언 칸 → 정보 창");
        Assert.IsTrue(info.equiptButton.activeSelf, "보유·미장착이면 장착 버튼");
        Assert.IsNotNull(info.usingObject, "[사용중] 표시 연결 (Tools/Lobby/Connect Minion Info Using)");
        Assert.IsFalse(info.usingObject.activeSelf, "미장착이면 [사용중] 숨김");
        info.OnClickedEquipt();
        yield return WaitFrames(2);
        var equipCanvas = MinionEquipCanvas.Instance;
        Assert.IsTrue(equipCanvas.gameObject.activeInHierarchy, "장착 창이 안 열림");
        var equipSlots = equipCanvas.slotPanels.Where(s => s != null && s.gameObject.activeSelf).ToArray();
        Assert.AreEqual(5, equipSlots.Length, "장착 창 슬롯 5칸");
        if (equipCanvas.minionPanel != null && equipCanvas.minionPanel.titleText != null)
            Assert.AreEqual(target.MinionData.Title, equipCanvas.minionPanel.titleText.text, "장착 창 = 고른 미니언");
        string replaced = EquippedKeys()[2];
        equipSlots.First(s => s.idx == 2).OnClickedSlot();
        yield return WaitFrames(2);
        Assert.IsFalse(equipCanvas.gameObject.activeSelf, "장착하면 장착 창 닫힘");
        Assert.AreEqual(target.key, EquippedKeys()[2], "슬롯 2에 장착");
        Assert.IsFalse(Mgr.GetUserMinion(replaced).Equiping, "원래 슬롯 2 미니언은 장착 해제");
        if (canvas.equipedSlotPanels[2].titleText != null)
            Assert.AreEqual(target.MinionData.Title, canvas.equipedSlotPanels[2].titleText.text, "관리 화면 장착 슬롯 갱신");
        CollectionAssert.AreEqual(EquippedKeys(), Mgr.GetPresetKeys(Mgr.SelectedPresetIdx), "장착을 바꾸면 선택된 프리셋에 자동 저장");
        // (2026-11-28) 장착하고 돌아온 정보 창: [장착하기] → [사용중]
        Assert.IsTrue(info.gameObject.activeInHierarchy, "장착 후에도 정보 창은 열려 있음");
        Assert.IsFalse(info.equiptButton.activeSelf, "장착했으면 [장착하기] 숨김");
        Assert.IsTrue(info.usingObject.activeSelf, "장착했으면 [사용중]");
        info.CloseCanvas();

        // 이미 장착한 미니언을 다른 칸에 장착 → 두 칸 맞바꿈
        string at0 = EquippedKeys()[0];
        Mgr.EquiptUserMinion(Mgr.GetUserMinion(target.key), 0);
        Assert.AreEqual(target.key, EquippedKeys()[0]);
        Assert.AreEqual(at0, EquippedKeys()[2], "맞바꿈");

        // ---- 장착 슬롯 누름 → 정보 창(장착 버튼 숨김)
        canvas.UpdateCanvas();
        yield return WaitFrames(2);
        canvas.equipedSlotPanels[0].OnClickedSlot();
        yield return WaitFrames(2);
        Assert.IsTrue(info.gameObject.activeInHierarchy, "장착 슬롯 → 정보 창");
        Assert.IsFalse(info.equiptButton.activeSelf, "이미 장착한 미니언은 장착 버튼 숨김");
        Assert.IsTrue(info.usingObject.activeSelf, "장착 중이면 [사용중]");
        info.CloseCanvas();

        // ---- 미보유 미니언 정보 창: [장착하기]·[사용중] 둘 다 숨김
        UserMinion notOwned = Mgr.userMinionData.userMinions.First(u => GameSetting.IsUsedMinion(u.key) && !u.Equiping);
        notOwned.own = false;
        info.OpenCanvas(notOwned.MinionData);
        yield return WaitFrames(2);
        Assert.IsFalse(info.equiptButton.activeSelf, "미보유 = [장착하기] 숨김");
        Assert.IsFalse(info.usingObject.activeSelf, "미보유 = [사용중] 숨김");
        info.CloseCanvas();
        notOwned.own = true;

        // ---- 잠김 미니언 칸 → 정보 창 (있을 때만: 레벨 해금 미니언을 미보유로 되돌려 확인)
        var lockedKey = Mgr.userMinionData.userMinions.Where(u => GameSetting.IsUsedMinion(u.key) && !u.Equiping && UserMinionManager.GetUnlockLevel(u.key) > UserDataManager.Instance.userMyInfoManager.userMyInfoData.lv)
            .Select(u => u.key).FirstOrDefault();
        if (lockedKey != null)
        {
            Mgr.GetUserMinion(lockedKey).own = false;
            canvas.UpdateCanvas();
            yield return WaitFrames(2);
            var lockedEntry = canvas.ownContainer.GetComponentsInChildren<MinionEntryPanel>().First(p => p.minionData != null && p.minionData.key == lockedKey);
            Assert.AreEqual(MinionBuyState.Locked, lockedEntry.BuyState);
            if (lockedEntry.lockedObject != null)
                Assert.IsTrue(lockedEntry.lockedObject.activeSelf, "잠김 표시");
            CountAfter(canvas, lockedEntry); // 잠김 칸 뒤 = 모두 잠김
            lockedEntry.OnClickedPanel();
            yield return WaitFrames(2);
            Assert.IsTrue(info.gameObject.activeInHierarchy, "잠김 미니언 칸 → 정보 창");
            Assert.IsFalse(info.equiptButton.activeSelf, "미보유는 장착 버튼 숨김");
            Assert.IsFalse(info.usingObject.activeSelf, "미보유는 [사용중] 숨김");
            info.CloseCanvas();
        }
    }

    // lockedEntry 뒤에 있는 칸 수 (뒤 칸은 모두 잠김이어야 함)
    static int CountAfter(MinionManageCanvas canvas, MinionEntryPanel entry)
    {
        int n = 0;
        for (int i = entry.transform.GetSiblingIndex() + 1; i < canvas.ownContainer.childCount; i++)
        {
            var p = canvas.ownContainer.GetChild(i).GetComponent<MinionEntryPanel>();
            if (p != null && p.minionData != null)
                Assert.AreNotEqual(MinionBuyState.Owned, p.BuyState, "잠김 칸 뒤에 보유 칸이 옴");
            n++;
        }
        return n;
    }
}
