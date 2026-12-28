using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;

// (2026-12-28 사용자) [마계로 가는 길] 인게임 진행 (규칙·상태 = DemonRoad)
// - 열쇠 2개를 모은 브레이크타임(wave 31 전)에 주 경로 출발 지점의 문(EnemyGate)이 나타나고 손가락 안내(gateHint)
// - 문을 누르면 페이드 → 마계 맵: 배경(normalBackground → demonBackground) + 경로(Resources/StageMap/Stage4) → wave 31부터 계속
// - 처음 한 번 = 이야기: 마계 첫 wave에 아주 강한 적 → 슬라임 체력이 1이 되면 용사 각성(체력 가득, 강한 적은 각성 충격으로 사라짐)
//   그다음부터 = 들어가자마자 각성
// - 각성 = 칸 위 그대로, 용사 그림 변경 + 스킬 각성 (HeroSlimeAbility.Awaken, 2026-12-28 사용자: 경로로 안 나감)
// 씬 오브젝트·연결 = 메뉴 Tools/DemonRoad/Add Demon Road To InGame Scene (DemonRoadSceneBuilder)
public class DemonRoadController : MonoSingleton<DemonRoadController>
{
    [Header("맵 겉모습 (원래 배경 / 마계 배경)")]
    public GameObject normalBackground;
    public GameObject demonBackground;

    [Header("문 안내")]
    [Tooltip("문 위에서 누르라고 움직이는 손가락 (월드 오브젝트). 문이 보일 때만 켜짐")]
    public Transform gateHint;
    public Vector2 gateHintOffset = new Vector2(0.2f, 1.6f);
    [Tooltip("문을 누른 것으로 보는 거리 (문 그림 범위 + 이 값)")]
    public float gateClickPadding = 0.4f;

    [Header("각성 연출")]
    public float awakenFxHold = 1.6f;
    public Color storyTextColor = new Color(1f, 0.35f, 0.4f);
    public Color awakenTextColor = new Color(1f, 0.85f, 0.3f);

    EnemyGate shownGate;
    Stage demonStage;
    bool entering;
    bool storyHpOnePending;

    void OnEnable()
    {
        GameEventBus.Subscribe<WaveStartEvent>(OnWaveStart);
        GameEventBus.Subscribe<BreakTimeStartEvent>(OnBreakTimeStart);
    }

    void OnDisable()
    {
        GameEventBus.Unsubscribe<WaveStartEvent>(OnWaveStart);
        GameEventBus.Unsubscribe<BreakTimeStartEvent>(OnBreakTimeStart);
    }

    void OnBreakTimeStart(BreakTimeStartEvent e) => HideGate();

    void OnWaveStart(WaveStartEvent e)
    {
        HideGate(); // Next를 눌러 문을 지나쳤으면 이번 판은 마계 없이 계속
        if (DemonRoad.StoryActive && e.waveIdx + 1 == DemonRoad.ENTER_WAVE && Slime.Instance != null)
            EffectManager.PlayPopText(Slime.Instance.transform.position + Vector3.up * 1.6f, TranslateManager.GetText("DemonRoad_StoryWarn"), storyTextColor, 2f);
    }

