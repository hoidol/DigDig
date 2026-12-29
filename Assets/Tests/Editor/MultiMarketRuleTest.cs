using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

// (2026-12-29) 멀티 새 규칙: 공용 미니언 · 공용 시장 (MultiMarket, 씬 없이 계산하는 규칙)
public class MultiMarketRuleTest
{
    static readonly string[] MINIONS = { "Ice", "Flame", "Bounce", "Orbit", "Ray", "Pierce" };
    static readonly string[] RUNES = { "CriticalTile", "AttackPowerTile", "StunTile" };
    static readonly string[] GEARS = { "SplitShot", "GiantSlayer" };

    // ---- 공용 미니언
    [Test]
    public void CommonMinion_SameRoomSameKey_OrderIndependent()
    {
        string a = MultiMarket.CommonMinionKey("room1", MINIONS);
        string b = MultiMarket.CommonMinionKey("room1", MINIONS.Reverse().ToList());
        Assert.AreEqual(a, b, "pool 순서와 상관없이 같은 방 = 같은 미니언");
        CollectionAssert.Contains(MINIONS, a);
        Assert.IsNull(MultiMarket.CommonMinionKey("room1", new string[0]));
        Assert.IsNull(MultiMarket.CommonMinionKey("room1", null));
        // 방이 다르면 골고루 나옴
        var seen = new HashSet<string>();
        for (int i = 0; i < 200; i++)
            seen.Add(MultiMarket.CommonMinionKey("room" + i, MINIONS));
        Assert.Greater(seen.Count, 3);
    }

    [Test]
    public void Deck_FormatParse_RoundTrip()
    {
        string s = MultiMarket.FormatDeck(new[] { "Ice", "", "Flame", null, "Ray" });
        Assert.AreEqual("Ice,Flame,Ray", s);
        CollectionAssert.AreEqual(new[] { "Ice", "Flame", "Ray" }, MultiMarket.ParseDeck(s));
        Assert.IsEmpty(MultiMarket.ParseDeck(null));
        Assert.IsEmpty(MultiMarket.ParseDeck(""));
    }

    // ---- 시장 wave · 수치
    [Test]
    public void MarketWaves_15_30_45()
    {
        CollectionAssert.AreEqual(new[] { 15, 30, 45 }, MultiMarket.MARKET_WAVES);
        Assert.IsTrue(MultiMarket.IsMarketWave(15));
        Assert.IsFalse(MultiMarket.IsMarketWave(10));
        Assert.AreEqual(2, MultiMarket.MarketIndex(45));
        Assert.AreEqual(5, MultiMarket.CoinValue(0));
        Assert.AreEqual(8, MultiMarket.CoinValue(9), "범위 밖 = 마지막 값");
        Assert.AreEqual(7f, MultiMarket.TURN_SEC);
        Assert.AreEqual(20, MultiMarket.COMMON_SWAP_SEC);
    }

    // ---- 물건 만들기
    [TestCase(1)]
    [TestCase(4)]
    [TestCase(8)]
    public void GenerateItems_CountAndRequiredItems(int count)
    {
        for (int seed = 0; seed < 30; seed++)
        {
            var items = MultiMarket.GenerateItems(count, 0, MINIONS, RUNES, GEARS, new System.Random(seed));
            Assert.AreEqual(count, items.Count);
            var types = items.Select(i => i.type).ToList();
            if (count >= 4)
                foreach (var must in new[] { MarketItemType.Minion, MarketItemType.Rune, MarketItemType.Gear, MarketItemType.Coin })
                    CollectionAssert.Contains(types, must, $"seed {seed}: {must} 없음");
            Assert.LessOrEqual(types.Count(t => t == MarketItemType.Coin), 1);
            Assert.LessOrEqual(types.Count(t => t == MarketItemType.Heal), 1);
            Assert.LessOrEqual(types.Count(t => t == MarketItemType.Unblock), 1);
            foreach (var m in items.Where(i => i.type == MarketItemType.Minion))
            {
                Assert.That(m.value, Is.InRange(0, 1), "미니언 = Lv.1~2");
                CollectionAssert.Contains(MINIONS, m.key);
            }
            Assert.AreEqual(items.Count, items.Distinct().Count(), "같은 물건 겹침");
        }
    }

    [Test]
    public void GenerateItems_LastMarket_NoUnblock_BigRoomStillFilled()
    {
        for (int seed = 0; seed < 30; seed++)
        {
            var items = MultiMarket.GenerateItems(8, 2, new[] { "Ice" }, new[] { "StunTile" }, new string[0], new System.Random(seed));
            Assert.AreEqual(8, items.Count, "풀이 작아도 인원 수만큼");
            Assert.IsFalse(items.Any(i => i.type == MarketItemType.Unblock), "wave 45엔 막힌 칸 해제 없음");
            Assert.AreEqual(8, items.First(i => i.type == MarketItemType.Coin).value);
        }
        Assert.IsEmpty(MultiMarket.GenerateItems(0, 0, MINIONS, RUNES, GEARS, new System.Random(1)));
    }

