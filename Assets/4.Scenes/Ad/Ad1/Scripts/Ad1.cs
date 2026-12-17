// (2026-12-17) 광고 전용: 씬에 붙는 스크립트는 Editor 폴더에 둘 수 없어서(Unity가 막음) 파일 전체를 UNITY_EDITOR로 감쌈 → 빌드(플레이어)에는 코드가 없음
#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-17 사용자) 광고 영상 1 녹화용 감독. Ad1 씬(= InGame 씬 복사본 + AdCanvas)에서 Play하면 아래 순서로 자동 진행
//   ① 슬라임 혼자 적을 막음(약해서 힘듦) → 손가락이 하단 가운데 [레벨업] 버튼을 누름
//   ② 용사 선택 화면 → 기사 선택 → 기사로 변신 → 웨이브를 막음
//   ③ "강력한 적들이 몰려옵니다!" → 강한 wave → 슬롯머신이 올라와 스핀 → 미니언 2마리 칸에 배치 → 슬롯머신 내려감 → 수월하게 막음
//   ④ "강력한 적들이 몰려옵니다!" → 더 많은 적 → [레벨업] → 새 스킬(칼날 회오리) → 스킬로 방어
//   레벨업은 용사 선택·스킬 얻기 화면만 (실제 게임의 스탯 변화·미니언 강화 단계 없음)
//
// ★ 플레이어(빌드)에 영향 없음: 광고 스크립트는 파일 전체가 UNITY_EDITOR(빌드 땐 코드 없음), 메뉴 빌더는 Scripts/Editor(Assembly-CSharp-Editor)
//   게임 코드는 고치지 않고 공개 함수만 부름. Ad1 씬은 빌드 설정에 넣지 말 것
//   녹화 중 실제 데이터 보호: 이어하기 저장 파일은 Play 시작 때 백업 → 끝나면 되돌림, 플레이 기록(PlayRecorder)은 남기지 않음, 튜토리얼 끔
public class Ad1 : MonoBehaviour
{
    [System.Serializable]
    public class MinionPick
    {
        public string minionKey = "Flame";
        [Tooltip("합성 레벨 (0 = Lv.1)")] public int level;
        [Tooltip("놓을 칸 index (왼쪽 위 = 0,0 / 오른쪽 x+ / 아래 y+)")] public Vector2Int tile = new Vector2Int(1, 1);
    }

    // (2026-12-17 사용자) 구간별 적: wave 번호(적 종류·그림·기본 체력·엘리트 여부) + 수·간격·체력 배율·이동속도 배율
    //   원래 wave의 소환은 첫 마리 뒤 멈추고 감독이 count마리까지 소환. 배율은 그 구간에 나온 모든 적(엘리트 포함)에 적용
    [System.Serializable]
    public class PhaseEnemy
    {
        [Tooltip("waveIdx (0 = wave 1). 적 종류·그림·기본 체력이 이 wave 기준, wave 5·10…이면 엘리트도 1기")] public int waveIdx;
        [Tooltip("일반 적 수")] [Min(1)] public int count = 10;
        [Tooltip("소환 간격 (게임 시간, 초)")] [Min(0.05f)] public float spawnInterval = 0.8f;
        [Tooltip("체력 배율 (1 = 이 wave 원래 체력)")] [Min(0.01f)] public float hpMul = 1f;
        [Tooltip("이동속도 배율 (1 = 원래 속도)")] [Min(0.01f)] public float speedMul = 1f;
    }

    [Header("UI (Ad1 씬 AdCanvas, 메뉴 Tools/Ad/Ad1/2. Add Ad UI To Ad1 Scene)")]
    public AdFinger finger;
    public Button levelUpButton;
    public AdBanner banner;
    public AdHeroSelectPanel heroSelectPanel;
    public AdSkillPanel skillPanel;
    public AdSlotMachine slotMachine;

