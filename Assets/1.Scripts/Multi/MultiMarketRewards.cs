using UnityEngine;

// (2026-12-29 사용자) 공용 시장 물건: 화면 표시(이름·설명·그림) + 받기 (MultiMarketController가 시장이 끝나면 부름)
//   미니언 = 빈 칸에 바로 놓음 (빈 칸이 없거나 최대 수면 같은 종·레벨과 합성, 그것도 안 되면 주사위 코인)
//   룬 = 정해진 룬 1개 → 칸 고르기 (RuneRewardSystem.AddFixedReward) · 장비 = 정해진 장비 1개 → 미니언 고르기 (MinionGearRewardSystem.AddFixedReward)
//   코인 = 최대 보유 수를 넘어도 받음 · 회복 = 슬라임 체력 · 막힌 칸 해제 = 랜덤 1칸 (막힌 칸이 없으면 주사위 코인)
public static class MultiMarketRewards
{
    public static MinionData Minion(MarketItem it) => it != null && it.type == MarketItemType.Minion && MinionManager.Instance != null ? MinionManager.Instance.GetMinionData(it.key) : null;
    public static RuneData Rune(MarketItem it) => it != null && it.type == MarketItemType.Rune && RuneManager.Instance != null ? RuneManager.Instance.GetRuneData(it.key) : null;
    public static MinionGearData Gear(MarketItem it) => it != null && it.type == MarketItemType.Gear && MinionGearDataTable.Instance != null ? MinionGearDataTable.Instance.Get(it.key) : null;

    public static string Name(MarketItem it)
    {
        if (it == null)
            return "";
        switch (it.type)
        {
            case MarketItemType.Minion: MinionData d = Minion(it); return d != null ? d.Title : it.key;
            case MarketItemType.Rune: RuneData r = Rune(it); return r != null ? r.Title : it.key;
            case MarketItemType.Gear: MinionGearData g = Gear(it); return g != null ? g.Name : it.key;
            case MarketItemType.Coin: return string.Format(TranslateManager.GetText("Market_Coin"), it.value);
            case MarketItemType.Heal: return string.Format(TranslateManager.GetText("Market_Heal"), it.value);
            case MarketItemType.Unblock: return TranslateManager.GetText("Market_Unblock");
        }
        return "";
    }

    public static string Desc(MarketItem it)
    {
        if (it == null)
            return "";
        switch (it.type)
        {
            case MarketItemType.Minion:
                return InGameDeck.Contains(it.key) ? TranslateManager.GetText("Market_MinionDesc") : TranslateManager.GetText("Market_MinionNotInDeck");
            case MarketItemType.Rune: RuneData r = Rune(it); return r != null ? r.GetDescription() : "";
            case MarketItemType.Gear: MinionGearData g = Gear(it); return g != null ? g.GetDescription() : "";
            case MarketItemType.Coin: return TranslateManager.GetText("Market_CoinDesc");
            case MarketItemType.Heal: return TranslateManager.GetText("Market_HealDesc");
            case MarketItemType.Unblock: return TranslateManager.GetText("Market_UnblockDesc");
        }
        return "";
    }

    // 미니언·룬·장비는 데이터 그림, 나머지는 panel이 들고 있는 그림 (coin·heal·unblock)
    public static Sprite Icon(MarketItem it, MultiMarketPanel panel)
    {
        if (it == null)
            return null;
        switch (it.type)
        {
            case MarketItemType.Minion: return Minion(it)?.thum;
            case MarketItemType.Rune: return Rune(it)?.thum;
            case MarketItemType.Gear: return Gear(it)?.icon;
            case MarketItemType.Coin: return panel != null ? panel.coinSprite : null;
            case MarketItemType.Heal: return panel != null ? panel.healSprite : null;
            case MarketItemType.Unblock: return panel != null ? panel.unblockSprite : null;
        }
        return null;
    }

    // 표시 레벨 글씨 (미니언만 "Lv.1"/"Lv.2", 나머지 빈칸)
    public static string LevelText(MarketItem it) => it != null && it.type == MarketItemType.Minion ? $"Lv.{it.value + 1}" : "";

    public static void Grant(MarketItem it)
    {
        Slime slime = Slime.Instance;
        if (it == null || slime == null)
            return;
        Vector3 pos = slime.transform.position + Vector3.up * 1.2f;
        Color color = new Color(1f, 0.85f, 0.35f);
        switch (it.type)
        {
            case MarketItemType.Minion:
                if (!PlaceMinion(it.key, Mathf.Clamp(it.value, 0, 1)))
                    GiveFallbackCoin();
                break;
            case MarketItemType.Rune:
                RuneData r = Rune(it);
                if (r != null) RuneRewardSystem.AddFixedReward(r); else GiveFallbackCoin();
                break;
            case MarketItemType.Gear:
                MinionGearData g = Gear(it);
                if (g != null) MinionGearRewardSystem.AddFixedReward(g); else GiveFallbackCoin();
                break;
            case MarketItemType.Coin:
                slime.AddDiceCoin(it.value, ignoreCap: true);
                break;
            case MarketItemType.Heal:
                slime.AddHp(it.value);
                break;
            case MarketItemType.Unblock:
                if (TileManager.Instance == null || !TileManager.Instance.UnblockRandomTile())
                    GiveFallbackCoin();
                break;
        }
        EffectManager.PlayPopText(pos, Name(it), color);
        ToastCanvas.Toast(string.Format(TranslateManager.GetText("Market_Got"), Name(it)));
    }

    static void GiveFallbackCoin()
    {
        if (Slime.Instance != null)
            Slime.Instance.AddDiceCoin(MultiMarket.FALLBACK_COIN, ignoreCap: true);
    }

    // 빈 칸에 소환 → 안 되면 같은 종·레벨 필드 미니언과 합성. 성공하면 true
    static bool PlaceMinion(string key, int mergeLevel)
    {
        TileManager tm = TileManager.Instance;
        MinionFieldController field = MinionFieldController.Instance;
        if (tm == null || field == null || MinionManager.Instance == null || MinionManager.Instance.GetMinionData(key) == null)
            return false;
        Tile tile = field.minionMaxCount > field.CountedMinionCount ? tm.GetRandomEmptyTile() : null;
        if (tile != null)
        {
            Minion minion = Slime.Instance.AddMinion(key, mergeLevel);
            tile.SetTileObject(minion);
            SoundManager.Play(SFXType.MinionAppear);
            minion.PlayPowerUpEffect(0.8f, false);
            return true;
        }
        foreach (Minion m in MinionGearRewardSystem.FieldMinions())
        {
            if (m.key != key || m.mergeLevel != mergeLevel || m.isEvolved)
                continue;
            Minion merged = field.ReplaceMinion(m, key, m.mergeLevel + 1);
            merged.PlayMergeHop();
            if (EffectManager.Instance != null)
                EffectManager.Instance.Play(EffectType.Merge, merged.transform.position);
            SoundManager.Play(SFXType.MinionMerge);
            MinionFieldController.PublishMerged(merged);
            return true;
        }
        return false;
    }
}