    [Test]
    public void Items_EncodeDecode_RoundTrip()
    {
        var items = MultiMarket.GenerateItems(8, 0, MINIONS, RUNES, GEARS, new System.Random(7));
        string s = MultiMarket.FormatItems(items);
        CollectionAssert.AreEqual(items, MultiMarket.ParseItems(s));
        Assert.IsNull(MarketItem.Decode("X|a|1"));
        Assert.IsNull(MarketItem.Decode("M|a"));
        Assert.IsEmpty(MultiMarket.ParseItems(null));
    }

    // ---- 차례
    [Test]
    public void BuildOrder_LowHpFirst_TiesShareTurn()
    {
        var order = MultiMarket.BuildOrder(new[] { ("a", 10), ("b", 3), ("c", 10), ("d", 7), ("", 1) });
        Assert.AreEqual(0, order["b"]);
        Assert.AreEqual(1, order["d"]);
        Assert.AreEqual(2, order["a"]);
        Assert.AreEqual(2, order["c"], "같은 체력 = 같은 차례");
        Assert.AreEqual(4, order.Count, "빈 uid 제외");
        CollectionAssert.AreEquivalent(order, MultiMarket.ParseOrder(MultiMarket.FormatOrder(order)));
    }

    static MultiMarketState Market(int items, params (string uid, int hp)[] players)
    {
        return new MultiMarketState
        {
            wave = 15,
            items = Enumerable.Range(0, items).Select(i => new MarketItem(MarketItemType.Coin, "", i + 1)).ToList(),
            order = MultiMarket.BuildOrder(players),
            startAtMs = 1000,
        };
    }

    [Test]
    public void Turns_AdvanceWhenEveryonePicks_StartTimeIsLastPick()
    {
        var m = Market(4, ("a", 1), ("b", 5), ("c", 5), ("d", 9));
        Assert.AreEqual(0, m.CurrentTurn(out long start));
        Assert.AreEqual(1000, start);
        Assert.IsTrue(m.CanPick("a"));
        Assert.IsFalse(m.CanPick("b"), "차례 아님");

        m.picks[2] = ("a", 3000);
        Assert.IsFalse(m.CanPick("a"), "이미 고름");
        Assert.AreEqual(1, m.CurrentTurn(out start));
        Assert.AreEqual(3000, start, "앞사람이 고른 순간 다음 차례 시작");
        Assert.IsTrue(m.CanPick("b") && m.CanPick("c"), "같은 체력 = 동시");

        m.picks[0] = ("c", 4000);
        Assert.AreEqual(1, m.CurrentTurn(), "b가 아직");
        m.picks[1] = ("b", 5000);
        Assert.AreEqual(2, m.CurrentTurn(out start));
        Assert.AreEqual(5000, start);
        CollectionAssert.AreEqual(new[] { 3 }, m.FreeItems());
        Assert.IsFalse(m.IsDone);

        m.picks[3] = ("d", 6000);
        Assert.IsTrue(m.IsDone);
        Assert.AreEqual(6000, m.DoneAtMs);
        Assert.AreEqual(-1, m.CurrentTurn());
    }

    [Test]
    public void Market_EndsWhenItemsRunOut()
    {
        var m = Market(1, ("a", 1), ("b", 2));
        m.picks[0] = ("a", 2000);
        Assert.IsTrue(m.IsDone, "물건이 없으면 남은 차례는 건너뜀");
        Assert.IsFalse(m.CanPick("b"));
        Assert.AreEqual(0, m.RemainingItems);
    }

    [Test]
    public void Pick_FormatParse()
    {
        string s = MultiMarketState.FormatPick("uid|odd", 12345);
        Assert.IsTrue(MultiMarketState.TryParsePick(s, out string uid, out long at));
        Assert.AreEqual("uid|odd", uid);
        Assert.AreEqual(12345, at);
        Assert.IsFalse(MultiMarketState.TryParsePick("nope", out _, out _));
        Assert.IsFalse(MultiMarketState.TryParsePick(null, out _, out _));
    }

    // ---- 방 wave 자동 넘김 기준 (시장 중엔 세지 않음)
    [Test]
    public void WaveTimer_PausedDuringMarket()
    {
        var room = new MultiRoomState { waveAtMs = 100_000 };
        room.waveIdx = 14; // wave 15
        long waveAt = room.CurrentWaveAtMs;

        Assert.AreEqual(-1, MultiMarket.WaveTimerBaseMs(room, waveAt + 1000), "시장 기다리는 중");
        Assert.AreEqual(waveAt, MultiMarket.WaveTimerBaseMs(room, waveAt + MultiMarket.CREATE_WAIT_MS + 1), "15초 지나도 시장 없으면 그냥 진행");

        var m = Market(2, ("a", 1), ("b", 2));
        m.wave = 15;
        room.markets[15] = m;
        Assert.AreEqual(-1, MultiMarket.WaveTimerBaseMs(room, waveAt + 1000), "시장 중");
        m.picks[0] = ("a", waveAt + 3000);
        m.picks[1] = ("b", waveAt + 5000);
        Assert.AreEqual(waveAt + 5000, MultiMarket.WaveTimerBaseMs(room, waveAt + 6000), "시장이 끝난 시각부터");

        room.waveIdx = 15; // wave 16 = 시장 없음
        Assert.AreEqual(room.CurrentWaveAtMs, MultiMarket.WaveTimerBaseMs(room, 0));
        Assert.AreEqual(-1, MultiMarket.WaveTimerBaseMs(null, 0));
    }
}