    [Header("공통")]
    [Tooltip("켜면 손가락이 나온 뒤 자동으로 누름 / 끄면 직접 눌러야 다음으로")]
    public bool autoPlay = true;
    [Tooltip("손가락이 한 번 누르는 모양을 보여 준 뒤 실제로 누르기까지 (실제 시간)")]
    public float autoTapDelay = 0.6f;
    [Tooltip("숨길 게임 UI 캔버스 이름 (Canvas만 끔 = 동작은 그대로). 하단 카드 창·전리품·룬 선택 등")]
    public string[] hideCanvasNames = { "BottomGameCanvas", "LootCanvas", "SelectRuneCanvas", "LevelUpCanvas" };
    [Tooltip("숨길 게임 UI 오브젝트 (씬 맨 위부터 경로). 투명 + 터치 막음 = 게임 코드가 다시 켜도 안 보임. 웨이브·배속·미션·피해량")]
    public string[] hideObjectPaths =
    {
        "====Canvas/GameCanvas/Panel/WaveText",
        "====Canvas/GameCanvas/Panel/WaveTimerPanel",
        "====Canvas/GameCanvas/Panel/WaveEnemyInfoPanel",
        "====Canvas/GameCanvas/Panel/SpeedUpButton",
        "====Canvas/GameCanvas/Panel/MissionButton",
        "====Canvas/GameCanvas/Panel/MissionPanel",
        "====Canvas/GameCanvas/Panel/DamageMeterSystemButton",
        "====Canvas/GameCanvas/Panel/DamageMeterSystemContainer",
    };
    [Tooltip("녹화 중 슬라임이 쓰러지지 않게 체력을 최대 체력의 이 비율 밑으로 안 내려가게 함 (0 = 끔)")]
    [Range(0f, 1f)] public float minSlimeHpRatio = 0.2f;
    [Tooltip("슬라임 시작 칸 (-1,-1 = 게임이 정한 랜덤 칸 그대로)")]
    public Vector2Int slimeTile = new Vector2Int(-1, -1);
    [Tooltip("게임이 시작(첫 브레이크타임)된 뒤 첫 wave까지 (실제 시간)")]
    public float startDelay = 0.8f;
    [Tooltip("wave를 막은 뒤 다음 안내까지 (실제 시간)")]
    public float afterWaveDelay = 1.0f;
    public float bannerHold = 1.6f;
    [Tooltip("안내 글씨 (씬 Banner 글씨가 아니라 여기 값을 씀)")]
    public string strongEnemyText = "강력한 적들이 몰려옵니다!";
    [Tooltip("용사 선택·새 스킬·슬롯머신이 떠 있는 동안 게임 시간을 멈춤")]
    public bool pauseDuringUI = true;

    [Header("① 슬라임 혼자 → 레벨업 버튼")]
    public PhaseEnemy enemies1 = new PhaseEnemy { waveIdx = 0, count = 10, spawnInterval = 0.8f };
    [Tooltip("wave 시작 뒤 레벨업 버튼이 나오기까지 (게임 시간)")] public float levelUp1Delay = 6f;

    [Header("② 용사 선택")]
    [Tooltip("선택 화면에 보일 용사 (HeroData key)")] public string[] heroKeys = { "Knight", "Ranger", "Necromancer" };
    [Tooltip("손가락이 고를 용사")] public string pickHeroKey = "Knight";

    [Header("③ 강한 적 + 슬롯머신")]
    public PhaseEnemy enemies2 = new PhaseEnemy { waveIdx = 4, count = 15, spawnInterval = 0.6f, hpMul = 1.5f };
    [Tooltip("wave 시작 뒤 슬롯머신이 올라오기까지 (게임 시간, 0 = 시작하자마자)")] public float slotDelay = 1.5f;
    [Tooltip("릴이 도는 시간 (첫 릴이 멈추기 전까지, 실제 시간)")] public float slotSpinHold = 1.0f;
    public MinionPick[] slotPicks =
    {
        new MinionPick { minionKey = "Flame", tile = new Vector2Int(1, 1) },
        new MinionPick { minionKey = "Ice", tile = new Vector2Int(3, 1) },
    };

