using System;
using UnityEngine.Serialization;
using UnityEngine;
using TMPro;

// InGame 씬 하단: 칸을 누르면 유닛 정보(AllySettingPanel)·칸 정보(TileRuneInfoPanel)
// (2026-12-13 사용자) 카드 창(BreaktimePanel)·스킬 바(HeroSkillHud)·멀티 탭은 싱글/멀티 UI 씬으로 옮김 → GameBottomUI (칸 선택 상태만 알려 줌)
public class BottomGameCanvas : MonoBehaviour
{
    public GameObject buttonObject; // 기존 버튼 줄(Buttons_Hor). 카드 소환 모드에선 항상 숨김
    public AllySettingPanel allySettingPanel;
    [FormerlySerializedAs("tileItemInfoPanel")] public TileRuneInfoPanel tileRuneInfoPanel;

    // 칸 선택 중 (유닛·칸 정보가 하단을 차지) → GameBottomUI가 카드 창·스킬 바를 숨김
    public static bool TileSelected { get; private set; }
    public static event Action<bool> TileSelectionChanged;

    void Start()
    {
        SetTileSelected(false);
        GameEventBus.Subscribe<TileSelectedEvent>(OnTileSelectedEvent);
        GameEventBus.Subscribe<TileDeselectedEvent>(OnTileDeselectedEvent);
        if (buttonObject != null) // (2026-11-28) 씬에서 Buttons_Hor를 지워도 됨 (카드 소환 모드에선 안 씀)
            buttonObject.SetActive(!GameSetting.USE_WAVE_MINION_OFFER);
    }

    void OnDestroy()
    {
        GameEventBus.Unsubscribe<TileSelectedEvent>(OnTileSelectedEvent);
        GameEventBus.Unsubscribe<TileDeselectedEvent>(OnTileDeselectedEvent);
        TileSelected = false;
    }

    static void SetTileSelected(bool selected)
    {
        TileSelected = selected;
        TileSelectionChanged?.Invoke(selected);
    }

    // 타일 선택 시 위 유닛 정보 + 타일(아이템) 정보. 빈 타일(유닛·아이템 없음)은 반응 없음 (슬라임 버프 칸이면 버프 칸 정보)
    void OnTileSelectedEvent(TileSelectedEvent e)
    {
        if (e.tile.tileObject == null && e.tile.tileRune == null && !EliteArea.IsEliteTile(e.tile))
        {
            OnTileDeselectedEvent(null);
            return;
        }

        SetTileSelected(true);
        allySettingPanel.SetMinion(e.tile.tileObject as IAllyUnit);
        tileRuneInfoPanel.SetTile(e.tile);
    }

    void OnTileDeselectedEvent(TileDeselectedEvent e)
    {
        SetTileSelected(false);
        allySettingPanel.SetMinion(null);
        tileRuneInfoPanel.SetTile(null);
    }
}
