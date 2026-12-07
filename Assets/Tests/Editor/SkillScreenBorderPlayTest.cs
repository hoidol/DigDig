using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

// (2026-12-07) 용사 스킬 화면 테두리: 발동 중 내내 보임(용사 에너지 색 + "OO 발동 중!"), 끝나면 사라짐 / 즉시 스킬 = 잠깐 번쩍
public class SkillScreenBorderPlayTest : InGamePlayTestBase
{
    [UnityTest]
    public IEnumerator Border_FollowsSkill()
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

        // 칼날 회오리(2단계) = 효과가 이어지는 스킬
        current = "칼날 회오리";
        Assert.AreEqual(HeroSlimeAbility.UseResult.Used, GameTestUtil.UseHeroSkill(hero, 1));
        yield return WaitRealtime(0.3f);
        Assert.IsTrue(hero.IsSkillRunning(1));
        Assert.IsTrue(border.IsShowing, "발동 중인데 테두리가 안 보임");
        Assert.IsTrue(border.root.gameObject.activeSelf);
        Color e = hero.energyColor;
        Assert.AreEqual(e.r, border.CurrentColor.r, 0.01f, "테두리 색 = 용사 에너지 색");
        StringAssert.Contains(hero.GetSkillName(1), border.CurrentLabel);
        // flashTime이 지나도 발동 중이면 남아 있음
        yield return WaitRealtime(border.flashTime + 0.2f);
        if (hero.IsSkillRunning(1))
            Assert.IsTrue(border.IsShowing, "발동 중인데 번쩍임 시간 뒤 사라짐");

        // 끝나면 사라짐
        Time.timeScale = 5f;
        float t = 0f;
        while (hero.IsSkillRunning(1) && t < 10f) { t += Time.unscaledDeltaTime; yield return null; }
        Time.timeScale = 1f;
        Assert.IsFalse(hero.IsSkillRunning(1), "회오리가 안 끝남");
        yield return WaitRealtime(border.flashTime + border.fadeOutTime + 0.2f);
        Assert.IsFalse(border.IsShowing, "스킬이 끝났는데 테두리가 남음");
        Assert.IsFalse(border.root.gameObject.activeSelf);

        // 심판의 대검(1단계) = 즉시 스킬 → 잠깐 번쩍 후 사라짐
        current = "심판의 대검";
        Assert.AreEqual(HeroSlimeAbility.UseResult.Used, GameTestUtil.UseHeroSkill(hero, 0));
        yield return WaitRealtime(0.2f);
        Assert.IsTrue(border.IsShowing, "즉시 스킬인데 번쩍이지 않음");
        yield return WaitRealtime(border.flashTime + border.fadeOutTime + 0.3f);
        Assert.IsFalse(border.IsShowing, "즉시 스킬 번쩍임이 안 사라짐");
    }
}
