using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// (2026-11-25) 기기(모바일)용 인게임 테스트 패널
// BuildSetting.isTestMode일 때 InGame 씬(GameManager가 있는 씬)에 자동으로 생김 (테스트 도구라 씬에 두지 않고 실행 중 코드로 UI 생성)
// 화면 왼쪽 "TEST" 버튼 → 패널 열기, 패널 오른쪽 위 X → 닫기
// (2026-11-26) 위쪽 탭: [미니언 소환] [적 소환] [웨이브 전환] [적 체력] [용사] [기타]
//   웨이브 전환: 브레이크타임마다 판 상태를 저장(WaveSnapshotSystem) → [이전/다음 웨이브] = 그 wave 브레이크타임(레벨업·카드 사용 전)으로 복구
//               [정지] = 적 전부 제거 + 바로 다음 wave 브레이크타임 / [웨이브 시작] = 적이 나옴 / 번호 고르고 [이동] = 배치 그대로 그 wave로
//   wave 결과 요약: wave가 끝날 때마다 걸린 시간·처치·도착·슬라임이 받은 피해·피해 상위 미니언 (웨이브 전환 탭, 최근 5개)
//   속성 탭 (2026-12-20): 속성·갈래·단계(1~4) 고르고 [장착] = 보급품 창 없이 바로 그 단계까지 받은 상태 · [보급 받기] = 실제 보급품 창으로 다음 단계
//   기타 탭 [로비로] = 결과 창 [홈]처럼 바로 로비로 (2026-12-13)
//   적 체력: EnemyHp·AddHpRatioPerWave·MultiHpPerWave·CycleHpMuls 입력 → 적용(지금 판만, 씬을 나가면 원래대로) + wave별 체력 표시
// 동작은 에디터 Minion Test 창과 같은 GameTestUtil
public class MobileTestPanel : TestPanelUI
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
        if (FindFirstObjectByType<GameManager>() == null || FindFirstObjectByType<MobileTestPanel>() != null)
            return;
        new GameObject("MobileTestPanel").AddComponent<MobileTestPanel>();
    }

    readonly List<GameObject> pages = new();
    readonly List<Image> tabImages = new();
    int curTab;
    static readonly Color TAB_ON = new Color(0.95f, 0.6f, 0.15f, 1f);
    static readonly Color TAB_OFF = new Color(0.3f, 0.3f, 0.35f, 1f);

    // 미니언·용사·기타
    TMP_Text minionText, mergeText, evolveText, heroText, levelText, enhanceText, speedText, invincibleText, infoText;
    readonly TMP_Text[] skillTexts = new TMP_Text[HeroSlimeAbility.SKILL_COUNT];
    int minionIdx, mergeLevel, heroIdx, heroLevel = GameSetting.SLIME_MAX_LEVEL, speed = 1;
    bool evolve, enhance;
    bool invincible; // (2026-11-26) 기본 꺼짐 (켜져 있으면 슬라임 체력이 줄지 않음)
    static readonly int[] SPEEDS = { 1, 2, 4, 8 };

    // 적 소환
    static readonly EnemyType[] ENEMY_TYPES = { EnemyType.Normal, EnemyType.Elite, EnemyType.BonusElite, EnemyType.Boss };
    static readonly DefenceType[] DEFENCE_TYPES = { DefenceType.Light, DefenceType.Normal, DefenceType.Armored, DefenceType.Ethereal };
    static readonly int[] COUNTS = { 1, 5, 10, 20, 40 };
    int enemyTypeIdx, defenceIdx = -1, countIdx; // defenceIdx -1 = 지금 wave 방어 타입
    bool freezeEnemies;
    TMP_Text enemyTypeText, defenceText, countText, freezeText, enemyInfoText;

    // 웨이브 전환
    int jumpWave = 1; // 표시 번호
    TMP_Text waveInfoText, jumpText, noEliteText, summaryText;

    // wave 결과 요약 (진행 중인 wave 기록 → 브레이크타임이 오면 한 줄로)
    bool recording;
    int recWave, recKills, recLeaked;
    float recStartTime, recStartHp;
    double recStartSlimeDamage;
    readonly Dictionary<string, double> recStartDamage = new();
    readonly List<string> summaries = new();
    const int MAX_SUMMARIES = 5;

    // 적 체력
    TMP_InputField hpInput, addInput, mulInput, cycleInput;
    TMP_Text hpInfoText, hpWaveText;
    int hpWave = 1; // 표시 번호
    bool savedOriginal;
    float origHp, origAdd, origMul;
    float[] origCycle;

    // 속성(각인) (2026-12-20)
    int engraveElemIdx, engraveBranchIdx, engraveStage = 2;
    TMP_Text engraveElemText, engraveBranchText, engraveStageText, engraveInfoText;

    void Start()
    {
        TMP_Text any = FindFirstObjectByType<TMP_Text>(FindObjectsInactive.Include);
        font = any != null ? any.font : TMP_Settings.defaultFontAsset;
        BuildUI();
        panel.SetActive(false);
        WaveSnapshotSystem.Begin(this);
        GameEventBus.Subscribe<WaveStartEvent>(OnWaveStart);
        GameEventBus.Subscribe<EnemyDeadEvent>(OnEnemyDead);
        GameEventBus.Subscribe<BreakTimeStartEvent>(OnBreakStart);
    }

    void OnDestroy()
    {
        GameEventBus.Unsubscribe<WaveStartEvent>(OnWaveStart);
        GameEventBus.Unsubscribe<EnemyDeadEvent>(OnEnemyDead);
        GameEventBus.Unsubscribe<BreakTimeStartEvent>(OnBreakStart);
        WaveSnapshotSystem.End();
        RevertHpData(); // 에디터에서 에셋이 바뀐 채로 남지 않게
        if (freezeEnemies)
            Enemy.ClearFreezeAll();
        GameManager.forceBattleWaveForTest = false;
    }

    void Update()
    {
        Slime slime = Slime.Instance;
        if (slime == null)
            return;
        if (invincible && slime.health != null && slime.health.curHp < slime.MaxHp)
            slime.health.curHp = slime.MaxHp;
        if (speed > 1 && Time.timeScale > 0f && !HitStop.IsActive && !Mathf.Approximately(Time.timeScale, speed)) // 히트스톱 중엔 덮어쓰지 않음
            Time.timeScale = speed;
        if (freezeEnemies)
            Enemy.FreezeAll(1f);
        if (panel != null && panel.activeSelf)
            RefreshTexts();
    }

    #region 동작: 미니언·용사·기타
    List<string> Keys => GameTestUtil.MinionKeys();
    AbilityData[] Heroes => GameTestUtil.Heroes();
    HeroSlimeAbility CurrentHero => Slime.Instance != null ? Slime.Instance.abilityInventory.Get<HeroSlimeAbility>() : null;

    void SpawnMinion()
    {
        List<string> keys = Keys;
        if (keys.Count == 0)
            return;
        Minion m = GameTestUtil.SpawnMinion(keys[Mathf.Clamp(minionIdx, 0, keys.Count - 1)], mergeLevel, evolve);
        if (m == null)
            ToastCanvas.Toast("빈 칸이 없습니다");
    }

    void EquipHero()
    {
        AbilityData[] heroes = Heroes;
        if (heroes.Length == 0)
            return;
        HeroSlimeAbility hero = GameTestUtil.EquipHero(heroes[Mathf.Clamp(heroIdx, 0, heroes.Length - 1)], heroLevel, enhance);
        ToastCanvas.Toast(hero != null ? $"{hero.data.title} Lv.{heroLevel} 장착" : "용사 장착 실패");
    }

    void UseSkill(int idx)
    {
        HeroSlimeAbility hero = CurrentHero;
        if (hero == null)
        {
            ToastCanvas.Toast("용사를 먼저 장착하세요");
            return;
        }
        HeroSlimeAbility.UseResult r = GameTestUtil.UseHeroSkill(hero, idx);
        if (r != HeroSlimeAbility.UseResult.Used)
            ToastCanvas.Toast($"{hero.GetSkillName(idx)}: {r}");
    }

    void ToggleSpeed()
    {
        int i = Array.IndexOf(SPEEDS, speed);
        speed = SPEEDS[(i + 1) % SPEEDS.Length];
        Time.timeScale = speed;
    }

    void FullHeal()
    {
        Slime slime = Slime.Instance;
        if (slime != null && slime.health != null)
            slime.health.curHp = slime.MaxHp;
    }
    #endregion

    #region 동작: 적 소환
    void SpawnEnemies()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null)
            return;
        EnemyType type = ENEMY_TYPES[enemyTypeIdx];
        DefenceType def = defenceIdx < 0 ? GameManager.GetWaveDefenceType(gm.waveIdx) : DEFENCE_TYPES[defenceIdx];
        int n = GameTestUtil.SpawnEnemies(type, def, COUNTS[countIdx]);
        if (n == 0)
            ToastCanvas.Toast("적 소환 실패 (프리팹 없음)");
    }

    // (2026-11-30) 고른 종류·방어 타입의 적 그림을 전부 경로에 줄지어 세움 (크기·방향·걷기 확인)
    void SpawnSkinGallery()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null)
            return;
        EnemyType type = ENEMY_TYPES[enemyTypeIdx];
        DefenceType def = defenceIdx < 0 ? GameManager.GetWaveDefenceType(gm.waveIdx) : DEFENCE_TYPES[defenceIdx];
        var list = GameTestUtil.SpawnSkinGallery(type, def);
        if (list.Count == 0)
        {
            ToastCanvas.Toast($"{type} {def}: 바꿀 그림 없음");
            return;
        }
        freezeEnemies = true;
        ToastCanvas.Toast($"{type} {def} 그림 {list.Count}개 (적 정지 켬)");
    }

    void ToggleFreeze()
    {
        freezeEnemies = !freezeEnemies;
        if (!freezeEnemies)
            Enemy.ClearFreezeAll();
    }
    #endregion

    #region 동작: 웨이브 전환
    // 지금 기준 wave (waveIdx): 브레이크타임 = 다음에 시작할 wave, wave 중 = 진행 중인 wave
    static int CurrentWaveIdx
    {
        get
        {
            GameManager gm = GameManager.Instance;
            return gm == null ? 0 : gm.isBreakTime ? gm.breakTimeNextWaveIdx : gm.waveIdx;
        }
    }

    void StopWave() => GameTestUtil.StopWaveForTest();

    void StartWave() => GameTestUtil.StartWaveForTest();

    // (2026-12-08) 이전/다음 웨이브 = GameTestUtil 공용 (에디터 키 W+P / W+N과 같음)
    void PrevWave() => GameTestUtil.PrevWaveForTest();
    void NextWave() => GameTestUtil.NextWaveForTest();
    void JumpTo(int waveIdx) => GameTestUtil.JumpToWaveForTest(waveIdx);

    void ToggleNoEliteBoss() => GameManager.forceBattleWaveForTest = !GameManager.forceBattleWaveForTest;
    #endregion

    #region wave 결과 요약
    void OnWaveStart(WaveStartEvent e)
    {
        Slime slime = Slime.Instance;
        recording = true;
        recWave = e.waveIdx;
        recKills = recLeaked = 0;
        recStartTime = GameManager.Instance != null ? GameManager.Instance.gameTimer : 0f;
        recStartHp = slime != null && slime.health != null ? slime.health.curHp : 0f;
        recStartSlimeDamage = DamageMeterSystem.SlimeTotalDamage;
        recStartDamage.Clear();
        foreach (string key in Keys)
            recStartDamage[key] = DamageMeterSystem.GetDamage(key);
    }

    void OnEnemyDead(EnemyDeadEvent e)
    {
        if (!recording || e.enemy == null)
            return;
        if (e.enemy.CurHp <= 0)
            recKills++;
        else
            recLeaked++;
    }

    void OnBreakStart(BreakTimeStartEvent e)
    {
        if (!recording)
            return;
        recording = false;
        Slime slime = Slime.Instance;
        float time = (GameManager.Instance != null ? GameManager.Instance.gameTimer : 0f) - recStartTime;
        float hpLost = slime != null && slime.health != null ? Mathf.Max(0f, recStartHp - slime.health.curHp) : 0f;
        var top = recStartDamage.Keys
            .Select(k => (k, d: DamageMeterSystem.GetDamage(k) - recStartDamage[k]))
            .Where(x => x.d > 0).OrderByDescending(x => x.d).Take(3)
            .Select(x => $"{MinionName(x.k)} {x.d:N0}");
        double slimeDmg = DamageMeterSystem.SlimeTotalDamage - recStartSlimeDamage;
        summaries.Insert(0, $"W{recWave + 1} {time:0}초 · 처치 {recKills} · 도착 {recLeaked} · 슬라임 -{hpLost:0}{(invincible ? "(무적)" : "")} · 슬라임 피해 {slimeDmg:N0}"
            + (top.Any() ? $"\n   {string.Join(" / ", top)}" : ""));
        while (summaries.Count > MAX_SUMMARIES)
            summaries.RemoveAt(summaries.Count - 1);
    }

    static string MinionName(string key) =>
        MinionManager.Instance != null && MinionManager.Instance.minionDataDic.TryGetValue(key, out MinionData d) ? d.Title : key;
    #endregion

    #region 동작: 적 체력
    StageData Stage => GameManager.Instance != null ? GameManager.Instance.stageData : null;

    void SaveOriginalHp()
    {
        StageData s = Stage;
        if (savedOriginal || s == null)
            return;
        savedOriginal = true;
        origHp = s.enemyHp;
        origAdd = s.addHpRatioPerWave;
        origMul = s.multiHpPerWave;
        origCycle = s.cycleHpMuls != null ? (float[])s.cycleHpMuls.Clone() : null;
    }

    void ApplyHp()
    {
        StageData s = Stage;
        if (s == null)
            return;
        SaveOriginalHp();
        if (float.TryParse(hpInput.text, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float hp)) s.enemyHp = hp;
        if (float.TryParse(addInput.text, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float add)) s.addHpRatioPerWave = add;
        if (float.TryParse(mulInput.text, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float mul)) s.multiHpPerWave = mul;
        s.cycleHpMuls = string.IsNullOrWhiteSpace(cycleInput.text) ? null : ParseFloats(cycleInput.text);
        ToastCanvas.Toast("적 체력 수치 적용 (새로 나오는 적부터)");
        FillHpInputs();
    }

    // "1/1.1/1.21" → {1, 1.1, 1.21} (StageData.ParseFloatList는 에디터 전용이라 빌드에서 못 씀)
    static float[] ParseFloats(string raw)
    {
        var list = new List<float>();
        foreach (string part in raw.Trim().Split('/'))
            if (float.TryParse(part.Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float v))
                list.Add(v);
        return list.ToArray();
    }

    void RevertHpData()
    {
        StageData s = Stage;
        if (!savedOriginal || s == null)
            return;
        s.enemyHp = origHp;
        s.addHpRatioPerWave = origAdd;
        s.multiHpPerWave = origMul;
        s.cycleHpMuls = origCycle != null ? (float[])origCycle.Clone() : null;
        savedOriginal = false;
    }

    void ResetHp()
    {
        RevertHpData();
        FillHpInputs();
        ToastCanvas.Toast("원래 수치로 되돌림");
    }

    void FillHpInputs()
    {
        StageData s = Stage;
        if (s == null || hpInput == null)
            return;
        hpInput.text = s.enemyHp.ToString("0.###");
        addInput.text = s.addHpRatioPerWave.ToString("0.###");
        mulInput.text = s.multiHpPerWave.ToString("0.####");
        cycleInput.text = s.cycleHpMuls != null ? string.Join("/", s.cycleHpMuls.Select(v => v.ToString("0.###"))) : "";
    }

    string GetHpInfo()
    {
        StageData s = Stage;
        if (s == null)
            return "스테이지 데이터 없음";
        int w = Mathf.Clamp(hpWave, 1, GameSetting.LAST_WAVE) - 1;
        float normal = GameTestUtil.GetEnemyHp(s, w, EnemyType.Normal);
        float elite = GameTestUtil.GetEnemyHp(s, w, EnemyType.Elite);
        float boss = GameTestUtil.GetEnemyHp(s, w, EnemyType.Boss);
        WaveType type = GameManager.GetWaveType(w);
        float total = normal * GameSetting.WAVE_ENEMY_COUNT + (type == WaveType.Elite ? elite : 0f) + (type == WaveType.Boss ? boss : 0f);
        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"<color=#FFD94D>Wave {w + 1}</color> ({type}, 일반 적 방어 {DefenceInfo.Title(GameManager.GetWaveDefenceType(w))})");
        sb.AppendLine($"일반 {normal:N0} · 엘리트 {elite:N0} · 보스 {boss:N0}");
        sb.AppendLine($"wave 총 체력 약 {total:N0} (일반 {GameSetting.WAVE_ENEMY_COUNT}마리{(type == WaveType.Elite ? " + 엘리트" : type == WaveType.Boss ? " + 보스" : "")})");
        sb.Append("<size=80%>일반 적: ");
        int[] samples = { 1, 5, 10, 15, 20, 25, 30, 40, 50 };
        sb.Append(string.Join(" · ", samples.Where(n => n <= GameSetting.LAST_WAVE).Select(n => $"W{n} {GameTestUtil.GetEnemyHp(s, n - 1, EnemyType.Normal):N0}")));
        sb.Append("</size>");
        return sb.ToString();
    }
    #endregion

    protected override void RefreshTexts()
    {
        GameManager gm = GameManager.Instance;
        Slime slime = Slime.Instance;
        // 미니언
        List<string> keys = Keys;
        if (keys.Count > 0)
        {
            minionIdx = (minionIdx % keys.Count + keys.Count) % keys.Count;
            MinionData d = MinionManager.Instance.minionDataDic[keys[minionIdx]];
            minionText.text = $"{d.Title} ({d.key})";
        }
        mergeText.text = $"머지 Lv.{mergeLevel + 1}";
        evolveText.text = evolve ? "진화 ON" : "진화 OFF";
        // 용사
        AbilityData[] heroes = Heroes;
        if (heroes.Length > 0)
        {
            heroIdx = (heroIdx % heroes.Length + heroes.Length) % heroes.Length;
            heroText.text = heroes[heroIdx].title;
        }
        levelText.text = $"슬라임 Lv.{heroLevel}";
        enhanceText.text = enhance ? "스킬 강화 ON" : "스킬 강화 OFF";
        HeroSlimeAbility hero = CurrentHero;
        for (int i = 0; i < skillTexts.Length; i++)
            skillTexts[i].text = hero != null ? $"{i + 1}. {hero.GetSkillName(i)}{(hero.IsSkillUnlocked(i) ? "" : " (잠김)")}" : $"스킬 {i + 1}";
        // 속성 (각인)
        string el = HeroCoreElement;
        HeroCoreData br = HeroCoreBranch;
        HeroCoreData elData = GameTestUtil.HeroCoreOfStage(el, "", 1);
        engraveElemText.text = elData != null ? $"속성: {elData.Name} ({el})" : "속성 데이터 없음";
        engraveBranchText.text = br != null ? $"초월: {br.Name} ({br.Branch}){(string.IsNullOrEmpty(br.form) ? "" : $" [{br.form}]")}" : "갈래 없음";
        engraveStageText.text = $"1 ~ {engraveStage}단계";
        ElementHeroCores.State st = ElementHeroCores.Current;
        string Nm(HeroCoreData d) => d != null ? d.Name : "-";
        engraveInfoText.text = $"지금: 1 {Nm(st.element)} · 2 {Nm(st.branch)} · 3 {Nm(st.infuse)} · 4 {Nm(st.awaken)}"
            + (CurrentHero != null ? $"\n용사: {CurrentHero.AttackForm}" : "\n용사 없음")
            + (engraveLastMsg.Length > 0 ? $"\n{engraveLastMsg}" : "")
            + "\n4단계는 [용사가 될거야!] 동안만 발동";
        // 기타
        speedText.text = $"x{speed}";
        invincibleText.text = invincible ? "무적 ON" : "무적 OFF";
        // 적 소환
        enemyTypeText.text = ENEMY_TYPES[enemyTypeIdx].ToString();
        defenceText.text = ENEMY_TYPES[enemyTypeIdx] != EnemyType.Normal ? "방어: 중갑(고정)"
            : defenceIdx < 0 ? $"방어: wave 기본({DefenceInfo.Title(GameManager.GetWaveDefenceType(gm != null ? gm.waveIdx : 0))})" : $"방어: {DefenceInfo.Title(DEFENCE_TYPES[defenceIdx])}";
        countText.text = $"{COUNTS[countIdx]}마리";
        freezeText.text = freezeEnemies ? "적 정지 ON" : "적 정지 OFF";
        int enemyCount = EnemyFieldController.Instance != null ? EnemyFieldController.Instance.GetTargetEnemies().Count : 0;
        enemyInfoText.text = $"필드 적 {enemyCount}마리 · 지금 wave 일반 적 체력 {GameTestUtil.GetEnemyHp(Stage, gm != null ? gm.waveIdx : 0, EnemyType.Normal):N0}";
        // 웨이브 전환
        jumpText.text = $"Wave {jumpWave}";
        noEliteText.text = GameManager.forceBattleWaveForTest ? "엘리트·보스 없이 ON" : "엘리트·보스 없이 OFF";
        string saved = string.Join(",", WaveSnapshotSystem.SavedWaves.Select(i => (i + 1).ToString()));
        waveInfoText.text = gm == null ? "" :
            (gm.isBreakTime ? $"지금: <color=#7CFF6B>Wave {gm.breakTimeNextWaveIdx + 1} 브레이크타임</color>" : $"지금: <color=#FF9A5C>Wave {gm.waveIdx + 1} 진행 중</color> (적 {enemyCount})")
            + $"\n저장된 wave: {(saved.Length > 0 ? saved : "없음")}";
        summaryText.text = summaries.Count > 0 ? "<color=#FFD94D>wave 결과</color>\n" + string.Join("\n", summaries) : "wave 결과: 아직 없음";
        // 적 체력
        hpWaveText.text = $"Wave {hpWave}";
        hpInfoText.text = GetHpInfo();
        // 아래 공통 정보
        infoText.text = slime == null ? "" :
            $"슬라임 체력 {(slime.health != null ? slime.health.curHp : 0):0}/{slime.MaxHp:0} · Lv.{slime.lv} · 주사위 {slime.diceCoin}"
            + (hero != null ? $" · {hero.data.title} 에너지 {hero.Charges}/{hero.MaxCharges}" : "")
            + $"\n슬라임 피해 {DamageMeterSystem.SlimeTotalDamage:N0} · 미니언 피해 {DamageMeterSystem.TotalDamage:N0}";
    }

    #region UI (코드로 생성)
    void BuildUI()
    {
        var canvasGo = new GameObject("TestCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 900;
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080, 1920);
        scaler.matchWidthOrHeight = 0.5f;
        RectTransform root = (RectTransform)canvasGo.transform;

        // 열기 버튼 (왼쪽 가운데)
        Button toggle = NewButton(root, "TEST", new Color(0.85f, 0.2f, 0.2f, 0.85f), () => panel.SetActive(!panel.activeSelf), out _);
        RectTransform trt = (RectTransform)toggle.transform;
        trt.anchorMin = trt.anchorMax = new Vector2(0f, 0.62f);
        trt.pivot = new Vector2(0f, 0.5f);
        trt.anchoredPosition = new Vector2(8f, 0f);
        trt.sizeDelta = new Vector2(120f, 70f);

        // 패널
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

        // 탭 줄 + 닫기
        string[] tabNames = { "미니언 소환", "적 소환", "웨이브 전환", "적 체력", "용사", "코어", "기타" };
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

        pages.Add(Page(prt, BuildMinionPage));
        pages.Add(Page(prt, BuildEnemyPage));
        pages.Add(Page(prt, BuildWavePage));
        pages.Add(Page(prt, BuildHpPage));
        pages.Add(Page(prt, BuildHeroPage));
        pages.Add(Page(prt, BuildHeroCorePage));
        pages.Add(Page(prt, BuildEtcPage));

        infoText = Label(prt, "");
        infoText.fontSize = 26;
        infoText.GetComponent<LayoutElement>().preferredHeight = 80f;
        SelectTab(0);
        FillHpInputs();
    }

    void SelectTab(int idx)
    {
        curTab = idx;
        for (int i = 0; i < pages.Count; i++)
            pages[i].SetActive(i == idx);
        for (int i = 0; i < tabImages.Count; i++)
            tabImages[i].color = i == idx ? TAB_ON : TAB_OFF;
        if (idx == 3)
        {
            GameManager gm = GameManager.Instance;
            hpWave = (gm != null ? CurrentWaveIdx : 0) + 1;
            FillHpInputs(); // 탭을 열 때마다 지금 적용 중인 수치를 미리 채움 (패널 생성 땐 스테이지 데이터가 아직 없을 수 있음)
        }
        if (idx == 2)
            jumpWave = CurrentWaveIdx + 1;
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

    void BuildMinionPage(RectTransform p)
    {
        Title(p, "미니언 소환");
        Row(p, r => { Arrow(r, "◀", () => minionIdx--); minionText = Label(r, ""); Arrow(r, "▶", () => minionIdx++); });
        Row(p, r =>
        {
            Arrow(r, "◀", () => mergeLevel = Mathf.Max(0, mergeLevel - 1));
            mergeText = Label(r, "");
            Arrow(r, "▶", () => mergeLevel = Mathf.Min(MinionData.MAX_MERGE_LEVEL, mergeLevel + 1));
            Btn(r, "", () => evolve = !evolve, out evolveText);
        });
        Row(p, r => { Btn(r, "소환 (빈 칸)", SpawnMinion, out _); Btn(r, "필드 미니언 제거", GameTestUtil.ClearFieldMinions, out _); });
        // (2026-12-12) 슬롯 3장이 같은 연출 보기 (카드 다시 지급)
        Row(p, r => { Btn(r, "슬롯 3장 같음 (대박 → 모두 Lv.2)", () => MinionOfferSystem.Instance?.DealJackpotForTest(), out _); });
    }

    void BuildEnemyPage(RectTransform p)
    {
        Title(p, "적 소환");
        Row(p, r => { Arrow(r, "◀", () => enemyTypeIdx = (enemyTypeIdx + ENEMY_TYPES.Length - 1) % ENEMY_TYPES.Length); enemyTypeText = Label(r, ""); Arrow(r, "▶", () => enemyTypeIdx = (enemyTypeIdx + 1) % ENEMY_TYPES.Length); });
        Row(p, r => { Arrow(r, "◀", () => defenceIdx = defenceIdx <= -1 ? DEFENCE_TYPES.Length - 1 : defenceIdx - 1); defenceText = Label(r, ""); Arrow(r, "▶", () => defenceIdx = defenceIdx >= DEFENCE_TYPES.Length - 1 ? -1 : defenceIdx + 1); });
        Row(p, r => { Arrow(r, "◀", () => countIdx = Mathf.Max(0, countIdx - 1)); countText = Label(r, ""); Arrow(r, "▶", () => countIdx = Mathf.Min(COUNTS.Length - 1, countIdx + 1)); });
        Row(p, r =>
        {
            Btn(r, "적 소환", SpawnEnemies, out _);
            Btn(r, "적 모두 제거", () => EnemyFieldController.Instance?.ClearAllForTest(), out _);
            Btn(r, "", ToggleFreeze, out freezeText);
        });
        Row(p, r => { Btn(r, "그림 전부 보기 (종류·방어 타입)", SpawnSkinGallery, out _); });
        enemyInfoText = Label(p, "");
        enemyInfoText.fontSize = 26;
    }

    void BuildWavePage(RectTransform p)
    {
        Title(p, "웨이브 전환");
        waveInfoText = Label(p, "");
        waveInfoText.GetComponent<LayoutElement>().preferredHeight = 90f;
        Row(p, r => { Btn(r, "◀ 이전 웨이브", PrevWave, out _); Btn(r, "다음 웨이브 ▶", NextWave, out _); });
        Row(p, r => { Btn(r, "정지 (적 제거 → 다음 wave)", StopWave, out _); Btn(r, "웨이브 시작", StartWave, out _); });
        Row(p, r =>
        {
            Arrow(r, "◀", () => jumpWave = Mathf.Max(1, jumpWave - 1));
            jumpText = Label(r, "");
            Arrow(r, "▶", () => jumpWave = Mathf.Min(GameSetting.LAST_WAVE, jumpWave + 1));
            Btn(r, "이동 (배치 유지)", () => JumpTo(jumpWave - 1), out _);
        });
        Row(p, r => { Btn(r, "", ToggleNoEliteBoss, out noEliteText); });
        summaryText = Label(p, "");
        summaryText.fontSize = 24;
        summaryText.fontSizeMax = 24;
        summaryText.alignment = TextAlignmentOptions.TopLeft;
        summaryText.GetComponent<LayoutElement>().preferredHeight = 300f;
        TMP_Text help = Label(p, "이전/다음 웨이브 = 그 wave 브레이크타임(레벨업·카드 사용 전) 상태로 복구: 미니언·룬·막힌 칸·슬라임 레벨·용사·미니언 강화·주사위 코인. 카드는 새로 받음.\n다음 웨이브에 저장이 없으면 지금 배치 그대로 이동.");
        help.fontSize = 22;
        help.fontSizeMax = 22;
        help.GetComponent<LayoutElement>().preferredHeight = 90f;
    }

    void BuildHpPage(RectTransform p)
    {
        Title(p, "적 체력 (지금 판만 적용, 씬을 나가면 원래대로)");
        Row(p, r => { FieldName(r, "EnemyHp"); hpInput = Input(r, TMP_InputField.ContentType.DecimalNumber); });
        Row(p, r => { FieldName(r, "AddHpRatioPerWave"); addInput = Input(r, TMP_InputField.ContentType.DecimalNumber); });
        Row(p, r => { FieldName(r, "MultiHpPerWave"); mulInput = Input(r, TMP_InputField.ContentType.DecimalNumber); });
        Row(p, r => { FieldName(r, "CycleHpMuls"); cycleInput = Input(r, TMP_InputField.ContentType.Standard); });
        Row(p, r => { Btn(r, "적용", ApplyHp, out _); Btn(r, "원래대로", ResetHp, out _); });
        Row(p, r =>
        {
            Arrow(r, "◀", () => hpWave = Mathf.Max(1, hpWave - 1));
            hpWaveText = Label(r, "");
            Arrow(r, "▶", () => hpWave = Mathf.Min(GameSetting.LAST_WAVE, hpWave + 1));
            Btn(r, "-10", () => hpWave = Mathf.Max(1, hpWave - 10), out _);
            Btn(r, "+10", () => hpWave = Mathf.Min(GameSetting.LAST_WAVE, hpWave + 10), out _);
        });
        hpInfoText = Label(p, "");
        hpInfoText.fontSize = 26;
        hpInfoText.alignment = TextAlignmentOptions.TopLeft;
        hpInfoText.GetComponent<LayoutElement>().preferredHeight = 200f;
    }

    void BuildHeroPage(RectTransform p)
    {
        Title(p, "용사");
        Row(p, r => { Arrow(r, "◀", () => heroIdx--); heroText = Label(r, ""); Arrow(r, "▶", () => heroIdx++); });
        Row(p, r =>
        {
            Arrow(r, "◀", () => heroLevel = Mathf.Max(1, heroLevel - 1));
            levelText = Label(r, "");
            Arrow(r, "▶", () => heroLevel = Mathf.Min(GameSetting.SLIME_MAX_LEVEL, heroLevel + 1));
            Btn(r, "", () => enhance = !enhance, out enhanceText);
        });
        Row(p, r => { Btn(r, "용사 장착", EquipHero, out _); Btn(r, "에너지 채우기", () => CurrentHero?.FillChargesForTest(), out _); });
        Row(p, r =>
        {
            for (int i = 0; i < HeroSlimeAbility.SKILL_COUNT; i++)
            {
                int idx = i;
                Btn(r, "", () => UseSkill(idx), out skillTexts[i]);
            }
        });
    }

    // (2026-12-20 사용자) 속성(각인) 테스트
    void BuildHeroCorePage(RectTransform p)
    {
        Title(p, "슬라임 코어 (각인)");
        Row(p, r => { Arrow(r, "◀", () => { engraveElemIdx--; engraveBranchIdx = 0; }); engraveElemText = Label(r, ""); Arrow(r, "▶", () => { engraveElemIdx++; engraveBranchIdx = 0; }); });
        Row(p, r => { Arrow(r, "◀", () => engraveBranchIdx--); engraveBranchText = Label(r, ""); Arrow(r, "▶", () => engraveBranchIdx++); });
        Row(p, r => { Arrow(r, "◀", () => engraveStage = Mathf.Max(1, engraveStage - 1)); engraveStageText = Label(r, ""); Arrow(r, "▶", () => engraveStage = Mathf.Min(ItemManager.SUPPLY_WAVES.Length, engraveStage + 1)); });
        Row(p, r => { Btn(r, "장착 (1단계부터 바로)", EquipHeroCores, out _); Btn(r, "코어 모두 빼기", () => ToastCanvas.Toast(GameTestUtil.EquipHeroCoresForTest("", "", 0)), out _); });
        Row(p, r => { Btn(r, "보급 받기 (다음 단계 창)", GiveHeroCoreSupply, out _); });
        Row(p, r => { Btn(r, "에너지 채우기", () => CurrentHero?.FillChargesForTest(), out _); Btn(r, "용사가 될거야! (4단계)", () => UseSkill(2), out _); });
        engraveInfoText = Label(p, "");
        engraveInfoText.fontSize = 24;
        engraveInfoText.fontSizeMax = 24;
        engraveInfoText.alignment = TextAlignmentOptions.TopLeft;
        engraveInfoText.GetComponent<LayoutElement>().preferredHeight = 220f;
    }

    string HeroCoreElement
    {
        get
        {
            List<string> els = GameTestUtil.HeroCoreElements();
            if (els.Count == 0)
                return "";
            engraveElemIdx = (engraveElemIdx % els.Count + els.Count) % els.Count;
            return els[engraveElemIdx];
        }
    }

    HeroCoreData HeroCoreBranch
    {
        get
        {
            List<HeroCoreData> bs = GameTestUtil.HeroCoreBranches(HeroCoreElement);
            if (bs.Count == 0)
                return null;
            engraveBranchIdx = (engraveBranchIdx % bs.Count + bs.Count) % bs.Count;
            return bs[engraveBranchIdx];
        }
    }

    void EquipHeroCores()
    {
        if (CurrentHero == null)
            ToastCanvas.Toast("용사가 없음 (용사 탭에서 장착하면 형태 확인 가능)");
        string msg = GameTestUtil.EquipHeroCoresForTest(HeroCoreElement, HeroCoreBranch?.Branch ?? "", engraveStage);
        engraveLastMsg = msg;
        ToastCanvas.Toast(msg.Split('\n')[0]);
    }
    string engraveLastMsg = "";

    // 실제 흐름: 다음 단계 wave로 보급 1개 → 보급품 창 (싱글 = 브레이크타임에만 열림)
    void GiveHeroCoreSupply()
    {
        Slime slime = Slime.Instance;
        if (slime == null || slime.itemSupply == null)
            return;
        int next = ElementHeroCores.Current.NextStage;
        int[] waves = ItemManager.SUPPLY_WAVES;
        if (next > waves.Length)
        {
            ToastCanvas.Toast($"{waves.Length}단계까지 다 받음");
            return;
        }
        slime.itemSupply.AddSupply(waves[next - 1]);
        if (!ItemSupplySystem.CanOpenWindow())
            ToastCanvas.Toast("보급 +1 (지금은 창을 못 엶 → 브레이크타임에 열림)");
        panel.SetActive(false);
        ItemSupplySystem.TryOpen();
    }

    void BuildEtcPage(RectTransform p)
    {
        Title(p, "기타");
        Row(p, r =>
        {
            Btn(r, "", ToggleSpeed, out speedText);
            Btn(r, "", () => invincible = !invincible, out invincibleText);
            Btn(r, "체력 회복", FullHeal, out _);
        });
        Row(p, r =>
        {
            Btn(r, "주사위 +10", () => Slime.Instance?.AddDiceCoin(10), out _);
            Btn(r, "경험치 +1", () => Slime.Instance?.AddExp(1), out _);
        });
        // (2026-12-05) 룬 선택 창 바로 열기 (엘리트·보스 보상과 같은 창, 보상 수는 안 바뀜) · 보상 상자 떨어뜨리기 (상자 크기 확인용)
        Row(p, r =>
        {
            Btn(r, "룬 선택 열기", OpenRuneSelect, out _);
            Btn(r, "보상 상자", () => { if (Slime.Instance != null) RuneRewardChest.Spawn(Slime.Instance.transform.position + Vector3.right * 1.5f); }, out _);
        });
        // (2026-12-08) 보스 경고 연출(BossWarningCanvas)만 바로 재생 (보스는 소환 안 함)
        Row(p, r =>
        {
            Btn(r, "보스 연출", () => PlayBossWarning(false), out _);
            Btn(r, "최종 보스 연출", () => PlayBossWarning(true), out _);
        });
        // (2026-12-09) 인게임 색 보정(InGamePostFx) 켜고 끄기 비교
        Row(p, r =>
        {
            Btn(r, "후처리 켜기/끄기", TogglePostFx, out _);
        });
        // (2026-12-13) 판을 끝내지 않고 바로 로비로 (결과 창 [홈]과 같은 이동)
        Row(p, r =>
        {
            Btn(r, "로비로", GoLobby, out _);
        });
    }

    void GoLobby()
    {
        speed = 1;
        Time.timeScale = 1f;
        panel.SetActive(false);
        if (MultiGame.IsActive && MultiMatchManager.Exists) // 멀티 판 = 멀티 상태 정리 + 로비
        {
            MultiMatchManager.Instance.ExitMultiGame();
            return;
        }
        if (FadeCanvs.Instance != null)
            FadeCanvs.Instance.FadeOutIn(null, () => SceneManager.LoadScene("Lobby"));
        else
            SceneManager.LoadScene("Lobby");
    }

    static void TogglePostFx()
    {
        bool on = !InGamePostFx.IsEnabled;
        if (!InGamePostFx.SetEnabled(on))
        {
            ToastCanvas.Toast("InGamePostFx가 씬에 없음");
            return;
        }
        ToastCanvas.Toast(on ? "후처리 켬" : "후처리 끔");
    }

    static void PlayBossWarning(bool isLast)
    {
        var warn = UnityEngine.Object.FindFirstObjectByType<BossWarningCanvas>(FindObjectsInactive.Include);
        if (warn == null)
        {
            ToastCanvas.Toast("BossWarningCanvas가 씬에 없음");
            return;
        }
        warn.Play(isLast);
    }

    static void OpenRuneSelect()
    {
        if (SelectRuneCanvas.Instance == null || SelectRuneCanvas.Instance.IsRuneRewardOpen)
            return;
        List<RuneData> runes = RuneRewardSystem.PickChoices();
        if (runes.Count > 0)
            SelectRuneCanvas.Instance.OpenRuneReward(runes, null);
    }

    #endregion
}
