using System.Collections.Generic;
using System.Linq;
using Cysharp.Threading.Tasks;
using UnityEngine;
namespace Lobby
{
    public class LobbyManager : MonoSingleton<LobbyManager>
    {
        public BaseLobbyCanvas[] lobbyCanvases;
        public LobbyStateButton[] lobbyStateButtons;
        public LobbyCanvas lobbyCanvas;
        void Awake()
        {

            lobbyCanvases = FindObjectsByType<BaseLobbyCanvas>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            lobbyCanvas = FindFirstObjectByType<LobbyCanvas>();
            GameEventBus.Clear();
        }

        async void Start()
        {
            UIClickSound.Ensure(gameObject); // (2026-12-06 사용자) 로비 버튼 공용 클릭 소리
            // 처음 실행한 유저는 로비 대신 바로 InGame (첫 플레이 튜토리얼). 에너지 소모 없음
            if (TutorialManager.TryRedirectToFirstPlay())
            {
                UnityEngine.SceneManagement.SceneManager.LoadScene("InGame");
                return;
            }

            await UniTask.WhenAll(
                StageManager.Instance.LoadTask,
                BulletManager.Instance.LoadTask,
                RuneManager.Instance.LoadTask,
                EnemyManager.Instance.LoadTask,
                MinionManager.Instance.LoadTask
            );
            UserDataManager.Instance.GrantAutoUnlocks(); // (2026-11-27) 미니언 데이터를 읽은 뒤 자동 해금 미니언 지급
            UserDataManager.Instance.userMyInfoManager.MarkLoginDay(); // (2026-12-18) 켜 둔 채 날짜가 바뀐 경우 접속 일차 +1 (강제 광고 ForcedAdSystem)
            MultiMatchManager.CleanupOldRoomsOnLobby(); // (2026-11-27) 시작 5시간 지난 멀티 방 정리 (누구든 로비에 들어오면, 10분에 한 번)
            PlayRecordBackup.UploadPendingAsync().Forget(); // (2026-11-27) 못 올린 플레이 기록 다시 올리기
            var sound = SoundManager.Instance;
            if (sound != null)
                sound.PlayBGM(BGMType.Lobby);
            var fadeDone = new UniTaskCompletionSource();
            StartLobby(fadeDone.Task);
            FadeCanvs.Instance.FadeIn("", () => fadeDone.TrySetResult());
        }

        // (2026-12-06 사용자) 로비 레벨업 창·해금 창은 인게임에서 로비로 돌아왔을 때만. 앱을 껐다 켜서 바로 로비면 창 없이 레벨만 올림(해금 지급은 그대로)
        public static bool ReturnedFromInGame;

