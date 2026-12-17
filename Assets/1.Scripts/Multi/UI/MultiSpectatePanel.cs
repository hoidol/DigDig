using System.Collections.Generic;
using System.Linq;
using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// (2026-11-27) 보기 화면 (MultiGameUI 씬): 다른 유저의 판 + wave·슬라임
// 내 게임은 그대로 돌아가고 메인 카메라만 끔 (화면 = 이 창). 닫으면 카메라 다시 켬
// (2026-11-28) 위 글씨 = "WAVE 12 · Lv.5 기사"(도착했으면 "· 도착 12:34")
//   < > 버튼(prevButton·nextButton, 로비 스테이지 화살표 그림) = 방에 들어온 순서로 이전·다음 유저 (나 포함, 끝에서 처음으로). 버튼 = 메뉴 Tools/Multi/Add Spectate Arrows
// (2026-12-02) 칸 그림(UI) 대신 실제 진행처럼: 보기 월드(MultiSpectateWorld)가 그 유저 판을 다시 그리고 전용 카메라가 찍어 viewImage(RawImage)에 보여 줌 (1배속)
// (2026-12-17 사용자) 탈락한 유저(IsOut)는 보기 월드를 숨김 (화면 viewImage도 끔, 위 글씨에 "· 탈락") — SetWorldVisible
//   열 때 Firebase에서 그 유저 상황을 받아오고(FetchPlayerAsync), 이후엔 방 구독으로 바뀔 때마다 반영. 연결 = 메뉴 Tools/Multi/Replace Spectate Board With Camera View
public class MultiSpectatePanel : MonoBehaviour
{
    public GameObject root;            // 창 전체 (비우면 이 오브젝트)
    public TMP_Text nicknameText;
    public TMP_Text infoText;          // "WAVE 23 · Lv.5 기사"
    public Button prevButton;          // < 이전 유저
    public Button nextButton;          // > 다음 유저
    public RawImage viewImage;         // 보기 카메라 화면
    public MultiSpectateWorld world;   // 그 유저 판을 다시 그리는 곳 (MultiGameUI 씬 SpectateWorld)
    public Button closeButton;

    string targetUid;
    Camera hiddenCamera;
    int openVersion;

    GameObject Root => root != null ? root : gameObject;
    public bool IsOpen => Root.activeSelf && targetUid != null;
    public string TargetUid => targetUid;

    void Awake()
    {
        if (closeButton != null)
            closeButton.onClick.AddListener(Close);
        if (prevButton != null)
            prevButton.onClick.AddListener(() => Step(-1));
        if (nextButton != null)
            nextButton.onClick.AddListener(() => Step(1));
    }

    void Start()
    {
        if (targetUid == null)
            Root.SetActive(false);
    }

    void OnDestroy() => RestoreCamera();

    int hiddenCameraMask;

    public void Open(string uid)
    {
        targetUid = uid;
        Root.SetActive(true);
        if (hiddenCamera == null && Camera.main != null)
        {
            hiddenCamera = Camera.main;
            hiddenCameraMask = hiddenCamera.cullingMask;
        }
        MultiPlayerState cached = MultiGame.Room?.Get(uid);
        if (world != null)
            SetWorldVisible(cached == null || !cached.IsOut, cached, true); // 탈락한 유저면 숨김
        else
            Debug.LogWarning("[MultiSpectatePanel] world 없음 — 메뉴 Tools/Multi/Replace Spectate Board With Camera View");
        // (2026-12-13) 내 판은 계속 돌고 그리기만 끔: 카메라를 끄면 화면에 그리는 카메라가 없어져
        //   "No cameras rendering"·화면 잔상 → 켜 둔 채 아무것도 안 찍게(cullingMask 0, 배경만 지움)
        if (hiddenCamera != null)
            hiddenCamera.cullingMask = 0;
        Refresh(MultiGame.Room);
        FetchFromServer(uid, ++openVersion).Forget();
    }

    // 열 때 서버에서 그 유저 상황을 바로 받아 반영 (방 구독보다 늦게 오면 그 값이 더 최신일 수 있음)
    async UniTaskVoid FetchFromServer(string uid, int version)
    {
        if (!MultiMatchManager.Exists || MultiMatchManager.Instance.Backend == null || string.IsNullOrEmpty(MultiGame.RoomId))
            return;
        MultiPlayerState p = await MultiMatchManager.Instance.Backend.FetchPlayerAsync(MultiGame.RoomId, uid);
        if (p == null || version != openVersion || targetUid != uid || !IsOpen)
            return;
        ApplyPlayer(p, MultiGame.Room);
    }

    // 방에 들어온 순서 (나 포함) — 다른 유저 목록(MultiPlayersPanel)과 같은 순서
    public static List<string> ViewOrder(MultiRoomState room) => room == null ? new List<string>()
        : room.players.Where(p => p != null).OrderBy(p => p.joinedAt).ThenBy(p => p.uid).Select(p => p.uid).ToList();

    // < > : 이전·다음 유저 (끝 ↔ 처음 이어짐)
    public void Step(int dir)
    {
        List<string> order = ViewOrder(MultiGame.Room);
        if (order.Count == 0 || targetUid == null)
            return;
        int idx = order.IndexOf(targetUid);
        idx = idx < 0 ? 0 : ((idx + dir) % order.Count + order.Count) % order.Count;
        Open(order[idx]);
    }

    public void Close()
    {
        targetUid = null;
        openVersion++;
        Root.SetActive(false);
        if (world != null)
            world.Hide();
        RestoreCamera();
    }

    void RestoreCamera()
    {
        if (hiddenCamera != null)
            hiddenCamera.cullingMask = hiddenCameraMask;
        hiddenCamera = null;
    }

    public void Refresh(MultiRoomState room)
    {
        if (!IsOpen || room == null)
            return;
        MultiPlayerState p = room.Get(targetUid);
        if (p == null)
        {
            Close();
            return;
        }
        ApplyPlayer(p, room);
    }

    void ApplyPlayer(MultiPlayerState p, MultiRoomState room)
    {
        bool me = MultiMatchManager.Exists && p.uid == MultiMatchManager.Instance.MyUid;
        if (nicknameText != null) nicknameText.text = me ? $"{MultiGame.DisplayName(p)} ({TranslateManager.GetText("Multi_Me")})" : MultiGame.DisplayName(p);
        if (infoText != null)
        {
            string info = $"{MultiUiText.Wave(p)} · {MultiUiText.Slime(p)}";
            if (p.HasReached && room != null)
                info += $" · {MultiUiText.Status(p, room.StartAtMs)}";
            else if (p.IsOut)
                info += $" · {TranslateManager.GetText("Multi_StatusOut")}";
            infoText.text = info;
        }
        bool visible = SetWorldVisible(!p.IsOut, p);
        if (visible)
            world.Apply(p);
    }

    // 보기 월드·화면 켜기/끄기 (탈락한 유저 = 끔). 켜져 있으면 true
    bool SetWorldVisible(bool visible, MultiPlayerState p, bool reopen = false)
    {
        if (viewImage != null && viewImage.gameObject.activeSelf != visible)
            viewImage.gameObject.SetActive(visible);
        if (world == null)
            return false;
        if (!visible)
        {
            if (world.IsShowing)
                world.Hide();
            return false;
        }
        if (!world.IsShowing || reopen) // reopen = 다른 유저로 바뀜 → 새로 그림
            world.Show(p, hiddenCamera, viewImage); // Show 안에서 Apply까지 함
        return true;
    }
}
