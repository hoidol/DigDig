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
        float breatheBefore = system.BreatheStartTime;
        system.DealOffers();
        yield return null;
        panel.SetActive(true);
        // (2026-12-29) 한 프레임 뒤 IsSpinning만 보면 프레임 타이밍(대기 슬롯은 LateUpdate에서 시작·느린 프레임이면 실제 시간 슬롯이 금방 끝남)에 따라 실패
        //   → 최대 2초 안에 "도는 중"이거나 "돌다가 멈춤"(멈출 때 BreatheStartTime 갱신)이면 통과. 슬롯 없이 바로 보이면 여전히 실패
        if (BuildSetting.SlotMachineOffer)
            yield return WaitFor(() => system.IsSpinning || system.BreatheStartTime > breatheBefore, "켜지면 슬롯이 돎", 2f);
        else
            yield return null;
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
            yield return WaitFor(() => GameManager.Instance.IsGameStarted, "시작 안 함", 25f + MultiMarket.COMMON_SWAP_SEC);
            // (2026-12-29 사용자) 막힌 칸 = 유저마다 랜덤 (이전 2026-12-13: 방 공용 시드). 용사 강화로 몇 칸 풀렸을 수 있어 "정한 수 이하"
            var blocked = TileManager.Instance.tiles.Where(t => t.isBlocked).Select(t => t.index).ToList();
            Debug.Log($"[OfferDealTest] room={MultiGame.RoomId} blocked=[{string.Join(",", blocked)}]");
            Assert.LessOrEqual(blocked.Count, GameSetting.BLOCKED_TILE_COUNT, "막힌 칸 수");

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
            // (2026-12-29) 기획 변경(2026-12-22): 멀티 다시 뽑기 버튼 삭제(MultiGameUI에 rerollButton 없음) → 카드를 다 쓰면 자동 새로 뽑기만
            Assert.IsTrue(system.rerollButton == null || !system.rerollButton.gameObject.activeInHierarchy, "멀티: 다시 뽑기 버튼 없음");
            // (2026-12-13) 3번 배치 = 탭 없이 카드 창 + 스킬 바 함께
            Assert.IsTrue(bottom.multiShowBoth, "MultiGameUI = 한눈에 배치(multiShowBoth)");
            Assert.IsFalse(bottom.multiTabBar != null && bottom.multiTabBar.activeInHierarchy, "탭 줄 숨김");
            Assert.IsTrue(system.gameObject.activeInHierarchy, "카드 창 보임");
            Assert.IsTrue(bottom.heroSkillHud.gameObject.activeInHierarchy, "스킬 바도 함께 보임");
            // 카드를 다 쓰면 자동으로 다시 돌림 (무료)
            system.hand[0] = system.hand[1] = null;
            var last = system.hand[2];
            int idx = 2;
            Slime.Instance.AddDiceCoin(last.Price);
            int coin = Slime.Instance.diceCoin;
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
            yield return WaitFor(() => GameManager.Instance.IsGameStarted, "시작 안 함", 25f + MultiMarket.COMMON_SWAP_SEC);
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
