using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// (2026-11-26) 용사 보유 (UserHero.own). 저장 파일 = UserHeroData (서버 항목도 같은 이름)
// - (2026-11-27) HeroData.csv isFree TRUE = 유저 레벨 ≥ unnlockLv면 무료 보유(own, 불러올 때·레벨업·로비 시작)
//   isFree가 아닌 용사 = (2026-12-24) 하나씩 구매(상품 key = 용사 key, 영구) 또는 용사 패스(영구, HeroPass)로 이용. 레벨 조건 없음
// - 상태 = 보유(이용 가능) / 해금 가능(패스 필요) / 잠김(무료 용사 레벨 미달) (미니언 MinionBuyState와 같은 이름, GetBuyState)
// - UnlockHero = 유료 용사면 그 용사 상품 결제(개별 상품이 없으면 용사 패스) → BoughtHeroEvent
// - 인게임 Lv.1 용사 선택 카드는 보유한 용사만 (LevelUpCanvas.MakeChoiceInput), 로비 [용사] 탭 보유 표시도 여기 기준
[System.Serializable]
public class UserHeroManager : UserBaseManager
{
    public const string UserDataFileName = "UserHeroData";

    [field: SerializeField]
    public UserHeroData userHeroData { get; private set; }

    public override void LoadData()
    {
        userHeroData = SaveManager.LoadData<UserHeroData>(UserDataFileName) ?? new UserHeroData();
        MigrateKeys();
        RequestSave(); // 자동 해금은 UserDataManager.LoadAll 끝에서 (유저 레벨을 읽은 뒤)
    }

    // (2026-12-18) 용사 key 이름 변경 (OrcGuardian → GuardianShield, ProductData·HeroData key와 맞춤) → 예전 저장 key를 새 key로
    static readonly (string from, string to)[] KEY_RENAMES = { ("OrcGuardian", "GuardianShield") };

    void MigrateKeys()
    {
        foreach (var (from, to) in KEY_RENAMES)
        {
            UserHero old = userHeroData.userHeroes.Find(h => h.key == from);
            if (old == null)
                continue;
            UserHero cur = userHeroData.userHeroes.Find(h => h.key == to);
            if (cur == null)
                old.key = to;
            else
            {
                cur.own |= old.own;
                cur.maxLevelCount += old.maxLevelCount;
                userHeroData.userHeroes.Remove(old);
            }
        }
    }

    // (2026-12-01) 정확히 이 레벨에서 자동 해금되는 용사 key (isFree, 숨김 제외, unnlockLv == lv) → 로비 해금 창
    public static List<string> GetLevelUnlockKeysAt(int lv)
    {
        var keys = new List<string>();
        HeroDataTable table = HeroDataTable.Instance;
        if (table == null || lv <= 0)
            return keys;
        foreach (HeroDataTable.HeroData hero in table.heroDatas)
            if (hero != null && !hero.hidden && hero.isFree && hero.unlockLv == lv)
                keys.Add(hero.key);
        return keys;
    }

    // 자동 해금 용사 중 레벨이 된 것 보유 (데이터에 새로 생긴 용사도)
    public void GrantAutoUnlocks(int userLv)
    {
        HeroDataTable table = HeroDataTable.Instance;
        if (table == null || userHeroData == null)
            return;
        bool changed = false;
        foreach (HeroDataTable.HeroData hero in table.heroDatas)
        {
            if (hero == null || hero.hidden)
                continue;
            if (!BuildSetting.AllHero && (!hero.isFree || userLv < hero.unlockLv)) // (2026-12-03) BuildSetting.allHero = 전부 지급
                continue;
            UserHero user = GetUserHero(hero.key);
            if (user.own)
                continue;
            user.own = true;
            changed = true;
        }
        if (changed)
            RequestSave();
    }

    // (2026-12-06) 인게임에서 용사를 최대 레벨(GameSetting.SLIME_MAX_LEVEL)까지 올린 횟수 (용사마다 누적, 저장됨)
    public void AddMaxLevelCount(string key, int count = 1)
    {
        if (string.IsNullOrEmpty(key) || count <= 0)
            return;
        GetUserHero(key).maxLevelCount += count;
        RequestSave();
    }

    // (2026-12-07) 용사로 변신하지 않고(슬라임 그대로) 스테이지를 클리어한 횟수 (업적 "신화")
    public void AddSlimeClear()
    {
        userHeroData.slimeClearCount++;
        RequestSave();
    }

    public int SlimeClearCount => userHeroData != null ? userHeroData.slimeClearCount : 0;

    public int GetMaxLevelCount(string key) => userHeroData.userHeroes.Find(h => h.key == key)?.maxLevelCount ?? 0;

    public UserHero GetUserHero(string key)
    {
        UserHero hero = userHeroData.userHeroes.Find(h => h.key == key);
        if (hero == null)
        {
            hero = new UserHero { key = key };
            userHeroData.userHeroes.Add(hero);
        }
        return hero;
    }