        async void StartLobby(UniTask fadeDone)
        {
            bool showLevelUp = ReturnedFromInGame;
            ReturnedFromInGame = false;
            OpenCanvas(LobbyState.Battle);
            LobbyCanvas.Instance.UpdateCanvas();
            var myInfo = UserDataManager.Instance.userMyInfoManager;
            var panels = FindObjectsByType<MyInfoPanel>(FindObjectsInactive.Include, FindObjectsSortMode.None);

            // 인게임에서 받은 경험치: 받기 전 값으로 보여 주고 페이드가 끝나면 바가 차오름 (레벨 경계마다 레벨업 창)
            int gainExp = Mathf.Min(UserMyInfoManager.unshownGainExp, myInfo.userMyInfoData.exp);
            UserMyInfoManager.unshownGainExp = 0;
            if (gainExp > 0)
            {
                int displayExp = myInfo.userMyInfoData.exp - gainExp;
                foreach (var p in panels)
                    p.BeginExpAnimation(myInfo.userMyInfoData.lv, displayExp);
                await fadeDone;
            }
            else
            {
                // Awake의 GameEventBus.Clear가 패널 구독보다 늦게 돌 수 있어 이벤트에만 의존하지 않고 직접 갱신
                UpdateMyInfoPanels();
            }

            // 레벨업 창을 닫아야 다음 레벨업 (여러 레벨이 한 번에 올라도 하나씩 보여줌)
            bool leveledUp = false;
            int fromExp = gainExp > 0 ? myInfo.userMyInfoData.exp - gainExp : 0;
            while (true)
            {
                int lv = myInfo.userMyInfoData.lv;
                if (gainExp > 0)
                {
                    int toExp = Mathf.Min(myInfo.userMyInfoData.exp, myInfo.GetMaxExp(lv));
                    await UniTask.WhenAll(System.Array.ConvertAll(panels, p => p.AnimateExp(lv, fromExp, toExp)));
                    fromExp = 0;
                }

                if (!myInfo.LevelUp())
                    break;
                lv = myInfo.userMyInfoData.lv;
                leveledUp = true;
                if (!showLevelUp)
                {
                    UpdateMyInfoPanels();
                    continue;
                }
                var closed = new UniTaskCompletionSource();
                UserLevelUpCanvas.Instance.OpenCanvas(() => closed.TrySetResult());
                if (gainExp > 0)
                {
                    // 새 레벨의 빈 바에서 다시 차오름 (최대 레벨이면 MAX)
                    foreach (var p in panels)
                        p.BeginExpAnimation(lv, 0);
                }
                else
                {
                    UpdateMyInfoPanels();
                }
                await closed.Task;

                // (2026-12-01) 이 레벨에 해금된 미니언·용사 창 (자동 = 획득!, 인앱 = 구매 가능). 닫아야 다음 레벨업 (이전: 토스트)
                var unlocked = new List<UnlockedCanvas.Entry>();
                foreach (string key in myInfo.lastUnlockedHeroKeys)
                    unlocked.Add(new UnlockedCanvas.Entry(UnlockedCanvas.Kind.Hero, key));
                foreach (string key in myInfo.lastUnlockedMinionKeys)
                    unlocked.Add(new UnlockedCanvas.Entry(UnlockedCanvas.Kind.Minion, key));
                if (unlocked.Count > 0)
                {
                    if (UnlockedCanvas.Instance != null)
                    {
                        var unlockClosed = new UniTaskCompletionSource();
                        UnlockedCanvas.Instance.Open(unlocked, () => unlockClosed.TrySetResult());
                        await unlockClosed.Task;
                    }
                    else
                    {
                        Debug.LogWarning("[LobbyManager] UnlockedCanvas가 씬에 없음 (메뉴 Tools/Lobby/Add Unlocked Canvas To Lobby Scene)");
                    }
                }
            }
            if (gainExp > 0)
                foreach (var p in panels)
                    p.EndExpAnimation();

            // (2026-11-24) 레벨업으로 슬라임 스탯 포인트가 생겼으면 안내 (레벨 1당 1포인트, 슬라임 관리 화면에서 찍음)
            int remainPoints = UserDataManager.Instance.userSlimeManager.RemainPoints;
            if (leveledUp && remainPoints > 0)
                ToastCanvas.Toast(string.Format(TranslateManager.GetText("SlimeStat_PointGained"), remainPoints));

            await fadeDone;
            await ShowFirstClearNextDifficulty(showLevelUp);
            AskResumeSingleGame();
        }

        // (2026-12-28 사용자) 싱글 첫 클리어 후 로비로 돌아오면 "축하드립니다. 난이도 {다음}이 진행할 수 있습니다." (확인 버튼만)
        //   ResultCanvas가 첫 클리어 때 key를 남김. 다음 난이도 스테이지 데이터가 없으면(지옥 등) 띄우지 않음
        public static string FirstClearedStageKey;

