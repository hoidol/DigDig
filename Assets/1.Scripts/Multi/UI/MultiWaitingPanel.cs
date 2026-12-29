using System.Collections.Generic;
using System.Linq;
using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// (2026-11-27) 온라인 게임(8인 모드) 대기 창 — Lobby 씬 (메뉴 Tools/Lobby/Add Online Waiting Canvas), 화면 전체를 막음
// 가운데 크게 "1/8" · 남은 시간 300 → 0초 · 상태 안내("다른 유저를 기다리는 중…" / "AI 봇으로 채우는 중…" / "5초 후 시작합니다!")
// · 작게 "부족한 인원은 AI봇으로 대체됩니다." · 방 코드 · [친구 초대](방 코드 + 게임 링크를 SNS로, 받은 친구는 [코드입력]으로 같은 방) · 내 전적 · 취소 (방이 차면 취소 숨김)
// MultiMatchManager가 대기 중에 켜고 글씨를 갱신. 대기 중엔 싱글 게임·다른 로비 화면을 못 씀 (대기 중 로컬 게임·이어하기 없음)
// (2026-12-29 사용자) 대기실 기능 (씬 오브젝트는 메뉴 Tools/Lobby/Apply Multi Waiting Room):
//   · 참가자 목록 8칸(MultiWaitingRow 템플릿 복사): 닉네임 누르면 신고·숨기기(UserSafetyCanvas), 숨긴 유저의 채팅은 안 뜸
//   · 빠른 채팅(MultiChat 문구 6 + 이모지 6): 보낸 말 = 그 사람 줄 말풍선. 문구는 번역 key라 받는 사람 언어로 보임
//   · 방장 버튼: [봇 추가](누를 때마다 1명, 최대 MultiGame.MAX_AI) · [게임 시작](방 인원 MANUAL_START_MIN명 이상이면 바로 시작)
//     방장이 아니면 hostOnlyText "방장이 봇을 추가하거나 게임을 시작할 수 있어요". 300초 자동 채우기는 그대로
public class MultiWaitingPanel : MonoBehaviour
{
    // (2026-12-11 사용자) 켜고 끄는 것 = 이 캔버스 루트 오브젝트 자체 (씬에서 꺼 둠). root = 안쪽 창(선택) → 보일 때 켜져 있게만 함
    public GameObject root;
    public TMP_Text countText;     // "1/8" (가운데 크게)
    public TMP_Text timerText;     // 남은 초 "300"
    public TMP_Text noticeText;    // 상태 안내
    public TMP_Text aiNoticeText;  // 작게 "부족한 인원은 AI봇으로 대체됩니다."
    public TMP_Text codeText;      // "코드 1234567"
    public TMP_Text recordText;    // "우승 N · 클리어 N"
    public GameObject hostMark;    // 내가 방장 (선택)
    public Button cancelButton;
    public Button inviteButton;    // 친구 초대 = 방 코드 + 게임 링크 공유 (2026-11-27 코드 공유 버튼과 합침)
    // (2026-12-11 사용자) 에너지 안내 칸 (EnergeNotice): "-5" + "게임이 시작될 때 소모됩니다" (차감 = MultiMatchManager.EnterMultiGame). 메뉴 Tools/Lobby/Apply Multi Entry Changes
    public TMP_Text energeCostText;

    [Header("(2026-12-29) 참가자 목록")]
    public MultiWaitingRow rowTemplate;   // 꺼 둔 템플릿 (복사해서 8칸)
    public Transform rowContainer;

    [Header("(2026-12-29) 방장 버튼")]
    public GameObject hostButtonsRoot;    // 방장일 때만 켜짐 ([봇 추가][게임 시작])
    public Button addBotButton;
    public Button startNowButton;
    public TMP_Text botCountText;         // "2/5" (봇 수)
    public TMP_Text hostOnlyText;         // 방장이 아닐 때 안내

