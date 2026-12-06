using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// (2026-12-06) 기기·에디터용 로비 테스트 패널
// BuildSetting.isTestMode일 때 Lobby 씬(LobbyManager가 있는 씬)에 자동으로 생김 (테스트 도구라 실행 중 코드로 UI 생성)
// 화면 왼쪽 "TEST" 버튼 → 패널 열기, 오른쪽 위 X → 닫기
// 탭: [레벨·경험치] [재화·보유] [기록] [기타]
//   레벨·경험치: 경험치를 더하면 결과 화면에서 돌아온 것처럼 바가 차오르고 레벨업 창 → 해금 창 (LobbyManager.ReplayLobbyEnter)
//               레벨 직접 설정 = 창 없이 바로 그 레벨(경험치 0)
//   재화·보유: 에너지 · 모든 미니언·용사 보유 · 용사 패스(이번 실행만) · 수련 포인트 초기화
//   기록: 지금 고른 스테이지·난이도의 최고 wave·클리어 · 보스 처치 연출 · 멀티 전적
//   기타: 첫 플레이 튜토리얼 다시 보기 · 로비 진입 다시
// 실제 저장 데이터를 바꿈 (끄고 켜도 남음)
public class LobbyTestPanel : TestPanelUI
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Init()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        TryCreate();
    }

    static void OnSceneLoaded(Scene s, LoadSceneMode m) => TryCreate();

    static void TryCreate()
    {
        if (BuildSetting.Instance == null || !BuildSetting.Instance.isTestMode)
            return;
        if (FindFirstObjectByType<Lobby.LobbyManager>() == null || FindFirstObjectByType<LobbyTestPanel>() != null)
            return;
        new GameObject("LobbyTestPanel").AddComponent<LobbyTestPanel>();
    }

    readonly List<GameObject> pages = new();
    readonly List<Image> tabImages = new();
    static readonly Color TAB_ON = new Color(0.95f, 0.6f, 0.15f, 1f);
    static readonly Color TAB_OFF = new Color(0.3f, 0.3f, 0.35f, 1f);

    TMP_Text levelInfoText, setLevelText;
    TMP_Text ownInfoText, heroPassText;
    TMP_Text stageInfoText, bestWaveText, clearText, bossWaveText, multiText;
    TMP_Text etcInfoText, infoText;
    int setLevel = 1;
    int bestWave = 1;   // 표시 번호
    int bossWaveIdx;    // 0 = 첫 보스

    static UserDataManager Udm => UserDataManager.Instance;
    static UserMyInfoManager MyInfo => Udm.userMyInfoManager;

    void Start()
    {
        FindFont();
        BuildUI();
        panel.SetActive(false);
    }

    void Update()
    {
        if (panel != null && panel.activeSelf)
            RefreshTexts();
    }

    #region 동작
    // 경험치를 더하고 로비 진입처럼 바가 차오름 → 레벨업 창 → 해금 창
    void GainExp(int exp)
    {
        int lvBefore = MyInfo.userMyInfoData.lv;
        int before = MyInfo.userMyInfoData.exp;
        MyInfo.AddExp(exp);
        int gained = MyInfo.userMyInfoData.exp - before;
        if (gained <= 0)
        {
            ToastCanvas.Toast(UserMyInfoManager.IsMaxLevel(lvBefore) ? "최대 레벨입니다" : "경험치가 오르지 않음");
            return;
        }
        panel.SetActive(false); // 레벨업 창을 가리지 않게
        Lobby.LobbyManager.Instance.ReplayLobbyEnter(gained);
    }

    // 지금 레벨에서 n레벨 오를 만큼의 경험치
    int ExpForLevels(int n)
    {
        int lv = MyInfo.userMyInfoData.lv;
        int need = MyInfo.GetMaxExp(lv) - MyInfo.userMyInfoData.exp;
        for (int i = 1; i < n && !UserMyInfoManager.IsMaxLevel(lv + i); i++)
            need += UserMyInfoManager.CalcMaxExp(lv + i);
        return Mathf.Max(1, need);
    }

    // 창 없이 바로 그 레벨 (경험치 0). 그 레벨까지 자동 해금되는 미니언·용사는 조용히 지급
    void SetLevel()
    {
        MyInfo.userMyInfoData.lv = Mathf.Clamp(setLevel, 0, UserMyInfoManager.MAX_LEVEL);
        MyInfo.userMyInfoData.exp = 0;
        MyInfo.SaveData();
        Udm.GrantAutoUnlocks();
        GameEventBus.Publish(new ChangedUserExpEvent());
        RefreshLobby();
        ToastCanvas.Toast($"Lv.{MyInfo.userMyInfoData.lv}로 설정");
    }

    void AddEnerge(int count) => Udm.AddEnerge(count);

    void SetEnergeZero()
    {
        if (Udm.userData.energe != 0)
            Udm.AddEnerge(-Udm.userData.energe);
    }

    void OwnAllMinions()
    {
        foreach (var e in GameSetting.MINION_LEVEL_UNLOCKS)
            Udm.userMinionManager.AddUserMinion(e.key);
        RefreshLobby();
        ToastCanvas.Toast("모든 미니언 보유");
    }

    void OwnAllHeroes()
    {
        HeroDataTable table = HeroDataTable.Instance;
        if (table == null)
            return;
        foreach (var hero in table.heroDatas.Where(h => h != null && !h.hidden))
            Udm.userHeroManager.AddUserHero(hero.key);
        RefreshLobby();
        ToastCanvas.Toast("모든 용사 보유");
    }

    // 용사 패스: 원래 상태 → 강제 켜기 → 강제 끄기 → 원래 상태 (이번 실행만, 저장 안 함)
    void ToggleHeroPass()
    {
        HeroPass.ForceActiveForTest = HeroPass.ForceActiveForTest switch
        {
            null => true,
            true => false,
            _ => null,
        };
        HeroPass.NotifyChanged();
        RefreshLobby();
    }

    void ResetTraining()
    {
        Udm.userSlimeManager.ResetPoints();
        RefreshLobby();
        ToastCanvas.Toast("수련 포인트 초기화");
    }

    UserStage CurrentStage => Udm.userStageManager.GetCurrentStage();

    void SetBestWave()
    {
        UserStage stage = CurrentStage;
        stage.maxWave = Mathf.Clamp(bestWave, 1, GameSetting.LAST_WAVE) - 1; // 저장값은 waveIdx
        Udm.userStageManager.SaveData();
        RefreshLobby();
    }

    void ToggleClear()
    {
        UserStage stage = CurrentStage;
        stage.isClear = !stage.isClear;
        if (stage.isClear && stage.maxWave < GameSetting.LAST_WAVE - 1)
            stage.maxWave = GameSetting.LAST_WAVE - 1;
        Udm.userStageManager.SaveData();
        RefreshLobby();
    }

    static int[] BossWaves => Enumerable.Range(1, Mathf.Max(1, GameSetting.LAST_WAVE / GameSetting.BOSS_WAVE_INTERVAL))
        .Select(i => i * GameSetting.BOSS_WAVE_INTERVAL).ToArray();

    // 그 보스를 처음 잡고 돌아온 것처럼 로비 보스 처치 연출 (기록은 안 바꿈)
    void PlayBossReturn()
    {
        int[] waves = BossWaves;
        LobbyReturnController.unshownDefeatedBossWave = waves[Mathf.Clamp(bossWaveIdx, 0, waves.Length - 1)];
        panel.SetActive(false);
        Lobby.LobbyManager.Instance.ReplayLobbyEnter(0);
    }

    void AddMulti(bool champion)
    {
        Udm.AddMultiRecord(champion, true);
        RefreshLobby();
    }

    void ResetMulti()
    {
        Udm.userData.multiChampion = Udm.userData.multiClear = Udm.userData.multiGames = 0;
        Udm.AddEnerge(0); // 저장 (에너지 변화 없음)
        RefreshLobby();
    }

    void ResetTutorial()
    {
        TutorialManager.SetCompleted(TutorialType.FirstPlay, false);
        ToastCanvas.Toast("첫 플레이 튜토리얼: 다음 Play(또는 앱 재시작)부터 다시 진행");
    }

    // 열려 있는 로비 화면 다시 그림
    static void RefreshLobby()
    {
        if (LobbyCanvas.Instance != null)
            LobbyCanvas.Instance.UpdateCanvas();
        foreach (var c in FindObjectsByType<BaseLobbyCanvas>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            c.UpdateCanvas();
        foreach (var p in FindObjectsByType<MyInfoPanel>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            p.UpdatePanel();
    }
    #endregion

    protected override void RefreshTexts()
    {
        if (Udm == null)
            return;
        var my = MyInfo.userMyInfoData;
        levelInfoText.text = UserMyInfoManager.IsMaxLevel(my.lv)
            ? $"지금 Lv.{my.lv} (MAX)"
            : $"지금 Lv.{my.lv} · 경험치 {my.exp}/{MyInfo.GetMaxExp()}";
        setLevelText.text = $"Lv.{setLevel}";

        int ownMinions = GameSetting.MINION_LEVEL_UNLOCKS.Count(e => Udm.userMinionManager.GetUserMinion(e.key).own);
        int heroTotal = HeroDataTable.Instance != null ? HeroDataTable.Instance.heroDatas.Count(h => h != null && !h.hidden) : 0;
        ownInfoText.text = $"에너지 {Udm.userData.energe} · 미니언 {ownMinions}/{GameSetting.MINION_LEVEL_UNLOCKS.Length} · 용사 {Udm.userHeroManager.GetOwnedKeys().Count}/{heroTotal}"
            + $" · 수련 남은 포인트 {Udm.userSlimeManager.RemainPoints}";
        heroPassText.text = HeroPass.ForceActiveForTest switch
        {
            true => "용사 패스: 강제 켬",
            false => "용사 패스: 강제 끔",
            _ => $"용사 패스: 원래({(HeroPass.IsActive ? "켬" : "끔")})",
        };

        UserStage stage = CurrentStage;
        stageInfoText.text = $"스테이지 {UserDataManager.stageOrder + 1} {UserDataManager.difficultyType} · 최고 W{stage.maxWave + 1} · {(stage.isClear ? "클리어" : "미클리어")}";
        bestWaveText.text = $"W{bestWave}";
        clearText.text = stage.isClear ? "클리어 끄기" : "클리어 켜기";
        int[] waves = BossWaves;
        bossWaveText.text = $"보스 W{waves[Mathf.Clamp(bossWaveIdx, 0, waves.Length - 1)]}";
        multiText.text = $"멀티 전적: 우승 {Udm.userData.multiChampion} · 클리어 {Udm.userData.multiClear} · 총 {Udm.userData.multiGames}";

        etcInfoText.text = $"첫 플레이 튜토리얼: {(TutorialManager.IsCompleted(TutorialType.FirstPlay) ? "완료" : "미완료")}";
        infoText.text = "실제 저장 데이터를 바꿉니다 (용사 패스만 이번 실행 한정)";
    }

    #region UI (코드로 생성)
    void BuildUI()
    {
        var canvasGo = new GameObject("TestCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 2900; // 로비 창·팝업 위
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080, 1920);
        scaler.matchWidthOrHeight = 0.5f;
        RectTransform root = (RectTransform)canvasGo.transform;

        Button toggle = NewButton(root, "TEST", new Color(0.85f, 0.2f, 0.2f, 0.85f), () => panel.SetActive(!panel.activeSelf), out _);
        RectTransform trt = (RectTransform)toggle.transform;
        trt.anchorMin = trt.anchorMax = new Vector2(0f, 0.62f);
        trt.pivot = new Vector2(0f, 0.5f);
        trt.anchoredPosition = new Vector2(8f, 0f);
        trt.sizeDelta = new Vector2(120f, 70f);

        panel = new GameObject("Panel", typeof(RectTransform), typeof(Image), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
        RectTransform prt = (RectTransform)panel.transform;
        prt.SetParent(root, false);
        prt.anchorMin = prt.anchorMax = new Vector2(0.5f, 0.5f);
        prt.pivot = new Vector2(0.5f, 0.5f);
        prt.sizeDelta = new Vector2(1040f, 0f);
        panel.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.9f);
        var v = panel.GetComponent<VerticalLayoutGroup>();
        v.padding = new RectOffset(16, 16, 16, 16);
        v.spacing = 10f;
        v.childControlWidth = v.childControlHeight = true;
        v.childForceExpandWidth = true;
        v.childForceExpandHeight = false;
        panel.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        string[] tabNames = { "레벨·경험치", "재화·보유", "기록", "기타" };
        Row(prt, r =>
        {
            for (int i = 0; i < tabNames.Length; i++)
            {
                int idx = i;
                Button b = NewButton(r, tabNames[i], TAB_OFF, () => SelectTab(idx), out TMP_Text t);
                b.gameObject.AddComponent<LayoutElement>().flexibleWidth = 2f;
                t.fontSizeMax = 30;
                tabImages.Add(b.GetComponent<Image>());
            }
            Button close = NewButton(r, "X", new Color(0.75f, 0.2f, 0.2f, 1f), () => panel.SetActive(false), out _);
            var le = close.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = 90f;
            le.flexibleWidth = 0f;
        }, 80f);

        pages.Add(Page(prt, BuildLevelPage));
        pages.Add(Page(prt, BuildOwnPage));
        pages.Add(Page(prt, BuildRecordPage));
        pages.Add(Page(prt, BuildEtcPage));

        infoText = Label(prt, "");
        infoText.fontSize = 24;
        infoText.color = new Color(1f, 1f, 1f, 0.6f);
        SelectTab(0);
    }

    void SelectTab(int idx)
    {
        for (int i = 0; i < pages.Count; i++)
            pages[i].SetActive(i == idx);
        for (int i = 0; i < tabImages.Count; i++)
            tabImages[i].color = i == idx ? TAB_ON : TAB_OFF;
        if (idx == 0 && Udm != null)
            setLevel = Mathf.Min(UserMyInfoManager.MAX_LEVEL, MyInfo.userMyInfoData.lv + 1);
        if (idx == 2 && Udm != null)
            bestWave = CurrentStage.maxWave + 1;
    }

    GameObject Page(RectTransform parent, Action<RectTransform> build)
    {
        var go = new GameObject("Page", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        var v = go.GetComponent<VerticalLayoutGroup>();
        v.spacing = 10f;
        v.childControlWidth = v.childControlHeight = true;
        v.childForceExpandWidth = true;
        v.childForceExpandHeight = false;
        go.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        build(rt);
        return go;
    }

    void BuildLevelPage(RectTransform p)
    {
        Title(p, "경험치 받기 (결과 화면에서 돌아온 것처럼 → 레벨업 창 → 해금 창)");
        levelInfoText = Label(p, "");
        Row(p, r =>
        {
            Btn(r, "EXP +10", () => GainExp(10), out _);
            Btn(r, "EXP +50", () => GainExp(50), out _);
            Btn(r, "1레벨 분", () => GainExp(ExpForLevels(1)), out _);
            Btn(r, "3레벨 분", () => GainExp(ExpForLevels(3)), out _);
        });
        Title(p, "레벨 직접 설정 (창 없음, 경험치 0)");
        Row(p, r =>
        {
            Arrow(r, "◀◀", () => setLevel = Mathf.Max(0, setLevel - 5));
            Arrow(r, "◀", () => setLevel = Mathf.Max(0, setLevel - 1));
            setLevelText = Label(r, "");
            Arrow(r, "▶", () => setLevel = Mathf.Min(UserMyInfoManager.MAX_LEVEL, setLevel + 1));
            Arrow(r, "▶▶", () => setLevel = Mathf.Min(UserMyInfoManager.MAX_LEVEL, setLevel + 5));
            Btn(r, "설정", SetLevel, out _);
        });
    }

    void BuildOwnPage(RectTransform p)
    {
        Title(p, "재화·보유");
        ownInfoText = Label(p, "");
        Row(p, r =>
        {
            Btn(r, "에너지 +10", () => AddEnerge(10), out _);
            Btn(r, "에너지 +50", () => AddEnerge(50), out _);
            Btn(r, "에너지 0", SetEnergeZero, out _);
        });
        Row(p, r =>
        {
            Btn(r, "모든 미니언 보유", OwnAllMinions, out _);
            Btn(r, "모든 용사 보유", OwnAllHeroes, out _);
        });
        Row(p, r =>
        {
            Btn(r, "", ToggleHeroPass, out heroPassText);
            Btn(r, "수련 포인트 초기화", ResetTraining, out _);
        });
    }

    void BuildRecordPage(RectTransform p)
    {
        Title(p, "지금 고른 스테이지·난이도 기록");
        stageInfoText = Label(p, "");
        Row(p, r =>
        {
            Arrow(r, "◀◀", () => bestWave = Mathf.Max(1, bestWave - 5));
            Arrow(r, "◀", () => bestWave = Mathf.Max(1, bestWave - 1));
            bestWaveText = Label(r, "");
            Arrow(r, "▶", () => bestWave = Mathf.Min(GameSetting.LAST_WAVE, bestWave + 1));
            Arrow(r, "▶▶", () => bestWave = Mathf.Min(GameSetting.LAST_WAVE, bestWave + 5));
            Btn(r, "최고 wave 설정", SetBestWave, out _);
        });
        Row(p, r =>
        {
            Btn(r, "", ToggleClear, out clearText);
            Arrow(r, "◀", () => bossWaveIdx = Mathf.Max(0, bossWaveIdx - 1));
            bossWaveText = Label(r, "");
            Arrow(r, "▶", () => bossWaveIdx = Mathf.Min(BossWaves.Length - 1, bossWaveIdx + 1));
            Btn(r, "보스 처치 연출", PlayBossReturn, out _);
        });
        Title(p, "멀티 전적 (랭킹 점수 = 우승×10 + 클리어)");
        multiText = Label(p, "");
        Row(p, r =>
        {
            Btn(r, "우승 +1", () => AddMulti(true), out _);
            Btn(r, "클리어 +1", () => AddMulti(false), out _);
            Btn(r, "전적 초기화", ResetMulti, out _);
        });
    }

    void BuildEtcPage(RectTransform p)
    {
        Title(p, "기타");
        etcInfoText = Label(p, "");
        Row(p, r =>
        {
            Btn(r, "첫 플레이 튜토리얼 다시", ResetTutorial, out _);
            Btn(r, "로비 진입 다시", () => { panel.SetActive(false); Lobby.LobbyManager.Instance.ReplayLobbyEnter(0); }, out _);
        });
    }
    #endregion
}
