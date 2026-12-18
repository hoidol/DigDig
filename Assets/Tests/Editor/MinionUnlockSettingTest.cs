using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

// (2026-11-20) 미니언 지급 설정 (Resources/MinionUnlockSetting): 초기 지급·레벨 지급 key가 실제 미니언인지, 중복·권능 해금 레벨 겹침 없음
public class MinionUnlockSettingTest
{
    static HashSet<string> AllMinionKeys()
    {
        var keys = new HashSet<string>();
        foreach (string guid in AssetDatabase.FindAssets("t:MinionData"))
        {
            var data = AssetDatabase.LoadAssetAtPath<MinionData>(AssetDatabase.GUIDToAssetPath(guid));
            if (data != null && !string.IsNullOrEmpty(data.key))
                keys.Add(data.key);
        }
        return keys;
    }

    [Test]
    public void Setting_KeysValid_NoDuplicate()
    {
        var setting = Resources.Load<MinionUnlockSetting>(MinionUnlockSetting.RESOURCE_PATH);
        Assert.IsNotNull(setting, "Resources/MinionUnlockSetting 없음");
        Assert.AreEqual(GameSetting.MINION_SLOT_COUNT, setting.initMinionKeys.Length, "초기 지급 = 장착 칸 수");

        var all = AllMinionKeys();
        var used = setting.initMinionKeys.Concat(setting.levelUnlocks.Select(e => e.key)).ToList();
        foreach (string key in used)
            Assert.IsTrue(all.Contains(key), $"없는 미니언 key: {key}");
        Assert.AreEqual(used.Count, used.Distinct().Count(), "중복 key");

        // (2026-12-01) 자동 해금은 레벨 1 이상, 인앱(NeedToBuy)은 0(처음부터 구매 가능)도 됨
        var dataByKey = new Dictionary<string, MinionData>();
        foreach (string guid in AssetDatabase.FindAssets("t:MinionData"))
        {
            var d = AssetDatabase.LoadAssetAtPath<MinionData>(AssetDatabase.GUIDToAssetPath(guid));
            if (d != null && !string.IsNullOrEmpty(d.key)) dataByKey[d.key] = d;
        }
        foreach (var e in setting.levelUnlocks)
        {
            bool paid = dataByKey.TryGetValue(e.key, out var d) && d.unlockType == UnitUnlockType.InApp;
            if (!paid)
                Assert.Greater(e.level, 0, e.key);
        }
    }

    [Test]
    public void ScavengerAndBreeze_NotUsed()
    {
        Assert.IsFalse(GameSetting.IsUsedMinion("Scavenger"));
        Assert.IsFalse(GameSetting.IsUsedMinion("Breeze"));
        // (2026-12-02) 잎새(Vine) 추가 → 13종
        Assert.AreEqual(13, GameSetting.INIT_MINION_KEYS.Length + GameSetting.MINION_LEVEL_UNLOCKS.Length);
    }

    [Test]
    public void LevelUnlockKeys_ByLevel()
    {
        // (2026-12-01) MinionData.csv unnlockLv: Iron 2 · Bounce 5 · Pierce 8 · Mine 10, 인앱(Thunder·Berserker·Mortar) = 0
        CollectionAssert.AreEquivalent(new[] { "Iron", "Thunder", "Berserker", "Mortar" }, UserMinionManager.GetLevelUnlockKeys(4));
        CollectionAssert.AreEquivalent(new[] { "Thunder", "Berserker", "Mortar" }, UserMinionManager.GetLevelUnlockKeys(0));
    }

    // (2026-11-24) 레벨 해금 = 구매 가능 (자동 지급 아님)
    [Test]
    public void BuyState_ByLevel()
    {
        Assert.AreEqual(MinionBuyState.Owned, UserMinionManager.GetBuyState(true, 3, 0), "보유면 레벨과 상관없이 보유");
        Assert.AreEqual(MinionBuyState.Locked, UserMinionManager.GetBuyState(false, 3, 2), "레벨 미달 = 잠김");
        Assert.AreEqual(MinionBuyState.Buyable, UserMinionManager.GetBuyState(false, 3, 3), "레벨 도달 = 구매 가능");
        Assert.AreEqual(MinionBuyState.Locked, UserMinionManager.GetBuyState(false, -1, 30), "목록에 없는 미니언 = 잠김");
        Assert.AreEqual(5, UserMinionManager.GetUnlockLevel("Bounce"));
        Assert.AreEqual(0, UserMinionManager.GetUnlockLevel(GameSetting.INIT_MINION_KEYS[0]));
        CollectionAssert.AreEqual(new[] { "Iron" }, UserMinionManager.GetLevelUnlockKeysAt(2));
    }

    // (2026-12-01) MinionData.csv NeedToBuy: FALSE·빈칸·0 = 자동 / TRUE·가격 = 인앱
    [Test]
    public void NeedToBuy_Parse()
    {
        Assert.AreEqual(UnitUnlockType.Auto, UnitUnlock.ParseNeedToBuy("FALSE"));
        Assert.AreEqual(UnitUnlockType.Auto, UnitUnlock.ParseNeedToBuy(""));
        Assert.AreEqual(UnitUnlockType.Auto, UnitUnlock.ParseNeedToBuy("0"));
        Assert.AreEqual(UnitUnlockType.InApp, UnitUnlock.ParseNeedToBuy("TRUE"));
        Assert.AreEqual(UnitUnlockType.InApp, UnitUnlock.ParseNeedToBuy("1.99"));
    }

    // (2026-12-01) 용사 자동 해금 (HeroData.csv isFree + unnlockLv) → 로비 해금 창: 가디언 쉴드 Lv.6
    [Test]
    public void HeroLevelUnlock_GuardianShieldAt6()
    {
        CollectionAssert.Contains(UserHeroManager.GetLevelUnlockKeysAt(6), "GuardianShield");
        CollectionAssert.DoesNotContain(UserHeroManager.GetLevelUnlockKeysAt(5), "GuardianShield");
        CollectionAssert.IsEmpty(UserHeroManager.GetLevelUnlockKeysAt(0), "처음부터 보유하는 용사는 해금 창 없음");
    }
}