    [Header("(2026-12-29) 빠른 채팅")]
    public Button chatButton;
    public GameObject chatMenu;           // 꺼 둔 메뉴 (아래 MultiChatItemButton들)
    public Button chatMenuCloseButton;    // 메뉴 바깥(화면 전체 투명) 누르면 닫힘 (선택)
    public Sprite[] emojis;               // MultiChat.EMOJI_NAMES 순서

    const float DISABLED_ALPHA = 0.45f;

    int shownCount = -1; // (2026-12-13 사용자) 인원이 늘 때마다 소리 (SFXType.MultiPlayerJoin). 창을 새로 켜면 처음 값은 소리 없이
    readonly List<MultiWaitingRow> rows = new List<MultiWaitingRow>();
    readonly Dictionary<string, string> seenChat = new Dictionary<string, string>();
    bool subscribed;

    void Awake()
    {
        if (cancelButton != null)
            cancelButton.onClick.AddListener(OnClickedCancel);
        if (inviteButton != null)
            inviteButton.onClick.AddListener(() =>
            {
                // 코드가 있으면 코드 + 링크, 아직 없으면 링크만
                if (!MultiShare.ShareCode(MultiMatchManager.Instance.RoomCode))
                    MultiShare.ShareInvite();
            });
        if (addBotButton != null)
            addBotButton.onClick.AddListener(OnClickedAddBot);
        if (startNowButton != null)
            startNowButton.onClick.AddListener(OnClickedStartNow);
        if (chatButton != null)
            chatButton.onClick.AddListener(() => SetChatMenu(chatMenu != null && !chatMenu.activeSelf));
        if (chatMenuCloseButton != null)
            chatMenuCloseButton.onClick.AddListener(() => SetChatMenu(false));
        if (chatMenu != null)
        {
            foreach (MultiChatItemButton item in chatMenu.GetComponentsInChildren<MultiChatItemButton>(true))
            {
                string id = item.id;
                item.GetComponent<Button>().onClick.AddListener(() =>
                {
                    if (MultiChat.Send(id))
                        SetChatMenu(false);
                });
            }
        }
        if (rowTemplate != null)
            rowTemplate.gameObject.SetActive(false);
    }

    void OnEnable()
    {
        SetChatMenu(false);
        MultiChat.Sent += OnMySent;
        if (MultiMatchManager.Exists && !subscribed)
        {
            subscribed = true;
            MultiMatchManager.Instance.RoomChanged += RefreshRoom;
        }
        if (MultiMatchManager.Exists)
            RefreshRoom(MultiMatchManager.Instance.Room);
    }

    void OnDisable()
    {
        MultiChat.Sent -= OnMySent;
        if (subscribed && MultiMatchManager.Exists)
            MultiMatchManager.Instance.RoomChanged -= RefreshRoom;
        subscribed = false;
        seenChat.Clear();
    }

    void SetChatMenu(bool open)
    {
        if (chatMenu != null && chatMenu.activeSelf != open)
            chatMenu.SetActive(open);
        if (chatMenuCloseButton != null && chatMenuCloseButton.gameObject.activeSelf != open)
            chatMenuCloseButton.gameObject.SetActive(open);
    }

    // ---- 참가자 목록 (방이 바뀔 때마다)
    void RefreshRoom(MultiRoomState room)
    {
        if (rowTemplate == null)
            return;
        MultiMatchManager mm = MultiMatchManager.Exists ? MultiMatchManager.Instance : null;
        string me = mm != null ? mm.MyUid : null;
        string host = room?.HostUid;
        List<MultiPlayerState> players = room?.players == null ? new List<MultiPlayerState>()
            : room.players.Where(p => p != null).OrderBy(p => p.joinedAt).ThenBy(p => p.uid).ToList();
        if (room == null && !string.IsNullOrEmpty(me)) // 방 찾는 중: 나만
            players.Add(new MultiPlayerState { uid = me, nickname = RankingManager.GetMyNickname(me) });
        Transform parent = rowContainer != null ? rowContainer : rowTemplate.transform.parent;
        while (rows.Count < MultiGame.ROOM_SIZE)
            rows.Add(Instantiate(rowTemplate, parent));
        for (int i = 0; i < rows.Count; i++)
        {
            rows[i].gameObject.SetActive(true);
            if (i < players.Count)
            {
                MultiPlayerState p = players[i];
                rows[i].Set(p, p.uid == me, p.uid == host, OnClickedReport);
                if (p.uid != me)
                    CheckChat(p, rows[i]);
            }
            else
                rows[i].SetEmpty();
        }
    }

