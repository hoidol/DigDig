using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

// (2026-11-26) 슬라임 레벨업 구성: [Lv.1 용사 선택] → 스탯 변화 화면(스킬 해방 자동) → [용사 강화] → 미니언 강화
// Lv.1 용사(레인저) → 2 스킬 1 → 3·4·5 용사 강화 → 6 스킬 2 → 7(미니언 수 +1)·8·9 용사 강화 → 10 스킬 3 → 11·12 용사 강화 → MAX
// (2026-11-25) 레벨업마다 용사 스탯(HeroData Add*)·정예병 칸 버프(Init + Add × (Lv-1)) 자동 상승, 단계 카드 화면에 변화 표시
//   용사 강화 = 정예 칸 추가(카드마다 다른 칸) · 충전 가속(-10%/Lv)
public class SlimeLevelUpFlowPlayTest : InGamePlayTestBase
{
    [UnityTest]
    public IEnumerator LevelUp_1To12()
    {
        if (!Application.isPlaying) { BeforeEnterPlayMode(); yield return new EnterPlayMode(); }
        yield return WaitGameStart();
        yield return Body();
        AssertNoErrors();
    }

    IEnumerator Body()
    {
        Slime slime = Slime.Instance;
        var setting = SlimeGrowthSetting.Instance;
        var canvas = InGame.LevelUpCanvas.Instance;
        var inv = slime.abilityInventory;
        int baseMinionMax = MinionFieldController.Instance.minionMaxCount;
        Assert.AreEqual(0, slime.lv);

        // 슬라임을 가운데쪽 (1,1)로 옮기고 레인저 칸(왼위·오른위) 풀기 (슬라임 시작 칸은 랜덤)
        Tile center = TileManager.Instance.GetTile(new Vector2Int(1, 1));
        foreach (var idx in new[] { new Vector2Int(1, 1), new Vector2Int(0, 0), new Vector2Int(2, 0) })
        {
            Tile t = TileManager.Instance.GetTile(idx);
            if (t.isBlocked) t.Unblock();
            if (t.tileObject != null && t.tileObject != (object)slime) t.SetTileObject(null);
        }
        Tile from = TileManager.Instance.GetTile(slime);
        if (from != center)
        {
            if (from != null) from.SetTileObject(null);
            center.SetTileObject(slime);
            slime.transform.position = center.transform.position;
        }
        yield return WaitFrames(2);

        // Lv.1 용사 = 레인저 (버프 칸 2칸, 칸 미니언 2발 확률, 슬라임 물리 다중 타겟)
        yield return LevelUp(slime);
        Assert.AreEqual(InGame.LevelUpCanvas.Step.Hero, canvas.CurrentStep, "레벨업 첫 화면 = 용사 카드");
        // (2026-11-27) 용사 선택 = 전용 카드(HeroSelectCard): 이름 + "정예 버프 : …" 한 줄만
        var heroCards = canvas.heroSelectCards.Where(c => c != null && c.gameObject.activeInHierarchy).ToArray();
        Assert.AreEqual(3, heroCards.Length, "용사 3장 (HeroSelectCard)");
        Assert.AreEqual(0, Shown(canvas).Count(p => p.gameObject.activeInHierarchy), "용사 선택 중엔 일반 카드 줄 숨김");
        // (2026-11-28) 제목 "정예 버프"는 씬 고정 글씨(EliteBuffTitle), 수치 글씨는 수치만
        Assert.IsFalse(string.IsNullOrEmpty(heroCards[0].eliteBuffText.text), "정예 버프 수치");
        Assert.IsFalse(heroCards[0].eliteBuffText.text.StartsWith("정예 버프"), "수치 글씨엔 제목을 붙이지 않음");
        AbilityData archer = setting.heroAbilities.First(d => d.prefab is RangerHero);
        int bonusBefore = slime.shotModifier.bonusShootCount;
        var heroTiles = new[] { new Vector2Int(-1, -1), new Vector2Int(1, -1) };
        heroCards[0].Set(archer, heroTiles);
        // (2026-11-29) 카드를 누르면 선택: 바탕 Raycast Target이 켜져 있어야 클릭이 카드에 닿음
        var cardGraphic = heroCards[0].GetComponent<UnityEngine.UI.Graphic>();
        Assert.IsTrue(cardGraphic != null && cardGraphic.raycastTarget, "용사 카드 바탕 Raycast Target 켜짐");
        yield return new WaitForSecondsRealtime(1f); // 튀어나오는 연출(실제 시간) 중엔 클릭 무시
        var es = UnityEngine.EventSystems.EventSystem.current;
        UnityEngine.EventSystems.ExecuteEvents.Execute(heroCards[0].gameObject, new UnityEngine.EventSystems.PointerEventData(es), UnityEngine.EventSystems.ExecuteEvents.pointerClickHandler);
        yield return WaitFrames(2);
        Assert.AreEqual(1, inv.GetLevel(archer));
        // (2026-12-12 사용자) 용사를 고르면 바로 다음 단계(스탯 변화), 변신은 레벨업 창이 다 닫힐 때
        Assert.IsTrue(canvas.gameObject.activeSelf, "용사를 골라도 레벨업 창 이어짐");
        Assert.AreEqual(InGame.LevelUpCanvas.Step.StatChange, canvas.CurrentStep, "용사 다음 = 스탯 변화 화면");
        Assert.AreNotEqual(((RangerHero)archer.prefab).heroSprite, inv.Abilities.OfType<HeroSlimeAbility>().First().FindBodyRenderer().sprite, "창이 열려 있는 동안은 슬라임 그림 그대로");
        // (2026-11-29) 용사 그림 = 2.Sprites/Hero/Ranger.png → 칸 위 슬라임 몸 + 카드 그림
        var ranger = (RangerHero)archer.prefab;
        Assert.IsNotNull(ranger.heroSprite, "레인저 heroSprite (HeroData 임포트)");
        Assert.AreEqual(ranger.heroSprite, archer.thum, "카드 그림 = 용사 그림");
        // (2026-11-28) 레벨업 보상 줄은 스탯 변화 화면(제목 "레벨 업!" 아래)에서만 보임
        Assert.IsTrue(canvas.rewardPanel != null && canvas.rewardPanel.gameObject.activeInHierarchy, "레벨업 보상(주사위 코인 +1) 표시");
        // (2026-11-26) 용사를 고르면 용사 스탯 변화 화면 (슬라임 기본 → 용사 Lv.1 + 정예병 칸)
        yield return ConfirmStatScreen(canvas, "정예 버프");
        // (2026-11-25) 미니언 강화 카드 새로고침: 무료 2번 → 광고 3번 (테스트에선 광고 바로 성공), 다 쓰면 버튼 숨김
        Assert.IsTrue(canvas.IsStatStep);
        Assert.IsTrue(canvas.rerollButton != null && canvas.rerollButton.gameObject.activeInHierarchy, "새로고침 버튼");
        var counter = RerollCounter.MinionEnhance;
        Assert.AreEqual(counter.MaxFree, counter.FreeLeft);
        Assert.AreEqual(RerollCounter.AD_PER_GAME, counter.AdLeft);
        for (int r = 0; r < 3; r++)
        {
            canvas.OnClickedReroll();
            yield return WaitFrames(3);
            Assert.IsTrue(canvas.IsStatStep && canvas.gameObject.activeSelf, "새로고침해도 미니언 강화 단계");
            Assert.AreEqual(3, Shown(canvas).Count(p => p.Data != null && p.Data.IsMinionEnhance), "새로고침 후 카드 3장");
        }
        Assert.AreEqual(0, counter.FreeLeft, "무료 2번 다 씀");
        Assert.AreEqual(RerollCounter.AD_PER_GAME - 1, counter.AdLeft, "3번째는 광고");
        // (2026-11-28) 버튼 글씨 = "다시 뽑기", 광고 단계는 광고 아이콘 + 횟수 "2/3"
        Assert.IsTrue(canvas.rerollAdImage == null || canvas.rerollAdImage.gameObject.activeInHierarchy, "광고 단계 = 광고 아이콘");
        if (canvas.rerollCount != null)
            Assert.AreEqual($"{RerollCounter.AD_PER_GAME - 1}/{RerollCounter.AD_PER_GAME}", canvas.rerollCount.text, "광고 남은 횟수");
        for (int r = 0; r < RerollCounter.AD_PER_GAME - 1; r++)
        {
            canvas.OnClickedReroll();
            yield return WaitFrames(3);
        }
        Assert.IsFalse(counter.CanReroll);
        Assert.IsFalse(canvas.rerollButton.gameObject.activeSelf, "다 쓰면 새로고침 버튼 숨김");
        Assert.AreEqual(1, slime.pendingLevelUps, "새로고침은 레벨업을 소모하지 않음");
        yield return LevelUpRunePlayTest.PickMinionEnhanceCard();
        var heroAbility = inv.Abilities.OfType<HeroSlimeAbility>().First();
        // (2026-12-29) 변신 = 창이 닫히고 0.5초(실제 시간, HeroSlimeAbility.TRANSFORM_DELAY) 뒤 → 최대 2초 기다림
        for (double end = UnityEditor.EditorApplication.timeSinceStartup + 2; UnityEditor.EditorApplication.timeSinceStartup < end && heroAbility.FindBodyRenderer().sprite != ranger.heroSprite;)
            yield return WaitFrames(1);
        Assert.AreEqual(ranger.heroSprite, heroAbility.FindBodyRenderer().sprite, "레벨업 창이 다 닫히면 슬라임 몸 = 용사 그림");
        CollectionAssert.AreEquivalent(heroTiles, inv.GetBuffTileOffsets(), "카드에 나온 정예병 칸 2칸");
        Assert.AreEqual(AttackType.Physic, slime.AttackType, "레인저 = 물리");
        Assert.AreEqual(bonusBefore + 1, slime.shotModifier.bonusShootCount, "레인저 = 다중 타겟 2");
        var hero = inv.Get<RangerHero>();
        Assert.AreEqual(0, hero.UnlockedSkillCount, "(2026-12-11) Lv.1 = 스킬 없음");
        Assert.AreEqual(2, hero.MaxCharges, "Lv.1 = 스킬은 없어도 에너지 충전 시작");

        Tile buffTile = slime.GetComponent<EliteArea>().GetEliteTiles().First(t => t.tileObject == null);
        Minion minion = SpawnMinion("Ray", buffTile, 0);
        yield return WaitFrames(3);
        Assert.AreEqual(HeroDataTable.Get("Ranger").GetEliteBuffValue(1), minion.DoubleShotChance, 0.01f, "레인저 Lv.1 2발 확률 (HeroData InitBuffValue)");

        HeroDataTable.HeroData archerData = HeroDataTable.Get("Ranger");
        Assert.IsNotNull(archerData);
        float atkLv1 = slime.statMgr.AttackPower;

        // (2026-12-11 사용자) Lv.2 1단계 스킬 해방 = 스탯 변화 화면에서 자동 (카드 없음) + 용사 레벨 2, 용사 강화 없음
        yield return LevelUp(slime);
        Assert.IsNotNull(canvas.newSkillPanel, "새 스킬 칸(StatChangeScreen/NewSkill) 연결");
        Assert.IsTrue(canvas.newSkillPanel.gameObject.activeSelf, "Lv.2 스킬 해방 = 새 스킬 칸 보임");
        Assert.AreEqual(hero.GetSkillName(0), canvas.newSkillPanel.titleText.text, "새 스킬 칸 = 1단계 스킬 이름");
        StringAssert.Contains("1단계", canvas.newSkillPanel.headerText.text);
        StringAssert.Contains("소모", canvas.newSkillPanel.descText.text, "소모 에너지 표시");
        yield return ConfirmStatScreen(canvas, hero.GetSkillName(0));
        if (canvas.CurrentStep == InGame.LevelUpCanvas.Step.HeroBoost)
            Assert.Fail("Lv.2엔 용사 강화 없음");
        yield return LevelUpRunePlayTest.PickMinionEnhanceCard();
        Assert.AreEqual(1, hero.UnlockedSkillCount);
        Assert.AreEqual(atkLv1 + archerData.GetAdd(StatType.AttackPower), slime.statMgr.AttackPower, 0.01f, "레벨업 = 슬라임 공격력 +AddAttackPower");
        Assert.AreEqual(archerData.GetEliteBuffValue(2), minion.DoubleShotChance, 0.01f, "레인저 Lv.2 2발 확률 (Init + Add)");
        Assert.AreEqual(2, hero.MaxCharges, "Lv.2 에너지 최대 2");

        // Lv.3 용사 강화 3장 = 정예 칸 추가 아닌 카드 2장 + 정예 칸 추가 1장 → 정예 칸 추가 (2단계 스킬 강화는 아직 안 나옴)
        yield return LevelUp(slime);
        Assert.IsFalse(canvas.newSkillPanel.gameObject.activeSelf, "스킬 해방이 없는 레벨 = 새 스킬 칸 숨김");
        yield return ConfirmStatScreen(canvas, "→");
        Assert.AreEqual(InGame.LevelUpCanvas.Step.HeroBoost, canvas.CurrentStep);
        var boost = Shown(canvas);
        Assert.AreEqual(3, boost.Length, "용사 강화 3장");
        Assert.IsFalse(boost.Any(p => p.Data == archer), "용사 카드는 안 나옴");
        var expandCards = boost.Where(p => p.Data.category == AbilityCategory.TileExpand).ToArray();
        Assert.AreEqual(1, expandCards.Length, "정예 칸 추가 1장");
        foreach (var p in boost) // (2026-11-26) 정예 칸 추가 카드 = 칸 그림만(아이콘 숨김), 나머지 = 아이콘
        {
            bool isExpand = p.Data.category == AbilityCategory.TileExpand;
            if (p.iconBgImage != null)
                Assert.AreEqual(!isExpand, p.iconBgImage.gameObject.activeSelf, $"{p.Data.title} IconBg 표시");
            if (p.shapeGrid != null && isExpand)
                Assert.IsTrue(p.shapeGrid.activeSelf, "정예 칸 추가 카드 = 칸 그림");
        }
        Assert.IsFalse(boost.Any(p => p.Data.prefab is HeroSkillEnhanceSlimeAbility s && s.skillIndex == 1), "2단계 스킬 강화는 2단계 해방 후");
        // (2026-11-29) 용사 강화 카드도 실제 클릭으로 선택 (바탕 Raycast Target 켜짐)
        var expandGraphic = expandCards[0].GetComponent<UnityEngine.UI.Graphic>();
        Assert.IsTrue(expandGraphic != null && expandGraphic.raycastTarget, "레벨업 카드 바탕 Raycast Target 켜짐");
        yield return new WaitForSecondsRealtime(1f); // 튀어나오는 연출(실제 시간) 중엔 클릭 무시
        UnityEngine.EventSystems.ExecuteEvents.Execute(expandCards[0].gameObject,
            new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current), UnityEngine.EventSystems.ExecuteEvents.pointerClickHandler);
        yield return WaitFrames(2);
        yield return LevelUpRunePlayTest.PickMinionEnhanceCard();
        Assert.AreEqual(3, inv.GetBuffTileOffsets().Count, "정예 칸 3칸");
        Assert.AreEqual(archerData.GetEliteBuffValue(3), minion.DoubleShotChance, 0.01f, "레인저 Lv.3 2발 확률");