    // 이용 가능 = 보유(own) 또는 그 용사 구매 기록 또는 (유료 용사 + 용사 패스)
    public bool IsOwned(string key)
    {
        if (string.IsNullOrEmpty(key) || userHeroData == null)
            return false;
        if (userHeroData.userHeroes.Exists(h => h.key == key && h.own))
            return true;
        HeroDataTable.HeroData data = HeroDataTable.Get(key);
        if (data == null || data.hidden || data.isFree)
            return false;
        var purchase = UserDataManager.Instance != null ? UserDataManager.Instance.userPurchaseManager : null;
        if (purchase?.userPurchaseData != null && purchase.HasPurchased(HeroProductKey(key)))
            return true; // 구매 복원으로 기록만 돌아온 경우도
        return HeroPass.IsActive;
    }

    // (2026-12-24) 용사 개별 상품 key = 용사 key 그대로 (ProductData.csv InApp 행, 미니언과 같은 규칙)
    public static string HeroProductKey(string key) => key;

    // 개별 상품이 있는 유료 용사인지 (없으면 용사 패스로만)
    public static bool HasHeroProduct(string key)
    {
        ProductData product = ProductManager.Instance != null ? ProductManager.Instance.GetProductData(HeroProductKey(key)) : null;
        return product != null && product.currencyType == CurrencyType.InApp && !string.IsNullOrEmpty(product.productId);
    }

    public List<string> GetOwnedKeys()
    {
        HeroDataTable table = HeroDataTable.Instance;
        if (table == null)
            return userHeroData.userHeroes.Where(h => h.own).Select(h => h.key).ToList();
        return table.heroDatas.Where(h => h != null && IsOwned(h.key)).Select(h => h.key).ToList();
    }

    // 보유 처리 (구매·보상). 이미 있으면 그대로
    public void AddUserHero(string key)
    {
        UserHero hero = GetUserHero(key);
        if (hero.own)
            return;
        hero.own = true;
        RequestSave();
    }

    #region 해금 (상점 용사 칸)
    static int UserLevel => UserDataManager.Instance != null ? UserDataManager.Instance.userMyInfoManager.userMyInfoData.lv : 0;

    public static MinionBuyState GetBuyState(bool own, int unlockLevel, int userLv) => UserMinionManager.GetBuyState(own, unlockLevel, userLv);

    public MinionBuyState GetBuyState(string key)
    {
        HeroDataTable.HeroData data = HeroDataTable.Get(key);
        if (data == null || data.hidden)
            return MinionBuyState.Locked;
        if (IsOwned(key))
            return MinionBuyState.Owned;
        return data.isFree ? GetBuyState(false, data.unlockLv, UserLevel) : MinionBuyState.Buyable; // 유료 용사 = 개별 구매·패스
    }

    // 해금: 무료 용사(레벨 도달) = 바로 보유 / 유료 용사 = 그 용사 결제(개별 상품 없으면 용사 패스). 결과는 done으로 (결제는 나중에 옴)
    public void UnlockHero(string key, System.Action<MinionBuyResult> done)
    {
        HeroDataTable.HeroData data = HeroDataTable.Get(key);
        MinionBuyState state = data == null || data.hidden ? MinionBuyState.Locked : GetBuyState(key);
        if (state != MinionBuyState.Buyable)
        {
            done?.Invoke(state == MinionBuyState.Owned ? MinionBuyResult.AlreadyOwned : MinionBuyResult.Locked);
            return;
        }
        if (data.isFree)
        {
            AddUserHero(key);
            GameEventBus.Publish(new BoughtHeroEvent(key));
            done?.Invoke(MinionBuyResult.Success);
            return;
        }
        if (HasHeroProduct(key))
        {
            UnitUnlock.Pay(UnitUnlockType.InApp, HeroProductKey(key), ok =>
            {
                if (ok)
                {
                    AddUserHero(key);
                    GameEventBus.Publish(new BoughtHeroEvent(key));
                }
                done?.Invoke(ok ? MinionBuyResult.Success : MinionBuyResult.Cancelled);
            });
            return;
        }
        HeroPass.Buy(ok =>
        {
            if (ok)
                GameEventBus.Publish(new BoughtHeroEvent(key));
            done?.Invoke(ok ? MinionBuyResult.Success : MinionBuyResult.Cancelled);
        });
    }
    #endregion

    public override void SaveData()
    {
        SaveManager.SaveData(UserDataFileName, userHeroData);
    }
}

[System.Serializable]
public class UserHeroData
{
    public List<UserHero> userHeroes = new List<UserHero>();
    public int slimeClearCount; // (2026-12-07) 슬라임으로 클리어한 횟수 (업적 "신화")
}

[System.Serializable]
public class UserHero
{
    public string key;
    public bool own;
    public int maxLevelCount; // (2026-12-06) 인게임에서 이 용사를 최대 레벨(12)까지 올린 횟수 (누적)
}

public class BoughtHeroEvent
{
    public string key;
    public BoughtHeroEvent(string key) { this.key = key; }
}