    // 받은 빠른 채팅: 처음 본 값은 지난 말이라 안 띄움, 바뀌면 그 사람 줄에 말풍선
    void CheckChat(MultiPlayerState p, MultiWaitingRow row)
    {
        string chat = p.chat ?? "";
        bool known = seenChat.TryGetValue(p.uid, out string prev);
        seenChat[p.uid] = chat;
        if (!known || chat == prev || string.IsNullOrEmpty(chat) || BlockedUsers.IsBlocked(p.uid))
            return;
        if (row.chatBubble != null)
            row.chatBubble.Show(null, MultiChat.ParseId(chat, p.uid), emojis); // 운영자 문장은 운영자가 보냈을 때만 (null이면 안 띄움)
    }

    void OnMySent(string id)
    {
        string me = MultiMatchManager.Exists ? MultiMatchManager.Instance.MyUid : null;
        MultiWaitingRow row = rows.FirstOrDefault(r => r.gameObject.activeSelf && r.Uid == me);
        if (row != null && row.chatBubble != null)
            row.chatBubble.Show(null, id, emojis);
    }

    void OnClickedReport(string uid, string nickname) =>
        UserSafetyCanvas.TryOpenForUser(uid, nickname, null, UserReport.SOURCE_MULTI);

    // ---- 방장 버튼 (매 프레임 Set에서 상태만 갱신)
    void RefreshHostButtons(bool isHost)
    {
        MultiMatchManager mm = MultiMatchManager.Exists ? MultiMatchManager.Instance : null;
        bool waiting = mm != null && mm.State == MultiMatchManager.MatchState.Waiting;
        if (hostButtonsRoot != null)
            hostButtonsRoot.SetActive(isHost && waiting);
        if (hostOnlyText != null)
        {
            hostOnlyText.gameObject.SetActive(!isHost && waiting);
            hostOnlyText.text = TranslateManager.GetText("Multi_HostCanStart");
        }
        if (!isHost || mm == null)
            return;
        SetDim(addBotButton, mm.CanAddBot);
        SetDim(startNowButton, mm.CanStartNow);
        if (botCountText != null)
            botCountText.text = $"{MultiGame.AiCount(mm.Room)}/{MultiGame.MAX_AI}";
    }

    // 눌러도 되지만(안 되는 이유 토스트) 흐리게
    static void SetDim(Button b, bool on)
    {
        if (b == null)
            return;
        CanvasGroup g = b.GetComponent<CanvasGroup>();
        if (g == null)
            g = b.gameObject.AddComponent<CanvasGroup>();
        g.alpha = on ? 1f : DISABLED_ALPHA;
    }

    void OnClickedAddBot()
    {
        MultiMatchManager mm = MultiMatchManager.Instance;
        if (mm.AddBot())
        {
            SoundManager.Play(SFXType.Click);
            return;
        }
        if (mm.IsAiAdding)
            return; // 넣는 중 (곧 반영)
        SoundManager.Play(SFXType.Fail_NotEnough);
        MultiRoomState room = mm.Room;
        if (room != null && MultiGame.AiCount(room) >= MultiGame.MAX_AI)
            ToastCanvas.Toast(string.Format(TranslateManager.GetText("Multi_BotMax"), MultiGame.MAX_AI));
    }

