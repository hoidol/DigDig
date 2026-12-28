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
//   게임 코드는 공개 함수만 부름 (예외: 피해 숫자 모양 = AllyUnitDamageData.adTextStyle, UNITY_EDITOR 전용). Ad1 씬은 빌드 설정에 넣지 말 것
//   녹화 중 실제 데이터 보호: 이어하기 저장 파일은 Play 시작 때 백업 → 끝나면 되돌림, 플레이 기록(PlayRecorder)은 남기지 않음, 튜토리얼 끔
public class Ad1 : MonoBehaviour
{
    [System.Serializable]
    public class MinionPick
    {
        public string minionKey = "Flame";
        [Tooltip("합성 레벨 (0 = Lv.1, 2 = Lv.3)")] public int level;
        [Tooltip("놓을 칸 index (왼쪽 위 = 0,0 / 오른쪽 x+ / 아래 y+). -1,-1 = 릴에만 보이고 놓지 않음")] public Vector2Int tile = new Vector2Int(1, 1);
        [Tooltip("공격력 (0 = 게임 값 그대로)")] [Min(0f)] public float attackPower;
        [Tooltip("공격속도 배율 (1 = 그대로). 오빗은 회전 속도도 이 배율")] [Min(0.01f)] public float attackSpeedMul = 1f;
        [Tooltip("오빗 회전체 수 (0 = 게임 값 그대로)")] [Min(0)] public int orbitCount;
        [Tooltip("한 번 공격에 동시에 노리는 적 수 (서로 다른 적, 0·1 = 게임 값 그대로). 예티 3 = 세 마리에게 동시에 냉기")] [Min(0)] public int targetCount;
    }

    // (2026-12-17 사용자) 구간: 적은 처음부터 끝까지 끊기지 않고 계속 나옴 (wave는 처음 하나만 시작하고 끝내지 않음 = 브레이크타임 없음)
    //   구간이 바뀌는 시점 = 아래 진행 시간표(영상 시간). 바뀌는 순간부터 그 구간 설정(체력 기준 wave·간격·체력·속도·종류)으로 소환
    //   체력·속도는 그 구간에 나온 모든 적(엘리트 포함)에 적용. Play 중에 인스펙터 값을 바꿔도 다음 소환부터 바로 적용
    [System.Serializable]
    public class PhaseEnemy
    {
        [Tooltip("적 기본 체력 기준 wave (0 = wave 1)")] public int waveIdx;
        [Tooltip("소환 간격 (게임 시간, 초)")] [Min(0.05f)] public float spawnInterval = 0.8f;
        [Tooltip("일반 적 체력 (0 = 이 wave 원래 체력 × hpMul). 엘리트는 hpMul만")] [Min(0f)] public float hp;
        [Tooltip("체력 배율 (1 = 이 wave 원래 체력). hp가 0일 때만")] [Min(0.01f)] public float hpMul = 1f;
        [Tooltip("구간 안에서 1초마다 체력 배율이 늘어나는 양 (0.02 = 10초 뒤 +20%, 0 = 안 늘어남)")] [Min(0f)] public float hpGrowPerSec;
        [Tooltip("이동속도 배율 (1 = 원래 속도). 아래 '강해지면 빨라짐'과 곱해짐")] [Min(0.01f)] public float speedMul = 1f;
        [Tooltip("켜면 용사가 된 뒤 이 구간 적은 체력 1 = 한 방에 쓰러짐 (이미 나와 있는 적 포함)")] public bool oneHitAfterHero;
        [Tooltip("적 종류(몸 그림) = 구간 시작 뒤 at초부터 skin (at 오름차순). Resources/Enemy 아래 프리팹 이름. 적은 그림이 든 폴더의 방어 타입으로 만듦")]
        public TimedSkin[] skins = { new TimedSkin { at = 0f, skin = "5_Wolf_Gray" } };
        [Header("슬라임·용사 (이 구간 동안)")]
        [Tooltip("슬라임(용사) 공격력 배율 (1 = 그대로). 용사 기본 공격·스킬 피해도 이 공격력 기준")] [Min(0.01f)] public float slimeAttackMul = 1f;
        [Tooltip("슬라임(용사) 공격속도 배율 (1 = 그대로)")] [Min(0.01f)] public float slimeAttackSpeedMul = 1f;
        [Header("엘리트 (감독이 따로 1기, wave 종류와 관계없이)")]
        public bool spawnElite;
        [Tooltip("엘리트 몸 그림 = Resources/Enemy 아래 프리팹 이름 (비우면 게임 그대로)")] public string eliteSkin;
        [Tooltip("구간 시작 뒤 엘리트가 나오기까지 (게임 시간, 초)")] [Min(0f)] public float eliteSpawnDelay = 2f;
        [Tooltip("엘리트 이동속도 배율 (스킬 전에 경로 끝에 닿지 않게 느리게)")] [Min(0.01f)] public float eliteSpeedMul = 1f;
        [Tooltip("켜면 용사가 스킬을 쓰기 전까지 안 죽음 → 스킬을 쓰면 체력 1 (다음 타격에 쓰러짐)")] public bool eliteDiesOnHeroSkill;
        [Tooltip("스킬을 쓴 뒤 이 시간 안에 안 쓰러지면(스킬 범위 밖 등) 바로 쓰러짐 (게임 시간, 초)")] [Min(0f)] public float eliteKillDelay = 1.2f;
    }

    // (2026-12-17 사용자) 타이밍에 따라 적 종류(몸 그림) 변경: 구간 시작 뒤 at초부터 이 그림. 그림만 바뀜 (체력·속도는 구간 설정)
    [System.Serializable]
    public class TimedSkin
    {
        [Tooltip("구간 시작 뒤 이 시간(게임 시간, 초)부터")] [Min(0f)] public float at;
        [Tooltip("Resources/Enemy 아래 몸 그림 프리팹 이름 (예: 5_Wolf_Gray)")] public string skin;
    }

    [Header("UI (Ad1 씬 AdCanvas, 메뉴 Tools/Ad/Ad1/2. Add Ad UI To Ad1 Scene)")]
    public AdFinger finger;
    public Button levelUpButton;
    public AdBanner banner;
    public AdHeroSelectPanel heroSelectPanel;
    public AdSkillPanel skillPanel;
    public AdSlotMachine slotMachine;
    [Tooltip("스킬 발동 버튼 (새 스킬 창 뒤 손가락이 누름). 비우면 바로 발동")] public Button skillButton;
    [Tooltip("스킬 버튼 안 아이콘 (스킬 그림으로 바뀜)")] public Image skillButtonIcon;