        // Lv.4 용사 강화 → 충전 가속 (×0.8)
        AbilityData charge = setting.heroBoostAbilities.First(d => d.prefab is HeroEnergySlimeAbility e && e.boostType == HeroEnergyBoostType.ChargeTime);
        yield return LevelUpFlow(slime, canvas, "→", charge);
        Assert.AreEqual(GameSetting.HERO_ENERGY_CHARGE_TIME * 0.88f, hero.ChargeTime, 0.01f, "충전 가속 1 = ×0.88");

        // Lv.5 용사 강화 → 에너지 보유 증가 2 → 3, 최대 미니언 수 그대로
        AbilityData energyMax = setting.heroBoostAbilities.First(d => d.prefab is HeroEnergySlimeAbility e && e.boostType == HeroEnergyBoostType.MaxCharges);
        yield return LevelUpFlow(slime, canvas, "→", energyMax);
        Assert.AreEqual(3, hero.MaxCharges, "에너지 보유 증가 = 최대 3");
        Assert.AreEqual(baseMinionMax + LevelUpChoiceRule.GetMinionCountAdd(5), MinionFieldController.Instance.minionMaxCount, "Lv.5 최대 미니언 수");

        // Lv.6 2단계 스킬 해방 (자동)
        yield return LevelUpFlow(slime, canvas, hero.GetSkillName(1));
        Assert.AreEqual(2, hero.UnlockedSkillCount);

