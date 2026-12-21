using UnityEngine.Serialization;
using UnityEngine;
using UnityEngine.UI;

public class Tile : MonoBehaviour
{
    // 전체 격자 좌표 (x 왼→오, y 위→아래). 씬에 저장: Stage 컴포넌트 버튼으로 자동 설정하거나 직접 입력
    public Vector2Int index;
    public TileGroup tileGroup; // 속한 3*3 그룹 (TileManager에서 지정)

    public ITileObject tileObject;
    [FormerlySerializedAs("tileItem")] public ITileRune tileRune; // 타일 하나에 아이템 하나만 설치
    public bool isBlocked; // 사용 불가 타일 (게임 시작 시 TileManager에서 랜덤 지정)

    public bool IsEmpty => !isBlocked && tileObject == null;
    public bool CanAddTileRune => !isBlocked && tileRune == null;

    Image image;
    Sprite defaultSprite; // 씬에 지정된 원래 타일 이미지 (TileManager.baseTile이 없을 때 사용)
    Color defaultColor = Color.white; // 씬에 지정된 원래 타일 색 (아이템이 빠지면 이 색으로)
    Color baseColor = Color.white;    // 강조를 빼면 돌아갈 색 (원래 색 또는 룬 레벨 색)
    bool highlighted;                 // (2026-12-21) 드래그 중 보너스 칸 표시 (TileManager.ShowBonusTiles)
    Color highlightColor;

    Image TileImage
    {
        get
        {
            if (image == null)
            {
                image = GetComponent<Image>();
                if (image != null)
                {
                    defaultSprite = image.sprite;
                    defaultColor = image.color;
                    baseColor = defaultColor;
                }
            }
            return image;
        }
    }

    // 막힌 타일은 깨진 타일 이미지로 보여줌. 콜라이더는 켜 둬서 개척 타일로 눌러 해제할 수 있음
    // 드롭·소환·아이템 설치는 isBlocked(IsEmpty/CanAddTileRune)로 막힘
    public void Block()
    {
        isBlocked = true;
        SetSprite(TileManager.Instance != null ? TileManager.Instance.breakTile : null);
    }

    public void Unblock()
    {
        isBlocked = false;
        SetSprite(TileManager.Instance != null ? TileManager.Instance.baseTile : null);
    }

    void SetSprite(Sprite sprite)
    {
        Image img = TileImage;
        if (img != null)
            img.sprite = sprite != null ? sprite : defaultSprite;
    }

    public void SetTileObject(ITileObject obj)
    {
        if (tileObject == obj) return;
        ITileObject prev = tileObject;
        if (tileObject != null)
        {
            tileRune?.OnExit(tileObject);                       // 이전 오브젝트에서 효과 제거
            UnlinkTileRune(tileObject);
        }
        tileObject = obj;
        if (obj != null)
        {
            obj.Transform.position = transform.position;
            tileRune?.OnEnter(obj);                             // 새 오브젝트에 효과 적용
            LinkTileRune(obj);
        }
        // 주변 배치에 따라 효과가 바뀌는 아이템(GrantRune)이 다시 계산하도록 알림
        GameEventBus.Publish(new TileObjectChangedEvent(this, prev, obj));
    }
    public void Clear() => SetTileObject(null);                 // Clear도 반드시 Exit를 타게 한다

    public bool AddTileRune(ITileRune rune)
    {
        if (rune == null || !CanAddTileRune)
            return false;

        tileRune = rune;
        if (tileObject != null)
        {
            rune.OnEnter(tileObject);  // 이미 누가 올라가 있으면 바로 적용
            LinkTileRune(tileObject);
        }
        GameEventBus.Publish(new TileRuneChangedEvent(this));
        return true;
    }

    public void RemoveTileRune(ITileRune rune)
    {
        if (rune == null || tileRune != rune)
            return;
        if (tileObject != null)
        {
            rune.OnExit(tileObject);
            UnlinkTileRune(tileObject);
        }
        tileRune = null;
        ResetRuneColor(); // 아이템이 빠지면 타일 색 원래대로
        GameEventBus.Publish(new TileRuneChangedEvent(this));
    }

    // 설치된 타일 아이템의 강화 레벨 색 (TileRune.ApplyLevelColor). 타일 이미지 색만 바꾸고 아이템 그림은 그대로
    public void SetRuneColor(Color color)
    {
        if (TileImage == null)
            return;
        baseColor = color;
        ApplyColor();
    }

    public void ResetRuneColor()
    {
        if (TileImage == null) // 먼저 읽어야 defaultColor가 채워짐
            return;
        baseColor = defaultColor;
        ApplyColor();
    }

    // (2026-12-21 사용자) 드래그 중인 미니언이 더 강해지는 칸 표시 (레이 = 가운데 칸). 색 = TileManager.bonusTileColor
    public void SetHighlight(bool on, Color color)
    {
        if (TileImage == null)
            return;
        highlighted = on;
        highlightColor = color;
        ApplyColor();
    }

    void ApplyColor()
    {
        Image img = TileImage;
        if (img == null)
            return;
        Color c = baseColor;
        if (highlighted) // 강조 색의 알파 = 섞는 정도 (타일 투명도는 그대로)
        {
            c = Color.Lerp(baseColor, highlightColor, highlightColor.a);
            c.a = baseColor.a;
        }
        img.color = c;
    }

    // 유닛이 발사할 때 이 타일 아이템의 OnFired를 부를 수 있도록 연결
    void LinkTileRune(ITileObject obj)
    {
        if (obj is IShotModifiable m)
            m.ShotModifier.tileRune = tileRune as TileRune;
    }

    // 다른 타일로 먼저 옮겨져 연결이 바뀐 경우는 건드리지 않음
    void UnlinkTileRune(ITileObject obj)
    {
        if (obj is IShotModifiable m && m.ShotModifier.tileRune == tileRune as TileRune)
            m.ShotModifier.tileRune = null;
    }
}

public class TileObjectChangedEvent
{
    public Tile tile;
    public ITileObject prev;
    public ITileObject cur;
    public TileObjectChangedEvent(Tile tile, ITileObject prev, ITileObject cur)
    {
        this.tile = tile;
        this.prev = prev;
        this.cur = cur;
    }
}

// 타일 아이템 설치/제거됨
public class TileRuneChangedEvent
{
    public Tile tile;
    public TileRuneChangedEvent(Tile tile) { this.tile = tile; }
}