    [Header("④ 더 많은 적 + 스킬")]
    public PhaseEnemy enemies3 = new PhaseEnemy { waveIdx = 8, count = 30, spawnInterval = 0.35f, hpMul = 1.5f };
    [Tooltip("wave 시작 뒤 레벨업 버튼이 나오기까지 (게임 시간)")] public float levelUp2Delay = 3f;
    [Tooltip("얻을 스킬 번호 (기사 0 = 심판의 대검, 1 = 칼날 회오리). 앞 번호 스킬도 같이 해방됨")] public int skillIndex = 1;
    [Tooltip("스킬을 얻은 뒤 자동으로 계속 씀 (끝나면 다시)")] public bool autoCastSkill = true;
    [Tooltip("스킬 에너지를 계속 채움")] public bool infiniteSkillEnergy = true;

    [Header("⑤ 끝")]
    [Tooltip("마지막 wave를 막은 뒤 게임 시간을 멈춤 (녹화 끝 화면)")] public bool pauseAtEnd = false;

    GameManager Gm => GameManager.Instance;
    Slime SlimeObj => Slime.Instance;
    HeroSlimeAbility Hero => SlimeObj != null ? SlimeObj.abilityInventory.Get<HeroSlimeAbility>() : null;

    bool levelUpClicked;
    float prevTimeScale = 1f;
    bool paused;
    readonly List<Canvas> hiddenCanvases = new List<Canvas>();
    readonly List<CanvasGroup> hiddenGroups = new List<CanvasGroup>();
    Tween levelUpPulse;

    #region 실제 데이터 보호 (이어하기 저장·플레이 기록·튜토리얼)
    byte[] resumeBackup;
    bool resumeBackupTaken;
    bool tutorialStateSet;
    bool tutorialStateValue;

