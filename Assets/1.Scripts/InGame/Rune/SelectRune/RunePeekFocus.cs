using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-08 사용자) 룬 선택 창 바탕을 누르고 있는 동안(RunePeekArea) 튜토리얼 포커스처럼
//   타일 영역(지금 맵의 모든 칸을 감싼 사각형)만 밝게 남기고 나머지 화면을 어둡게 + 맨 아래 "타일 확인 중" 안내(guideRoot).
// 씬 오브젝트: SelectRuneCanvas/Panel/RunePeekFocus (메뉴 Tools/InGame/Add Rune Peek Focus To SelectRuneCanvas), 처음엔 꺼 둠.
//   모양(색·여백·맥박)은 인스펙터, 안내 글씨 위치·모양은 씬에서. 터치는 막지 않음 (Raycast Target 끔).
public class RunePeekFocus : MaskableGraphic
{
    [Tooltip("타일 영역 바깥 여백 (캔버스 단위)")]
    public float padding = 24f;
    [Tooltip("구멍이 커졌다 작아지는 크기 (튜토리얼 포커스처럼)")]
    public float pulse = 10f;
    public float fadeTime = 0.12f;
    [Tooltip("맨 아래 안내 (\"타일 확인 중\"). 비우면 안내 없음")]
    public GameObject guideRoot;

    bool hasHole;
    Rect hole;
    float time;
    float alphaMul;
    Tween fadeTween;

    protected override void Awake()
    {
        base.Awake();
        raycastTarget = false;
    }

    public void Show()
    {
        gameObject.SetActive(true);
        if (guideRoot != null)
            guideRoot.SetActive(true);
        time = 0;
        Fade(1f);
        UpdateHole();
    }

    public void Hide(bool instant = false)
    {
        if (!gameObject.activeSelf)
            return;
        if (!gameObject.activeInHierarchy) // 창이 닫히는 중 (부모가 꺼지는 중엔 SetActive 불가) → 다음에 열 때 SelectRuneCanvas가 끔
        {
            fadeTween?.Kill();
            alphaMul = 0;
            return;
        }
        if (instant || fadeTime <= 0)
        {
            fadeTween?.Kill();
            alphaMul = 0;
            gameObject.SetActive(false);
            return;
        }
        Fade(0f, () => gameObject.SetActive(false));
    }

    void Fade(float to, TweenCallback done = null)
    {
        fadeTween?.Kill();
        fadeTween = DOTween.To(() => alphaMul, v => { alphaMul = v; SetVerticesDirty(); }, to, fadeTime)
            .SetUpdate(true).SetLink(gameObject).OnComplete(done);
    }

    void LateUpdate()
    {
        time += Time.unscaledDeltaTime;
        UpdateHole(); // 카메라가 움직여도 따라감
    }

    void UpdateHole()
    {
        hasHole = TryGetTileScreenRect(out Rect r);
        if (hasHole)
        {
            float grow = padding + pulse * Mathf.PingPong(time * 2f, 1f);
            r.min -= Vector2.one * grow;
            r.max += Vector2.one * grow;
            hole = r;
        }
        SetVerticesDirty();
    }

    // 모든 칸(막힌 칸 포함)을 감싼 월드 영역 → 이 그래픽 로컬 좌표
    bool TryGetTileScreenRect(out Rect rect)
    {
        rect = default;
        Camera cam = Camera.main;
        if (cam == null || TileManager.Instance == null || TileManager.Instance.tiles == null)
            return false;
        bool any = false;
        Bounds bounds = default;
        foreach (Tile tile in TileManager.Instance.tiles)
        {
            if (tile == null || !tile.gameObject.activeInHierarchy)
                continue;
            Bounds b = GetTileBounds(tile);
            if (!any) { bounds = b; any = true; }
            else bounds.Encapsulate(b);
        }
        if (!any)
            return false;

        Canvas c = canvas;
        Camera uiCam = c == null || c.renderMode == RenderMode.ScreenSpaceOverlay ? null : c.worldCamera;
        Vector2 a = ToLocal(cam.WorldToScreenPoint(bounds.min), uiCam);
        Vector2 b2 = ToLocal(cam.WorldToScreenPoint(bounds.max), uiCam);
        rect = Rect.MinMaxRect(Mathf.Min(a.x, b2.x), Mathf.Min(a.y, b2.y), Mathf.Max(a.x, b2.x), Mathf.Max(a.y, b2.y));
        return true;
    }

    Vector2 ToLocal(Vector3 screen, Camera uiCam)
    {
        RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, screen, uiCam, out Vector2 local);
        return local;
    }

    static Bounds GetTileBounds(Tile tile)
    {
        if (tile.TryGetComponent(out Collider2D col))
            return col.bounds;
        Renderer r = tile.GetComponentInChildren<Renderer>();
        if (r != null)
            return r.bounds;
        float size = TileManager.Instance != null ? TileManager.Instance.TileSpacing : 1f;
        return new Bounds(tile.transform.position, new Vector3(size, size, 0));
    }

    // 화면 전체에서 구멍(타일 영역)을 뺀 4조각
    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        Rect r = GetPixelAdjustedRect();
        Color32 c = color;
        c.a = (byte)Mathf.RoundToInt(c.a * Mathf.Clamp01(alphaMul));
        if (!hasHole)
        {
            AddQuad(vh, c, r.xMin, r.yMin, r.xMax, r.yMax);
            return;
        }
        Rect h = Rect.MinMaxRect(
            Mathf.Clamp(hole.xMin, r.xMin, r.xMax), Mathf.Clamp(hole.yMin, r.yMin, r.yMax),
            Mathf.Clamp(hole.xMax, r.xMin, r.xMax), Mathf.Clamp(hole.yMax, r.yMin, r.yMax));
        AddQuad(vh, c, r.xMin, h.yMax, r.xMax, r.yMax); // 위
        AddQuad(vh, c, r.xMin, r.yMin, r.xMax, h.yMin); // 아래
        AddQuad(vh, c, r.xMin, h.yMin, h.xMin, h.yMax); // 왼쪽
        AddQuad(vh, c, h.xMax, h.yMin, r.xMax, h.yMax); // 오른쪽
    }

    static void AddQuad(VertexHelper vh, Color32 c, float x0, float y0, float x1, float y1)
    {
        if (x1 <= x0 || y1 <= y0)
            return;
        int i = vh.currentVertCount;
        vh.AddVert(new Vector3(x0, y0), c, Vector2.zero);
        vh.AddVert(new Vector3(x0, y1), c, Vector2.zero);
        vh.AddVert(new Vector3(x1, y1), c, Vector2.zero);
        vh.AddVert(new Vector3(x1, y0), c, Vector2.zero);
        vh.AddTriangle(i, i + 1, i + 2);
        vh.AddTriangle(i + 2, i + 3, i);
    }
}
