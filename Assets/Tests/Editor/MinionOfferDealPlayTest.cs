using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Cysharp.Threading.Tasks;

// (2026-12-13) UI 씬 분리 후: 첫 브레이크타임에 카드 3장이 서로 다른 자리에 보여야 함
public class MinionOfferDealPlayTest : InGamePlayTestBase
{
    [UnityTest]
    public IEnumerator FirstBreak_ThreeCardsSpread()
    {
        if (!Application.isPlaying) { BeforeEnterPlayMode(); yield return new EnterPlayMode(); }
        yield return WaitGameStart();
        if (BuildSetting.SlotMachineOffer)
            Assert.IsTrue(MinionOfferSystem.Instance.IsSpinningOrPending, "브레이크타임 카드 = 슬롯이 돌아야 함");
        yield return Body();
        // 카드 창이 꺼진 채 지급 → 켜지면 3장이 펼쳐지고 슬롯이 돎 (예전: 한 자리에 겹쳐 1장처럼 보임)
        var system = MinionOfferSystem.Instance;
        system.FinishAllSpins();
        GameObject panel = GameBottomUI.Instance.offerButtonObject;
        panel.SetActive(false);
        foreach (var c in system.cardContainer.GetComponentsInChildren<MinionOfferCard>(true))
            ((RectTransform)c.transform).anchoredPosition = Vector2.zero; // 겹친 상태에서 시작
        system.DealOffers();
        yield return null;
        panel.SetActive(true);
        yield return null;
        if (BuildSetting.SlotMachineOffer)
            Assert.IsTrue(system.IsSpinning, "켜지면 슬롯이 돎");
        yield return Body();
        AssertNoErrors();
    }

    [UnityTest]
    public IEnumerator Multi_Start_ThreeCardsSpread()
    {
        if (!Application.isPlaying) { BeforeEnterPlayMode(); yield return new EnterPlayMode(); }
        yield return WaitGameStart();
        yield return MultiBody();
        AssertNoErrors();
    }

    static IEnumerator WaitFor(System.Func<bool> cond, string msg, float seconds = 30f)
    {
        double end = UnityEditor.EditorApplication.timeSinceStartup + seconds;
        while (!cond())
        {
            Assert.Less(UnityEditor.EditorApplication.timeSinceStartup, end, msg);
            yield return null;
        }
    }

