using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

// (2026-12-02) 멀티 보기 = 다른 유저 판을 "실제로 진행되는 것처럼" 다시 그림 → 전용 카메라(viewCamera)가 찍어 RawImage로 보여 줌
// - 내 판과 떨어진 곳(worldOffset)에 같은 스테이지 맵을 복사하고, 서버에서 받은 판 배치(MultiBoard)대로 미니언·슬라임·룬·막힌 칸을 놓음
// - 그 유저가 wave 중이면(breakTime = false) 그 wave의 적(방어 타입·엘리트·보스 그림 = 실제 규칙)이 경로를 따라 나오고, 미니언·슬라임이 탄을 쏘아 잡음
//   (상대 기기의 전투를 그대로 받는 게 아니라 판 배치로 다시 연출. 적 체력·피해는 보기용 계산)
// - 속도 = 항상 1배속 (내 게임 배속·일시정지와 무관 = unscaled time, 애니메이션도 UnscaledTime)
// - 게임 프리팹(맵·미니언·적 그림)을 복사한 뒤 게임 스크립트를 떼어 그림만 남김(SpectateClone) → 내 게임 시스템(이벤트·풀·처치 보상)에 영향 없음
// - (2026-12-02) 용사 스킬: 서버 lastSkill 번호가 바뀌면 그 자리(위치 지정 스킬 = 누른 곳, 아니면 슬라임)에 범위 원·고리·스킬 이름 + 범위 안 적 피해 (보기용)
// 씬 = MultiGameUI 씬 루트 SpectateWorld (메뉴 Tools/Multi/Replace Spectate Board With Camera View), 카메라 설정·거리 값은 인스펙터에서
public class MultiSpectateWorld : MonoBehaviour
{
    public Camera viewCamera;
    [Tooltip("내 판에서 떨어진 거리 (보기 카메라에 내 판이 안 찍히게)")]
    public Vector3 worldOffset = new Vector3(5000f, 0f, 0f);
    [Tooltip("맵 바깥 여백 (월드 단위)")]
    public float viewPadding = 0.4f;
    [Tooltip("(2026-12-20 사용자) 켜면 내 실제 화면과 같은 크기·자리로 찍음 (끄면 맵 전체가 들어오게 맞춤 = 예전, 아래 여백 값 사용)")]
    public bool matchMainCamera = true;
    [Tooltip("(2026-12-13 사용자) 칸·경로 위에 서 있는 그림(적·미니언·도착 지점) 몫 여백 (월드 단위, 사방). 크게 = 판이 작아지고 가장자리가 안 잘림")]
    public float edgeMargin = 1.1f;
    [Tooltip("같이 복사해 보여 줄 InGame 씬 오브젝트 이름 (배경 등, 켜져 있는 것만)")]
    public string[] extraSceneObjectNames;

    [Header("연출 (보기용)")]
    public float bulletSpeed = 12f;
    public float slimeAttackInterval = 1f;
    public float slimeAttackRange = 2.5f;
    public float normalSpeed = 2.6f;
    public float eliteSpeed = 0.8f;
    public float bossSpeed = 0.6f;
    public float levelTextHeight = 0.95f;
    [Tooltip("위치 지정이 아닌 스킬 연출 반경 (슬라임 주변)")]
    public float selfSkillRadius = 2.5f;
    public float skillFxTime = 0.9f;

    public bool IsShowing { get; private set; }
    // 확인용 (테스트)
    public int MinionCount => minions.Count;
    public int EnemyCount => enemies.Count(e => !e.dead);
    public bool HasSlime => slime?.go != null;
    public bool IsWaveRunning => IsShowing && !breakTime && !ended;
    public int SkillFxCount { get; private set; } // 지금까지 연출한 스킬 수
    public int BlockedTileCount { get; private set; } // 보이는 막힌 칸 수

    Transform root;     // 보기 월드 (worldOffset)
    Transform staging;  // 복사 직후 스크립트를 떼는 곳 (꺼 둠 → 복사본 Awake 안 불림)
    bool built;
    Bounds viewBounds;
    Vector3 stageOrigin; // 보기 월드 맵 원점 (스킬 위치 = 이 기준)
    const int SKILL_UNKNOWN = int.MinValue;
    int lastSkillSeq = SKILL_UNKNOWN;
    readonly List<TimedFx> fxs = new List<TimedFx>();
    class TimedFx { public GameObject go; public float life, t; public Action<float> update; }
    readonly Dictionary<Vector2Int, TileView> tiles = new Dictionary<Vector2Int, TileView>();
    readonly List<List<Vector3>> routes = new List<List<Vector3>>();
    readonly Dictionary<Vector2Int, MinionView> minions = new Dictionary<Vector2Int, MinionView>();
    readonly List<EnemyView> enemies = new List<EnemyView>();
    readonly List<BulletView> bullets = new List<BulletView>();
    SlimeView slime;
    RawImage target;
    RenderTexture rt;

    // 진행 상태 (서버에서 받은 그 유저 상황)
    int wave;
    bool breakTime = true;
    bool ended;
    int spawnedNormals;
    float spawnTimer;
    int routeCursor;

    class TileView { public RectTransform rt; public Image image; public Sprite baseSprite; public Color baseColor; public Image glyph; }
    class MinionView { public string sig; public GameObject go; public Animator anim; public float interval, range, timer, damage; public Color color; public int sortLayer, sortOrder; }
    class SlimeView { public string heroKey; public GameObject go; public Vector2Int cell; public float timer; public float damage; }
    class EnemyView { public GameObject go; public Animator anim; public List<Vector3> route; public int idx; public float speed, hp; public bool dead; public float deadTimer; public Vector3 HitPos => go.transform.position + Vector3.up * 0.4f; }
    class BulletView { public GameObject go; public EnemyView target; public Vector3 lastPos; public float damage; }

