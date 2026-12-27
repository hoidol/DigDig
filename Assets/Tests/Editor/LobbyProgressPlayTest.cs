using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

// (2026-12-05 사용자) 로비 성장 테스트: 유저 경험치 얻기 · 유저 레벨업 · 미니언 구매(해금) · 용사 구매(해금)
// 데이터(해금 레벨·해금 방식)는 시트 값으로 매번 바뀌므로 대상 미니언·용사는 실행 중 데이터에서 고른다
// 저장 파일(Assets/User*.json)은 InGamePlayTestBase가 백업·복원, 용사 패스 PlayerPrefs는 이 테스트가 복원
public class LobbyProgressPlayTest : InGamePlayTestBase
{
    const float TIMEOUT = 30f;

    static UserDataManager User => UserDataManager.Instance;
    static UserMyInfoManager MyInfo => User.userMyInfoManager;
    static UserMyInfoData Info => MyInfo.userMyInfoData;
    static UserMinionManager Minions => User.userMinionManager;
    static UserHeroManager Heroes => User.userHeroManager;
    static UserMyInfoData SavedMyInfo => SaveManager.LoadData<UserMyInfoData>(UserMyInfoManager.UserDataFileName);

    IEnumerator EnterLobby()
    {
        if (!Application.isPlaying) { BeforeEnterPlayMode(LOBBY_SCENE_PATH); yield return new EnterPlayMode(); }
        yield return WaitLobbyStart();
        yield return WaitUntil(() => Lobby.LobbyManager.Instance != null && Lobby.LobbyManager.Instance.lobbyState == LobbyState.Battle, "로비가 시작되지 않음");
        UserMyInfoManager.unshownGainExp = 0;
    }

    // ───────────────────────── 1. 경험치 얻기 ─────────────────────────
    [UnityTest]
    public IEnumerator UserExp_Gain()
    {
        yield return EnterLobby();
        yield return ExpBody();
        AssertNoErrors();
    }

    IEnumerator ExpBody()
    {
        current = "경험치 얻기";
        Info.lv = 3;
        Info.exp = 0;
        int expEvents = 0;
        System.Action<ChangedUserExpEvent> onExp = _ => expEvents++;
        GameEventBus.Subscribe(onExp);
        try
        {
            MyInfo.AddExp(10);
            Assert.AreEqual(10, Info.exp, "경험치 +10");
            Assert.AreEqual(3, Info.lv, "경험치만으로는 레벨이 안 오름 (레벨업은 로비 처리)");
            Assert.AreEqual(1, expEvents, "경험치 변경 이벤트");
            yield return WaitFrames(3);
            AssertMyInfoPanels();

            // 0·음수는 무시
            MyInfo.AddExp(0);
            MyInfo.AddExp(-5);
            Assert.AreEqual(10, Info.exp, "0·음수 경험치는 무시");
            Assert.AreEqual(1, expEvents, "무시한 경험치는 이벤트 없음");

            // 필요 경험치를 넘겨도 경험치는 쌓이기만 (넘친 경험치 이월은 레벨업 때)
            MyInfo.AddExp(MyInfo.GetMaxExp());
            Assert.AreEqual(10 + UserMyInfoManager.CalcMaxExp(3), Info.exp);
            Assert.IsTrue(MyInfo.CheckLevelUp(), "필요 경험치 이상 = 레벨업 가능");

            yield return WaitSaveFlushed();
            Assert.AreEqual(Info.exp, SavedMyInfo.exp, "저장: 경험치");

            // 최대 레벨이면 경험치를 안 받고 0 유지
            Info.lv = UserMyInfoManager.MAX_LEVEL;
            Info.exp = 0;
            MyInfo.AddExp(100);
            Assert.AreEqual(0, Info.exp, "최대 레벨 = 경험치 0 유지");
            Assert.IsFalse(MyInfo.CheckLevelUp(), "최대 레벨은 레벨업 없음");
            Assert.AreEqual(0, UserMyInfoManager.GetGainExp(UserMyInfoManager.MAX_LEVEL, 100), "결과 화면 보상도 0");
        }
        finally
        {
            GameEventBus.Unsubscribe(onExp);
        }

        // 필요 경험치 표 = 50 + 25 × lv
        Assert.AreEqual(50, UserMyInfoManager.CalcMaxExp(0));
        Assert.AreEqual(75, UserMyInfoManager.CalcMaxExp(1));
        Assert.AreEqual(100, UserMyInfoManager.CalcMaxExp(2));
        // 결과 화면 미리보기: 레벨 경계를 넘으면 다음 레벨로
        var (lv, exp) = UserMyInfoManager.AdvanceExp(0, 40, 50); // 90 → Lv.1 + 40
        Assert.AreEqual(1, lv);
        Assert.AreEqual(40f, exp, 0.001f);
        var (maxLv, maxExp) = UserMyInfoManager.AdvanceExp(UserMyInfoManager.MAX_LEVEL - 1, 0, 100000);
        Assert.AreEqual(UserMyInfoManager.MAX_LEVEL, maxLv, "최대 레벨에서 멈춤");
        Assert.AreEqual(0f, maxExp, "최대 레벨 경험치 0");
    }

