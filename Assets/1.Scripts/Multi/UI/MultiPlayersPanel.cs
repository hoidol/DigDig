using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// (2026-11-27) 멀티 판 중 다른 유저 상황 (MultiGameUI 씬): 방에 들어온 순서로 7명 (나 제외, 순위 표시 없음), 접기 버튼, [보기] → MultiSpectatePanel
// 줄 = 씬의 템플릿(rowTemplate) 복사. 게임이 시작되면 보임
// (2026-12-13 사용자) 오른쪽 아래로 이동: wave 중 = waveSlot(용사 스킬 HUD 바로 위), 브레이크타임 = breakSlot(카드 창 바로 위)
//   - 자리표 2개 = 씬 MultiGameUICanvas 아래 빈 RectTransform (에디터에서 옮기면 그 자리로). 없으면 씬에 놓인 자리 그대로
//   - 브레이크타임엔 목록 자동 접기(판을 보며 카드를 놓는 시간), wave가 시작되면 원래 펼침 상태로
//   - [참가자] 머리글 왼쪽 = 빠른 채팅 버튼(MultiChat): 문구 6 + 이모티콘 8 메뉴, 받은 말 = 그 사람 줄 옆 말풍선 (접혀 있으면 latestBubble에 이름과 함께)
public class MultiPlayersPanel : MonoBehaviour
{
    public GameObject listRoot;          // 접으면 숨기는 부분
    public Button toggleButton;          // 접기·펴기
    public TMP_Text toggleText;          // "참가자 ▲/▼" (선택)
    public bool listAbove;               // (2026-12-13) 목록이 머리글 위로 펼쳐짐 (화살표 방향만 바뀜)
    public TMP_Text myRankText;          // (2026-11-27) 순위 표시 삭제 → 씬에 남아 있으면 숨김 (메뉴 Tools/Multi/Remove Rank From Players Panel)
    public MultiStatusRow rowTemplate;
    public Transform rowContainer;
    public MultiSpectatePanel spectatePanel;

    [Header("(2026-12-13) 자리 (씬 MultiGameUICanvas 아래 빈 RectTransform)")]
    public RectTransform waveSlot;       // wave 중 (용사 스킬 HUD 위)
    public RectTransform breakSlot;      // 브레이크타임 (카드 창 위)
    public float moveSpeed = 12f;

    [Header("(2026-12-13) 빠른 채팅")]
    public Button chatButton;
    public GameObject chatMenu;          // 꺼 둔 메뉴 (아래 MultiChatItemButton들)
    public MultiChatBubble latestBubble; // 목록이 접혀 있을 때 받은 말 (이름 포함)
    public MultiChatBubble myBubble;     // 내가 보낸 말
    public Sprite[] emojis;              // MultiChat.EMOJI_NAMES 순서

    readonly List<MultiStatusRow> rows = new List<MultiStatusRow>();
    readonly Dictionary<string, string> seenChat = new Dictionary<string, string>();
    bool open = true;      // 지금 펼침
    bool userOpen = true;  // wave 중 사용자가 정한 펼침 (브레이크타임 자동 접기 뒤 되돌림)
    bool shown;
    bool inBreak;
    bool slotsWarned;

    void Start()
    {
        if (toggleButton != null)
            toggleButton.onClick.AddListener(() =>
            {
                open = !open;
                if (!inBreak)
                    userOpen = open;
                ApplyOpen();
            });
        if (chatButton != null)
            chatButton.onClick.AddListener(() => { if (chatMenu != null) chatMenu.SetActive(!chatMenu.activeSelf); });
        if (chatMenu != null)
        {
            foreach (MultiChatItemButton item in chatMenu.GetComponentsInChildren<MultiChatItemButton>(true))
            {
                string id = item.id;
                item.GetComponent<Button>().onClick.AddListener(() =>
                {
                    if (MultiChat.Send(id))
                        chatMenu.SetActive(false);
                });
            }
            chatMenu.SetActive(false);
        }
        MultiChat.Sent += OnMySent;
        gameObject.SetActive(MultiGame.IsActive);
        if (MultiMatchManager.Exists)
            MultiMatchManager.Instance.RoomChanged += Refresh;
        if (latestBubble != null) latestBubble.Hide();
        if (myBubble != null) myBubble.Hide();
        ApplyOpen();
        Refresh(MultiGame.Room);
        SnapToSlot();
    }

    void OnDestroy()
    {
        MultiChat.Sent -= OnMySent;
        if (MultiMatchManager.Exists)
            MultiMatchManager.Instance.RoomChanged -= Refresh;
    }

