using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 다음(또는 지금) wave 일반 적의 방어 타입 안내
// (2026-11-20) 카드 소환 모드: 브레이크타임이 되면 다음 wave 정보를 띄움 → X(closeButton)로 닫기, wave 시작 시 자동으로 닫힘,
// 필드의 일반 적(NormalEnemy)을 누르면 다시 보임 (MinionFieldController.BeginDrag → ShowByEnemyClick)
// 카드 소환 모드가 아니면 이전처럼 wave 시작 시 SHOW_TIME초 동안 보임
public class WaveEnemyInfoPanel : MonoBehaviour
{
    public static WaveEnemyInfoPanel Instance { get; private set; }

    public GameObject obj;
    public DefenceTypePanel defenceTypePanel;
    public Button closeButton; // X 버튼 (비워도 됨)
    public Button infoButton;  // (2026-11-22) i 버튼 → 방어·공격 상성표(DefenceTableCanvas), 지금 보고 있는 방어 타입 행 강조
    // (2026-12-08 사용자) 엘리트·보스를 눌렀을 때만 보이는 안내 "체력이 높고 상태 이상 효과 절반" (씬 Root/StrongEnemyNote, 메뉴 Tools/InGame/Add Strong Enemy Note To WaveEnemyInfoPanel)
    public TMPro.TMP_Text strongEnemyNote;
    // (2026-12-28 사용자) 그 wave(또는 누른 적) 적 특성 + 맵 고유 특성 (씬 Root/EnemyTraitList, 메뉴 Tools/InGame/Add Enemy Trait List To WaveEnemyInfoPanel)
    public EnemyTraitListPanel traitList;
    DefenceType shownDefence;
    // public TMP_Text waveText;
    // public TMP_Text defenceTypeDesc;
    // public Image thumImage;

    void Awake()
    {
        Instance = this;
    }

    void Start()
    {
        obj.SetActive(false);
        if (closeButton != null)
            closeButton.onClick.AddListener(Hide);
        if (infoButton != null)
            infoButton.onClick.AddListener(() => DefenceTableCanvas.Instance?.Open(shownDefence));
        GameEventBus.Subscribe<WaveStartEvent>(OnWaveStartEvent);
        GameEventBus.Subscribe<BreakTimeStartEvent>(OnBreakTimeStartEvent);
    }

    void OnDestroy()
    {
        GameEventBus.Unsubscribe<WaveStartEvent>(OnWaveStartEvent);
        GameEventBus.Unsubscribe<BreakTimeStartEvent>(OnBreakTimeStartEvent);
        if (Instance == this)
            Instance = null;
    }

    const float SHOW_TIME = 10f;
    Coroutine showCo;

    void OnWaveStartEvent(WaveStartEvent e)
    {
        if (GameSetting.USE_WAVE_MINION_OFFER)
        {
            Hide();
            return;
        }
        SetWaveInfo(e.waveIdx);
        StopShowCo();
        showCo = StartCoroutine(ShowCo());
    }

    void OnBreakTimeStartEvent(BreakTimeStartEvent e)
    {
        Show(e.nextWaveIdx);
    }

    // 브레이크타임 = 다음 wave, wave 중 = 지금 wave 정보
    // (2026-12-08) 누른 적이 엘리트·보스면 그 적의 방어 타입 + 강적 안내(strongEnemyNote)
    public void ShowByEnemyClick(Enemy enemy = null)
    {
        GameManager gm = GameManager.Instance;
        if (gm == null || !gm.isPlaying)
            return;
        if (enemy != null && enemy.IsEliteOrBoss)
        {
            StopShowCo();
            shownDefence = enemy.defenceType;
            defenceTypePanel.SetDefenceType(shownDefence);
            SetStrongNote(enemy);
            ShowTraits(EnemyTraitPlan.GetEnemyTraits(enemy));
            obj.SetActive(true);
            return;
        }
        Show(gm.isBreakTime ? gm.breakTimeNextWaveIdx : gm.waveIdx);
    }

    public void Show(int waveIdx)
    {
        StopShowCo();
        SetWaveInfo(waveIdx);
        obj.SetActive(true);
    }

    void SetStrongNote(Enemy enemy)
    {
        if (strongEnemyNote == null)
        {
            if (enemy != null)
                Debug.LogWarning("[WaveEnemyInfoPanel] strongEnemyNote 연결 없음 → 메뉴 Tools/InGame/Add Strong Enemy Note To WaveEnemyInfoPanel");
            return;
        }
        bool on = enemy != null;
        strongEnemyNote.gameObject.SetActive(on);
        if (on)
            strongEnemyNote.text = TranslateManager.GetText(enemy is Boss ? "StrongEnemyNote_Boss" : "StrongEnemyNote_Elite");
    }

    public void Hide()
    {
        StopShowCo();
        obj.SetActive(false);
    }

    void StopShowCo()
    {
        if (showCo != null)
            StopCoroutine(showCo);
        showCo = null;
    }

    // obj를 SHOW_TIME초 동안 보여준 뒤 숨김 (도중에 다시 호출되면 처음부터 다시 셈)
    IEnumerator ShowCo()
    {
        obj.SetActive(true);
        yield return new WaitForSeconds(SHOW_TIME);
        obj.SetActive(false);
        showCo = null;
    }

    // 방어 타입은 wave 번호로 정해지므로 아직 시작 전인 wave도 표시 가능
    public void SetWaveInfo(int w)
    {
        // waveText.text = string.Format(TranslateManager.GetText("WaveEnemyInfo"), w+1);
        shownDefence = GameManager.GetWaveDefenceType(w);
        defenceTypePanel.SetDefenceType(shownDefence);
        SetStrongNote(null);
        // 이번 판 특성 (wave별로 안 바뀜) + 엘리트 wave면 쌍둥이 엘리트
        var traits = new System.Collections.Generic.List<EnemyTraitType>();
        foreach (EnemyTraitType t in EnemyTraitPlan.Current)
        {
            EnemyTraitData d = EnemyTraitDataTable.Get(t);
            if (d != null && (!d.eliteWave || GameManager.GetWaveType(w) == WaveType.Elite))
                traits.Add(t);
        }
        ShowTraits(traits);
    }

    void ShowTraits(System.Collections.Generic.List<EnemyTraitType> traits)
    {
        if (traitList != null)
            traitList.Show(traits);
    }
}