        static async UniTask ShowFirstClearNextDifficulty(bool returnedFromInGame)
        {
            string key = FirstClearedStageKey;
            FirstClearedStageKey = null;
            if (!returnedFromInGame || string.IsNullOrEmpty(key))
                return;
            if (!UserStageManager.TryParseKey(key, out int order, out DifficultyType difficulty))
                return;
            DifficultyType next = difficulty + 1;
            if (!System.Enum.IsDefined(typeof(DifficultyType), next) || StageManager.Instance.GetStageData(order, next) == null)
                return;
            if (YesOrNoCanvas.Instance == null)
            {
                Debug.LogWarning("[LobbyManager] YesOrNoCanvas가 씬에 없음 → 첫 클리어 안내 생략");
                return;
            }
            string body = string.Format(TranslateManager.GetText("FirstClear_NextDifficulty"),
                DifficultyDisplayButton.GetDifficultyText(next)).Replace("\\n", "\n");
            // (2026-12-28 사용자) 일반 난이도 첫 클리어 = [마계로 가는 길] 컨텐츠 오픈 안내를 아래에 붙임
            if (difficulty == DifficultyType.Normal)
                body += "\n\n" + string.Format(TranslateManager.GetText("FirstClear_DemonRoadOpen"), TranslateManager.GetText("DemonRoad_Name"));
            var closed = new UniTaskCompletionSource();
            YesOrNoCanvas.Instance.OpenCanvas(TranslateManager.GetText("FirstClear_Title"), body, true, () => closed.TrySetResult());
            await closed.Task;
        }

        // (2026-12-15 사용자) 싱글 판 이어하기: 끝내지 못한 판이 있으면 "진행 중인 게임이 있습니다. 이어하시겠습니까?"
        //   [예] = 저장한 wave 브레이크 시작 시점으로 InGame (에너지 안 씀) · [아니오] = 저장 삭제
        static void AskResumeSingleGame()
        {
            if (!SingleGameSave.HasSave || YesOrNoCanvas.Instance == null)
                return;
            if (MultiMatchManager.Exists && MultiMatchManager.Instance.IsWaiting)
                return;
            GameSnapshot save = SingleGameSave.Load();
            if (save == null)
                return;
            string body = string.Format(TranslateManager.GetText("Resume_Body"), save.nextWaveIdx + 1).Replace("\\n", "\n");
            YesOrNoCanvas.Instance.OpenCanvas(TranslateManager.GetText("Resume_Title"), body, yes =>
            {
                if (!yes)
                {
                    SingleGameSave.Delete();
                    return;
                }
                if (!SingleGameSave.BeginResume())
                    return;
                FadeCanvs.Instance.FadeOut(() => UnityEngine.SceneManagement.SceneManager.LoadScene("InGame")); // (2026-12-24) 어두운 채로 → GameManager가 밝힘
            });
        }

        // (2026-12-06) 테스트 패널·테스트용: 로비 진입 처리(경험치 바 차오름·레벨업 창·해금 창·보스 연출)를 다시 돌림
        // gainExp > 0 = 결과 화면에서 받은 경험치처럼 받기 전 값부터 차오름 (경험치는 이미 더해져 있어야 함)
        public void ReplayLobbyEnter(int gainExp = 0)
        {
            UserMyInfoManager.unshownGainExp = Mathf.Max(0, gainExp);
            ReturnedFromInGame = true;
            StartLobby(UniTask.CompletedTask);
        }

        void UpdateMyInfoPanels()
        {
            foreach (var panel in FindObjectsByType<MyInfoPanel>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                panel.UpdatePanel();
        }

        public LobbyState lobbyState;
        public void OpenCanvas(LobbyState state)
        {
            lobbyState = state;
            for (int i = 0; i < lobbyCanvases.Length; i++)
            {
                lobbyCanvases[i].CloseCanvas();
            }
            var canvas = lobbyCanvases.FirstOrDefault(c => c.state == state);
            canvas?.OpenCanvas();
            lobbyCanvas.UpdateCanvas();

            for (int i = 0; i < lobbyStateButtons.Length; i++)
            {
                lobbyStateButtons[i].UpdateButton();
            }
        }

        public BaseLobbyCanvas GetLobbyCanvas(LobbyState state)
        {
            var canvas = lobbyCanvases.FirstOrDefault(c => c.state == state);
            return canvas;
        }
    }
}

public enum LobbyState
{
    Shop,
    Minion,
    Battle,
    SlimeManagement,
    Town
}