    void Update()
    {
        // 카운트다운이 끝나 게임이 시작되면 보임
        bool show = MultiGame.IsActive && MultiGame.CanStart;
        if (show != shown)
        {
            shown = show;
            if (listRoot != null && open) listRoot.SetActive(show);
            if (toggleButton != null) toggleButton.gameObject.SetActive(show);
            if (chatButton != null) chatButton.gameObject.SetActive(show);
            if (!show && chatMenu != null) chatMenu.SetActive(false);
            if (myRankText != null) myRankText.gameObject.SetActive(false);
        }

        // 브레이크타임: 자동 접기 / wave 시작: 원래대로
        bool breakNow = GameManager.Instance != null && GameManager.Instance.isBreakTime;
        if (breakNow != inBreak)
        {
            inBreak = breakNow;
            open = inBreak ? false : userOpen;
            ApplyOpen();
        }
        MoveToSlot(Time.unscaledDeltaTime);
    }

    RectTransform TargetSlot => inBreak && breakSlot != null ? breakSlot : waveSlot;

    void SnapToSlot() => MoveToSlot(-1f);

    // dt < 0 = 바로
    void MoveToSlot(float dt)
    {
        RectTransform slot = TargetSlot;
        if (slot == null)
        {
            if (!slotsWarned)
            {
                slotsWarned = true;
                Debug.LogWarning("[MultiPlayersPanel] waveSlot·breakSlot 없음 → 씬에 놓인 자리 그대로 (메뉴 Tools/UI/MultiGameUI/Apply Players Bottom + Chat)");
            }
            return;
        }
        var rt = (RectTransform)transform;
        rt.anchorMin = slot.anchorMin;
        rt.anchorMax = slot.anchorMax;
        rt.pivot = slot.pivot;
        Vector2 to = slot.anchoredPosition;
        rt.anchoredPosition = dt < 0f ? to : Vector2.Lerp(rt.anchoredPosition, to, 1f - Mathf.Exp(-moveSpeed * dt));
    }

    void ApplyOpen()
    {
        if (listRoot != null)
            listRoot.SetActive(open && shown);
        if (toggleText != null)
        {
            // 목록이 위로 펼쳐지면: 펼침 = ▼(접기), 접힘 = ▲ / 아래로 펼쳐지면 반대
            bool up = listAbove ? !open : open;
            toggleText.text = $"{TranslateManager.GetText("Multi_Players")} {(up ? "▲" : "▼")}";
        }
        if (open && latestBubble != null)
            latestBubble.Hide();
    }

    void Refresh(MultiRoomState room)
    {
        if (room == null)
            return;
        if (rowTemplate == null)
        {
            Debug.LogWarning("[MultiPlayersPanel] rowTemplate 없음 — 메뉴 Tools/Multi/Create MultiGameUI Scene");
            return;
        }
        string me = MultiMatchManager.Exists ? MultiMatchManager.Instance.MyUid : null;
        // (2026-11-27) 순위 대신 방에 들어온 순서 (joinedAt), (2026-12-24 사용자) 탈락한 사람은 목록에서 뺌 (이전: 아래로)
        List<MultiPlayerState> others = room.players.Where(p => p != null && p.uid != me && !p.IsOut)
            .OrderBy(p => p.joinedAt).ThenBy(p => p.uid).ToList();
        rowTemplate.gameObject.SetActive(false);
        Transform parent = rowContainer != null ? rowContainer : rowTemplate.transform.parent;
        while (rows.Count < others.Count)
            rows.Add(Instantiate(rowTemplate, parent));
        for (int i = 0; i < rows.Count; i++)
        {
            bool active = i < others.Count;
            rows[i].gameObject.SetActive(active);
            if (active)
            {
                rows[i].Set(others[i], OnView);
                CheckChat(others[i], rows[i]);
            }
        }
        if (spectatePanel != null)
            spectatePanel.Refresh(room);
    }

    // 받은 빠른 채팅: 처음 본 값은 지난 말이라 안 띄움, 바뀌면 말풍선
    void CheckChat(MultiPlayerState p, MultiStatusRow row)
    {
        string chat = p.chat ?? "";
        bool known = seenChat.TryGetValue(p.uid, out string prev);
        seenChat[p.uid] = chat;
        if (!known || chat == prev || string.IsNullOrEmpty(chat) || !shown)
            return;
        if (BlockedUsers.IsBlocked(p.uid)) // (2026-12-28 사용자) 숨긴 유저의 빠른 채팅은 안 띄움
            return;
        string id = MultiChat.ParseId(chat, p.uid); // 운영자 문장은 운영자가 보냈을 때만
        if (id == null)
            return;
        if (open && row.chatBubble != null)
            row.chatBubble.Show(null, id, emojis);
        else if (latestBubble != null)
            latestBubble.Show(MultiGame.DisplayName(p), id, emojis);
    }

    void OnMySent(string id)
    {
        if (myBubble != null)
            myBubble.Show(null, id, emojis);
    }

    void OnView(string uid)
    {
        if (spectatePanel == null)
        {
            Debug.LogWarning("[MultiPlayersPanel] spectatePanel 없음 — 메뉴 Tools/Multi/Create MultiGameUI Scene");
            return;
        }
        spectatePanel.Open(uid);
    }
}
