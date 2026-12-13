using System.Collections;
using Cysharp.Threading.Tasks;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

// (2026-11-27) 멀티 1단계 흐름 (가짜 서버 FakeMultiBackend: 봇이 채움)
// 대기열 참여 → 8명 → 멀티 InGame + MultiGameUI(Ready 창 8줄) → Ready → 카운트다운 끝 → 동시 시작(배속·광고 제거 효과 없음)
// → (2단계) 오른쪽 위 다른 유저 7줄(봇 상황) · [보기] = 그 유저 배치 + 내 카메라 끔 · 웨이브 50 보스 처치 = 결과 창(우승) + 전적
// → 로비 (2026-11-27 대기 중 로컬 게임·이어하기 삭제)
public class MultiMatchPlayTest : InGamePlayTestBase
{
    [UnityTest]
    public IEnumerator Match_Ready_Start_ThenResumeLocal()
    {
        if (!Application.isPlaying) { BeforeEnterPlayMode(); yield return new EnterPlayMode(); }
        yield return WaitGameStart();
        yield return Body();
        AssertNoErrors();
    }

    static IEnumerator WaitFor(System.Func<bool> cond, string msg, float seconds = 30f)
    {
        double end = EditorApplication.timeSinceStartup + seconds;
        while (!cond())
        {
            Assert.Less(EditorApplication.timeSinceStartup, end, msg);
            if (EditorApplication.isPaused)
                EditorApplication.isPaused = false;
            // (2026-12-13) 멀티 = wave마다 15마리·바로 다음 wave → 미니언 없이 기다리면 슬라임이 쓰러져 판이 끝남. 테스트는 진행 흐름만 보므로 체력 유지
            Slime slime = Slime.Instance;
            if (slime != null && slime.health.curHp > 0 && slime.health.curHp < slime.MaxHp)
                slime.health.curHp = slime.MaxHp;
            yield return null;
        }
    }