        // Lv.7 용사 강화(2단계 스킬 강화), 최대 미니언 수는 그대로 (2026-12-01, 이전 +1)
        AbilityData skill2 = setting.heroBoostAbilities.First(d => d.prefab is HeroSkillEnhanceSlimeAbility s && s.skillIndex == 1);
        StringAssert.Contains("→", skill2.GetDescription(1), "스킬 강화 카드 설명 = 강화 내용 (2026-12-08 스킬 이름은 카드 제목)");
        string eyeDesc = hero.GetSkillDesc(1);
        yield return LevelUpFlow(slime, canvas, "→", skill2);
        Assert.IsTrue(hero.IsSkillEnhanced(1));
        Assert.AreNotEqual(eyeDesc, hero.GetSkillDesc(1), "강화하면 스킬 설명 수치가 바뀜");
        Assert.AreEqual(baseMinionMax + LevelUpChoiceRule.GetMinionCountAdd(7), MinionFieldController.Instance.minionMaxCount, "Lv.7 최대 미니언 수");

        // Lv.8 충전 가속 2 (×0.64), Lv.9 아무 강화
        yield return LevelUpFlow(slime, canvas, "→", charge);
        Assert.AreEqual(GameSetting.HERO_ENERGY_CHARGE_TIME * 0.88f * 0.88f, hero.ChargeTime, 0.01f, "충전 가속 2 = ×0.88^2");
        yield return LevelUpFlow(slime, canvas, "→", null);