    // ───────────────────────── 2. 레벨업 ─────────────────────────
    [UnityTest]
    public IEnumerator UserLevel_Up()
    {
        yield return EnterLobby();
        yield return LevelUpBody();
        AssertNoErrors();
    }

    IEnumerator LevelUpBody()
    {
        // ── 직접: 경험치가 모자라면 안 오름 / 딱 맞으면 오르고 남은 경험치 이월 ──
        current = "레벨업 계산";
        Info.lv = 1;
        Info.exp = UserMyInfoManager.CalcMaxExp(1) - 1;
        Assert.IsFalse(MyInfo.CheckLevelUp());
        Assert.IsFalse(MyInfo.LevelUp(), "경험치가 모자라면 레벨업 안 함");
        Assert.AreEqual(1, Info.lv);
        Info.exp = UserMyInfoManager.CalcMaxExp(1) + 7;
        Assert.IsTrue(MyInfo.LevelUp());
        Assert.AreEqual(2, Info.lv);
        Assert.AreEqual(7, Info.exp, "넘친 경험치 이월");

        // 최대 레벨에 닿으면 남은 경험치는 버림
        Info.lv = UserMyInfoManager.MAX_LEVEL - 1;
        Info.exp = UserMyInfoManager.CalcMaxExp(Info.lv) + 30;
        Assert.IsTrue(MyInfo.LevelUp());
        Assert.AreEqual(UserMyInfoManager.MAX_LEVEL, Info.lv);
        Assert.AreEqual(0, Info.exp, "최대 레벨 = 남은 경험치 버림");
        Assert.IsFalse(MyInfo.LevelUp(), "최대 레벨에선 더 안 오름");

        // ── 로비 흐름: 받은 경험치로 2레벨 → 레벨마다 레벨업 창 → (해금이 있으면) 해금 창 ──
        // 해금이 있는 레벨 = 자동 해금 미니언이 있는 가장 낮은 레벨 (없으면 2)
        current = "로비 레벨업 창";
        int target = GameSetting.MINION_LEVEL_UNLOCKS
            .Where(e => e.lv > 0 && MinionManager.Instance.GetMinionData(e.key)?.unlockType == UnitUnlockType.Auto)
            .Select(e => e.lv).DefaultIfEmpty(2).Min();
        int startLv = target - 1;
        // 그 레벨들에 해금되는 미니언·용사는 미보유로 (해금 창에 나오게)
        foreach (int lv in new[] { target, target + 1 })
        {
            foreach (string key in UserMinionManager.GetLevelUnlockKeysAt(lv))
                if (!User.userPurchaseManager.HasPurchased(UnitUnlock.MinionProductKey(key)))
                    Minions.GetUserMinion(key).own = false;
            foreach (string key in UserHeroManager.GetLevelUnlockKeysAt(lv))
                Heroes.GetUserHero(key).own = false;
        }
        var expected = new Dictionary<int, int>(); // 레벨 → 해금 창 카드 수
        foreach (int lv in new[] { target, target + 1 })
            expected[lv] = UserMinionManager.GetLevelUnlockKeysAt(lv).Count(k => !Minions.GetUserMinion(k).own)
                + UserHeroManager.GetLevelUnlockKeysAt(lv).Count(k => !Heroes.GetUserHero(k).own);

        int gain = UserMyInfoManager.CalcMaxExp(startLv) + UserMyInfoManager.CalcMaxExp(target) + 5;
        Info.lv = startLv;
        Info.exp = gain;
        UserMyInfoManager.unshownGainExp = gain; // 결과 화면에서 받고 로비로 돌아온 것과 같음
        StartLobbyAgain();

        // 받기 전 경험치(0)부터 바가 차오름
        yield return WaitUntil(() => Object.FindObjectsByType<MyInfoPanel>(FindObjectsInactive.Include, FindObjectsSortMode.None).Any(p => p.IsAnimating), "경험치 바 연출이 안 시작됨");
        for (int lv = target; lv <= target + 1; lv++)
        {
            current = $"Lv.{lv} 레벨업 창";
            int checkLv = lv;
            yield return WaitUntil(() => Lobby.UserLevelUpCanvas.Instance != null && Lobby.UserLevelUpCanvas.Instance.gameObject.activeInHierarchy, $"Lv.{lv} 레벨업 창이 안 열림");
            Assert.AreEqual(lv, Info.lv, "레벨");
            Assert.AreEqual(lv.ToString(), Lobby.UserLevelUpCanvas.Instance.lvText.text, "레벨업 창 레벨 글씨");
            foreach (string key in UserMinionManager.GetLevelUnlockKeysAt(lv))
                if (MinionManager.Instance.GetMinionData(key)?.unlockType == UnitUnlockType.Auto)
                    Assert.IsTrue(Minions.GetUserMinion(key).own, $"자동 해금 미니언 {key} 보유");
            foreach (string key in UserHeroManager.GetLevelUnlockKeysAt(lv))
                Assert.IsTrue(Heroes.GetUserHero(key).own, $"무료 용사 {key} 보유");
            Lobby.UserLevelUpCanvas.Instance.CloseCanvas();
            yield return WaitFrames(3);

            if (expected[lv] > 0)
            {
                current = $"Lv.{lv} 해금 창";
                yield return WaitUntil(() => Lobby.UnlockedCanvas.Instance != null && Lobby.UnlockedCanvas.Instance.gameObject.activeInHierarchy, $"Lv.{lv} 해금 창이 안 열림");
                var unlocked = Lobby.UnlockedCanvas.Instance;
                int cards = unlocked.cardContainer.Cast<Transform>().Count(t => t.gameObject.activeSelf && t.gameObject != unlocked.cardTemplate);
                Assert.AreEqual(expected[lv], cards, "해금 창 카드 수 = 이 레벨에 새로 받은 미니언·용사");
                unlocked.CloseCanvas();
                yield return WaitFrames(3);
            }
        }
        current = "로비 레벨업 끝";
        yield return WaitUntil(() => Object.FindObjectsByType<MyInfoPanel>(FindObjectsInactive.Include, FindObjectsSortMode.None).All(p => !p.IsAnimating), "경험치 바 연출이 안 끝남");
        Assert.IsFalse(Lobby.UserLevelUpCanvas.Instance.gameObject.activeInHierarchy, "2레벨만 올라야 함");
        Assert.AreEqual(target + 1, Info.lv);
        Assert.AreEqual(5, Info.exp, "남은 경험치");
        Assert.AreEqual(0, UserMyInfoManager.unshownGainExp);
        Assert.AreEqual(UserSlimeManager.GetTotalPoints(target + 1), User.userSlimeManager.TotalPoints, "레벨업으로 수련 포인트");
        AssertMyInfoPanels();
        yield return WaitSaveFlushed();
        Assert.AreEqual(target + 1, SavedMyInfo.lv, "저장: 레벨");
        Assert.AreEqual(5, SavedMyInfo.exp, "저장: 경험치");
    }