    IEnumerator Body()
    {
        MultiMatchManager.ResetForTest();
        MultiMatchManager.ForceFakeBackend = true;
        float prevInterval = FakeMultiBackend.botJoinInterval;
        FakeMultiBackend.botJoinInterval = 0.05f;
        try
        {
            // 2) 대기열 → 8명 → 멀티 InGame
            GameManager singleGm = GameManager.Instance;
            // (2026-11-28) 멀티 판 = 에너지 PLAY_COST_ENERGE 소모 (InGame으로 들어갈 때)
            UserDataManager.Instance.AddEnerge(GameSetting.PLAY_COST_ENERGE * 2);
            int energe = UserDataManager.Instance.userData.energe;
            MultiMatchManager.Instance.Join().Forget();
            yield return WaitFor(() => MultiGame.IsActive && GameManager.Instance != null && GameManager.Instance != singleGm
                && Object.FindFirstObjectByType<MultiReadyPanel>() != null, "멀티 InGame + Ready 창이 안 열림");
            Assert.AreEqual(energe - GameSetting.PLAY_COST_ENERGE, UserDataManager.Instance.userData.energe, "멀티 InGame 들어가면 에너지 소모");
            Assert.AreEqual(MultiGame.MULTI_STAGE_ORDER, UserDataManager.stageOrder, "멀티 스테이지");
            Assert.IsFalse(UserDataManager.Instance.IsGameSpeedUp, "멀티: 배속 상품 효과 없음");
            Assert.IsFalse(UserDataManager.Instance.IsAdRemovedEffective, "멀티: 광고 제거 효과 없음");

            MultiReadyPanel ready = Object.FindFirstObjectByType<MultiReadyPanel>();
            yield return WaitFor(() => ready.GetComponentsInChildren<MultiPlayerRow>(false).Length == MultiGame.ROOM_SIZE, "Ready 창 8줄");
            Assert.IsFalse(GameManager.Instance.IsGameStarted, "카운트다운 전에 시작함");

            // 3) Ready → 내 Ready 표시 → 카운트다운 끝 → 시작
            ready.readyButton.onClick.Invoke();
            yield return WaitFrames(3);
            Assert.IsTrue(MultiGame.Room.IsReady(MultiMatchManager.Instance.MyUid), "Ready 기록");
            Assert.IsFalse(ready.readyButton.interactable, "Ready는 한 번만");
            yield return WaitFor(() => GameManager.Instance.IsGameStarted, "카운트다운이 끝났는데 시작 안 함", 25f);
            Assert.IsTrue(MultiGame.CanStart);
            Assert.IsFalse(ready.root.activeSelf, "시작하면 Ready 창 닫힘");

            // 4) 다른 유저 상황: 7줄 (나 제외), 봇 wave가 오르면 갱신
            MultiPlayersPanel players = Object.FindFirstObjectByType<MultiPlayersPanel>();
            Assert.IsNotNull(players, "다른 유저 목록 없음");
            yield return WaitFor(() => players.GetComponentsInChildren<MultiStatusRow>(false).Length == MultiGame.ROOM_SIZE - 1, "다른 유저 7줄");
            // (2026-12-13) 봇 = 방 wave를 따라감 → 방 wave를 두 번 넘기면 봇도 wave 3
            MultiMatchManager.Instance.Backend.AdvanceWaveAsync(MultiGame.RoomId, 0).Forget();
            MultiMatchManager.Instance.Backend.AdvanceWaveAsync(MultiGame.RoomId, 1).Forget();
            yield return WaitFor(() => MultiGame.Room.players.Any(p => p.uid != MultiMatchManager.Instance.MyUid && p.wave >= 3), "봇 wave가 안 오름");
            yield return WaitFor(() => GameManager.Instance.waveIdx >= 2, "방 wave가 넘어가도 내 wave가 안 따라감");
            Assert.IsTrue(MultiGame.Room.Get(MultiMatchManager.Instance.MyUid).wave >= 1, "내 상황 올림");

            // 5) 보기: 그 유저 배치 + 메인 카메라 끔 → 닫기 = 카메라 다시
            MultiStatusRow row = players.GetComponentsInChildren<MultiStatusRow>(false).First();
            Camera cam = Camera.main;
            row.viewButton.onClick.Invoke();
            yield return WaitFrames(2);
            MultiSpectatePanel spectate = players.spectatePanel;
            Assert.IsTrue(spectate.IsOpen, "보기 창이 안 열림");
            Assert.AreEqual(row.Uid, spectate.TargetUid);
            Assert.IsTrue(cam.enabled && cam.cullingMask == 0, "보기 중 내 카메라 = 켜 둔 채 아무것도 안 찍음 (화면에 그리는 카메라는 남김)");
            // (2026-12-02) 보기 = 그 유저 판을 다시 그린 보기 월드를 카메라로 찍어 RawImage에 (1배속)
            Assert.IsNotNull(spectate.world, "보기 월드 (Tools/Multi/Replace Spectate Board With Camera View)");
            Assert.IsNotNull(spectate.viewImage, "보기 RawImage");
            Assert.IsTrue(spectate.world.IsShowing, "보기 월드 켜짐");
            Assert.IsTrue(spectate.world.viewCamera.enabled, "보기 카메라 켜짐");
            Assert.IsInstanceOf<RenderTexture>(spectate.viewImage.texture, "RawImage = 보기 카메라 화면");
            yield return WaitFor(() => spectate.world.MinionCount == MultiGame.ParseMinions(MultiGame.Room.Get(spectate.TargetUid).minions).Count,
                "보기 월드 미니언 수 = 그 유저 판 미니언 수");
            // 봇이 wave 진행 중이 되면 적이 나옴 (보기용, 1배속). 그 봇이 탈락했으면 적 없음
            yield return WaitFor(() => spectate.world.EnemyCount > 0 || MultiGame.Room.Get(spectate.TargetUid).ended, "보기 월드에 적이 안 나옴", 30f);
            // (2026-12-02) 봇이 용사 스킬을 쓰면(lastSkill 번호 변경) 보기 화면에 연출. 그 봇이 탈락했으면 없음
            yield return WaitFor(() => spectate.world.SkillFxCount > 0 || MultiGame.Room.Get(spectate.TargetUid).ended, "보기 화면에 용사 스킬 연출이 안 나옴", 60f);
            Assert.IsTrue(GameManager.Instance.isPlaying, "보기 중에도 내 게임 진행");
            // (2026-11-28) < > = 방에 들어온 순서로 이전·다음 유저 (나 포함, 한 바퀴 돌면 처음)
            Assert.IsNotNull(spectate.nextButton, "> 버튼 (Tools/Multi/Add Spectate Arrows)");
            Assert.IsNotNull(spectate.prevButton, "< 버튼");
            var order = MultiSpectatePanel.ViewOrder(MultiGame.Room);
            Assert.AreEqual(MultiGame.ROOM_SIZE, order.Count);
            Assert.Contains(MultiMatchManager.Instance.MyUid, order, "보기 순서에 나 포함");
            string first = spectate.TargetUid;
            var seen = new System.Collections.Generic.HashSet<string> { first };
            for (int i = 0; i < order.Count - 1; i++)
            {
                string before = spectate.TargetUid;
                spectate.nextButton.onClick.Invoke();
                yield return WaitFrames(1);
                Assert.AreEqual(order[(order.IndexOf(before) + 1) % order.Count], spectate.TargetUid, "> = 다음 유저");
                seen.Add(spectate.TargetUid);
            }
            Assert.AreEqual(order.Count, seen.Count, "> 로 모든 유저(나 포함)를 봄");
            spectate.nextButton.onClick.Invoke();
            yield return WaitFrames(1);
            Assert.AreEqual(first, spectate.TargetUid, "끝 다음 = 처음");
            spectate.prevButton.onClick.Invoke();
            yield return WaitFrames(1);
            Assert.AreEqual(order[(order.IndexOf(first) - 1 + order.Count) % order.Count], spectate.TargetUid, "< = 이전 유저");
            StringAssert.StartsWith("WAVE ", spectate.infoText.text, "웨이브는 WAVE N");
            Assert.AreEqual(0, cam.cullingMask, "넘겨 보는 중에도 내 판은 안 찍음");
            spectate.closeButton.onClick.Invoke();
            yield return WaitFrames(2);
            Assert.IsFalse(spectate.IsOpen);
            Assert.AreNotEqual(0, cam.cullingMask, "닫으면 내 판 다시 찍음");

            // 6) 웨이브 50 보스 처치(클리어) → 결과 창 + 우승·클리어·판수
            var user = UserDataManager.Instance.userData;
            int champ = user.multiChampion, clear = user.multiClear, games = user.multiGames;
            GameManager.Instance.isCleared = true;
            ResultCanvas.Instance.OpenCanvas();
            MultiResultPanel result = Object.FindFirstObjectByType<MultiResultPanel>(FindObjectsInactive.Include);
            yield return WaitFor(() => result.root.activeSelf, "멀티 결과 창이 안 열림");
            Assert.IsFalse(ResultCanvas.Instance.gameObject.activeSelf, "멀티는 싱글 결과 창 대신 멀티 결과 창");
            Assert.AreEqual(champ + 1, user.multiChampion, "1등 = 우승 +1");
            Assert.AreEqual(clear + 1, user.multiClear, "1등 = 클리어도 +1");
            Assert.AreEqual(games + 1, user.multiGames, "판수 +1");
            Assert.AreEqual(MultiMatchManager.Instance.MyUid, MultiGame.Room.winnerUid);
            Assert.AreEqual(MultiGame.ROOM_SIZE, result.GetComponentsInChildren<MultiResultRow>(false).Length, "결과 8줄");

            // 7) 로비로 → 이어하기
            result.lobbyButton.onClick.Invoke();
            yield return WaitFor(() => SceneManager.GetActiveScene().name == "Lobby", "로비로 안 감");
            Assert.IsFalse(MultiGame.IsActive);
        }
        finally
        {
            FakeMultiBackend.botJoinInterval = prevInterval;
            MultiMatchManager.ForceFakeBackend = null;
            MultiMatchManager.ResetForTest();
        }
    }
}