    static readonly int WALK = Animator.StringToHash("Walk");
    static readonly int DEAD = Animator.StringToHash("Dead");
    static readonly int ATTACK = Animator.StringToHash("Attack");

    void Awake()
    {
        if (viewCamera != null)
            viewCamera.enabled = false;
    }

    void OnDestroy()
    {
        if (rt != null)
        {
            rt.Release();
            Destroy(rt);
        }
    }

    // ---- 보이기 / 숨기기
    // sourceCamera = 내 메인 카메라 (배경색) / view = 찍은 화면을 보여 줄 RawImage
    public void Show(MultiPlayerState p, Camera sourceCamera, RawImage view)
    {
        if (!EnsureBuilt())
            return;
        target = view;
        ClearActors();
        wave = 0;
        breakTime = true;
        ended = false;
        lastSkillSeq = SKILL_UNKNOWN; // 열기 전에 쓴 스킬은 연출 안 함
        IsShowing = true;
        root.gameObject.SetActive(true);
        RebuildTileLayout();
        SetupCamera(sourceCamera);
        Apply(p);
    }

    // (2026-12-24) 복사한 맵은 꺼진 채 만들어져 칸 위치(GridLayoutGroup)가 아직 계산 전 →
    //   처음 열 때 바로 칸 위치를 읽으면 미니언이 엉뚱한 자리에 놓였음. 켠 직후 칸 배치를 바로 계산
    void RebuildTileLayout()
    {
        if (root == null)
            return;
        foreach (LayoutGroup g in root.GetComponentsInChildren<LayoutGroup>(true))
            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)g.transform);
        Canvas.ForceUpdateCanvases();
    }

    public void Hide()
    {
        IsShowing = false;
        ClearActors();
        if (root != null)
            root.gameObject.SetActive(false);
        if (viewCamera != null)
            viewCamera.enabled = false;
    }

    // 서버 상황이 바뀔 때마다 (방 구독·보기 창을 열 때 서버에서 받은 값)
    public void Apply(MultiPlayerState p)
    {
        if (!IsShowing || p == null)
            return;
        ApplyBoard(ParseBoard(p.board), p.heroKey, p.slimeLv, p.ai, p.uid);
        ended = p.ended;
        bool newWave = !p.breakTime && (p.wave != wave || breakTime);
        wave = p.wave;
        breakTime = p.breakTime;
        if (newWave)
            StartWave();
        ApplySkill(p);
    }

    // ---- 용사 스킬 (lastSkill 번호가 바뀌면 연출)
    void ApplySkill(MultiPlayerState p)
    {
        if (!MultiGame.TryParseSkill(p.lastSkill, out int seq, out PlayRecord.SkillUse use))
        {
            if (lastSkillSeq == SKILL_UNKNOWN)
                lastSkillSeq = 0; // 아직 안 씀 → 다음 사용부터 연출
            return;
        }
        if (seq == lastSkillSeq)
            return;
        bool first = lastSkillSeq == SKILL_UNKNOWN;
        lastSkillSeq = seq;
        if (!first)
            PlaySkill(p.heroKey, use);
    }

    void PlaySkill(string heroKey, PlayRecord.SkillUse use)
    {
        HeroSlimeAbility hero = FindHero(heroKey);
        Color color = hero != null ? hero.energyColor : new Color(1f, 0.85f, 0.3f);
        color.a = 1f;
        Vector3 center = use.hasPos || slime?.go == null ? stageOrigin + new Vector3(use.x, use.y, 0f) : slime.go.transform.position;
        float radius = use.radius > 0f ? use.radius : use.hasPos ? 1.5f : selfSkillRadius;
        SkillFxCount++;

        // 범위 원 (반투명) → 사라짐
        var disc = new GameObject("SkillArea").AddComponent<SpriteRenderer>();
        disc.transform.SetParent(root, false);
        disc.transform.position = center;
        disc.sprite = SpectateClone.DotSprite;
        disc.sortingLayerName = HeroSkillVisual.SORTING_LAYER;
        disc.sortingOrder = HeroSkillVisual.SORTING_ORDER - 1;
        AddFx(disc.gameObject, skillFxTime, t =>
        {
            disc.transform.localScale = Vector3.one * radius * 2f * Mathf.Lerp(0.7f, 1f, Mathf.Min(1f, t * 3f));
            disc.color = new Color(color.r, color.g, color.b, 0.35f * (1f - t));
        });
        // 고리 2개가 퍼짐
        for (int i = 0; i < 2; i++)
        {
            float delay = i * 0.15f;
            LineRenderer ring = HeroSkillVisual.CreateLine("SkillRing", color, 0.1f, true, root);
            AddFx(ring.gameObject, skillFxTime, t =>
            {
                float k = Mathf.Clamp01((t * skillFxTime - delay) / Mathf.Max(0.01f, skillFxTime - delay));
                HeroSkillVisual.SetCircle(ring, center, radius * Mathf.Lerp(0.4f, 1.1f, k));
                HeroSkillVisual.SetAlpha(ring, color, k <= 0f ? 0f : 1f - k);
            });
        }
        // 스킬 이름 (슬라임 머리 위, 없으면 스킬 자리)
        string name = SkillName(hero, use.skill);
        if (!string.IsNullOrEmpty(name))
        {
            Vector3 at = (slime?.go != null ? slime.go.transform.position : center) + Vector3.up * 1.3f;
            var tmp = CreateOutlinedText("SkillName", root);
            var go = tmp.gameObject;
            tmp.text = $"{name}!";
            tmp.fontSize = 4f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.rectTransform.sizeDelta = new Vector2(8f, 1f);
            MeshRenderer mr = tmp.GetComponent<MeshRenderer>();
            mr.sortingLayerName = HeroSkillVisual.SORTING_LAYER;
            mr.sortingOrder = HeroSkillVisual.SORTING_ORDER + 10;
            AddFx(go, 1.3f, t =>
            {
                go.transform.position = at + Vector3.up * (0.6f * t);
                tmp.color = new Color(color.r, color.g, color.b, t < 0.7f ? 1f : 1f - (t - 0.7f) / 0.3f);
            });
        }
        if (use.hasPos && EffectManager.Instance != null)
            EffectManager.Instance.Play(EffectType.Explosion, center);
        // 범위 안 적 피해 (보기용)
        float damage = 4f + wave * 0.5f;
        foreach (EnemyView e in enemies.ToList())
            if (!e.dead && e.go != null && ((Vector2)(e.go.transform.position - center)).sqrMagnitude <= radius * radius)
                Hit(e, damage);
    }

    static string SkillName(HeroSlimeAbility hero, int idx)
    {
        if (hero != null)
            try { return hero.GetSkillName(idx); }
            catch (Exception) { }
        return idx == HeroSlimeAbility.COMMON_SKILL_INDEX ? HeroSlimeAbility.COMMON_SKILL_NAME : HeroSlimeAbility.GetSkillStageName(idx);
    }

    void AddFx(GameObject go, float life, Action<float> update)
    {
        var fx = new TimedFx { go = go, life = Mathf.Max(0.01f, life), update = update };
        update(0f);
        fxs.Add(fx);
    }

    void UpdateFx(float dt)
    {
        for (int i = fxs.Count - 1; i >= 0; i--)
        {
            TimedFx fx = fxs[i];
            if (fx.go == null)
            {
                fxs.RemoveAt(i);
                continue;
            }
            fx.t += dt;
            float k = Mathf.Clamp01(fx.t / fx.life);
            fx.update(k);
            if (k >= 1f)
            {
                Destroy(fx.go);
                fxs.RemoveAt(i);
            }
        }
    }

    static MultiBoard ParseBoard(string text) => MultiBoard.Parse(text); // (2026-12-20) 짧은 형식·예전 JSON 모두

    // ---- 맵 복사 (한 번)
    bool EnsureBuilt()
    {
        if (built)
            return true;
        TileManager tm = TileManager.Instance;
        Stage myStage = tm != null ? tm.ActiveStage : null;
        if (myStage == null)
        {
            Debug.LogWarning("[MultiSpectateWorld] 내 스테이지 맵 없음 → 보기 화면 못 만듦");
            return false;
        }
        built = true;
        root = new GameObject("SpectateWorldRoot").transform;
        root.SetParent(transform, false);
        root.position = Vector3.zero;
        staging = new GameObject("Staging").transform;
        staging.SetParent(transform, false);
        staging.gameObject.SetActive(false);

        Stage prefab = TileManager.LoadStagePrefab(TileManager.GetWantedMapIndex(tm.testMapIndex));
        Stage map = Instantiate(prefab, staging);
        map.transform.SetPositionAndRotation(myStage.transform.position + worldOffset, myStage.transform.rotation);
        map.transform.localScale = myStage.transform.lossyScale;
        foreach (Tile t in map.GetComponentsInChildren<Tile>(true))
        {
            Image img = t.GetComponent<Image>();
            tiles[t.index] = new TileView { rt = t.transform as RectTransform, image = img, baseSprite = img != null ? img.sprite : null, baseColor = img != null ? img.color : Color.white };
        }
        if (map.routes != null)
            foreach (StageRoute r in map.routes)
            {
                Transform[] pts = r?.GetValidPoints();
                if (pts != null && pts.Length >= 2)
                    routes.Add(pts.Select(x => Flat(x.position)).ToList());
            }
        if (routes.Count == 0 && EnemyFieldController.Instance != null)
            foreach (List<Vector2> r in EnemyFieldController.Instance.GetRoutes())
                if (r.Count >= 2)
                    routes.Add(r.Select(v => (Vector3)v + worldOffset).ToList());
        GameObject mapGo = map.gameObject; // Strip이 Stage 컴포넌트를 지우므로 먼저 잡아 둠
        SpectateClone.Strip(mapGo);
        mapGo.transform.SetParent(root, true);

        if (extraSceneObjectNames != null)
            foreach (string n in extraSceneObjectNames)
            {
                GameObject src = string.IsNullOrEmpty(n) ? null : GameObject.Find(n);
                if (src == null)
                    continue;
                GameObject copy = Clone(src);
                copy.transform.SetPositionAndRotation(src.transform.position + worldOffset, src.transform.rotation);
                copy.transform.localScale = src.transform.lossyScale;
            }

        stageOrigin = myStage.transform.position + worldOffset;
        viewBounds = myStage.GetWorldBounds();
        viewBounds.center += worldOffset;
        root.gameObject.SetActive(false);
        return true;
    }

    static Vector3 Flat(Vector3 v) => new Vector3(v.x, v.y, 0f);

    // 게임 프리팹 복사 → 스크립트 떼기 → 보기 월드로
    GameObject Clone(GameObject source, Transform parent = null)
    {
        GameObject go = Instantiate(source, staging);
        SpectateClone.Strip(go);
        go.transform.SetParent(parent != null ? parent : root, false);
        foreach (Animator a in go.GetComponentsInChildren<Animator>(true))
        {
            a.updateMode = AnimatorUpdateMode.UnscaledTime; // 1배속 (내 게임 배속과 무관)
            a.applyRootMotion = false;
            a.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        }
        return go;
    }

    void SetupCamera(Camera source)
    {
        if (viewCamera == null || target == null)
        {
            Debug.LogWarning("[MultiSpectateWorld] viewCamera·RawImage 없음 — 메뉴 Tools/Multi/Replace Spectate Board With Camera View");
            return;
        }
        Rect r = target.rectTransform.rect;
        Canvas canvas = target.canvas;
        float scale = canvas != null ? canvas.scaleFactor : 1f;
        float pxW = Mathf.Max(1f, r.width * scale), pxH = Mathf.Max(1f, r.height * scale); // 화면에 보이는 크기 (픽셀)
        // (2026-12-20) 2048을 넘으면 가로·세로를 같은 비율로 줄임 (따로 자르면 비율이 어긋나 늘어나 보였음)
        float fit = Mathf.Min(1f, 2048f / Mathf.Max(pxW, pxH));
        int w = Mathf.Max(256, Mathf.RoundToInt(pxW * fit));
        int h = Mathf.Max(256, Mathf.RoundToInt(pxH * fit));
        if (rt == null || rt.width != w || rt.height != h)
        {
            if (rt != null)
            {
                rt.Release();
                Destroy(rt);
            }
            rt = new RenderTexture(w, h, 16) { name = "SpectateView" };
        }
        viewCamera.targetTexture = rt;
        target.texture = rt;
        viewCamera.orthographic = true;
        viewCamera.clearFlags = CameraClearFlags.SolidColor;
        if (source != null)
            viewCamera.backgroundColor = source.backgroundColor;
        float aspect = pxW / pxH;
        if (matchMainCamera && source != null && source.orthographic && Screen.height > 0)
        {
            // (2026-12-20 사용자) 실제 화면과 같은 크기: 내 메인 카메라가 화면 1픽셀에 담는 월드 크기 그대로,
            //   보기 화면(RawImage) 자리에 내 화면에서 보이던 곳 (+ worldOffset) → 미니언·용사·적·칸이 실제 화면과 같은 크기·자리
            float unitsPerPixel = source.orthographicSize * 2f / Screen.height;
            Canvas rootCanvas = canvas != null ? canvas.rootCanvas : null;
            Camera uiCam = rootCanvas != null && rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay ? rootCanvas.worldCamera : null;
            Vector2 screenCenter = RectTransformUtility.WorldToScreenPoint(uiCam, target.rectTransform.TransformPoint(r.center));
            Vector3 world = source.ScreenToWorldPoint(new Vector3(screenCenter.x, screenCenter.y, Mathf.Abs(source.transform.position.z)));
            viewCamera.transform.position = new Vector3(world.x + worldOffset.x, world.y + worldOffset.y, -10f);
            viewCamera.orthographicSize = unitsPerPixel * pxH * 0.5f;
        }
        else
        {
            Vector3 c = viewBounds.center;
            viewCamera.transform.position = new Vector3(c.x, c.y, -10f);
            float ey = viewBounds.extents.y + edgeMargin, ex = viewBounds.extents.x + edgeMargin;
            viewCamera.orthographicSize = Mathf.Max(ey, ex / aspect) + viewPadding;
        }
        viewCamera.enabled = true;
    }

    // ---- 판 배치
    void ApplyBoard(MultiBoard board, string heroKey, int slimeLv, bool ai, string uid)
    {
        var cells = new Dictionary<Vector2Int, MultiBoard.Cell>();
        if (board != null)
            foreach (MultiBoard.Cell c in board.cells)
                cells[new Vector2Int(c.x, c.y)] = c;

        TileManager tm = TileManager.Instance;
        // (2026-12-13 사용자) 막힌 칸: 유저가 보낸 판에 막힌 칸이 있으면 그대로(용사 강화로 풀린 칸 반영),
        //   AI(다른 판 기록 재생)·막힌 칸 정보가 없는 판(가짜 서버 봇) = 그 유저 uid 시드 막힌 칸 (미니언·슬라임이 있는 칸은 뺌, 2026-12-29 유저마다 다름)
        HashSet<Vector2Int> roomBlocked = null;
        if (ai || !cells.Values.Any(c => c.blocked))
        {
            List<Vector2Int> room = TileManager.RoomBlockedIndices(tm != null ? tm.tiles : null, GameSetting.BLOCKED_TILE_COUNT, uid);
            if (room != null)
                roomBlocked = new HashSet<Vector2Int>(room.Where(i => !cells.TryGetValue(i, out MultiBoard.Cell c) || (string.IsNullOrEmpty(c.minion) && !c.slime)));
        }
        BlockedTileCount = 0;
        foreach (var kv in tiles)
        {
            TileView tv = kv.Value;
            cells.TryGetValue(kv.Key, out MultiBoard.Cell cell);
            bool blocked = roomBlocked != null ? roomBlocked.Contains(kv.Key) : cell != null && cell.blocked;
            if (blocked)
                BlockedTileCount++;
            bool hasRune = cell != null && !string.IsNullOrEmpty(cell.rune);
            if (tv.image != null)
            {
                Sprite baseSprite = tm != null && tm.baseTile != null ? tm.baseTile : tv.baseSprite;
                tv.image.sprite = blocked && tm != null && tm.breakTile != null ? tm.breakTile : baseSprite;
                tv.image.color = hasRune ? TileRune.GetLevelColor(Mathf.Max(1, cell.runeLv)) : tv.baseColor;
            }
            SetGlyph(tv, hasRune ? cell.rune : null);
        }

        // 미니언: 칸마다 (종·레벨·진화)가 바뀐 곳만 다시 만듦
        foreach (Vector2Int key in minions.Keys.ToList())
        {
            cells.TryGetValue(key, out MultiBoard.Cell cell);
            if (cell == null || string.IsNullOrEmpty(cell.minion) || minions[key].sig != Sig(cell))
            {
                if (minions[key].go != null)
                    Destroy(minions[key].go);
                minions.Remove(key);
            }
        }
        foreach (MultiBoard.Cell cell in cells.Values)
            if (!string.IsNullOrEmpty(cell.minion) && !minions.ContainsKey(new Vector2Int(cell.x, cell.y)))
                CreateMinion(cell);
        // 이미 있는 미니언도 칸 자리로 다시 맞춤 (칸 위치가 늦게 계산돼도 다음 반영 때 바로잡힘)
        foreach (var kv in minions)
            if (kv.Value.go != null && tiles.TryGetValue(kv.Key, out TileView mtv) && mtv.rt != null)
                kv.Value.go.transform.position = Flat(mtv.rt.position);

        MultiBoard.Cell slimeCell = cells.Values.FirstOrDefault(c => c.slime);
        if (slimeCell == null)
        {
            if (slime?.go != null)
                Destroy(slime.go);
            slime = null;
        }
        else
        {
            if (slime == null || slime.heroKey != (heroKey ?? ""))
            {
                if (slime?.go != null)
                    Destroy(slime.go);
                slime = CreateSlime(heroKey ?? "");
            }
            if (slime != null)
            {
                slime.cell = new Vector2Int(slimeCell.x, slimeCell.y);
                slime.damage = 1f + slimeLv * 0.4f;
                if (slime.go != null && tiles.TryGetValue(slime.cell, out TileView tv))
                    slime.go.transform.position = Flat(tv.rt.position);
                else if (slime.go != null)
                    Debug.LogWarning($"[MultiSpectateWorld] 슬라임 칸 {slime.cell}이 보기 맵에 없음 (칸 {tiles.Count}개)");
            }
        }
    }

    static string Sig(MultiBoard.Cell c) => $"{c.minion}:{c.lv}:{c.evolved}";

    void SetGlyph(TileView tv, string runeKey)
    {
        RuneData rd = runeKey != null && RuneManager.Instance != null ? RuneManager.Instance.GetRuneData(runeKey) : null;
        if (rd == null || rd.thum == null)
        {
            if (tv.glyph != null)
                tv.glyph.gameObject.SetActive(false);
            return;
        }
        if (tv.glyph == null && tv.rt != null)
        {
            var go = new GameObject("RuneGlyph", typeof(RectTransform), typeof(Image));
            var grt = (RectTransform)go.transform;
            grt.SetParent(tv.rt, false);
            grt.anchorMin = new Vector2(0.15f, 0.15f);
            grt.anchorMax = new Vector2(0.85f, 0.85f);
            grt.offsetMin = grt.offsetMax = Vector2.zero;
            tv.glyph = go.GetComponent<Image>();
            tv.glyph.raycastTarget = false;
            tv.glyph.preserveAspect = true;
        }
        if (tv.glyph == null)
            return;
        tv.glyph.gameObject.SetActive(true);
        tv.glyph.sprite = rd.thum;
    }

    void CreateMinion(MultiBoard.Cell cell)
    {
        var key = new Vector2Int(cell.x, cell.y);
        if (!tiles.TryGetValue(key, out TileView tv) || MinionManager.Instance == null
            || !MinionManager.Instance.minionDataDic.TryGetValue(cell.minion, out MinionData md) || md.prefab == null)
            return;
        GameObject go = Clone(md.prefab.gameObject);
        go.name = $"Spectate_{cell.minion}";
        go.SetActive(true); // (2026-12-13) 미니언 프리팹은 루트가 꺼진 채 저장됨(풀에서 꺼낼 때 켬) → 복사본도 꺼져 있어 안 보였음
        go.transform.position = Flat(tv.rt.position);
        go.transform.localScale = md.prefab.transform.localScale;
        foreach (Transform t in go.GetComponentsInChildren<Transform>(true))
            if (t.name == "Range") // 사거리 표시 (게임에선 스크립트가 숨김)
                t.gameObject.SetActive(false);
        SpriteRenderer body = go.GetComponentsInChildren<SpriteRenderer>(true).FirstOrDefault(s => s.name == "Body")
            ?? go.GetComponentsInChildren<SpriteRenderer>(true).FirstOrDefault(s => s.sprite != null);
        if (cell.evolved)
        {
            Sprite evolvedSprite = md.GetEvolvedSprite(); // (2026-12-06) 판 배치엔 갈래가 없음 → 기본 진화 그림
            if (body != null && evolvedSprite != null)
                body.sprite = evolvedSprite;
            Transform r = go.transform.Find("Root");
            if (r != null)
                r.localScale *= Minion.EVOLVED_BODY_SCALE;
        }
        int mergeLv = Mathf.Max(0, cell.lv - 1);
        float atkSpeed = md.GetBaseStat(StatType.AttackSpeed)?.GetValue<float>(mergeLv) ?? GameSetting.ATTACK_SPEED_PER_SECOND;
        float range = md.GetBaseStat(StatType.AttackRange)?.GetValue<float>(mergeLv) ?? 2.5f;
        ColorUtility.TryParseHtmlString(MinionOfferCardInfo.GetAttackTypeColor(md.attackType), out Color color);
        var view = new MinionView
        {
            sig = Sig(cell),
            go = go,
            anim = go.GetComponentsInChildren<Animator>(true).FirstOrDefault(a => HasTrigger(a, ATTACK)),
            interval = Mathf.Clamp(GameSetting.ATTACK_SPEED_PER_SECOND / Mathf.Max(1f, atkSpeed), 0.2f, 4f),
            range = Mathf.Max(1f, range),
            timer = UnityEngine.Random.Range(0f, 0.5f),
            damage = cell.lv * (cell.evolved ? 1.5f : 1f),
            color = color,
            sortLayer = body != null ? body.sortingLayerID : 0,
            sortOrder = body != null ? body.sortingOrder + 20 : 100,
        };
        AddLevelText(go.transform, cell.lv, view.sortLayer, view.sortOrder + 5);
        minions[key] = view;
    }

    static bool HasTrigger(Animator a, int hash)
    {
        if (a == null || a.runtimeAnimatorController == null)
            return false;
        foreach (AnimatorControllerParameter p in a.parameters)
            if (p.nameHash == hash && p.type == AnimatorControllerParameterType.Trigger)
                return true;
        return false;
    }

    // (2026-12-13) 검은 외곽선 글씨. 부모가 꺼져 있으면 TextMeshPro.Awake가 안 돌아 외곽선 설정에서 NullReference
    //   → 켜진 상태(씬 맨 위)에서 만들고 외곽선을 넣은 뒤 부모로 옮김
    static TextMeshPro CreateOutlinedText(string name, Transform parent)
    {
        var go = new GameObject(name);
        var tmp = go.AddComponent<TextMeshPro>();
        tmp.outlineWidth = 0.25f;
        tmp.outlineColor = Color.black;
        go.transform.SetParent(parent, false);
        return tmp;
    }

    // 머리 위 "Lv3" (작은 글씨)
    void AddLevelText(Transform parent, int lv, int sortLayer, int sortOrder)
    {
        var tmp = CreateOutlinedText("LvText", parent);
        tmp.transform.localPosition = new Vector3(0f, levelTextHeight, 0f);
        tmp.text = $"Lv{lv}";
        tmp.fontSize = 2.6f;
        tmp.fontStyle = FontStyles.Bold;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = lv >= MinionData.MAX_MERGE_LEVEL + 1 ? new Color(1f, 0.85f, 0.3f) : Color.white;
        tmp.rectTransform.sizeDelta = new Vector2(2f, 0.6f);
        MeshRenderer mr = tmp.GetComponent<MeshRenderer>();
        mr.sortingLayerID = sortLayer;
        mr.sortingOrder = sortOrder;
    }

    SlimeView CreateSlime(string heroKey)
    {
        Slime mine = Slime.Instance;
        if (mine == null)
            return null;
        Transform src = mine.bodyRootTr != null ? mine.bodyRootTr : mine.transform;
        GameObject go = Clone(src.gameObject);
        go.name = "Spectate_Slime";
        // (2026-12-03) 그림은 왼쪽을 봄 → 보기 화면 슬라임은 오른쪽을 보게 x만 뒤집음 (내 슬라임이 지금 보는 방향과 무관)
        go.transform.localScale = new Vector3(-Mathf.Abs(src.lossyScale.x), Mathf.Abs(src.lossyScale.y), 1f);
        SpriteRenderer body = go.GetComponentsInChildren<SpriteRenderer>(true).FirstOrDefault(s => s.sprite != null);
        HeroSlimeAbility myHero = mine.abilityInventory != null ? mine.abilityInventory.Get<HeroSlimeAbility>() : null;
        Sprite defaultSprite = myHero != null && myHero.OriginalBodySprite != null ? myHero.OriginalBodySprite : body != null ? body.sprite : null;
        Sprite heroSprite = FindHeroSprite(heroKey);
        foreach (SpriteRenderer sr in go.GetComponentsInChildren<SpriteRenderer>(true))
            sr.color = new Color(1f, 1f, 1f, sr.color.a); // 내 용사 에너지 색 입힌 것 지움
        if (body != null)
            body.sprite = heroSprite != null ? heroSprite : defaultSprite;
        // (2026-12-13) 몸 그림 애니메이션이 자기 위치를 덮어써(통통 튀기) 칸에 놓아도 원점에 있었음 → 빈 부모를 칸에 놓고 그 아래에
        var holder = new GameObject("Spectate_Slime").transform;
        holder.SetParent(root, false);
        go.name = "Body";
        go.transform.SetParent(holder, false);
        go.transform.localPosition = Vector3.zero;
        return new SlimeView { heroKey = heroKey, go = holder.gameObject };
    }

    static Sprite FindHeroSprite(string heroKey) => FindHero(heroKey)?.heroSprite;

    // 용사 프리팹 (heroKey = HeroData key)
    static HeroSlimeAbility FindHero(string heroKey)
    {
        if (string.IsNullOrEmpty(heroKey) || SlimeGrowthSetting.Instance == null || SlimeGrowthSetting.Instance.heroAbilities == null)
            return null;
        foreach (AbilityData ad in SlimeGrowthSetting.Instance.heroAbilities)
            if (ad != null && ad.prefab is HeroSlimeAbility hero && hero.HeroDataKey == heroKey)
                return hero;
        return null;
    }

    // ---- 적
    void StartWave()
    {
        spawnedNormals = 0;
        spawnTimer = 0f;
        int waveIdx = Mathf.Max(0, wave - 1);
        WaveType type = GameManager.GetWaveType(waveIdx);
        DefenceType def = GameManager.GetWaveDefenceType(waveIdx);
        if (type == WaveType.Elite)
            SpawnEnemy(EnemyType.Elite, EnemyBodySkin.GetElitePrefab(def, waveIdx), MainRoute(), eliteSpeed, 30f + wave * 1.5f, def);
        else if (type == WaveType.Boss)
            SpawnEnemy(EnemyType.Boss, EnemyBodySkin.GetBossPrefab(StageOrder), MainRoute(), bossSpeed, 150f + wave * 6f, DefenceType.Normal);
    }

    static int StageOrder => GameManager.Instance != null && GameManager.Instance.stageData != null ? GameManager.Instance.stageData.order : MultiGame.MULTI_STAGE_ORDER;
    List<Vector3> MainRoute() => routes.Count > 0 ? routes[0] : null;
    List<Vector3> NextRoute() => routes.Count == 0 ? null : routes[routeCursor++ % routes.Count];

    void UpdateSpawn(float dt)
    {
        if (breakTime || ended || wave <= 0)
            return;
        int waveIdx = wave - 1;
        WaveType type = GameManager.GetWaveType(waveIdx);
        int count = type == WaveType.Boss ? (GameManager.IsLastWave(waveIdx) ? GameSetting.FINAL_BOSS_WAVE_NORMAL_COUNT : 0) : MultiGame.WaveEnemyCount; // (2026-12-13) 멀티 = 15마리
        if (spawnedNormals >= count)
            return;
        float interval = type == WaveType.Boss ? GameSetting.FINAL_BOSS_WAVE_SPAWN_INTERVAL : GameSetting.ENEMY_SPAWN_INTERVAL;
        spawnTimer -= dt;
        if (spawnTimer > 0f)
            return;
        spawnTimer = interval;
        spawnedNormals++;
        DefenceType def = GameManager.GetWaveDefenceType(waveIdx);
        SpawnEnemy(EnemyType.Normal, EnemyBodySkin.GetPrefab(def, waveIdx), NextRoute(), normalSpeed, 2f + wave * 0.35f, def);
    }

    // 게임 적 프리팹의 EnemyBody 위치·크기 (그림을 그 아래에 넣는 것과 같게)
    readonly Dictionary<EnemyType, (Vector3 pos, Vector3 scale)> bodyFrames = new Dictionary<EnemyType, (Vector3, Vector3)>();

    (Vector3 pos, Vector3 scale) GetBodyFrame(EnemyType type, DefenceType def)
    {
        if (bodyFrames.TryGetValue(type, out var f))
            return f;
        f = (Vector3.zero, Vector3.one);
        StageData sd = GameManager.Instance != null ? GameManager.Instance.stageData : null;
        Enemy prefab = sd == null ? null : type == EnemyType.Boss ? sd.boss : sd.GetEnemyPrefab(type, def);
        if (prefab != null)
            foreach (Transform t in prefab.GetComponentsInChildren<Transform>(true))
                if (t.name == "EnemyBody")
                {
                    f = (t.position - prefab.transform.position, t.lossyScale);
                    break;
                }
        bodyFrames[type] = f;
        return f;
    }

    void SpawnEnemy(EnemyType type, GameObject skin, List<Vector3> route, float speed, float hp, DefenceType def)
    {
        if (skin == null || route == null || route.Count < 2)
            return;
        var go = new GameObject($"Spectate_{type}");
        go.transform.SetParent(root, false);
        go.transform.position = route[0];
        var (pos, scale) = GetBodyFrame(type, def);
        var bodyTr = new GameObject("EnemyBody").transform;
        bodyTr.SetParent(go.transform, false);
        bodyTr.localPosition = pos;
        bodyTr.localScale = scale;
        GameObject body = Clone(skin, bodyTr);
        body.transform.localPosition = skin.transform.localPosition;
        body.transform.localRotation = skin.transform.localRotation;
        body.transform.localScale = skin.transform.localScale;
        Animator anim = body.GetComponentInChildren<Animator>(true);
        Play(anim, WALK);
        enemies.Add(new EnemyView { go = go, anim = anim, route = route, idx = 1, speed = speed, hp = hp });
    }

    static void Play(Animator a, int hash)
    {
        if (a != null && a.runtimeAnimatorController != null && a.HasState(0, hash))
            a.Play(hash, 0, 0f);
    }

    void UpdateEnemies(float dt)
    {
        for (int i = enemies.Count - 1; i >= 0; i--)
        {
            EnemyView e = enemies[i];
            if (e.go == null)
            {
                enemies.RemoveAt(i);
                continue;
            }
            if (e.dead)
            {
                e.deadTimer -= dt;
                if (e.deadTimer <= 0f)
                {
                    Destroy(e.go);
                    enemies.RemoveAt(i);
                }
                continue;
            }
            Vector3 p = e.go.transform.position;
            Vector3 next = e.route[e.idx];
            if (Mathf.Abs(next.x - p.x) > 0.001f) // (2026-12-03) 그림은 왼쪽을 봄 → 오른쪽으로 갈 때 뒤집음 (게임 Enemy.UpdateFacing과 같음)
                e.go.transform.localScale = new Vector3(next.x > p.x ? -1f : 1f, 1f, 1f);
            p = Vector3.MoveTowards(p, next, e.speed * dt);
            e.go.transform.position = p;
            if ((p - next).sqrMagnitude < 0.0004f && ++e.idx >= e.route.Count) // 도착 = 사라짐 (게임과 같이 Dead 없이)
            {
                Destroy(e.go);
                enemies.RemoveAt(i);
            }
        }
    }

    void Hit(EnemyView e, float damage)
    {
        if (e == null || e.dead || e.go == null)
            return;
        e.hp -= damage;
        if (e.hp > 0f)
            return;
        e.dead = true;
        bool hasDead = e.anim != null && e.anim.runtimeAnimatorController != null && e.anim.HasState(0, DEAD);
        Play(e.anim, DEAD);
        e.deadTimer = hasDead ? 0.6f : 0f;
    }

    // ---- 공격 (가까운 적에게 탄)
    EnemyView FindTarget(Vector3 from, float range)
    {
        EnemyView best = null;
        float bestD = range * range;
        foreach (EnemyView e in enemies)
        {
            if (e.dead || e.go == null)
                continue;
            float d = (e.go.transform.position - from).sqrMagnitude;
            if (d <= bestD)
            {
                bestD = d;
                best = e;
            }
        }
        return best;
    }

    void UpdateAttacks(float dt)
    {
        foreach (MinionView m in minions.Values)
        {
            if (m.go == null)
                continue;
            m.timer -= dt;
            if (m.timer > 0f)
                continue;
            EnemyView t = FindTarget(m.go.transform.position, m.range);
            if (t == null)
                continue;
            m.timer = m.interval;
            if (m.anim != null)
                m.anim.SetTrigger(ATTACK);
            Fire(m.go.transform.position + Vector3.up * 0.3f, t, m.damage, m.color, m.sortLayer, m.sortOrder);
        }
        if (slime?.go != null)
        {
            slime.timer -= dt;
            if (slime.timer <= 0f)
            {
                EnemyView t = FindTarget(slime.go.transform.position, slimeAttackRange);
                if (t != null)
                {
                    slime.timer = slimeAttackInterval;
                    SpriteRenderer sr = slime.go.GetComponentInChildren<SpriteRenderer>();
                    Fire(slime.go.transform.position + Vector3.up * 0.3f, t, slime.damage, new Color(1f, 0.95f, 0.6f),
                        sr != null ? sr.sortingLayerID : 0, sr != null ? sr.sortingOrder + 20 : 100);
                }
            }
        }
    }

    void Fire(Vector3 from, EnemyView target, float damage, Color color, int sortLayer, int sortOrder)
    {
        var go = new GameObject("Bullet");
        go.transform.SetParent(root, false);
        go.transform.position = from;
        go.transform.localScale = Vector3.one * 0.22f;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = SpectateClone.DotSprite;
        sr.color = color;
        sr.sortingLayerID = sortLayer;
        sr.sortingOrder = sortOrder;
        bullets.Add(new BulletView { go = go, target = target, lastPos = target.HitPos, damage = damage });
    }

    void UpdateBullets(float dt)
    {
        for (int i = bullets.Count - 1; i >= 0; i--)
        {
            BulletView b = bullets[i];
            if (b.go == null)
            {
                bullets.RemoveAt(i);
                continue;
            }
            bool alive = b.target != null && !b.target.dead && b.target.go != null;
            if (alive)
                b.lastPos = b.target.HitPos;
            Vector3 p = Vector3.MoveTowards(b.go.transform.position, b.lastPos, bulletSpeed * dt);
            b.go.transform.position = p;
            if ((p - b.lastPos).sqrMagnitude < 0.01f)
            {
                if (alive)
                    Hit(b.target, b.damage);
                Destroy(b.go);
                bullets.RemoveAt(i);
            }
        }
    }

    void Update()
    {
        if (!IsShowing)
            return;
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f); // 1배속
        UpdateSpawn(dt);
        UpdateEnemies(dt);
        UpdateAttacks(dt);
        UpdateBullets(dt);
        UpdateFx(dt);
    }

    void ClearActors()
    {
        foreach (TimedFx fx in fxs)
            if (fx.go != null)
                Destroy(fx.go);
        fxs.Clear();
        foreach (EnemyView e in enemies)
            if (e.go != null)
                Destroy(e.go);
        enemies.Clear();
        foreach (BulletView b in bullets)
            if (b.go != null)
                Destroy(b.go);
        bullets.Clear();
        foreach (MinionView m in minions.Values)
            if (m.go != null)
                Destroy(m.go);
        minions.Clear();
        if (slime?.go != null)
            Destroy(slime.go);
        slime = null;
    }
}