    static string ResumeFilePath
    {
        get
        {
            var prop = typeof(SingleGameSave).GetProperty("FilePath", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
            return prop != null ? prop.GetValue(null) as string : Path.Combine(Application.persistentDataPath, "single_game_resume.json");
        }
    }

    void ProtectUserData()
    {
        // 튜토리얼 끔 (에디터 세션 값, 끝나면 원래대로)
        string key = TutorialManager.DISABLE_FOR_TEST_KEY;
        tutorialStateSet = UnityEditor.SessionState.GetBool(key, false) == UnityEditor.SessionState.GetBool(key, true);
        tutorialStateValue = UnityEditor.SessionState.GetBool(key, false);
        UnityEditor.SessionState.SetBool(key, true);
        // 이어하기 저장 백업
        string path = ResumeFilePath;
        resumeBackupTaken = true;
        resumeBackup = File.Exists(path) ? File.ReadAllBytes(path) : null;
    }

    void RestoreUserData()
    {
        string key = TutorialManager.DISABLE_FOR_TEST_KEY;
        if (tutorialStateSet)
            UnityEditor.SessionState.SetBool(key, tutorialStateValue);
        else
            UnityEditor.SessionState.EraseBool(key);
        if (resumeBackupTaken)
        {
            resumeBackupTaken = false;
            string path = ResumeFilePath;
            try
            {
                if (resumeBackup != null)
                    File.WriteAllBytes(path, resumeBackup);
                else if (File.Exists(path))
                    File.Delete(path);
            }
            catch (System.Exception e) { Debug.LogWarning($"[Ad1] 이어하기 저장 복구 실패: {e.Message}"); }
        }
        ClearPlayRecord();
    }

    static void ClearPlayRecord()
    {
        PlayRecorder.End();
        SaveManager.SaveData(PlayRecorder.CURRENT_FILE, new PlayRecord { id = null }); // 광고 판 기록은 남기지 않음
    }
    #endregion

    void Awake()
    {
        ProtectUserData();
        if (levelUpButton != null)
        {
            levelUpButton.onClick.AddListener(() => levelUpClicked = true);
            levelUpButton.gameObject.SetActive(false);
        }
    }

    void Start() => StartCoroutine(Run());

    void OnDestroy()
    {
        if (paused)
            Time.timeScale = prevTimeScale;
        RestoreUserData();
        foreach (EnemyData clone in speedClones.Keys)
            if (clone != null)
                Destroy(clone);
    }

    void OnApplicationQuit() => RestoreUserData();

    void LateUpdate()
    {
        KeepSlimeAlive();
        ApplyPhaseToEnemies();
        foreach (Canvas c in hiddenCanvases)
            if (c != null && c.enabled)
                c.enabled = false;
        foreach (CanvasGroup g in hiddenGroups)
            if (g != null && (g.alpha > 0f || g.blocksRaycasts))
                HideGroup(g);
    }

    void KeepSlimeAlive()
    {
        Slime s = SlimeObj;
        if (minSlimeHpRatio <= 0f || s == null || s.health == null || Gm == null || !Gm.isPlaying)
            return;
        float min = s.health.MaxHp * minSlimeHpRatio;
        if (s.health.curHp < min)
        {
            s.health.curHp = min;
            GameEventBus.Publish(new SlimeHpChangedEvent(s.health.curHp, s.health.MaxHp));
        }
    }

    // ====================================================================
    IEnumerator Run()
    {
        // 게임 시작(첫 브레이크타임)까지
        while (Gm == null || !Gm.IsGameStarted || !Gm.isBreakTime || SlimeObj == null)
            yield return null;
        ClearPlayRecord();
        SingleGameSave.End(); // 이후 브레이크타임마다 저장하지 않음 (첫 저장은 OnDestroy에서 되돌림)
        HideGameCanvases();
        PlaceSlime();
        if (!CheckUI())
            yield break;
        yield return new WaitForSecondsRealtime(startDelay);

        // ① 슬라임 혼자
        StartWave(enemies1);
        yield return new WaitForSeconds(levelUp1Delay);
        yield return WaitLevelUpButton();
        LevelUpSlime();

        // ② 용사 선택
        yield return PickHero();
        yield return WaitWaveCleared();
        yield return new WaitForSecondsRealtime(afterWaveDelay);

        // ③ 강한 적 + 슬롯머신
        yield return banner.Show(strongEnemyText, bannerHold, SFXType.EliteAppear);
        StartWave(enemies2);
        if (slotDelay > 0f)
            yield return new WaitForSeconds(slotDelay);
        yield return RunSlotMachine();
        yield return WaitWaveCleared();
        yield return new WaitForSecondsRealtime(afterWaveDelay);

        // ④ 더 많은 적 + 스킬
        yield return banner.Show(strongEnemyText, bannerHold, SFXType.EliteAppear);
        StartWave(enemies3);
        yield return new WaitForSeconds(levelUp2Delay);
        yield return WaitLevelUpButton();
        LevelUpSlime();
        yield return GetSkill();
        Coroutine cast = autoCastSkill ? StartCoroutine(AutoCast()) : null;
        yield return WaitWaveCleared();
        if (cast != null)
            StopCoroutine(cast);

        Debug.Log("[Ad1] 광고 진행 끝");
        if (pauseAtEnd)
            Pause(true, true);
    }

    bool CheckUI()
    {
        var missing = new List<string>();
        if (finger == null) missing.Add(nameof(finger));
        if (levelUpButton == null) missing.Add(nameof(levelUpButton));
        if (banner == null) missing.Add(nameof(banner));
        if (heroSelectPanel == null) missing.Add(nameof(heroSelectPanel));
        if (skillPanel == null) missing.Add(nameof(skillPanel));
        if (slotMachine == null) missing.Add(nameof(slotMachine));
        if (missing.Count == 0)
            return true;
        Debug.LogWarning($"[Ad1] UI 연결 안 됨: {string.Join(", ", missing)} → 메뉴 Tools/Ad/Ad1/2. Add Ad UI To Ad1 Scene");
        return false;
    }

    void HideGameCanvases()
    {
        hiddenCanvases.Clear();
        if (hideCanvasNames != null && hideCanvasNames.Length > 0)
            foreach (Canvas c in FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (System.Array.IndexOf(hideCanvasNames, c.gameObject.name) >= 0)
                    hiddenCanvases.Add(c);

        hiddenGroups.Clear();
        foreach (string path in hideObjectPaths ?? new string[0])
        {
            Transform t = FindByPath(path);
            if (t == null)
            {
                Debug.LogWarning($"[Ad1] 숨길 오브젝트 없음: {path}");
                continue;
            }
            CanvasGroup g = t.GetComponent<CanvasGroup>();
            if (g == null) // (Unity 오브젝트는 ?? 로 비교하면 안 됨)
                g = t.gameObject.AddComponent<CanvasGroup>();
            HideGroup(g);
            hiddenGroups.Add(g);
        }
    }

    static void HideGroup(CanvasGroup g)
    {
        g.alpha = 0f;
        g.interactable = false;
        g.blocksRaycasts = false;
    }

    // "루트/자식/…" (불러온 모든 씬에서, 꺼진 오브젝트 포함)
    static Transform FindByPath(string path)
    {
        if (string.IsNullOrEmpty(path))
            return null;
        int slash = path.IndexOf('/');
        string rootName = slash < 0 ? path : path.Substring(0, slash);
        for (int i = 0; i < UnityEngine.SceneManagement.SceneManager.sceneCount; i++)
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetSceneAt(i);
            if (!scene.isLoaded)
                continue;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name != rootName)
                    continue;
                Transform found = slash < 0 ? root.transform : root.transform.Find(path.Substring(slash + 1));
                if (found != null)
                    return found;
            }
        }
        return null;
    }

    void PlaceSlime()
    {
        if (slimeTile.x < 0 || slimeTile.y < 0 || TileManager.Instance == null)
            return;
        Tile target = TileManager.Instance.GetTile(slimeTile);
        if (target == null)
        {
            Debug.LogWarning($"[Ad1] 슬라임 칸 {slimeTile} 없음 → 그대로");
            return;
        }
        if (target.tileObject == (ITileObject)SlimeObj)
            return;
        if (!target.IsEmpty)
        {
            Debug.LogWarning($"[Ad1] 슬라임 칸 {slimeTile}이 비어 있지 않음 → 그대로");
            return;
        }
        TileManager.Instance.RemoveTileObject(SlimeObj);
        target.SetTileObject(SlimeObj);
        SlimeObj.EndDrag(target);
    }

    #region 구간별 적 (수·체력·이동속도)
    PhaseEnemy curPhase;
    Coroutine spawnRoutine;
    readonly Dictionary<Enemy, int> adjustedSpawnIds = new Dictionary<Enemy, int>();
    readonly Dictionary<EnemyData, EnemyData> speedClones = new Dictionary<EnemyData, EnemyData>(); // 복사본 → 원본 (EnemyData는 공용 에셋이라 직접 안 바꿈)

    void StartWave(PhaseEnemy phase)
    {
        if (!Gm.isBreakTime)
        {
            Debug.LogWarning($"[Ad1] 브레이크타임이 아님 → wave {phase.waveIdx + 1} 시작 못 함");
            return;
        }
        curPhase = phase;
        Gm.breakTimeNextWaveIdx = Mathf.Clamp(phase.waveIdx, 0, GameSetting.LAST_WAVE - 1);
        Gm.EndBreakTime(); // wave 시작 소리·이벤트·엘리트는 게임 그대로 (원래 소환은 첫 마리가 바로 나옴)
        Wave wave = Gm.CurrentWave;
        if (!(wave is BattleWave battle))
        {
            Debug.LogWarning($"[Ad1] wave {phase.waveIdx + 1}은 일반·엘리트 wave가 아님 → 적 수 설정 안 됨 (보스 wave)");
            return;
        }
        // 원래 소환 멈춤 (BattleWave.cts) → 감독이 나머지 소환
        var ctsField = typeof(BattleWave).GetField("cts", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        if (ctsField?.GetValue(battle) is System.Threading.CancellationTokenSource cts)
            cts.Cancel();
        else
            Debug.LogWarning("[Ad1] 원래 wave 소환을 멈추지 못함 (BattleWave.cts) → 적이 더 나올 수 있음");
        if (spawnRoutine != null)
            StopCoroutine(spawnRoutine);
        spawnRoutine = StartCoroutine(SpawnPhase(phase, battle));
    }

    IEnumerator SpawnPhase(PhaseEnemy phase, BattleWave wave)
    {
        // 원래 소환이 이미 1마리를 냈음 → count - 1마리 더
        for (int i = 1; i < phase.count; i++)
        {
            yield return new WaitForSeconds(phase.spawnInterval);
            if (wave == null || wave.isEnd)
                yield break;
            Enemy e = BattleWave.SpawnEnemy(EnemyType.Normal, wave.waveIdx, wave.waveDefenceType);
            ApplyPhase(e);
        }
        if (wave != null)
            wave.isSpawnEnd = true; // 다 잡으면 게임이 wave 클리어 → 브레이크타임
        spawnRoutine = null;
    }

    void ApplyPhaseToEnemies()
    {
        if (curPhase == null || EnemyFieldController.Instance == null)
            return;
        foreach (Enemy e in HeroSlimeAbility.AliveEnemies())
            ApplyPhase(e);
    }

    // 새로 나온 적(풀 재사용 포함, SpawnId로 구분)에 한 번만
    void ApplyPhase(Enemy e)
    {
        if (e == null || curPhase == null)
            return;
        if (adjustedSpawnIds.TryGetValue(e, out int id) && id == e.SpawnId)
            return;
        adjustedSpawnIds[e] = e.SpawnId;
        // 이동속도: 원본 EnemyData를 복사해 끼움 (배율 1이면 원본으로 되돌림)
        EnemyData original = e.enemyData != null && speedClones.TryGetValue(e.enemyData, out EnemyData o) ? o : e.enemyData;
        if (original != null)
        {
            if (Mathf.Approximately(curPhase.speedMul, 1f))
                e.enemyData = original;
            else
            {
                EnemyData clone = Instantiate(original);
                clone.name = original.name + "_Ad";
                clone.moveSpeed = original.moveSpeed * curPhase.speedMul;
                speedClones[clone] = original;
                e.enemyData = clone;
            }
        }
        // 체력: 이 wave 원래 체력 × 배율
        if (!Mathf.Approximately(curPhase.hpMul, 1f))
        {
            float ratio = e.maxHp > 0f ? e.curHp / e.maxHp : 1f;
            e.maxHp *= curPhase.hpMul;
            e.curHp = e.maxHp * ratio;
        }
    }
    #endregion

    IEnumerator WaitWaveCleared()
    {
        while (!Gm.isBreakTime && Gm.isPlaying)
            yield return null;
    }

    void Pause(bool on, bool force = false)
    {
        if (on && !pauseDuringUI && !force)
            return;
        if (on == paused)
            return;
        paused = on;
        if (on)
        {
            prevTimeScale = Time.timeScale;
            Time.timeScale = 0f;
        }
        else
            Time.timeScale = prevTimeScale;
    }

    // 손가락이 누르는 모양을 보여 주고 (자동이면) 누름. target 버튼/카드가 눌릴 때까지
    IEnumerator TapWith(RectTransform target, System.Func<bool> done, System.Action autoTap)
    {
        finger.Tap(target);
        float autoAt = -1f;
        while (!done())
        {
            if (autoPlay && autoAt < 0f && finger.HasTappedOnce)
                autoAt = Time.realtimeSinceStartup + autoTapDelay;
            if (autoAt > 0f && Time.realtimeSinceStartup >= autoAt)
            {
                autoAt = float.MaxValue;
                autoTap();
            }
            yield return null;
        }
        finger.Hide();
    }

    // ---- 레벨업 버튼 ----
    IEnumerator WaitLevelUpButton()
    {
        levelUpClicked = false;
        RectTransform rt = (RectTransform)levelUpButton.transform;
        levelUpButton.gameObject.SetActive(true);
        rt.DOKill();
        rt.localScale = Vector3.zero;
        rt.DOScale(1f, 0.3f).SetEase(Ease.OutBack).SetUpdate(true).OnComplete(() =>
            levelUpPulse = rt.DOScale(1.08f, 0.45f).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo).SetUpdate(true));
        SoundManager.Play(SFXType.PopupOpen);
        yield return new WaitForSecondsRealtime(0.3f);
        yield return TapWith(rt, () => levelUpClicked, () => levelUpButton.onClick.Invoke());
        levelUpPulse?.Kill();
        rt.DOKill();
        rt.localScale = Vector3.one;
        rt.DOPunchScale(Vector3.one * -0.15f, 0.2f, 4).SetUpdate(true);
        yield return new WaitForSecondsRealtime(0.2f);
        levelUpButton.gameObject.SetActive(false);
    }

    void LevelUpSlime()
    {
        Slime s = SlimeObj;
        if (!s.IsMaxLv)
            s.lv++;
        GameEventBus.Publish(new ExpChangedEvent(s.exp, s.MaxExp, s.lv));
        Hero?.RefreshHeroLevel();
        SoundManager.Play(SFXType.SlimeLevelUp);
        if (EffectManager.Instance != null)
            EffectManager.Instance.Play(EffectType.PowerUp, s.transform.position);
    }

    // ---- 용사 선택 ----
    IEnumerator PickHero()
    {
        SlimeGrowthSetting setting = SlimeGrowthSetting.Instance;
        List<AbilityData> heroes = new List<AbilityData>();
        foreach (string key in heroKeys)
        {
            AbilityData d = FindHero(setting, key);
            if (d != null)
                heroes.Add(d);
            else
                Debug.LogWarning($"[Ad1] 용사 '{key}' 없음 (SlimeGrowthSetting.heroAbilities)");
        }
        AbilityData pick = FindHero(setting, pickHeroKey) ?? heroes.FirstOrDefault();
        if (pick == null)
            yield break;
        if (!heroes.Contains(pick))
            heroes.Add(pick);

        Pause(true);
        AbilityData chosen = null;
        heroSelectPanel.Open(heroes, d => chosen = d);
        yield return new WaitForSecondsRealtime(0.6f); // 카드가 다 튀어나올 때까지
        AdHeroCard card = heroSelectPanel.FindCard(pick);
        yield return TapWith(card != null ? card.Rect : null, () => chosen != null, () => heroSelectPanel.Pick(pick));
        Pause(false);
        EquipHero(chosen);
    }

    static AbilityData FindHero(SlimeGrowthSetting setting, string key)
    {
        if (setting == null || setting.heroAbilities == null || string.IsNullOrEmpty(key))
            return null;
        return setting.heroAbilities.FirstOrDefault(d => d != null && (d.key == key
            || (d.prefab is HeroSlimeAbility h && h.HeroDataKey == key)));
    }

    void EquipHero(AbilityData data)
    {
        Slime s = SlimeObj;
        s.abilityInventory.Add(data);
        HeroSlimeAbility hero = Hero;
        if (hero == null)
            return;
        hero.RefreshHeroLevel();
        // 실제 게임의 변신 연출과 같은 반짝임 + 소리 (HeroSlimeAbility.DoReveal)
        SoundManager.Play(SFXType.HeroTransform);
        if (EffectManager.Instance != null && EffectManager.Instance.GetEffect(EffectType.HeroCast) is FxEffect fx)
        {
            fx.SetColor(hero.energyColor);
            fx.PlayFollow(s.bodyCenterTr != null ? s.bodyCenterTr : s.transform, 1.2f);
        }
    }

    // ---- 슬롯머신 → 미니언 배치 ----
    IEnumerator RunSlotMachine()
    {
        MinionManager mm = MinionManager.Instance;
        Sprite[] pool = mm != null ? mm.minionDataDic.Values.Where(d => d != null && d.thum != null).Select(d => d.thum).ToArray() : new Sprite[0];
        MinionPick[] picks = (slotPicks ?? new MinionPick[0]).Where(p => p != null && mm != null && mm.minionDataDic.ContainsKey(p.minionKey)).ToArray();
        foreach (MinionPick p in slotPicks ?? new MinionPick[0])
            if (p != null && !picks.Contains(p))
                Debug.LogWarning($"[Ad1] 미니언 '{p.minionKey}' 없음 (MinionData)");
        Sprite[] results = picks.Select(p => mm.minionDataDic[p.minionKey].thum).ToArray();

        Pause(true);
        yield return slotMachine.Show(pool);
        if (slotMachine.SpinRect != null)
            yield return TapWith(slotMachine.SpinRect, () => slotMachine.SpinPressed, slotMachine.PressSpin);
        else
            slotMachine.PressSpin();
        yield return slotMachine.Spin(results, slotSpinHold);
        yield return new WaitForSecondsRealtime(0.3f);

        // 결과 그림이 칸으로 날아가 내려앉으면 미니언 등장
        for (int i = 0; i < picks.Length; i++)
        {
            Tile tile = TileManager.Instance != null ? TileManager.Instance.GetTile(picks[i].tile) : null;
            if (tile == null || !tile.IsEmpty)
            {
                Debug.LogWarning($"[Ad1] 미니언 칸 {picks[i].tile}이 없거나 비어 있지 않음");
                continue;
            }
            yield return slotMachine.FlyToWorld(i, tile.transform.position);
            Minion minion = SlimeObj.AddMinion(picks[i].minionKey, picks[i].level);
            tile.SetTileObject(minion);
            minion.PlayMergeHop();
            SoundManager.Play(SFXType.MinionAppear);
            if (EffectManager.Instance != null)
                EffectManager.Instance.Play(EffectType.Merge, tile.transform.position);
        }
        yield return new WaitForSecondsRealtime(0.4f);
        yield return slotMachine.Hide();
        Pause(false);
    }

    // ---- 새 스킬 ----
    IEnumerator GetSkill()
    {
        HeroSlimeAbility hero = Hero;
        if (hero == null)
        {
            Debug.LogWarning("[Ad1] 용사가 없어 스킬을 못 얻음");
            yield break;
        }
        int idx = Mathf.Clamp(skillIndex, 0, HeroSlimeAbility.SKILL_COUNT - 1);
        Pause(true);
        bool confirmed = false;
        skillPanel.Open(hero, idx, () => confirmed = true);
        yield return new WaitForSecondsRealtime(0.5f);
        yield return TapWith(skillPanel.ConfirmRect, () => confirmed, skillPanel.Confirm);
        Pause(false);
        int guard = 0;
        while (!hero.IsSkillUnlocked(idx) && guard++ < HeroSlimeAbility.SKILL_COUNT)
            hero.UnlockNextSkill();
    }

    IEnumerator AutoCast()
    {
        int idx = Mathf.Clamp(skillIndex, 0, HeroSlimeAbility.SKILL_COUNT - 1);
        var wait = new WaitForSeconds(0.25f);
        while (true)
        {
            HeroSlimeAbility hero = Hero;
            if (hero != null && !hero.IsSkillRunning(idx))
            {
                if (infiniteSkillEnergy)
                    hero.FillChargesForTest();
                hero.TryUseSkill(idx);
            }
            yield return wait;
        }
    }
}
#endif
