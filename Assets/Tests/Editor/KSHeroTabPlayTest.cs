using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

// (2026-11-26) 로비 슬라임 관리 화면 [용사] 탭: HeroData 용사 3열 그리드, 보유 용사를 누르면 슬라임 자리에 용사 정보, 다시 누르면 해제
// [수련] 탭 = 레벨 스탯. 미보유 용사는 눌러도 반응 없음
public class KSHeroTabPlayTest : InGamePlayTestBase
{
    [UnityTest]
    public IEnumerator HeroTab_SelectAndRelease()
    {
        if (!Application.isPlaying) { BeforeEnterPlayMode(LOBBY_SCENE_PATH); yield return new EnterPlayMode(); }
        yield return WaitLobbyStart();
        yield return Body();
        AssertNoErrors();
    }

    IEnumerator Body()
    {
        Lobby.LobbyManager.Instance.OpenCanvas(LobbyState.SlimeManagement);
        yield return WaitFrames(3);
        var canvas = Object.FindFirstObjectByType<KSManagementCanvas>(FindObjectsInactive.Include);
        Assert.IsTrue(canvas != null && canvas.gameObject.activeInHierarchy, "KSManagementCanvas가 안 열림");
        Assert.IsNotNull(canvas.heroContainer, "용사 탭 창");

        // 탭 글씨: 용사 / 수련
        var tabs = canvas.GetComponentsInChildren<KSMMenuTapButton>(true);
        Assert.AreEqual(2, tabs.Length);
        StringAssert.Contains(TranslateManager.GetText("KSM_Tab_Hero"), tabs.First(t => t.menuType == KSMenuType.Hero).GetComponentInChildren<TMPro.TMP_Text>(true).text);
        StringAssert.Contains(TranslateManager.GetText("KSM_Tab_Training"), tabs.First(t => t.menuType == KSMenuType.LevelStat).GetComponentInChildren<TMPro.TMP_Text>(true).text);

        // 처음 = 용사 탭: 용사 그리드 3열, 수련 창 숨김
        Assert.IsTrue(canvas.heroContainer.gameObject.activeInHierarchy, "처음 = 용사 탭");
        Assert.IsFalse(canvas.levelStatContainer.gameObject.activeInHierarchy);
        var grid = canvas.heroContainer.content.GetComponent<UnityEngine.UI.GridLayoutGroup>();
        Assert.AreEqual(HeroCollectionContainer.COLUMN_COUNT, grid.constraintCount, "3열");
        var heroes = HeroCollectionContainer.ShownHeroes();
        var slots = canvas.heroContainer.content.GetComponentsInChildren<HeroSlotPanel>().Where(s => s.gameObject.activeSelf).ToArray();
        Assert.AreEqual(heroes.Count, slots.Length, "HeroData 용사 수만큼 칸");
        Assert.Greater(slots.Length, 0);

        // 보유 용사를 누르면 용사 정보, 슬라임 숨김
        Assert.AreEqual(canvas.slimeSprite, canvas.heroThumImage.sprite, "처음엔 슬라임 그림");
        int lv = HeroCollectionContainer.UserLevel;
        int ownedIdx = heroes.FindIndex(h => HeroCollectionContainer.IsOwned(h, lv));
        Assert.GreaterOrEqual(ownedIdx, 0, "보유 용사 없음");
        var hero = heroes[ownedIdx];
        slots[ownedIdx].button.onClick.Invoke();
        yield return WaitFrames(2);
        Assert.AreEqual(hero.key, canvas.heroContainer.SelectedKey);
        var heroCard = HeroCollectionContainer.GetHeroCard(hero.key);
        Assert.IsFalse(HeroInfoCanvas.Instance != null && HeroInfoCanvas.Instance.gameObject.activeSelf, "칸만 누르면 정보 창은 안 열림");
        if (heroCard != null && heroCard.thum != null)
            Assert.AreEqual(heroCard.thum, canvas.heroThumImage.sprite, "HeroState 그림 = 용사");
        if (heroCard != null)
            Assert.AreEqual(heroCard.title, canvas.heroNameText.text, "HeroState 이름 = 용사");
        // 능력치 칸 = 용사 Lv.1 공격력 (+ 수련 포인트)
        var atkPanel = canvas.kSStatStateContainer.currentKSAbilityInfoPanels.FirstOrDefault(p => p != null && p.statType == StatType.AttackPower);
        if (atkPanel != null && hero.TryGetStat(StatType.AttackPower, 1, out float heroAtk))
            Assert.AreEqual(StatData.GetValueToString(StatType.AttackPower, SlimeManager.Instance.GetTotalStatValue(heroAtk, StatType.AttackPower)), atkPanel.valueText.text, "용사 공격력 표시");

        // (2026-12-05) [자세히] → 용사 정보 창: 이름·레벨 1 → ▶ 레벨 2 = 스탯 갱신, 스킬 칸 누르면 정보 말풍선
        slots[ownedIdx].infoButton.onClick.Invoke();
        yield return WaitFrames(2);
        HeroInfoCanvas info = HeroInfoCanvas.Instance;
        Assert.IsNotNull(info, "HeroInfoCanvas 없음 (Tools/Lobby/Setup HeroInfoCanvas)");
        Assert.IsTrue(info.gameObject.activeSelf, "보유 용사를 누르면 정보 창");
        Assert.AreEqual(hero.key, info.Hero.key);
        Assert.AreEqual(1, info.Level);
        Assert.AreEqual("1", info.levelText.text);
        string atk1 = info.statPanels[0].valueText.text;
        info.OnClickedLevelUp();
        yield return WaitFrames(1);
        Assert.AreEqual(2, info.Level);
        if (hero.GetAdd(StatType.AttackPower) != 0f)
            Assert.AreNotEqual(atk1, info.statPanels[0].valueText.text, "레벨을 올리면 공격력 갱신");
        Assert.AreEqual(3, info.skillSlots.Length, "스킬 칸 3개");
        info.skillSlots[0].button.onClick.Invoke();
        yield return WaitFrames(1);
        Assert.IsTrue(info.skillTooltip.activeSelf, "스킬 칸을 누르면 정보");
        Assert.IsFalse(string.IsNullOrEmpty(info.skillTooltipDesc.text), "스킬 설명");
        info.skillSlots[0].button.onClick.Invoke();
        yield return WaitFrames(1);
        Assert.IsFalse(info.skillTooltip.activeSelf, "같은 칸 다시 누르면 닫힘");
        info.CloseCanvas();
        slots[ownedIdx].button.onClick.Invoke(); // 다시 누르면 해제
        yield return WaitFrames(2);
        Assert.IsNull(canvas.heroContainer.SelectedKey, "다시 누르면 해제");
        Assert.AreEqual(canvas.slimeSprite, canvas.heroThumImage.sprite, "해제하면 슬라임");

        // 미보유 용사는 반응 없음 (있을 때만)
        int lockedIdx = heroes.FindIndex(h => !HeroCollectionContainer.IsOwned(h, lv));
        if (lockedIdx >= 0)
        {
            slots[lockedIdx].button.onClick.Invoke();
            yield return WaitFrames(2);
            Assert.IsNull(canvas.heroContainer.SelectedKey, "미보유 용사는 선택 안 됨");
        }

        // (2026-11-26) 보유 = UserHeroManager.own: 자동 해금 용사는 레벨이 되면 보유(2026-11-27), 보유를 끄면 선택 안 됨 → 다시 보유하면 선택됨
        var heroMgr = UserDataManager.Instance.userHeroManager;
        foreach (var h in heroes.Where(h => h.isFree && lv >= h.unlockLv))
            Assert.IsTrue(heroMgr.IsOwned(h.key), $"무료 용사 {h.key} 보유 (isFree, 레벨 도달)");
        MinionBuyResult result = MinionBuyResult.Locked;
        heroMgr.UnlockHero(hero.key, r => result = r);
        Assert.AreEqual(MinionBuyResult.AlreadyOwned, result, "보유한 용사는 다시 못 삼");
        heroMgr.GetUserHero(hero.key).own = false;
        canvas.heroContainer.Refresh();
        slots[ownedIdx].button.onClick.Invoke();
        yield return WaitFrames(2);
        Assert.IsNull(canvas.heroContainer.SelectedKey, "보유하지 않으면 선택 안 됨");
        Assert.AreEqual(MinionBuyState.Buyable, heroMgr.GetBuyState(hero.key), "해금 레벨 도달 + 미보유 = 해금 가능");
        heroMgr.UnlockHero(hero.key, r => result = r);
        yield return WaitFrames(3); // 광고(테스트 중엔 바로 성공)·자동 해금 콜백
        Assert.AreEqual(MinionBuyResult.Success, result, "해금 = 보유");
        Assert.IsTrue(heroMgr.IsOwned(hero.key));
        canvas.heroContainer.Refresh();
        slots[ownedIdx].button.onClick.Invoke();
        yield return WaitFrames(2);
        Assert.AreEqual(hero.key, canvas.heroContainer.SelectedKey, "다시 보유하면 선택됨");
        canvas.heroContainer.ClearSelection();
        yield return WaitFrames(2);

        // 수련 탭
        tabs.First(t => t.menuType == KSMenuType.LevelStat).OnClickedBtn();
        yield return WaitFrames(2);
        Assert.IsTrue(canvas.levelStatContainer.gameObject.activeInHierarchy, "수련 탭 = 레벨 스탯");
        Assert.IsFalse(canvas.heroContainer.gameObject.activeInHierarchy);
    }
}