// 게임 프리팹 복사본에서 게임 스크립트(Unity·TMP 것이 아닌 컴포넌트)와 충돌체를 떼어 그림만 남김
public static class SpectateClone
{
    public static void Strip(GameObject go)
    {
        for (int pass = 0; pass < 4; pass++)
        {
            bool any = false;
            foreach (Component c in go.GetComponentsInChildren<Component>(true))
            {
                if (c == null || Keep(c) || RequiredByOthers(c))
                    continue;
                Object.DestroyImmediate(c);
                any = true;
            }
            if (!any)
                break;
        }
    }

    static bool Keep(Component c)
    {
        if (c is Transform)
            return true;
        if (c is Collider2D || c is Collider || c is Rigidbody2D || c is Rigidbody || c is GraphicRaycaster || c is AudioSource || c is AudioListener || c is Camera)
            return false;
        string ns = c.GetType().Namespace ?? "";
        return ns.StartsWith("UnityEngine") || ns.StartsWith("TMPro");
    }

    static bool RequiredByOthers(Component c)
    {
        Type type = c.GetType();
        foreach (Component other in c.GetComponents<Component>())
        {
            if (other == null || other == c)
                continue;
            foreach (RequireComponent req in other.GetType().GetCustomAttributes(typeof(RequireComponent), true))
                if ((req.m_Type0 != null && req.m_Type0.IsAssignableFrom(type))
                    || (req.m_Type1 != null && req.m_Type1.IsAssignableFrom(type))
                    || (req.m_Type2 != null && req.m_Type2.IsAssignableFrom(type)))
                    return true;
        }
        return false;
    }

    static Sprite dot;
    // 탄 그림 (동그라미, 코드로 한 번 만듦)
    public static Sprite DotSprite
    {
        get
        {
            if (dot != null)
                return dot;
            const int size = 32;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            float r = size * 0.5f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r));
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(r - d)));
                }
            tex.Apply();
            dot = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
            return dot;
        }
    }
}