    void OnClickedStartNow()
    {
        MultiMatchManager mm = MultiMatchManager.Instance;
        if (mm.StartNow())
        {
            SoundManager.Play(SFXType.Click);
            return;
        }
        if (mm.IsAiAdding)
            return;
        SoundManager.Play(SFXType.Fail_NotEnough);
        ToastCanvas.Toast(string.Format(TranslateManager.GetText("Multi_StartNeedPlayers"), MultiGame.MANUAL_START_MIN));
    }

    public void SetVisible(bool visible)
    {
        if (visible && root != null && root != gameObject && !root.activeSelf)
            root.SetActive(true);
        if (!visible)
            shownCount = -1;
        if (gameObject.activeSelf != visible)
            gameObject.SetActive(visible);
    }

    public void Set(int count, int max, string code = null, bool isHost = false)
    {
        if (countText != null)
            countText.text = $"{count}/{max}";
        if (shownCount >= 0 && count > shownCount && gameObject.activeInHierarchy)
            SoundManager.Play(SFXType.MultiPlayerJoin);
        shownCount = count;
        if (codeText != null)
            codeText.text = string.IsNullOrEmpty(code) ? "" : string.Format(TranslateManager.GetText("Multi_CodeLabel"), code);
        if (hostMark != null)
            hostMark.SetActive(isHost);
        RefreshHostButtons(isHost);
        if (aiNoticeText != null)
            aiNoticeText.text = TranslateManager.GetText("Multi_AiNotice");
        if (energeCostText != null)
            energeCostText.text = $"-{GameSetting.PLAY_COST_ENERGE}";
        if (recordText != null && UserDataManager.Instance != null)
        {
            UserData user = UserDataManager.Instance.userData;
            recordText.text = string.Format(TranslateManager.GetText("Multi_Record"), user.multiChampion, user.multiClear);
        }
    }

    // 대기 중: 남은 초 (300 → 0)
    public void SetWaiting(float remainSec, bool filling)
    {
        if (timerText != null)
        {
            timerText.gameObject.SetActive(true);
            timerText.text = string.Format(TranslateManager.GetText("Multi_RemainSec"), Mathf.CeilToInt(Mathf.Max(0f, remainSec)));
        }
        if (noticeText != null)
            noticeText.text = TranslateManager.GetText(filling || remainSec <= 0f ? "Multi_AiFilling" : "Multi_WaitingOthers");
        if (cancelButton != null)
            cancelButton.gameObject.SetActive(true);
    }

    // (2026-12-18) 방 찾는 중 (방 접속 전): "방 찾는 중…" + 광고가 나오면 "찾는 동안 짧은 광고가 나옵니다." (강제 광고 ForcedAdSystem)
    public void SetSearching(bool withAd)
    {
        if (timerText != null)
            timerText.gameObject.SetActive(false);
        if (noticeText != null)
            noticeText.text = TranslateManager.GetText(withAd ? "Multi_SearchingWithAd" : "Multi_Searching");
        if (cancelButton != null)
            cancelButton.gameObject.SetActive(true);
    }

    // 방이 참: "N초 후 시작합니다!" (취소 안 됨)
    public void SetStarting(int seconds)
    {
        if (timerText != null)
            timerText.gameObject.SetActive(false);
        if (noticeText != null)
            noticeText.text = string.Format(TranslateManager.GetText("Multi_StartIn"), Mathf.Max(1, seconds));
        if (cancelButton != null)
            cancelButton.gameObject.SetActive(false);
    }

    void OnClickedCancel()
    {
        YesOrNoCanvas.Instance.OpenCanvas(TranslateManager.GetText("Multi_CancelTitle"), TranslateManager.GetText("Multi_CancelBody"), yes =>
        {
            if (yes)
                MultiMatchManager.Instance.Cancel().Forget();
        });
    }
}
