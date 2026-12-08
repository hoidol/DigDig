using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

// (2026-12-08) 용사 스킬 화면 테두리: 위치·적을 눌러야 하는 동안(조준 중)만 보임, 누르거나 취소하면 사라짐, 발동 중엔 안 보임
public class SkillScreenBorderPlayTest : InGamePlayTestBase
{
    [UnityTest]
    public IEnumerator Border_OnlyWhileAiming()
    {
        if (!Application.isPlaying) { BeforeEnterPlayMode(); yield return new EnterPlayMode(); }
        yield return WaitGameStart();
        yield return Body();
        AssertNoErrors();
    }

    IEnumerator Body()
    {
        SkillScreenBorder border = Object.FindFirstObjectByType<SkillScreenBorder>(FindObjectsInactive.Include);
        Assert.IsNotNull(border, "InGame 씬에 SkillScreenBorderCanvas 없음 → 메뉴 Tools/InGame/Add SkillScreenBorder To Scene");
        Assert.IsNotNull(border.root, "root 연결 없음");
        Assert.IsFalse(border.IsShowing, "시작부터 테두리가 보임");

        AbilityData knightData = GameTestUtil.Heroes().FirstOrDefault(h => h.prefab is KnightHero);
        Assert.IsNotNull(knightData, "기사 카드 없음");
        HeroSlimeAbility hero = GameTestUtil.EquipHero(knightData, GameSetting.SLIME_MAX_LEVEL, false);
        Assert.IsNotNull(hero);

        // 칼날 회오리(2단계) = 위치 지정 아님 → 발동 중에도 테두리 없음
        current = "칼날 회오리";
        Assert.AreEqual(HeroSlimeAbility.UseResult.Used, GameTestUtil.UseHeroSkill(hero, 1));
        yield return WaitRealtime(0.3f);
        Assert.IsFalse(border.IsShowing, "발동 중인데 테두리가 보임");

        // 심판의 대검(1단계) = 위치 지정 → 조준 중 테두리, 취소하면 사라짐
        current = "심판의 대검 조준";
        Assert.IsTrue(hero.NeedsTargetPosition(0));
        hero.FillChargesForTest();
        SkillScreenBorder.ShowAim(hero, 0);
        MinionFieldController.Instance.BeginPositionPick(_ => { });
        yield return WaitRealtime(border.fadeInTime + 0.2f);
        Assert.IsTrue(border.IsShowing, "조준 중인데 테두리가 안 보임");
        Assert.IsTrue(border.gameObject.activeSelf, "캔버스가 안 켜짐");
        Assert.AreEqual(hero.energyColor.r, border.CurrentColor.r, 0.01f, "테두리 색 = 용사 에너지 색");
        StringAssert.Contains(hero.GetSkillName(0), border.CurrentLabel);

        MinionFieldController.Instance.CancelPositionPick();
        SkillScreenBorder.HideAim();
        yield return WaitRealtime(border.fadeOutTime + 0.3f);
        Assert.IsFalse(border.IsShowing, "조준이 끝났는데 테두리가 남음");
        Assert.IsFalse(border.gameObject.activeSelf, "캔버스가 안 꺼짐");
    }
}