    IEnumerator MultiBody()
    {
        MultiMatchManager.ResetForTest();
        MultiMatchManager.ForceFakeBackend = true;
        float prevInterval = FakeMultiBackend.botJoinInterval;
        FakeMultiBackend.botJoinInterval = 0.05f;
        try
        {
            GameManager singleGm = GameManager.Instance;
            UserDataManager.Instance.AddEnerge(GameSetting.PLAY_COST_ENERGE * 2);
            MultiMatchManager.Instance.Join().Forget();
            yield return WaitFor(() => MultiGame.IsActive && GameManager.Instance != null && GameManager.Instance != singleGm
                && Object.FindFirstObjectByType<MultiReadyPanel>() != null, "멀티 InGame 안 열림");
            MultiReadyPanel ready = Object.FindFirstObjectByType<MultiReadyPanel>();
            yield return WaitFor(() => ready.GetComponentsInChildren<MultiPlayerRow>(false).Length == MultiGame.ROOM_SIZE, "Ready 8줄");
            ready.readyButton.onClick.Invoke();
            yield return WaitFor(() => GameManager.Instance.IsGameStarted, "시작 안 함", 25f);
            // (2026-12-13) 막힌 칸 = 방 공용 시드 (같은 방 유저 모두 같은 위치). 용사 강화로 몇 칸 풀렸을 수 있어 "막힌 칸 ⊆ 시드로 고른 칸"
            int? seed = MultiGame.RoomSeed("BlockedTiles");
            Assert.IsTrue(seed.HasValue, "멀티 방 시드");
            var ordered = TileManager.Instance.tiles.OrderBy(t => t.index.y).ThenBy(t => t.index.x).ToList();
            var rng = new System.Random(seed.Value);
            var expected = new System.Collections.Generic.HashSet<Vector2Int>();
            for (int i = 0; i < Mathf.Min(GameSetting.BLOCKED_TILE_COUNT, ordered.Count); i++)
            {
                int pick = rng.Next(ordered.Count);
                expected.Add(ordered[pick].index);
                ordered.RemoveAt(pick);
            }
            var blocked = TileManager.Instance.tiles.Where(t => t.isBlocked).Select(t => t.index).ToList();
            Debug.Log($"[OfferDealTest] room={MultiGame.RoomId} blocked=[{string.Join(",", blocked)}] expected=[{string.Join(",", expected)}]");
            Assert.IsTrue(blocked.All(expected.Contains), "막힌 칸이 방 시드 위치와 다름");

            var system = MinionOfferSystem.Instance;
            var bottom = GameBottomUI.Instance;
            Assert.IsNull(GameObject.Find("MinionOfferCanvas"), "씬 오퍼 UI를 써야 함 (기본 UI가 새로 생김)");
            Assert.IsTrue(system.cardContainer.IsChildOf(bottom.transform), "카드 줄 = MultiGameUI 씬의 것");
            Assert.IsNotNull(bottom);
            if (BuildSetting.SlotMachineOffer)
            {
                yield return WaitFrames(2);
                Assert.IsTrue(system.IsSpinningOrPending, "시작 카드 = 슬롯");
                if (!bottom.multiShowBoth)
                {
                    bottom.SelectMultiTab(GameBottomUI.MultiTab.Hero);
                    Assert.AreEqual(GameBottomUI.MultiTab.Growth, bottom.CurrentMultiTab, "도는 중엔 용사 탭 불가");
                }
                yield return WaitFor(() => !system.IsSpinningOrPending, "슬롯이 안 멈춤", 10f);
                yield return WaitFrames(2);
                if (!bottom.multiShowBoth)
                    Assert.IsTrue(bottom.multiHeroTabButton.interactable, "멈추면 용사 탭 가능");
            }
            Assert.IsTrue(system.rerollButton.gameObject.activeInHierarchy, "멀티: 다시 돌리기 버튼이 보여야 함");
            // (2026-12-13) 3번 배치 = 탭 없이 카드 창 + 스킬 바 함께, 다시 뽑기 값 = [주사위 아이콘] 2
            Assert.IsTrue(bottom.multiShowBoth, "MultiGameUI = 한눈에 배치(multiShowBoth)");
            Assert.IsFalse(bottom.multiTabBar != null && bottom.multiTabBar.activeInHierarchy, "탭 줄 숨김");
            Assert.IsTrue(system.gameObject.activeInHierarchy, "카드 창 보임");
            Assert.IsTrue(bottom.heroSkillHud.gameObject.activeInHierarchy, "스킬 바도 함께 보임");
            Assert.IsNotNull(system.rerollDiceIcon, "다시 뽑기 주사위 아이콘 연결");
            Assert.IsTrue(system.rerollDiceIcon.gameObject.activeInHierarchy, "주사위 아이콘 보임");
            Assert.AreEqual("2", system.rerollCount.text, "값 = 2 (횟수 없음)");
            Assert.IsFalse(system.rerollAdImage != null && system.rerollAdImage.gameObject.activeInHierarchy, "광고 아이콘 없음");
            // 카드 하나를 쓴 상태에서 다시 돌리기 → 코인 -2, 슬롯이 돌고 3장이 다시 참
            system.hand[0] = null;
            int coin = Slime.Instance.diceCoin;
            system.rerollButton.onClick.Invoke();
            Assert.AreEqual(coin - 2, Slime.Instance.diceCoin, "다시 돌리기 = 코인 -2");
            Assert.IsTrue(system.IsSpinningOrPending, "다시 돌리기 = 슬롯");
            system.FinishAllSpins();
            Assert.AreEqual(3, system.hand.Count(h => h != null), "다시 돌리면 3장");
            // 카드를 다 쓰면 자동으로 다시 돌림 (무료)
            system.hand[0] = system.hand[1] = null;
            var last = system.hand[2];
            int idx = 2;
            Slime.Instance.AddDiceCoin(last.Price);
            coin = Slime.Instance.diceCoin;
            Tile empty = TileManager.Instance.tiles.FirstOrDefault(t => t != null && t.IsEmpty);
            Assert.IsNotNull(empty);
            Assert.IsTrue(system.TryPlace(idx, empty.transform.position), "마지막 카드 놓기");
            Assert.AreEqual(coin - last.Price, Slime.Instance.diceCoin, "자동 다시 돌리기는 무료");
            Assert.AreEqual(3, system.hand.Count(h => h != null), "다 쓰면 자동으로 새 3장");
            Assert.IsTrue(system.IsSpinningOrPending, "자동 다시 돌리기 = 슬롯");
            system.FinishAllSpins();
            Log("after reroll");
            yield return Body();
        }
        finally
        {
            FakeMultiBackend.botJoinInterval = prevInterval;
            MultiMatchManager.ForceFakeBackend = null;
        }
    }

    // (2026-12-13) 관전 화면 PNG (Library/SpectateShot.png) — 잘림 확인용
    [UnityTest]
    public IEnumerator Multi_SpectateShot()
    {
        if (!Application.isPlaying) { BeforeEnterPlayMode(); yield return new EnterPlayMode(); }
        yield return WaitGameStart();
        yield return SpectateBody();
        AssertNoErrors();
    }