        // Lv.10 3단계 공용 스킬 (자동)
        yield return LevelUpFlow(slime, canvas, HeroSlimeAbility.COMMON_SKILL_NAME);
        Assert.AreEqual(3, hero.UnlockedSkillCount);
        Assert.AreEqual(archerData.GetEliteBuffValue(10), minion.DoubleShotChance, 0.01f, "레인저 Lv.10 2발 확률");

        // Lv.11·12 용사 강화
        yield return LevelUpFlow(slime, canvas, "→", null);
        yield return LevelUpFlow(slime, canvas, "→", null);
        Assert.AreEqual(baseMinionMax + LevelUpChoiceRule.GetMinionCountAdd(12), MinionFieldController.Instance.minionMaxCount, "Lv.12 최대 미니언 수");
        Assert.AreEqual(11, GameSetting.MINION_MIN_EXIST_COUNT + LevelUpChoiceRule.GetMinionCountAdd(12), "슬라임 5 → 용사 7 → 최대 11 (Lv.3·6·9·12 +1)");

        // 최대 레벨(12)이면 경험치 MAX, 더 못 삼
        Assert.AreEqual(GameSetting.SLIME_MAX_LEVEL, slime.lv);
        Assert.IsTrue(slime.IsMaxLv);
        slime.AddDiceCoin(10);
        int coin = slime.diceCoin;
        Assert.IsFalse(slime.TryBuyExp(), "최대 레벨이면 경험치 구매 불가");
        Assert.AreEqual(coin, slime.diceCoin);
        slime.AddExp(5);
        Assert.AreEqual(GameSetting.SLIME_MAX_LEVEL, slime.lv);
        Assert.AreEqual(0, slime.pendingLevelUps);
    }

    static LevelUpStatPanel[] Shown(InGame.LevelUpCanvas canvas) => canvas.levelUpStatPanels.Where(p => p != null && p.gameObject.activeSelf).ToArray();

    static IEnumerator LevelUp(Slime slime)
    {
        slime.AddExp(slime.MaxExp);
        yield return WaitFrames(2);
        Assert.IsTrue(InGame.LevelUpCanvas.Instance.gameObject.activeSelf, $"Lv.{slime.lv} 레벨업 창이 안 열림");
    }

    // 스탯 변화 화면: contains가 글씨에 있어야 함 → 확인
    static IEnumerator ConfirmStatScreen(InGame.LevelUpCanvas canvas, string contains)
    {
        Assert.IsTrue(canvas.IsStatChangeScreen, $"Lv.{Slime.Instance.ChoiceLevel} 스탯 변화 화면이 안 나옴 (단계 {canvas.CurrentStep})");
        // (2026-11-28) 비교 칸 줄 + 추가 글씨 + 새 스킬 칸을 합친 내용으로 확인
        string shownText = canvas.StatScreenSummary;
        StringAssert.Contains(contains, shownText);
        Assert.IsTrue(canvas.statScreenConfirmButton != null, "확인 버튼");
        int pending = Slime.Instance.pendingLevelUps;
        canvas.statScreenConfirmButton.onClick.Invoke();
        yield return WaitFrames(2);
        Assert.AreEqual(pending, Slime.Instance.pendingLevelUps, "스탯 화면 확인으로는 레벨업이 소모되지 않음");
        Assert.IsTrue(canvas.gameObject.activeSelf, "확인 다음 단계로 다시 열려야 함");
    }

    // 레벨업 → 스탯 변화 화면(statText 포함) → (pickBoost가 있거나 용사 강화 단계면) 용사 강화 카드 → 미니언 강화
    // pickBoost = null이면 용사 강화 단계가 나오는지 보지 않고, 나오면 첫 카드
    static IEnumerator LevelUpFlow(Slime slime, InGame.LevelUpCanvas canvas, string statText, AbilityData pickBoost = null)
    {
        yield return LevelUp(slime);
        yield return ConfirmStatScreen(canvas, statText);
        if (canvas.CurrentStep == InGame.LevelUpCanvas.Step.HeroBoost)
        {
            var shown = Shown(canvas);
            Assert.AreEqual(3, shown.Length, $"Lv.{slime.ChoiceLevel} 용사 강화 카드 수");
            if (pickBoost != null)
                shown[0].SetData(pickBoost, slime.abilityInventory.GetLevel(pickBoost) + 1);
            shown[0].OnClickedSelect();
            yield return WaitFrames(2);
            Assert.AreEqual(1, slime.pendingLevelUps, "용사 강화로는 레벨업이 소모되지 않음");
        }
        else
            Assert.IsNull(pickBoost, $"Lv.{slime.ChoiceLevel} 용사 강화 단계가 안 나옴");
        yield return LevelUpRunePlayTest.PickMinionEnhanceCard();
        Assert.AreEqual(0, slime.pendingLevelUps);
    }
}