    [Header("공통")]
    [Tooltip("전체 재생 속도 (게임 시간 + 연출 대기·손가락·슬롯·UI 애니메이션). Play 중 바꿔도 바로 적용")]
    [Range(0.25f, 4f)] public float gameSpeed = 1f;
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
        "====Canvas/GameCanvas/Panel/MissionPopup",
        "====Canvas/GameCanvas/Panel/MenuButton",
        "====Canvas/GameCanvas/Panel/DamageMeterSystemButton",
        "====Canvas/GameCanvas/Panel/DamageMeterSystemContainer",
    };
    [Tooltip("적 머리 위 체력바 숨김 (EnemyWorldCanvas)")]
    public bool hideEnemyHpBar = true;
    [Tooltip("슬라임(용사) 머리 위 체력바 숨김")] public bool hideSlimeHpBar = true;
    [Header("적이 강해지면 빨라짐 (일반 적만)")]
    [Tooltip("적 체력이 첫 적보다 2배가 될 때마다 이동속도 +이 비율 (0.05 = +5%, 0 = 끔). 구간이 넘어가 wave 체력이 오르거나 hpMul·hpGrowPerSec로 오를 때")]
    [Min(0f)] public float speedPerHpDouble = 0.05f;
    [Tooltip("위로 빨라지는 최대치 (0.3 = 최대 +30%)")]
    [Min(0f)] public float maxStrengthSpeedBonus = 0.3f;
    [Tooltip("녹화 중 슬라임이 쓰러지지 않게 체력을 최대 체력의 이 비율 밑으로 안 내려가게 함 (0 = 끔)")]
    [Range(0f, 1f)] public float minSlimeHpRatio = 0.2f;
    [Tooltip("피해 숫자 크기 배율 (DamageText·치명타 숫자 글자 크기)")] [Min(0.1f)] public float damageTextScale = 1f;
    [Tooltip("슬라임 공격력 (용사가 되기 전, 0 = 게임 값 그대로)")] [Min(0f)] public float slimeAttackPower = 14f;
    [Tooltip("용사 공격력 (용사가 된 뒤, 0 = 게임 값 그대로)")] [Min(0f)] public float heroAttackPower = 35f;
    [Tooltip("슬라임·용사 몸 크기 배율 (Lucky_Slime/Root = 몸·공격 위치·체력 위치, 사거리 표시·체력바 UI는 그대로)")]
    [Min(0.1f)] public float slimeVisualScale = 1.5f;
    [Tooltip("용사 스킬 크기 배율 = 스킬 수치 프리팹의 범위(이름에 Radius) 값. 칼 그림 크기·자리도 범위에 비례해 커짐. Play 중 복사본만 바꿈 (프리팹 그대로)")]
    [Min(0.1f)] public float heroSkillScale = 1.5f;
    [Tooltip("슬라임 시작 칸 (-1,-1 = 게임이 정한 랜덤 칸 그대로)")]
    public Vector2Int slimeTile = new Vector2Int(3, 3);
    [Tooltip("켜면 용사가 되기 전 슬라임 공격의 피해 숫자 = 회색(내성 모양, 약해 보이게). 피해량은 그대로")]
    public bool slimeGrayDamageText = true;
    [Tooltip("미니언을 놓은 뒤 피해 숫자 크기 배율 (용사 스킬 제외). damageTextScale과 곱해짐")] [Min(0.1f)] public float textScaleAfterMinion = 0.7f;
    [Tooltip("용사 스킬 피해 숫자 크기 배율 (게임의 스킬 배율 1.3에 더 곱함)")] [Min(0.1f)] public float skillTextScale = 1.6f;
    [Tooltip("켜면 슬라임·용사가 가장 가까운 적부터 공격")] public bool slimeTargetClosest = true;
    [Tooltip("켜면 용사가 되기 전 슬라임은 항상 왼쪽을 봄 (공격 방향과 관계없이). 용사가 된 뒤엔 게임 그대로")]
    public bool slimeFaceLeft = true;
    [Tooltip("켜면 무상성: 모든 방어 타입 피해 배율 = 1 → 피해 숫자에 약점·내성 색/글씨가 안 나옴 (치명타 숫자는 그대로). Play 시작 때 적용")]
    public bool ignoreDefenceType = true;
    [Header("진행 시간표 (영상 시간, 초) — 0 = 게임이 시작되고 적이 나오기 시작한 순간. 용사 선택·슬롯처럼 게임이 멈춘 시간도 포함")]
    [Tooltip("하단 [레벨업] 버튼 + 손가락")] public float levelUp1At = 15f;
    [Tooltip("안내 띠 + ② 구간(강한 적)으로 바뀜")] public float phase2At = 21f;
    [Tooltip("슬롯머신이 올라옴")] public float slotAt = 24f;
    [Tooltip("안내 띠 + ③ 구간(더 강한 적·엘리트)으로 바뀜")] public float phase3At = 35f;
    [Tooltip("[레벨업] 버튼 + 손가락 → 새 스킬")] public float levelUp2At = 45f;
    [Tooltip("진행 끝 (pauseAtEnd면 여기서 멈춤, 아니면 적이 계속 나옴)")] public float endAt = 54f;
    [Tooltip("슬롯머신 연출만 이 배율로 빠르게 (1 = 그대로 약 7.8초, 2.5 = 약 3초)")] [Min(0.1f)] public float slotPlaySpeed = 2.5f;
    [Tooltip("켜면 강적이 나올 때 안내 띠(글씨)를 보여 줌. 끄면 경고 소리만")] public bool showBanner = false;
    [Tooltip("안내 띠가 떠 있는 시간 (실제 시간, 전체 속도 적용). 띠가 뜨는 순간 다음 구간 적이 나오기 시작")]
    public float bannerHold = 1.6f;
    [Tooltip("안내 글씨 (씬 Banner 글씨가 아니라 여기 값을 씀)")]
    public string strongEnemyText = "강적들이 몰려옵니다.";
    [Tooltip("용사 선택 창이 떠 있는 동안 게임 시간을 멈춤")] public bool pauseOnHeroSelect = true;
    [Tooltip("슬롯머신이 떠 있는 동안 게임 시간을 멈춤 (끄면 적이 계속 오고 싸움도 계속)")] public bool pauseOnSlot = false;
    [Tooltip("새 스킬 창이 떠 있는 동안 게임 시간을 멈춤")] public bool pauseOnSkill = true;

    [Header("① 슬라임 혼자 → 레벨업 버튼")]
    public PhaseEnemy enemies1 = new PhaseEnemy
    {
        waveIdx = 0, spawnInterval = 0.53f, oneHitAfterHero = true,
        skins = new[] { new TimedSkin { at = 0f, skin = "5_Wolf_Gray" } },
    };

    [Header("② 용사 선택")]
    [Tooltip("선택 화면에 보일 용사 (HeroData key)")] public string[] heroKeys = { "Knight", "Ranger", "Necromancer" };
    [Tooltip("손가락이 고를 용사")] public string pickHeroKey = "Knight";
    [Tooltip("변신한 뒤 손가락이 용사를 끌어 옮길 칸 (-1,-1 = 그대로). 변신은 슬라임이 있던 자리에서")] public Vector2Int heroTile = new Vector2Int(3, 3);
    [Tooltip("변신 뒤 드래그 시작까지 (실제 시간)")] public float heroDragDelay = 0.6f;
    [Tooltip("용사를 끌어 옮기는 시간 (실제 시간)")] public float heroDragTime = 0.7f;

    [Header("③ 강한 적 + 슬롯머신")]
    public PhaseEnemy enemies2 = new PhaseEnemy
    {
        waveIdx = 4, spawnInterval = 0.33f, hp = 90f, hpGrowPerSec = 0.03f,
        skins = new[] { new TimedSkin { at = 0f, skin = "0_Skeleton_Soldier" } },
    };
    [Tooltip("릴이 도는 시간 (첫 릴이 멈추기 전까지, 실제 시간)")] public float slotSpinHold = 1.0f;
    public MinionPick[] slotPicks =
    {
        new MinionPick { minionKey = "Ice", level = 2, tile = new Vector2Int(2, 2), attackPower = 10f, attackSpeedMul = 1.5f, targetCount = 3 },
        new MinionPick { minionKey = "Thunder", level = 2, tile = new Vector2Int(-1, -1) },
        new MinionPick { minionKey = "Orbit", level = 2, tile = new Vector2Int(3, 2), attackPower = 20f, attackSpeedMul = 1.2f, orbitCount = 3 },
    };

    [Header("④ 더 많은 적 + 스킬")]
    public PhaseEnemy enemies3 = new PhaseEnemy
    {
        waveIdx = 8, spawnInterval = 0.19f, hp = 400f, hpMul = 1.5f,
        skins = new[] { new TimedSkin { at = 0f, skin = "40_Scorpion_Stone" } },
        spawnElite = true, eliteSkin = "40_Skeleton_Warlord", eliteSpawnDelay = 0f, eliteSpeedMul = 0.6f, eliteDiesOnHeroSkill = true,
    };
    [Tooltip("얻을 스킬 번호 (기사 0 = 심판의 대검, 1 = 칼날 회오리). 앞 번호 스킬도 같이 해방됨")] public int skillIndex = 1;
    [Tooltip("칼날 회오리 한 번 맞을 때 피해 (0.5초마다, 0 = 게임 값). 회오리가 도는 동안만 공격력을 맞춤 (치명타는 그대로 적용, 상성은 ignoreDefenceType)")] [Min(0f)] public float spinHitDamage = 150f;
    [Tooltip("스킬을 얻은 뒤 자동으로 계속 씀 (끝나면 다시)")] public bool autoCastSkill = true;
    [Tooltip("스킬 에너지를 계속 채움")] public bool infiniteSkillEnergy = true;

    [Header("⑤ 끝")]
    [Tooltip("endAt에 게임 시간을 멈춤 (녹화 끝 화면). 끄면 적이 계속 나옴")] public bool pauseAtEnd = false;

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
        AllyUnitDamageData.adTextStyle = StyleDamageText;
        DefenceInfo.ignoreForTest = ignoreDefenceType; // (2026-12-27 사용자) 광고 = 무상성. 끝나면 OnDestroy에서 원래대로
        if (levelUpButton != null)
        {
            levelUpButton.onClick.AddListener(() => levelUpClicked = true);
            levelUpButton.gameObject.SetActive(false);
        }
        if (skillButton != null)
            skillButton.gameObject.SetActive(false);
    }

    void Start()
    {
        // 게임이 슬라임을 랜덤 칸에 놓은 직후(화면이 밝아지기 전) 시작 칸으로 옮김. GameManager.Awake가 구독을 비운 뒤라 Start에서 구독
        GameEventBus.Subscribe<StartGameEvent>(OnStartGame);
        StartCoroutine(Run());
    }

    void OnStartGame(StartGameEvent e) => PlaceSlime();

    void OnDestroy()
    {
        Time.timeScale = 1f;
        AdTime.Speed = 1f;
        DOTween.timeScale = 1f;
        DefenceInfo.ignoreForTest = false;
        AllyUnitDamageData.adTextStyle = null;
        GameEventBus.Unsubscribe<HeroSkillUsedEvent>(OnHeroSkillUsed);
        GameEventBus.Unsubscribe<StartGameEvent>(OnStartGame);
        RestoreUserData();
        foreach (EnemyData clone in speedClones.Keys)
            if (clone != null)
                Destroy(clone);
    }

    void OnApplicationQuit() => RestoreUserData();

    void LateUpdate()
    {
        ApplyGameSpeed();
        KeepSlimeAlive();
        KeepSlimeFacingLeft();
        HideSlimeHpBar();
        ScaleDamageTexts();
        ApplyPhaseToEnemies();
        KeepAdEliteAlive();
        UpdateSlimeBuffs();
        foreach (Canvas c in hiddenCanvases)
            if (c != null && c.enabled)
                c.enabled = false;
        foreach (CanvasGroup g in hiddenGroups)
            if (g != null && (g.alpha > 0f || g.blocksRaycasts))
                HideGroup(g);
    }

    // 전체 재생 속도: 게임 시간(멈춤 중 제외) + 광고 연출(AdTime) + UI 애니메이션(DOTween)
    bool slotPlaying; // 슬롯머신 연출 중 = 슬롯·손가락 연출만 slotPlaySpeed배 (게임은 그대로)

    void ApplyGameSpeed()
    {
        float speed = Mathf.Max(0.01f, gameSpeed);
        float uiSpeed = speed * (slotPlaying ? Mathf.Max(0.1f, slotPlaySpeed) : 1f);
        AdTime.Speed = uiSpeed;
        DOTween.timeScale = speed; // 게임·UI 트윈 전체 = 게임 속도 (슬롯 트윈은 AdSlotMachine이 따로 빠르게)
        if (!paused && !Mathf.Approximately(Time.timeScale, speed))
            Time.timeScale = speed;
        prevTimeScale = speed; // 멈췄다 풀면 이 속도로
    }

    // (2026-12-27 사용자) 슬라임은 왼쪽을 봄: 공격할 때 게임이 오른쪽으로 돌려도 그리기 전에 되돌림
    void KeepSlimeFacingLeft()
    {
        if (slimeFaceLeft && SlimeObj != null && Hero == null && SlimeObj.IsFacingRight)
            SlimeObj.SetFacing(false);
    }

    // 게임이 다시 켜도(피격·부활) 그리기 전에 끔
    void HideSlimeHpBar()
    {
        if (!hideSlimeHpBar || SlimeObj == null || SlimeObj.health == null || SlimeObj.health.healthCanvas == null)
            return;
        GameObject bar = SlimeObj.health.healthCanvas.gameObject;
        if (bar.activeSelf)
            bar.SetActive(false);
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
        GameEventBus.Subscribe<HeroSkillUsedEvent>(OnHeroSkillUsed); // GameManager.Awake가 구독을 비우므로 게임 시작 뒤에
        SingleGameSave.End(); // 이후 브레이크타임마다 저장하지 않음 (첫 저장은 OnDestroy에서 되돌림)
        HideGameCanvases();
        yield return Prewarm();
        PlaceSlime();
        if (slimeTargetClosest)
            SlimeObj.SetFindTargetType(FindTargetType.Closest);
        ScaleSlimeVisual();
        if (!CheckUI())
            yield break;

        // ① 슬라임 혼자 (적은 여기서부터 끝까지 끊기지 않음). 영상 시간 0
        BeginStream(enemies1);
        adClockRunning = true;
        Mark("① 시작 (늑대)");
        yield return WaitAdTime(levelUp1At);
        Mark("레벨업 버튼");
        yield return WaitLevelUpButton();
        LevelUpSlime();

        // ② 용사 선택
        Mark("용사 선택 창");
        yield return PickHero();
        Mark("기사 변신");

        // ③ 강한 적 + 슬롯머신 (안내 띠가 뜨는 순간 강한 적으로 바뀜)
        yield return WaitAdTime(phase2At);
        SwitchPhase(enemies2);
        Mark("② 안내 띠 + 강한 적");
        yield return WarnStrongEnemies();
        yield return WaitAdTime(slotAt);
        Mark("슬롯머신 올라옴");
        yield return RunSlotMachine();
        Mark("슬롯머신 내려감");

        // ④ 더 강한 적 + 엘리트 + 스킬
        yield return WaitAdTime(phase3At);
        SwitchPhase(enemies3);
        Mark("③ 안내 띠 + 더 강한 적 + 엘리트");
        yield return WarnStrongEnemies();
        yield return WaitAdTime(levelUp2At);
        Mark("레벨업 버튼");
        yield return WaitLevelUpButton();
        LevelUpSlime();
        Mark("새 스킬 창");
        yield return GetSkill();
        Mark("스킬 발동");
        if (autoCastSkill)
            StartCoroutine(AutoCast()); // 끝난 뒤에도 계속
        yield return WaitAdTime(endAt);

        Debug.Log($"[Ad1] 광고 진행 끝 (영상 {adClock:0.0}초, 적은 계속 나옴)");
        if (pauseAtEnd)
            Pause(true);
    }

    // ---- 영상 시간: 적이 나오기 시작한 순간부터 흐른 실제 시간 × 전체 속도 (게임이 멈춘 시간 포함) ----
    float adClock;
    bool adClockRunning;

    void Update()
    {
        if (adClockRunning)
            adClock += Mathf.Min(Time.unscaledDeltaTime, 0.1f) * Mathf.Max(0.01f, gameSpeed);
    }

    void Mark(string what) => Debug.Log($"[Ad1] {adClock:0.0}초 {what}");

    // 영상 시간 t초까지 기다림. 이미 지났으면 바로 (앞 연출이 길어 밀리면 경고)
    IEnumerator WaitAdTime(float t)
    {
        if (adClock > t + 0.5f)
            Debug.LogWarning($"[Ad1] 시간표 {t}초가 앞 연출 때문에 {adClock:0.0}초로 밀림");
        while (adClock < t)
            yield return null;
    }

    IEnumerator WarnStrongEnemies()
    {
        if (showBanner)
            yield return banner.Show(strongEnemyText, bannerHold, SFXType.EliteAppear);
        else
            SoundManager.Play(SFXType.EliteAppear);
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
        var names = new List<string>(hideCanvasNames ?? new string[0]);
        if (hideEnemyHpBar)
            names.Add("EnemyWorldCanvas");
        foreach (Canvas c in FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (names.Contains(c.gameObject.name))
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

    void PlaceSlime() => MoveSlimeTo(slimeTile);

    void MoveSlimeTo(Vector2Int tileIdx)
    {
        if (tileIdx.x < 0 || tileIdx.y < 0 || TileManager.Instance == null)
            return;
        Tile target = TileManager.Instance.GetTile(tileIdx);
        if (target == null)
        {
            Debug.LogWarning($"[Ad1] 슬라임 칸 {tileIdx} 없음 → 그대로");
            return;
        }
        if (target.tileObject == (ITileObject)SlimeObj)
            return;
        if (target.isBlocked && target.tileObject == null)
            TileManager.Instance.UnblockTile(target); // 막힌 칸(판마다 랜덤)이면 풀고 옮김
        if (!target.IsEmpty)
        {
            Debug.LogWarning($"[Ad1] 슬라임 칸 {tileIdx}이 비어 있지 않음 → 그대로");
            return;
        }
        TileManager.Instance.RemoveTileObject(SlimeObj);
        target.SetTileObject(SlimeObj);
        SlimeObj.EndDrag(target);
    }

    #region 구간별 적 (수·체력·이동속도)
    PhaseEnemy curPhase;
    float phaseStartTime;
    float referenceHp; // 이 광고에서 처음 나온 일반 적 체력 (강해지면 빨라짐 기준)
    Coroutine spawnRoutine;
    readonly Dictionary<Enemy, int> adjustedSpawnIds = new Dictionary<Enemy, int>();
    readonly Dictionary<EnemyData, EnemyData> speedClones = new Dictionary<EnemyData, EnemyData>(); // 복사본 → 원본 (EnemyData는 공용 에셋이라 직접 안 바꿈)

    BattleWave streamWave; // 처음 시작한 wave 하나 (끝내지 않음 = 브레이크타임이 안 옴, 미니언도 계속 싸움)

    // 게임 wave를 하나 시작하고 원래 소환을 멈춘 뒤 감독이 끊김 없이 소환
    void BeginStream(PhaseEnemy phase)
    {
        if (!Gm.isBreakTime)
        {
            Debug.LogWarning("[Ad1] 브레이크타임이 아님 → 적 소환 시작 못 함");
            return;
        }
        Gm.breakTimeNextWaveIdx = Mathf.Clamp(phase.waveIdx, 0, GameSetting.LAST_WAVE - 1);
        Gm.EndBreakTime(); // wave 시작 소리·이벤트는 게임 그대로 (원래 소환은 첫 마리가 바로 나옴)
        streamWave = Gm.CurrentWave as BattleWave;
        if (streamWave == null)
        {
            Debug.LogWarning($"[Ad1] wave {phase.waveIdx + 1}은 일반·엘리트 wave가 아님 (보스 wave) → ① 구간 waveIdx를 바꾸세요");
            return;
        }
        // 원래 소환 멈춤 (BattleWave.cts). isSpawnEnd를 켜지 않아 wave가 끝나지 않음
        var ctsField = typeof(BattleWave).GetField("cts", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        if (ctsField?.GetValue(streamWave) is System.Threading.CancellationTokenSource cts)
            cts.Cancel();
        else
            Debug.LogWarning("[Ad1] 원래 wave 소환을 멈추지 못함 (BattleWave.cts) → 적이 더 나올 수 있음");
        SwitchPhase(phase);
        if (spawnRoutine != null)
            StopCoroutine(spawnRoutine);
        spawnRoutine = StartCoroutine(StreamEnemies());
    }

    // 구간 바꾸기: 지금부터 나오는 적에 새 설정 (적은 끊기지 않음)
    void SwitchPhase(PhaseEnemy phase)
    {
        curPhase = phase;
        phaseStartTime = Time.time;
        if (phase.spawnElite)
            StartCoroutine(SpawnPhaseElite(phase));
    }

    IEnumerator StreamEnemies()
    {
        while (true)
        {
            yield return new WaitForSeconds(Mathf.Max(0.05f, curPhase.spawnInterval)); // 매번 다시 읽음 = Play 중 수정 반영
            if (streamWave == null || streamWave.isEnd || !Gm.isPlaying)
                continue;
            // 방어 타입 = 그림이 든 폴더 (영체형 프리팹은 몸이 0.6배라 일반형 그림을 입히면 작아 보였음)
            string skin = CurrentPhaseSkin();
            DefenceType def = SkinDefenceType(skin) ?? GameManager.GetWaveDefenceType(curPhase.waveIdx);
            Enemy e = BattleWave.SpawnEnemy(EnemyType.Normal, curPhase.waveIdx, def);
            ApplyPhase(e);
        }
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

        // 체력: 이 wave 원래 체력 × (구간 배율 + 시간에 따라 늘어난 만큼)
        float grow = 1f + curPhase.hpGrowPerSec * Mathf.Max(0f, Time.time - phaseStartTime);
        float hpMul = curPhase.hpMul * grow;
        if (curPhase.hp > 0f && !e.IsEliteOrBoss)
            e.maxHp = e.curHp = curPhase.hp * grow; // 체력 고정값 × 시간 증가
        else if (!Mathf.Approximately(hpMul, 1f))
        {
            float ratio = e.maxHp > 0f ? e.curHp / e.maxHp : 1f;
            e.maxHp *= hpMul;
            e.curHp = e.maxHp * ratio;
        }

        // 이동속도: 구간 배율 × 강해진 만큼 (일반 적만, 첫 적 체력 기준 2배마다 +speedPerHpDouble, 최대 maxStrengthSpeedBonus)
        float speed = curPhase.speedMul;
        if (!e.IsEliteOrBoss && e.maxHp > 0f)
        {
            if (referenceHp <= 0f)
                referenceHp = e.maxHp;
            float hpRatio = e.maxHp / referenceHp;
            speed *= 1f + Mathf.Clamp(speedPerHpDouble * Mathf.Log(hpRatio, 2f), 0f, maxStrengthSpeedBonus);
            ApplySkin(e, CurrentPhaseSkin());
        }
        if (e == adElite && adElitePhase != null)
            speed *= adElitePhase.eliteSpeedMul;
        SetSpeed(e, speed);
        if (curPhase.oneHitAfterHero && Hero != null && !e.IsEliteOrBoss)
            e.maxHp = e.curHp = 1f; // 용사가 된 뒤엔 한 방
    }

    // ---- (2026-12-17 사용자) 구간 엘리트: 그림 교체, 용사 스킬 전까지 안 죽음 → 스킬을 쓰면 쓰러짐 ----
    Enemy adElite;
    int adEliteSpawnId;
    PhaseEnemy adElitePhase;
    bool adEliteImmortal;

    bool AdEliteAlive => adElite != null && adElite.gameObject.activeInHierarchy && adElite.SpawnId == adEliteSpawnId && adElite.curHp > 0f && !adElite.IsDying;

    IEnumerator SpawnPhaseElite(PhaseEnemy phase)
    {
        if (phase.eliteSpawnDelay > 0f)
            yield return new WaitForSeconds(phase.eliteSpawnDelay);
        if (streamWave == null || streamWave.isEnd || EnemyFieldController.Instance == null)
            yield break;
        Enemy prefab = Gm.stageData.GetEnemyPrefab(EnemyType.Elite, SkinDefenceType(phase.eliteSkin) ?? DefenceType.Normal);
        Enemy e = prefab != null ? EnemyFieldController.Instance.Instantiate(prefab) : null;
        if (e == null)
        {
            Debug.LogWarning("[Ad1] 엘리트 프리팹 없음 (StageData Elite)");
            yield break;
        }
        // EliteWave와 같은 방법으로 소환
        e.Spawn(EnemyFieldController.Instance.GetSpawnPosition(), phase.waveIdx);
        adElite = e;
        adEliteSpawnId = e.SpawnId;
        adElitePhase = phase;
        adEliteImmortal = phase.eliteDiesOnHeroSkill;
        ApplyPhase(e);
        ApplySkin(e, phase.eliteSkin);
    }

    void KeepAdEliteAlive()
    {
        if (adEliteImmortal && AdEliteAlive && adElite.curHp < adElite.maxHp)
            adElite.curHp = adElite.maxHp; // 스킬 전엔 안 죽음 (한 프레임에 최대 체력 넘게 맞지 않는 한)
    }

    void OnHeroSkillUsed(HeroSkillUsedEvent e)
    {
        if (!adEliteImmortal || !AdEliteAlive)
            return;
        adEliteImmortal = false;
        adElite.curHp = 1f; // 다음 타격(스킬)에 쓰러짐
        Mark("엘리트 체력 1 (스킬 사용)");
        StartCoroutine(KillAdEliteAfter(adElite, adEliteSpawnId, adElitePhase != null ? adElitePhase.eliteKillDelay : 1f));
    }

    IEnumerator KillAdEliteAfter(Enemy e, int spawnId, float delay)
    {
        yield return new WaitForSeconds(delay);
        if (e == null || !e.gameObject.activeInHierarchy || e.SpawnId != spawnId || e.curHp <= 0f || e.IsDying)
            yield break;
        // 스킬 범위 밖이라 안 맞음 → 바로 쓰러짐 (Enemy.TakeDamage의 처치와 같은 순서)
        e.curHp = 0f;
        e.Reward();
        e.Destroy();
        Mark("엘리트 쓰러짐 (스킬 범위 밖 → 바로)");
    }

    // ---- 구간별 슬라임·용사 공격력·공격속도 (Buff 곱하기, 값이 바뀌면 다시 검 = Play 중 수정 반영) ----
    Buff slimeAtkBuff, slimeSpdBuff;

    void UpdateSlimeBuffs()
    {
        Slime s = SlimeObj;
        if (curPhase == null || s == null)
            return;
        slimeAtkBuff = SyncBuff(s, slimeAtkBuff, StatType.AttackPower, AttackMulFor(s) * curPhase.slimeAttackMul);
        slimeSpdBuff = SyncBuff(s, slimeSpdBuff, StatType.AttackSpeed, curPhase.slimeAttackSpeedMul);
    }

    // 목표 공격력 → 곱할 배율 (지금 공격력에서 감독 버프를 뺀 값 기준). 칼날 회오리 중엔 1타 피해가 spinHitDamage가 되게
    static System.Reflection.PropertyInfo spinDamageProp;

    float AttackMulFor(Slime s)
    {
        HeroSlimeAbility hero = Hero;
        float target = hero != null ? heroAttackPower : slimeAttackPower;
        if (hero is KnightHero knight && knight.IsSpinActive && spinHitDamage > 0f)
        {
            spinDamageProp ??= typeof(KnightHero).GetProperty("SpinDamage", PRIVATE);
            float spinMul = spinDamageProp != null ? (float)spinDamageProp.GetValue(knight) : 1f;
            if (spinMul > 0f)
                target = spinHitDamage / spinMul;
        }
        if (target <= 0f)
            return 1f;
        float baseAtk = s.statMgr.AttackPower / (slimeAtkBuff != null ? Mathf.Max(0.0001f, slimeAtkBuff.value) : 1f);
        return baseAtk > 0f ? target / baseAtk : 1f;
    }

    static Buff SyncBuff(Slime s, Buff current, StatType stat, float mul)
    {
        bool want = !Mathf.Approximately(mul, 1f);
        if (current != null && want && Mathf.Abs(current.value - mul) <= mul * 0.005f)
            return current;
        if (current != null)
            s.RemoveBuff(current);
        if (!want)
            return null;
        var buff = new Buff(stat, mul, StatOpType.Multiply);
        s.AddBuff(buff);
        return buff;
    }

    // ---- 강해지면 몸 그림 변경 ----
    Dictionary<string, GameObject> skinPrefabs;
    static System.Reflection.MethodInfo setBodySkinMethod, resetBodyScalesMethod, playAnimMethod;
    const System.Reflection.BindingFlags PRIVATE = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;

    // 그림이 든 폴더의 방어 타입 (Resources/Enemy/Normal/{타입}, Enemy/Elite/{타입}). 모르면 null
    Dictionary<string, DefenceType> skinDefence;

    DefenceType? SkinDefenceType(string skin)
    {
        if (string.IsNullOrEmpty(skin))
            return null;
        if (skinDefence == null)
        {
            skinDefence = new Dictionary<string, DefenceType>();
            foreach (DefenceType type in System.Enum.GetValues(typeof(DefenceType)))
                foreach (string dir in new[] { EnemyBodySkin.RESOURCE_DIR, EnemyBodySkin.ELITE_RESOURCE_DIR })
                    foreach (GameObject g in Resources.LoadAll<GameObject>(dir + type))
                        skinDefence.TryAdd(g.name, type);
        }
        return skinDefence.TryGetValue(skin, out DefenceType t) ? t : (DefenceType?)null;
    }

    // 지금 구간 시간에 맞는 종류 (at 이하 중 마지막)
    string CurrentPhaseSkin()
    {
        if (curPhase == null || curPhase.skins == null)
            return null;
        float t = Time.time - phaseStartTime;
        string skin = null;
        foreach (TimedSkin s in curPhase.skins)
            if (s != null && !string.IsNullOrEmpty(s.skin) && t >= s.at)
                skin = s.skin;
        return skin;
    }

    void ApplySkin(Enemy e, string skin)
    {
        if (string.IsNullOrEmpty(skin))
            return;
        if (skinPrefabs == null)
        {
            skinPrefabs = new Dictionary<string, GameObject>();
            foreach (GameObject g in Resources.LoadAll<GameObject>("Enemy")) // 일반·엘리트·보스 그림 (이름이 겹치면 먼저 찾은 것)
                if (!skinPrefabs.ContainsKey(g.name))
                    skinPrefabs[g.name] = g;
        }
        if (!skinPrefabs.TryGetValue(skin, out GameObject prefab))
        {
            Debug.LogWarning($"[Ad1] 몸 그림 '{skin}' 없음 (Resources/Enemy 아래)");
            skinPrefabs[skin] = null; // 경고 한 번만
            return;
        }
        if (prefab == null)
            return;
        // 게임 Enemy의 몸 그림 교체 (private) → 크기 되돌림 → 걷기 재생 (Enemy.Spawn과 같은 순서)
        setBodySkinMethod ??= typeof(Enemy).GetMethod("SetBodySkin", PRIVATE);
        resetBodyScalesMethod ??= typeof(Enemy).GetMethod("ResetBodyScales", PRIVATE);
        playAnimMethod ??= typeof(Enemy).GetMethod("PlayAnim", PRIVATE, null, new[] { typeof(int) }, null);
        if (setBodySkinMethod == null)
        {
            Debug.LogWarning("[Ad1] Enemy.SetBodySkin 없음 → 몸 그림 변경 안 됨");
            skinPrefabs[skin] = null;
            return;
        }
        setBodySkinMethod.Invoke(e, new object[] { prefab });
        resetBodyScalesMethod?.Invoke(e, null);
        playAnimMethod?.Invoke(e, new object[] { Enemy.WALK_ANIM_HASH });
    }

    // EnemyData는 공용 에셋이라 직접 안 바꿈 → 적마다 복사본을 끼움 (배율 1이면 원본으로 되돌림, 풀 재사용 때 복사본 재활용)
    void SetSpeed(Enemy e, float mul)
    {
        if (e.enemyData == null)
            return;
        bool isClone = speedClones.TryGetValue(e.enemyData, out EnemyData original);
        if (!isClone)
            original = e.enemyData;
        if (Mathf.Approximately(mul, 1f))
        {
            e.enemyData = original;
            return;
        }
        EnemyData clone = isClone ? e.enemyData : Instantiate(original);
        if (!isClone)
        {
            clone.name = original.name + "_Ad";
            speedClones[clone] = original;
            e.enemyData = clone;
        }
        clone.moveSpeed = original.moveSpeed * mul;
    }
    #endregion

    void Pause(bool on, bool want = true)
    {
        if (on && !want)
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
                autoAt = Time.realtimeSinceStartup + autoTapDelay / Mathf.Max(0.01f, AdTime.Speed);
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
        yield return AdTime.Wait(0.3f);
        yield return TapWith(rt, () => levelUpClicked, () => levelUpButton.onClick.Invoke());
        levelUpPulse?.Kill();
        rt.DOKill();
        rt.localScale = Vector3.one;
        rt.DOPunchScale(Vector3.one * -0.15f, 0.2f, 4).SetUpdate(true);
        yield return AdTime.Wait(0.2f);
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

    // ---- (2026-12-27 사용자) 창·스킬이 처음 뜰 때 버벅임 방지: 글자(동적 폰트)·용사 그림·스킬 이펙트를 영상 시작 전에 미리 준비 ----
    IEnumerator Prewarm()
    {
        var chars = new System.Text.StringBuilder("0123456789!%.,()+-×Lv ");
        var heroPrefabs = new List<HeroSlimeAbility>();
        SlimeGrowthSetting setting = SlimeGrowthSetting.Instance;
        foreach (string key in (heroKeys ?? new string[0]).Append(pickHeroKey))
        {
            AbilityData d = FindHero(setting, key);
            if (d == null || !(d.prefab is HeroSlimeAbility h) || heroPrefabs.Contains(h))
                continue;
            heroPrefabs.Add(h);
            chars.Append(d.title).Append(h.GetAttackFormLine());
        }
        int idx = Mathf.Clamp(skillIndex, 0, HeroSlimeAbility.SKILL_COUNT - 1);
        AbilityData pickData = FindHero(setting, pickHeroKey);
        var pick = pickData != null ? pickData.prefab as HeroSlimeAbility : null;
        if (pick != null)
        {
            pick.GetSkillIcon(idx);
            chars.Append(HeroSlimeAbility.GetSkillStageName(idx)).Append(pick.GetSkillName(idx));
            try { chars.Append(pick.GetSkillDesc(idx)); }
            catch (System.Exception e) { Debug.LogWarning($"[Ad1] 스킬 설명 글자 미리 준비 못 함: {e.Message}"); }
        }
        if (showBanner)
            chars.Append(strongEnemyText);

        // 광고 UI 글씨가 쓰는 폰트마다 필요한 글자를 한 번에 추가
        var texts = finger != null ? finger.transform.root.GetComponentsInChildren<TMPro.TMP_Text>(true) : new TMPro.TMP_Text[0];
        foreach (var t in texts)
            chars.Append(t.text);
        string all = new string(chars.ToString().Where(c => !char.IsControl(c)).Distinct().ToArray());
        foreach (var font in texts.Select(t => t.font).Where(f => f != null).Distinct())
            font.HasCharacters(all, out uint[] _, true, true);
        yield return null;

        // 스킬 이펙트: 아주 작게 몇 프레임 그려 그림·셰이더를 미리 올림
        var warm = new List<GameObject>();
        Camera cam = Camera.main;
        Vector3 pos = cam != null ? cam.transform.position : Vector3.zero;
        pos.z = 0f;
        if (pick is KnightHero knight && knight.spinSkill != null)
            foreach (GameObject fx in new[] { knight.spinSkill.spinFxPrefab, knight.spinSkill.bladeFxPrefab, knight.spinSkill.spinHitFxPrefab })
                if (fx != null)
                {
                    GameObject go = Instantiate(fx, pos, Quaternion.identity);
                    go.transform.localScale = Vector3.one * 0.001f;
                    warm.Add(go);
                }
        if (EffectManager.Instance != null)
            foreach (EffectType type in new[] { EffectType.PowerUp, EffectType.SmallExplosion, EffectType.Hit, EffectType.Merge })
                EffectManager.Instance.Play(type, new Vector2(1000f, 1000f)); // 화면 밖 (풀에 미리 하나)
        // 스킬이 여러 적을 한꺼번에 때릴 때 숫자를 새로 만들지 않게 풀에 미리
        for (int i = 0; i < 40; i++)
        {
            DamageText.SetText(new Vector2(1000f, 1000f), "0", 1f, DamageTextType.Normal);
            if (i < 15)
                CRTDamageText.SetText(new Vector2(1000f, 1000f), "0", 1f, DamageTextType.Normal);
        }
        // 구간마다 나올 적 그림
        foreach (PhaseEnemy phase in new[] { enemies1, enemies2, enemies3 })
            foreach (string skin in (phase.skins ?? new TimedSkin[0]).Select(t => t.skin).Append(phase.eliteSkin))
                if (!string.IsNullOrEmpty(skin))
                    SkinDefenceType(skin);
        yield return new WaitForSecondsRealtime(1f); // 숫자가 풀로 돌아갈 때까지
        foreach (GameObject go in warm)
            if (go != null)
                Destroy(go);
        System.GC.Collect(); // 쌓인 쓰레기를 녹화 전에 비움
        yield return null;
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

        Pause(true, pauseOnHeroSelect);
        AbilityData chosen = null;
        heroSelectPanel.Open(heroes, d => chosen = d);
        yield return AdTime.Wait(0.6f); // 카드가 다 튀어나올 때까지
        AdHeroCard card = heroSelectPanel.FindCard(pick);
        yield return TapWith(card != null ? card.Rect : null, () => chosen != null, () => heroSelectPanel.Pick(pick));
        Pause(false);
        EquipHero(chosen);
        yield return AdTime.Wait(heroDragDelay);
        yield return DragSlimeTo(heroTile);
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
        s.abilityInventory.Add(data); // 슬라임이 있던 자리에서 변신 (옮기기는 변신 뒤 드래그)
        HeroSlimeAbility hero = Hero;
        if (hero == null)
            return;
        hero.RefreshHeroLevel();
        ScaleHeroSkills(hero);
        // 실제 게임의 변신 연출과 같은 반짝임 + 소리 (HeroSlimeAbility.DoReveal)
        SoundManager.Play(SFXType.HeroTransform);
        if (EffectManager.Instance != null && EffectManager.Instance.GetEffect(EffectType.HeroCast) is FxEffect fx)
        {
            fx.SetColor(hero.energyColor);
            fx.PlayFollow(s.bodyCenterTr != null ? s.bodyCenterTr : s.transform, 1.2f);
        }
        // 용사가 된 순간 이미 나와 있는 적도 한 방 (oneHitAfterHero 구간)
        if (curPhase != null && curPhase.oneHitAfterHero)
            foreach (Enemy e in HeroSlimeAbility.AliveEnemies())
                if (!e.IsEliteOrBoss && e.curHp > 0f)
                    e.maxHp = e.curHp = 1f;
    }

    // ---- (2026-12-17 사용자) 광고에선 슬라임·용사·스킬 크기 1.5배 ----
    void ScaleSlimeVisual()
    {
        Slime s = SlimeObj;
        Transform root = s != null && s.bodyRootTr != null ? s.bodyRootTr.parent : null; // BodyRoot는 게임이 좌우 방향으로 크기를 덮어씀 → 그 부모(Root)
        if (root == null || root == s.transform)
        {
            Debug.LogWarning("[Ad1] 슬라임 Root 없음 → 몸 크기 그대로");
            return;
        }
        root.localScale = Vector3.one * slimeVisualScale;
    }

    // 용사의 스킬 수치 프리팹(HeroSkillConfig 필드)을 복사해 범위(이름에 Radius)만 배율 → 복사본을 끼움
    void ScaleHeroSkills(HeroSlimeAbility hero)
    {
        if (Mathf.Approximately(heroSkillScale, 1f))
            return;
        const System.Reflection.BindingFlags ALL = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
        foreach (var field in hero.GetType().GetFields(ALL))
        {
            if (!typeof(HeroSkillConfig).IsAssignableFrom(field.FieldType) || !(field.GetValue(hero) is HeroSkillConfig config) || config == null)
                continue;
            HeroSkillConfig clone = Instantiate(config);
            clone.name = config.name + "_Ad";
            clone.gameObject.SetActive(false);
            foreach (var f in clone.GetType().GetFields(ALL))
                if (f.FieldType == typeof(float) && f.Name.IndexOf("radius", System.StringComparison.OrdinalIgnoreCase) >= 0)
                    f.SetValue(clone, (float)f.GetValue(clone) * heroSkillScale);
            field.SetValue(hero, clone);
        }
    }

    // 손가락이 용사를 눌러 칸까지 끌어 옮김 (게임은 그대로 진행)
    RectTransform dragProxy; // 손가락이 따라갈 보이지 않는 점 (용사 위치)

    IEnumerator DragSlimeTo(Vector2Int tileIdx)
    {
        Slime s = SlimeObj;
        if (tileIdx.x < 0 || tileIdx.y < 0 || s == null || TileManager.Instance == null)
            yield break;
        Tile target = TileManager.Instance.GetTile(tileIdx);
        if (target == null)
        {
            Debug.LogWarning($"[Ad1] 용사 칸 {tileIdx} 없음");
            yield break;
        }
        if (target.tileObject == (ITileObject)s)
            yield break;
        if (target.isBlocked && target.tileObject == null)
            TileManager.Instance.UnblockTile(target);
        if (!target.IsEmpty)
        {
            Debug.LogWarning($"[Ad1] 용사 칸 {tileIdx}이 비어 있지 않음 → 그대로");
            yield break;
        }
        RectTransform canvasRect = (RectTransform)finger.transform.parent;
        if (dragProxy == null)
        {
            var go = new GameObject("AdDragProxy", typeof(RectTransform));
            go.layer = canvasRect.gameObject.layer;
            dragProxy = (RectTransform)go.transform;
            dragProxy.SetParent(canvasRect, false);
            dragProxy.sizeDelta = Vector2.zero;
        }
        Transform body = s.bodyCenterTr != null ? s.bodyCenterTr : s.transform;
        void FollowBody() => dragProxy.position = WorldToCanvas(canvasRect, body.position);
        FollowBody();
        finger.Hold(dragProxy);
        yield return AdTime.Wait(finger.pressTime + 0.1f);
        SoundManager.Play(SFXType.DragDrop);
        Vector3 start = s.transform.position, end = target.transform.position;
        for (float t = 0f; t < heroDragTime; t += AdTime.Delta)
        {
            float p = t / heroDragTime;
            s.transform.position = Vector3.Lerp(start, end, p * p * (3f - 2f * p));
            FollowBody();
            yield return null;
        }
        TileManager.Instance.RemoveTileObject(s);
        target.SetTileObject(s);
        s.EndDrag(target);
        FollowBody();
        yield return finger.Release();
    }

    static Vector3 WorldToCanvas(RectTransform canvasRect, Vector3 world)
    {
        Canvas canvas = canvasRect.GetComponentInParent<Canvas>().rootCanvas;
        Camera uiCam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        Camera cam = Camera.main;
        if (cam == null)
            return canvasRect.position;
        RectTransformUtility.ScreenPointToWorldPointInRectangle(canvasRect, cam.WorldToScreenPoint(world), uiCam, out Vector3 pos);
        return pos;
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

        Pause(true, pauseOnSlot);
        slotPlaying = true;
        yield return slotMachine.Show(pool);
        if (slotMachine.SpinRect != null)
            yield return TapWith(slotMachine.SpinRect, () => slotMachine.SpinPressed, slotMachine.PressSpin);
        else
            slotMachine.PressSpin();
        yield return slotMachine.Spin(results, slotSpinHold); // (Spin 안 대기도 AdTime = 전체 속도)
        yield return AdTime.Wait(0.3f);

        // 결과 그림이 칸으로 날아가 내려앉으면 미니언 등장
        for (int i = 0; i < picks.Length; i++)
        {
            if (picks[i].tile.x < 0 || picks[i].tile.y < 0)
                continue; // 릴에만 보이는 미니언 (놓지 않음)
            Tile tile = TileManager.Instance != null ? TileManager.Instance.GetTile(picks[i].tile) : null;
            if (tile != null && tile.isBlocked && tile.tileObject == null)
                TileManager.Instance.UnblockTile(tile); // 막힌 칸(판마다 랜덤)이면 풀고 놓음
            if (tile == null || !tile.IsEmpty)
            {
                Debug.LogWarning($"[Ad1] 미니언 칸 {picks[i].tile}이 없거나 비어 있지 않음");
                continue;
            }
            yield return slotMachine.DragToWorld(i, tile.transform.position, finger); // 손가락이 결과 그림을 칸까지 끌어 놓음
            Minion minion = SlimeObj.AddMinion(picks[i].minionKey, picks[i].level);
            tile.SetTileObject(minion);
            SetupMinion(minion, picks[i]);
            minionPlaced = true;
            minion.PlayMergeHop();
            SoundManager.Play(SFXType.MinionAppear);
            if (EffectManager.Instance != null)
                EffectManager.Instance.Play(EffectType.Merge, tile.transform.position);
        }
        yield return AdTime.Wait(0.4f);
        yield return slotMachine.Hide();
        slotPlaying = false;
        Pause(false);
    }

    // 슬롯 미니언 수치: 공격력(고정값) · 공격속도 배율 · 오빗 회전체 수 (게임 버프로 = 미니언 정보도 그 값)
    static void SetupMinion(Minion minion, MinionPick pick)
    {
        if (pick.attackPower > 0f && minion.statDic.TryGetValue(StatType.AttackPower, out float atk) && atk > 0f)
            minion.AddBuff(new Buff(StatType.AttackPower, pick.attackPower / atk, StatOpType.Multiply));
        if (!Mathf.Approximately(pick.attackSpeedMul, 1f))
            minion.AddBuff(new Buff(StatType.AttackSpeed, pick.attackSpeedMul, StatOpType.Multiply)); // 오빗 = 회전 속도도
        if (pick.targetCount > minion.ShootCount)
            minion.shotModifier.bonusShootCount += pick.targetCount - minion.ShootCount; // 서로 다른 적에게 1발씩
        if (pick.orbitCount > 0 && minion is OrbitMinion orbit && orbit.orbitMachine != null)
        {
            for (int n = orbit.orbitCount; n < pick.orbitCount; n++)
                orbit.orbitMachine.AddOrbit();
            orbit.orbitCount = Mathf.Max(orbit.orbitCount, pick.orbitCount);
            orbit.UpdateMinion();
        }
    }

    // (2026-12-27 사용자) 슬라임 공격 = 회색 / 미니언을 놓은 뒤 = 작게 / 용사 스킬 = 크게
    bool minionPlaced;

    void StyleDamageText(AllyUnitDamageData damage, ref float size, ref DamageTextType type)
    {
        bool skill = damage.meterTag == HeroSlimeAbility.TAG_SKILL1 || damage.meterTag == HeroSlimeAbility.TAG_SKILL2;
        if (skill)
            size *= skillTextScale;
        else if (minionPlaced)
            size *= textScaleAfterMinion;
        if (slimeGrayDamageText && damage.Attacker is Slime && Hero == null)
            type = DamageTextType.Resist;
    }

    // ---- 피해 숫자 크기 (풀에서 새로 생긴 숫자마다 한 번, 글자 크기 × damageTextScale) ----
    readonly HashSet<int> scaledDamageTexts = new HashSet<int>();
    float nextDamageTextScan;

    void ScaleDamageTexts()
    {
        if (Mathf.Approximately(damageTextScale, 1f) || Time.unscaledTime < nextDamageTextScan)
            return;
        nextDamageTextScan = Time.unscaledTime + 0.1f;
        foreach (var t in FindObjectsByType<DamageText>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            ScaleText(t.damageText);
        foreach (var t in FindObjectsByType<CRTDamageText>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            ScaleText(t.damageText);
    }

    void ScaleText(TMPro.TMP_Text text)
    {
        if (text == null || !scaledDamageTexts.Add(text.GetInstanceID()))
            return;
        text.fontSize *= damageTextScale;
        if (text.enableAutoSizing)
        {
            text.fontSizeMin *= damageTextScale;
            text.fontSizeMax *= damageTextScale;
        }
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
        Pause(true, pauseOnSkill);
        bool confirmed = false;
        skillPanel.Open(hero, idx, () => confirmed = true);
        yield return AdTime.Wait(0.5f);
        yield return TapWith(skillPanel.ConfirmRect, () => confirmed, skillPanel.Confirm);
        Pause(false);
        int guard = 0;
        while (!hero.IsSkillUnlocked(idx) && guard++ < HeroSlimeAbility.SKILL_COUNT)
            hero.UnlockNextSkill();

        // 스킬 버튼이 나오고 손가락이 눌러 첫 발동 (버튼이 없으면 바로)
        if (skillButton == null)
        {
            CastSkill(hero, idx);
            yield break;
        }
        if (skillButtonIcon != null)
        {
            skillButtonIcon.sprite = hero.GetSkillIcon(idx);
            skillButtonIcon.enabled = skillButtonIcon.sprite != null;
            skillButtonIcon.preserveAspect = true;
        }
        bool pressed = false;
        skillButton.onClick.RemoveAllListeners();
        skillButton.onClick.AddListener(() => pressed = true);
        RectTransform rt = (RectTransform)skillButton.transform;
        skillButton.gameObject.SetActive(true);
        rt.DOKill();
        rt.localScale = Vector3.zero;
        rt.DOScale(1f, 0.3f).SetEase(Ease.OutBack).SetUpdate(true);
        yield return AdTime.Wait(0.3f);
        yield return TapWith(rt, () => pressed, () => skillButton.onClick.Invoke());
        PunchSkillButton();
        CastSkill(hero, idx);
    }

    void CastSkill(HeroSlimeAbility hero, int idx)
    {
        hero.FillChargesForTest();
        HeroSlimeAbility.UseResult r = hero.TryUseSkill(idx);
        if (r != HeroSlimeAbility.UseResult.Used)
            Debug.LogWarning($"[Ad1] 스킬 발동 실패: {r}");
    }

    void PunchSkillButton()
    {
        if (skillButton == null || !skillButton.gameObject.activeInHierarchy)
            return;
        Transform t = skillButton.transform;
        t.DOKill();
        t.localScale = Vector3.one;
        t.DOPunchScale(Vector3.one * -0.15f, 0.25f, 4).SetUpdate(true);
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
                if (hero.TryUseSkill(idx) == HeroSlimeAbility.UseResult.Used)
                    PunchSkillButton(); // 다시 발동할 때 버튼이 눌리는 모양
            }
            yield return wait;
        }
    }
}
#endif