    IEnumerator SpectateBody()
    {
        MultiMatchManager.ResetForTest();
        MultiMatchManager.ForceFakeBackend = true;
        float prevInterval = FakeMultiBackend.botJoinInterval;
        FakeMultiBackend.botJoinInterval = 0.05f;
        try
        {
            GameManager singleGm = GameManager.Instance;
            UserDataManager.Instance.AddEnerge(GameSetting.PLAY_COST_ENERGE * 2);
            MultiMatchManager.Instance.Join().Forget();
            yield return WaitFor(() => MultiGame.IsActive && GameManager.Instance != null && GameManager.Instance != singleGm
                && Object.FindFirstObjectByType<MultiReadyPanel>() != null, "멀티 InGame 안 열림");
            MultiReadyPanel ready = Object.FindFirstObjectByType<MultiReadyPanel>();
            yield return WaitFor(() => ready.GetComponentsInChildren<MultiPlayerRow>(false).Length == MultiGame.ROOM_SIZE, "Ready 8줄");
            ready.readyButton.onClick.Invoke();
            yield return WaitFor(() => GameManager.Instance.IsGameStarted, "시작 안 함", 25f);
            MultiPlayersPanel players = Object.FindFirstObjectByType<MultiPlayersPanel>();
            yield return WaitFor(() => players.GetComponentsInChildren<MultiStatusRow>(false).Length == MultiGame.ROOM_SIZE - 1, "다른 유저 7줄");
            MultiStatusRow row = players.GetComponentsInChildren<MultiStatusRow>(false).First();
            row.viewButton.onClick.Invoke();
            MultiSpectatePanel spectate = players.spectatePanel;
            yield return WaitFor(() => spectate.world.MinionCount > 0, "보기 미니언", 10f);
            yield return WaitRealtime(1.5f);
            var rt = (RenderTexture)spectate.viewImage.texture;
            spectate.world.viewCamera.Render();
            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            System.IO.File.WriteAllBytes("Library/SpectateShot.png", tex.EncodeToPNG());
            Debug.Log($"[OfferDealTest] spectate shot {rt.width}x{rt.height} camSize={spectate.world.viewCamera.orthographicSize} blockedShown={spectate.world.BlockedTileCount}");
            var cam = spectate.world.viewCamera;
            foreach (Transform t in spectate.world.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("Spectate_")).Take(3))
            {
                var srs = t.GetComponentsInChildren<SpriteRenderer>(true);
                Debug.Log($"[OfferDealTest] {t.name} active={t.gameObject.activeInHierarchy} pos={t.position} vp={cam.WorldToViewportPoint(t.position)} scale={t.lossyScale} srs={srs.Length} enabled={srs.Count(r => r.enabled && r.gameObject.activeInHierarchy)} sprites={srs.Count(r => r.sprite != null)} layer={t.gameObject.layer} order={(srs.Length > 0 ? srs[0].sortingLayerName + "/" + srs[0].sortingOrder : "-")} color={(srs.Length > 0 ? srs[0].color.ToString() : "-")}");
            }
            foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(t => t.name == "Spectate_Slime"))
                Debug.Log($"[OfferDealTest] slimeObj parent={(t.parent ? t.parent.name : "-")} pos={t.position} local={t.localPosition} active={t.gameObject.activeInHierarchy} hasSlime={spectate.world.HasSlime}");
            spectate.Close();
        }
        finally
        {
            FakeMultiBackend.botJoinInterval = prevInterval;
            MultiMatchManager.ForceFakeBackend = null;
        }
    }

    static void Log(string tag)
    {
        var system = MinionOfferSystem.Instance;
        var all = system.cardContainer.GetComponentsInChildren<MinionOfferCard>(true);
        Debug.Log($"[OfferDealTest] {tag} hand={system.hand.Count}(nonnull {system.hand.Count(h => h != null)}) sysActive={system.gameObject.activeInHierarchy} containerActive={system.cardContainer.gameObject.activeInHierarchy} " +
            string.Join(" | ", all.Select(c => $"{c.name} act={c.gameObject.activeSelf} pos={((RectTransform)c.transform).anchoredPosition} scale={c.transform.localScale}")));
    }

    IEnumerator Body()
    {
        var system = MinionOfferSystem.Instance;
        Assert.IsNotNull(system);
        yield return WaitFrames(5);
        var cards = system.cardContainer.GetComponentsInChildren<MinionOfferCard>(false).Where(c => c.gameObject.activeInHierarchy).ToArray();
        string info = $"hand={system.hand.Count}(nonnull {system.hand.Count(h => h != null)}) panelActive={system.gameObject.activeInHierarchy} " +
            string.Join(" | ", cards.Select(c => $"{c.name} pos={((RectTransform)c.transform).anchoredPosition}"));
        Debug.Log("[OfferDealTest] " + info);
        Assert.AreEqual(3, cards.Length, info);
        Assert.AreEqual(3, cards.Select(c => Mathf.RoundToInt(((RectTransform)c.transform).anchoredPosition.x)).Distinct().Count(), "카드가 겹침: " + info);
    }
}