    void Update()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null || !gm.isPlaying)
            return;
        if (storyHpOnePending)
        {
            storyHpOnePending = false;
            Awaken(true);
        }
        if (entering)
            return;
        if (gm.isBreakTime && shownGate == null && DemonRoad.IsGateBreak(gm.breakTimeNextWaveIdx) && !RuneRewardSystem.IsOpen)
            ShowGate();
        if (shownGate != null)
        {
            UpdateGateHint();
            if (IsGateClicked())
                Enter();
        }
    }

    #region 문
    EnemyGate FindMainGate(Stage stage)
    {
        if (stage == null || EnemyFieldController.Instance == null)
            return null;
        Vector2 start = EnemyFieldController.Instance.PathStartPosition;
        EnemyGate best = null;
        float bestDist = float.MaxValue;
        foreach (EnemyGate g in stage.GetComponentsInChildren<EnemyGate>(true))
        {
            float d = ((Vector2)g.transform.position - start).sqrMagnitude;
            if (d < bestDist)
            {
                bestDist = d;
                best = g;
            }
        }
        return best;
    }

    void ShowGate()
    {
        TileManager tm = TileManager.Instance;
        EnemyGate gate = FindMainGate(tm != null ? tm.ActiveStage : null);
        if (gate == null)
        {
            Debug.LogWarning("[DemonRoadController] 주 경로 문(EnemyGate)이 맵에 없음 → 문 없이 바로 진입 안내 불가");
            return;
        }
        shownGate = gate;
        gate.Reveal(true);
        Transform t = gate.transform;
        Vector3 baseScale = t.localScale;
        t.DOKill();
        t.localScale = new Vector3(baseScale.x, 0f, baseScale.z);
        t.DOScaleY(baseScale.y, 0.45f).SetEase(Ease.OutBack).SetLink(gate.gameObject);
        SoundManager.Play(SFXType.RewardGet);
        ToastCanvas.Toast(TranslateManager.GetText("DemonRoad_GateOpened"));
        if (gateHint != null)
            gateHint.gameObject.SetActive(true);
        else
            Debug.LogWarning("[DemonRoadController] 손가락 안내(gateHint) 연결 없음 → 메뉴 Tools/DemonRoad/Add Demon Road To InGame Scene");
    }

    void HideGate()
    {
        if (gateHint != null)
            gateHint.gameObject.SetActive(false);
        if (shownGate == null)
            return;
        shownGate.Reveal(false);
        shownGate = null;
    }

    void UpdateGateHint()
    {
        if (gateHint == null || shownGate == null)
            return;
        float bob = Mathf.Abs(Mathf.Sin(Time.unscaledTime * 4f)) * 0.25f;
        gateHint.position = (Vector2)shownGate.transform.position + gateHintOffset + Vector2.up * bob;
    }

    bool IsGateClicked()
    {
        if (!Input.GetMouseButtonDown(0) || RuneRewardSystem.IsOpen || InGame.LevelUpCanvas.IsBusy)
            return false;
        if (IsPointerOverOverlayUI())
            return false;
        Camera cam = Camera.main;
        if (cam == null)
            return false;
        Vector2 world = cam.ScreenToWorldPoint(Input.mousePosition);
        Bounds b = shownGate.body != null ? shownGate.body.bounds : new Bounds(shownGate.transform.position, Vector3.one);
        b.Expand(gateClickPadding * 2f);
        b.center = new Vector3(b.center.x, b.center.y, 0f);
        return b.Contains(new Vector3(world.x, world.y, 0f));
    }

    // 화면 위 창(Overlay 캔버스)을 누른 경우는 문 클릭이 아님 (칸 캔버스 같은 월드 캔버스는 통과)
    static readonly List<RaycastResult> raycastResults = new List<RaycastResult>();
    static bool IsPointerOverOverlayUI()
    {
        EventSystem es = EventSystem.current;
        if (es == null)
            return false;
        var data = new PointerEventData(es) { position = Input.mousePosition };
        raycastResults.Clear();
        es.RaycastAll(data, raycastResults);
        foreach (RaycastResult r in raycastResults)
        {
            Canvas c = r.gameObject != null ? r.gameObject.GetComponentInParent<Canvas>() : null;
            if (c != null && c.rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay)
                return true;
        }
        return false;
    }
    #endregion

    #region 진입
    void Enter()
    {
        if (entering)
            return;
        entering = true;
        SoundManager.Play(SFXType.Click);
        if (gateHint != null)
            gateHint.gameObject.SetActive(false);
        if (FadeCanvs.Instance == null)
        {
            ApplyEnter();
            AfterEnterFade();
            return;
        }
        FadeCanvs.Instance.FadeOutIn(TranslateManager.GetText("DemonRoad_Name"), ApplyEnter, AfterEnterFade);
    }

    void ApplyEnter()
    {
        HideGate();
        DemonRoad.MarkEntered();
        ApplyDemonMap();
        if (!DemonRoad.StorySeen)
            DemonRoad.StoryActive = true; // 처음 = 마계 첫 wave가 이야기 (각성은 체력 1에서)
        GameEventBus.Publish(new DemonRoadEnteredEvent());
    }

    void AfterEnterFade()
    {
        entering = false;
        if (Slime.Instance != null)
            EffectManager.PlayPopText(Slime.Instance.transform.position + Vector3.up * 1.6f,
                TranslateManager.GetText(DemonRoad.StoryActive ? "DemonRoad_EnterStory" : "DemonRoad_Enter"), storyTextColor, 2f);
        if (!DemonRoad.StoryActive)
            Awaken(false);
    }

    // 마계 겉모습 + 경로 (칸 배치는 그대로)
    public void ApplyDemonMap()
    {
        if (normalBackground != null && demonBackground != null)
        {
            normalBackground.SetActive(false);
            demonBackground.SetActive(true);
        }
        else
            Debug.LogWarning("[DemonRoadController] 배경 연결 없음 → 메뉴 Tools/DemonRoad/Add Demon Road To InGame Scene");

        TileManager tm = TileManager.Instance;
        if (demonStage == null && tm != null)
        {
            Stage prefab = Resources.Load<Stage>(TileManager.STAGE_MAP_PATH + DemonRoad.MAP_INDEX);
            if (prefab != null)
            {
                demonStage = Instantiate(prefab, tm.transform);
                demonStage.name = prefab.name + "_DemonRoutes";
                // 칸은 원래 맵 것을 씀 → 마계 맵의 칸 캔버스는 끔 (경로 지점·문만 씀)
                foreach (Canvas c in demonStage.GetComponentsInChildren<Canvas>(true))
                    c.gameObject.SetActive(false);
            }
            else
                Debug.LogWarning($"[DemonRoadController] 마계 맵 Resources/{TileManager.STAGE_MAP_PATH}{DemonRoad.MAP_INDEX} 없음 → 경로는 원래 맵 그대로");
        }
        if (demonStage != null && EnemyFieldController.Instance != null)
            EnemyFieldController.Instance.SetRouteStage(demonStage);
    }
    #endregion

    #region 각성
    // SlimeHealth: 이야기 중 체력이 1이 됨 (맞는 도중이라 다음 프레임에 처리)
    public void OnStoryHpOne()
    {
        if (DemonRoad.StoryActive)
            storyHpOnePending = true;
    }

    public void Awaken(bool fromStory)
    {
        if (DemonRoad.Awakened)
            return;
        Slime slime = Slime.Instance;
        if (slime == null)
            return;
        DemonRoad.Awakened = true;
        DemonRoad.StoryActive = false;
        if (fromStory)
        {
            DemonRoad.StorySeen = true;
            slime.AddHp(slime.MaxHp);
            EnemyFieldController.Instance?.ClearAllForTest(); // 각성 충격: 이야기의 강한 적은 사라짐 (보상 없음)
        }
        // 칸 위 그대로: 그림 변경 + 스킬 각성 (HeroSlimeAbility.Awaken)
        HeroSlimeAbility hero = slime.abilityInventory != null ? slime.abilityInventory.Get<HeroSlimeAbility>() : null;
        if (hero != null)
        {
            hero.Awaken();
            hero.PlayAwakenFx(awakenFxHold);
        }
        CameraManager.Instance?.Shake(0.6f, 0.5f);
        EffectManager.PlayPopText(slime.transform.position + Vector3.up * 1.6f, TranslateManager.GetText("DemonRoad_Awaken"), awakenTextColor, 2f);
    }

    // 이어하기: 마계에 들어간 판을 브레이크타임으로 복구 (GameSnapshot.Apply 끝)
    public void RestoreEntered()
    {
        ApplyDemonMap();
        if (!DemonRoad.StorySeen)
        {
            DemonRoad.StoryActive = true; // 이야기를 아직 못 봄 → 다음 wave가 이야기
            return;
        }
        Awaken(false);
    }
    #endregion
}

public class DemonRoadEnteredEvent { }