    // LobbyManager.StartLobby(로비 진입 처리: 경험치 바·레벨업 창·해금 창)를 다시 돌림 (씬을 다시 열지 않고)
    static void StartLobbyAgain()
    {
        var method = typeof(Lobby.LobbyManager).GetMethod("StartLobby", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        Assert.IsNotNull(method, "LobbyManager.StartLobby 없음");
        Lobby.LobbyManager.ReturnedFromInGame = true; // (2026-12-06) 레벨업 창은 인게임에서 돌아왔을 때만 뜸
        method.Invoke(Lobby.LobbyManager.Instance, new object[] { UniTask.CompletedTask });
    }

    // ───────────────────────── 3. 미니언 구매 ─────────────────────────
    [UnityTest]
    public IEnumerator Minion_Buy()
    {
        yield return EnterLobby();
        yield return MinionBuyBody();
        AssertNoErrors();
    }

    IEnumerator MinionBuyBody()
    {
        int bought = 0;
        System.Action<BoughtMinionEvent> onBought = _ => bought++;
        GameEventBus.Subscribe(onBought);
        try
        {
            // ── 자동 해금 미니언: 레벨 미달 = 잠김, 레벨 도달 = 해금 → 보유 ──
            var auto = GameSetting.MINION_LEVEL_UNLOCKS.FirstOrDefault(e => e.lv > 0 && MinionManager.Instance.GetMinionData(e.key)?.unlockType == UnitUnlockType.Auto);
            if (auto.key != null)
            {
                current = $"자동 해금 {auto.key}";
                Minions.GetUserMinion(auto.key).own = false;
                Info.lv = auto.lv - 1;
                Assert.AreEqual(MinionBuyState.Locked, Minions.GetBuyState(auto.key), "레벨 미달 = 잠김");
                MinionBuyResult result = MinionBuyResult.Success;
                Minions.UnlockMinion(auto.key, r => result = r);
                Assert.AreEqual(MinionBuyResult.Locked, result, "잠김이면 해금 안 됨");
                Assert.IsFalse(Minions.GetUserMinion(auto.key).own);

                Info.lv = auto.lv;
                Assert.AreEqual(MinionBuyState.Buyable, Minions.GetBuyState(auto.key), "레벨 도달 = 해금 가능");
                Minions.UnlockMinion(auto.key, r => result = r);
                yield return WaitFrames(3);
                Assert.AreEqual(MinionBuyResult.Success, result);
                Assert.IsTrue(Minions.GetUserMinion(auto.key).own, "해금 → 보유");
                Assert.AreEqual(MinionBuyState.Owned, Minions.GetBuyState(auto.key));
                Assert.AreEqual(1, bought, "BoughtMinionEvent");

                Minions.UnlockMinion(auto.key, r => result = r);
                Assert.AreEqual(MinionBuyResult.AlreadyOwned, result, "이미 보유");

                // 자동 지급: 보유를 빼도 로비 시작 때 다시 받음 (레벨이 됐으면)
                Minions.GetUserMinion(auto.key).own = false;
                User.GrantAutoUnlocks();
                Assert.IsTrue(Minions.GetUserMinion(auto.key).own, "자동 해금 미니언은 레벨이 되면 자동 지급");
                yield return WaitSaveFlushed();
                Assert.IsTrue(SavedMinion(auto.key), "저장: 보유");
            }

            // ── 인앱 미니언: 상점 칸 가격 → 결제(테스트 중엔 바로 성공) → 보유 + 구매 기록 → 구매 복원 ──
            string inApp = GameSetting.MINION_LEVEL_UNLOCKS.Select(e => e.key)
                .FirstOrDefault(k => MinionManager.Instance.GetMinionData(k)?.unlockType == UnitUnlockType.InApp);
            if (inApp != null)
            {
                current = $"인앱 {inApp}";
                string productKey = UnitUnlock.MinionProductKey(inApp);
                Assert.IsNotNull(ProductManager.Instance.GetProductData(productKey), $"ProductData.csv에 {productKey} 행 (인앱 미니언 상품)");
                User.userPurchaseManager.userPurchaseData.userPurchases.RemoveAll(p => p.key == productKey);
                Minions.GetUserMinion(inApp).own = false;
                Info.lv = Mathf.Max(Info.lv, UserMinionManager.GetUnlockLevel(inApp));
                Assert.AreEqual(MinionBuyState.Buyable, Minions.GetBuyState(inApp));

                Lobby.LobbyManager.Instance.OpenCanvas(LobbyState.Shop);
                yield return WaitFrames(3);
                var shop = Object.FindFirstObjectByType<ShopCanvas>(FindObjectsInactive.Include);
                UnitShopPanel panel = shop.GetComponentsInChildren<UnitShopPanel>(true).FirstOrDefault(p => p.kind == UnitShopPanel.UnitKind.Minion && p.key == inApp);
                Assert.IsNotNull(panel, $"상점에 {inApp} 칸");
                panel.UpdatePanel();
                Assert.IsTrue(panel.buyButton.interactable, "구매 가능");
                Assert.AreEqual(UnitUnlock.GetPriceText(UnitUnlockType.InApp, productKey), panel.priceDisplay.valueText.text, "가격 표시");

                int before = bought;
                MinionBuyResult result = MinionBuyResult.Locked;
                panel.Buy(r => result = r);
                yield return WaitUntil(() => result == MinionBuyResult.Success, "인앱 결제 결과가 안 옴");
                Assert.IsTrue(Minions.GetUserMinion(inApp).own, "결제 → 보유");
                Assert.IsTrue(User.userPurchaseManager.HasPurchased(productKey), "구매 기록");
                Assert.AreEqual(before + 1, bought, "BoughtMinionEvent");
                Assert.AreEqual(TranslateManager.GetText("Shop_Owned"), panel.priceDisplay.valueText.text, "칸 = 보유");
                Assert.IsFalse(panel.buyButton.interactable);

                // 구매 복원: 보유가 빠져도 구매 기록이 있으면 다시 보유
                Minions.GetUserMinion(inApp).own = false;
                User.GrantAutoUnlocks();
                Assert.IsTrue(Minions.GetUserMinion(inApp).own, "구매 기록 → 구매 복원");
                yield return WaitSaveFlushed();
                Assert.IsTrue(SavedMinion(inApp), "저장: 보유");
                Assert.IsTrue(SaveManager.LoadData<UserPurchaseData>(UserPurchaseManager.UserDataFileName).userPurchases.Any(p => p.key == productKey), "저장: 구매 기록");
            }

            Assert.IsTrue(auto.key != null || inApp != null, "해금할 미니언이 데이터에 없음");
        }
        finally
        {
            GameEventBus.Unsubscribe(onBought);
        }
    }

    static bool SavedMinion(string key) =>
        SaveManager.LoadData<UserMinionData>(UserMinionManager.UserDataFileName).userMinions.Any(m => m.key == key && m.own);

    // ───────────────────────── 4. 용사 구매 ─────────────────────────
    [UnityTest]
    public IEnumerator Hero_Buy()
    {
        yield return EnterLobby();
        try
        {
            yield return HeroBuyBody();
        }
        finally
        {
            HeroPass.ForceActiveForTest = null;
        }
        AssertNoErrors();
    }

    IEnumerator HeroBuyBody()
    {
        var heroes = HeroDataTable.Instance.heroDatas.Where(h => h != null && !h.hidden).ToList();
        int bought = 0;
        System.Action<BoughtHeroEvent> onBought = _ => bought++;
        GameEventBus.Subscribe(onBought);
        try
        {
            // 용사 패스가 없는 상태에서 시작 (용사 패스·프리미엄 게임 팩 기록 지움)
            User.userPurchaseManager.userPurchaseData.userPurchases.RemoveAll(p => HeroPass.KEYS.Contains(p.key) || HeroDataTable.Get(p.key) != null); // (2026-12-24) 용사 개별 구매 기록도
            Assert.IsFalse(HeroPass.IsActive, "용사 패스 없음");

            // ── 무료 용사: 레벨 미달 = 잠김, 레벨 도달 = 해금 → 보유 ──
            HeroDataTable.HeroData free = heroes.Where(h => h.isFree && h.unlockLv > 0).OrderBy(h => h.unlockLv).FirstOrDefault();
            if (free != null)
            {
                current = $"무료 용사 {free.key}";
                Heroes.GetUserHero(free.key).own = false;
                Info.lv = free.unlockLv - 1;
                Assert.AreEqual(MinionBuyState.Locked, Heroes.GetBuyState(free.key), "레벨 미달 = 잠김");
                MinionBuyResult result = MinionBuyResult.Success;
                Heroes.UnlockHero(free.key, r => result = r);
                Assert.AreEqual(MinionBuyResult.Locked, result);
                Assert.IsFalse(Heroes.IsOwned(free.key));

                Info.lv = free.unlockLv;
                Assert.AreEqual(MinionBuyState.Buyable, Heroes.GetBuyState(free.key));
                Heroes.UnlockHero(free.key, r => result = r);
                Assert.AreEqual(MinionBuyResult.Success, result);
                Assert.IsTrue(Heroes.IsOwned(free.key), "해금 → 보유");
                Assert.AreEqual(1, bought, "BoughtHeroEvent");
                Heroes.UnlockHero(free.key, r => result = r);
                Assert.AreEqual(MinionBuyResult.AlreadyOwned, result);

                // 자동 지급: 보유를 빼도 로비 시작 때 다시 받음
                Heroes.GetUserHero(free.key).own = false;
                User.GrantAutoUnlocks();
                Assert.IsTrue(Heroes.IsOwned(free.key), "무료 용사는 레벨이 되면 자동 지급");
                yield return WaitSaveFlushed();
                Assert.IsTrue(SaveManager.LoadData<UserHeroData>(UserHeroManager.UserDataFileName).userHeroes.Any(h => h.key == free.key && h.own), "저장: 보유");
            }

            // ── (2026-12-24) 유료 용사: 상점 칸 = 그 용사 가격 → 개별 결제(테스트 중엔 바로 성공) → 영구 보유 / 용사 패스 = 모든 유료 용사 영구 ──
            HeroDataTable.HeroData pass = heroes.FirstOrDefault(h => !h.isFree && UserHeroManager.HasHeroProduct(h.key));
            if (pass != null)
            {
                current = $"유료 용사 {pass.key}";
                Assert.IsNotNull(HeroPass.Product, "ProductData.csv에 HeroFullEdition 상품");
                Heroes.GetUserHero(pass.key).own = false;
                Assert.IsFalse(Heroes.IsOwned(pass.key), "구매 전 = 이용 불가");
                Assert.AreEqual(MinionBuyState.Buyable, Heroes.GetBuyState(pass.key), "유료 용사 = 레벨과 상관없이 구매");

                Lobby.LobbyManager.Instance.OpenCanvas(LobbyState.Shop);
                yield return WaitFrames(3);
                var shop = Object.FindFirstObjectByType<ShopCanvas>(FindObjectsInactive.Include);
                UnitShopPanel panel = shop.GetComponentsInChildren<UnitShopPanel>(true).FirstOrDefault(p => p.kind == UnitShopPanel.UnitKind.Hero && p.key == pass.key);
                Assert.IsNotNull(panel, $"상점에 {pass.key} 칸");
                panel.UpdatePanel();
                Assert.AreEqual(UnitUnlock.GetPriceText(UnitUnlockType.InApp, pass.key), panel.priceDisplay.valueText.text, "유료 용사 칸 = 그 용사 가격");
                Assert.IsTrue(panel.buyButton.interactable);

                int before = bought;
                MinionBuyResult result = MinionBuyResult.Locked;
                panel.Buy(r => result = r);
                yield return WaitUntil(() => result == MinionBuyResult.Success, "용사 결제 결과가 안 옴");
                Assert.IsTrue(User.userPurchaseManager.HasPurchased(pass.key), "구매 기록 = 용사 key");
                Assert.IsTrue(Heroes.IsOwned(pass.key));
                Assert.IsTrue(Heroes.GetUserHero(pass.key).own, "개별 구매 = 보유(own) 저장");
                Assert.IsFalse(HeroPass.IsActive, "개별 구매는 용사 패스가 아님");
                Assert.AreEqual(before + 1, bought, "BoughtHeroEvent");
                Assert.AreEqual(TranslateManager.GetText("Shop_Owned"), panel.priceDisplay.valueText.text, "칸 = 보유");

                // 용사 패스 = 남은 유료 용사 모두
                bool passOk = false;
                HeroPass.Buy(ok => passOk = ok);
                yield return WaitUntil(() => passOk, "용사 패스 결제 결과가 안 옴");
                Assert.IsTrue(HeroPass.IsActive);
                Assert.IsTrue(heroes.Where(h => !h.isFree).All(h => Heroes.IsOwned(h.key)), "용사 패스 = 모든 유료 용사");

                // 프리미엄 게임 팩만 있어도 이용 (오래전에 샀어도 = 영구)
                var purchases = User.userPurchaseManager.userPurchaseData.userPurchases;
                purchases.RemoveAll(p => p.key == InAppProductInfo.HERO_PASS_KEY);
                purchases.RemoveAll(p => p.key == pass.key); // 개별 구매 기록·보유도 지우고 확인
                Heroes.GetUserHero(pass.key).own = false;
                Assert.IsFalse(Heroes.IsOwned(pass.key), "구매 기록 없음 = 이용 불가");
                User.userPurchaseManager.AddUserPurchase(InAppProductInfo.BASE_GAME_PACK_KEY).purchaseTime =
                    TimeManager.DateTimeToString(TimeManager.Now.AddDays(-400));
                Assert.IsTrue(Heroes.IsOwned(pass.key), "프리미엄 게임 팩 = 영구 이용");
            }

            Assert.IsTrue(free != null || pass != null, "해금할 용사가 데이터에 없음");
        }
        finally
        {
            GameEventBus.Unsubscribe(onBought);
        }
    }

    // ───────────────────────── 공용 ─────────────────────────
    static void AssertMyInfoPanels()
    {
        foreach (var panel in Object.FindObjectsByType<MyInfoPanel>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            panel.UpdatePanel();
            Assert.AreEqual($"LV.{Info.lv}", panel.lvText.text, "MyInfoPanel 레벨 표시");
            if (!MyInfo.IsMaxLv)
                Assert.AreEqual($"{Info.exp}/{MyInfo.GetMaxExp()}", panel.expText.text, "MyInfoPanel 경험치 표시");
        }
    }

    // 저장은 UserDataManager.LateUpdate에서 몰아서 씀 → 대기 목록이 빌 때까지
    IEnumerator WaitSaveFlushed()
    {
        var field = typeof(UserDataManager).GetField("dirtySaveManagers", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        yield return WaitUntil(() => ((System.Collections.IList)field.GetValue(User)).Count == 0, "저장 대기 목록이 비지 않음");
    }

    IEnumerator WaitUntil(System.Func<bool> condition, string failMessage)
    {
        double end = EditorApplication.timeSinceStartup + TIMEOUT;
        while (!condition())
        {
            if (EditorApplication.timeSinceStartup > end)
                Assert.Fail($"{failMessage}\n{string.Join("\n", errors.Distinct())}");
            yield return WaitRealtime(0f);
        }
    }
}
