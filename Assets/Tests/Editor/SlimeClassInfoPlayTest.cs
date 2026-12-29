using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

// 슬라임 선택 시 유닛 정보 패널: (2026-11-23) 용사 칸(미선택 = 흐리게) + 설명(용사 설명·에너지, 스크롤), 미니언 선택 시 숨김
public class SlimeClassInfoPlayTest : InGamePlayTestBase
{
    [UnityTest]
    public IEnumerator SlimeSelect_ShowsRaceAndJob()
    {
        if (!Application.isPlaying) { BeforeEnterPlayMode(); yield return new EnterPlayMode(); }
        yield return WaitGameStart();
        yield return Body();
        AssertNoErrors();
    }

    IEnumerator Body()
    {
        Slime slime = Slime.Instance;
        var panel = Object.FindObjectsByType<AllySettingPanel>(FindObjectsInactive.Include, FindObjectsSortMode.None).First();
        var info = panel.slimeClassInfoPanel;
        Assert.IsNotNull(info, "SlimeClassInfoPanel 연결 없음");
        Assert.IsNotNull(info.descScroll, "설명 스크롤 없음");

        // 1) (2026-11-23) 용사 미선택 → 첫 칸(용사) 흐리게, 직업 칸은 숨김
        panel.SetMinion(slime);
        yield return WaitFrames(2);
        Assert.IsTrue(info.heroBadge.gameObject.activeSelf);
        Assert.AreEqual(TranslateManager.GetText("AllyInfo_SlimeName"), info.heroText.text, "슬라임 선택 시 이름 = 슬라임");

        // 2) 기사 고름 → 칸 켜짐
        // (2026-12-29) 기획 변경(2026-12-22): 이름 칸 = 용사 직업 이름, 설명 = 공격 형태 + 정예 버프 두 줄만(에너지·스킬 줄 삭제)
        var setting = SlimeGrowthSetting.Instance;
        AbilityData knight = setting.heroAbilities.First(d => d.prefab is KnightHero);
        slime.abilityInventory.Add(knight);
        panel.SetMinion(slime);
        yield return WaitFrames(2);
        Assert.AreEqual(knight.title, info.heroText.text, "용사를 고르면 이름 = 용사 직업 이름");
        HeroSlimeAbility hero = slime.abilityInventory.Get<HeroSlimeAbility>();
        Assert.IsNotNull(hero);
        Assert.AreEqual(hero.GetAllyInfoText(), info.descText.text, "설명 = 공격 형태 + 정예 버프");
        StringAssert.Contains(TranslateManager.GetText("HeroSelect_EliteBuff"), info.descText.text);

        // 3) 미니언 선택 → 같은 칸에 미니언 이름
        Tile tile = GetFreeTile();
        if (tile.isBlocked) tile.Unblock();
        Minion minion = SpawnMinion("Ray", tile);
        yield return WaitFrames(2);
        panel.SetMinion(minion);
        yield return WaitFrames(2);
        Assert.IsTrue(info.heroBadge.gameObject.activeSelf);
        Assert.AreEqual(minion.minionData.Title, info.heroText.text, "미니언 선택 시 이름 칸 = 미니언 이름");
    }
}
