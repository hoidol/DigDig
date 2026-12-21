using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// (2026-11-20) 슬라임 버프 칸: 슬라임 칸 기준 offsets(Tile.index 단위: x 오른쪽 +, y 아래쪽 +) 칸의 미니언에게 버프
// - (2026-11-21) 칸 모양도 출처별로 등록 (종족 3칸 + 직업 1칸 …) → 버프 칸 = 합친 모양. 모든 출처의 버프가 모든 버프 칸에 걸림
// - TileGroup 경계 무시, 모양은 회전 없이 고정, 막힌 칸 제외
// - 버프 출처(종족·직업 등)마다 버프 목록을 등록 → 대상 미니언마다 새 Buff 인스턴스로 건다 (RemoveBuff가 참조로 지우므로)
// - 타일 오브젝트가 바뀔 때마다(슬라임·미니언 이동·소환·머지) 대상 재계산 (CrossBuffMinion과 같은 방식)
// - 버프 칸은 타일 위에 반투명 색(markerColor)으로 표시
// - (2026-12-19) 표시 = 프리팹 Resources/Prefabs/EliteTileMarker(EliteTileMarker) 복사 (이전: 코드로 만든 단색 Image)
// - (2026-11-25) 종족 패시브용 버프 배율(IEliteBuffScaler)·TilesRefreshed 삭제 (패시브 삭제)

public class EliteArea : MonoBehaviour
{
    // (2026-11-24) 버프 칸이 다시 계산될 때마다 (용사 강화 정예병 능력이 미니언 스탯을 갱신, HeroUpgradeSystem)
    public static event System.Action AnyRefreshed;
    Slime slime;
    Vector2Int[] offsets = new Vector2Int[0]; // 출처별 모양을 합친 것
    readonly Dictionary<object, Vector2Int[]> shapes = new Dictionary<object, Vector2Int[]>();
    Color markerColor = new Color(1f, 0.85f, 0.3f, 0.35f);

    // 출처 → 버프 틀 (값만 쓰고 대상마다 새로 만듦)
    readonly Dictionary<object, List<Buff>> sources = new Dictionary<object, List<Buff>>();
    // 대상 → 걸어준 Buff들
    readonly Dictionary<IBuffable, List<Buff>> applied = new Dictionary<IBuffable, List<Buff>>();
    readonly List<EliteTileMarker> markers = new List<EliteTileMarker>();
    public const string MARKER_PREFAB_PATH = "Prefabs/EliteTileMarker"; // Resources 기준
    static EliteTileMarker markerPrefab;
    static bool markerPrefabMissingLogged;

    public IReadOnlyList<Vector2Int> Offsets => offsets;

    public static EliteArea GetOrCreate(Slime slime)
    {
        var area = slime.GetComponent<EliteArea>();
        if (area == null)
        {
            area = slime.gameObject.AddComponent<EliteArea>();
            area.slime = slime;
        }
        return area;
    }

    void OnEnable() => GameEventBus.Subscribe<TileObjectChangedEvent>(OnTileObjectChanged);

    void OnDisable()
    {
        GameEventBus.Unsubscribe<TileObjectChangedEvent>(OnTileObjectChanged);
        ClearApplied();
    }

    void OnTileObjectChanged(TileObjectChangedEvent e) => Refresh();

    // source 출처의 칸 모양 등록. markerColor를 주면 표시 색도 바꿈 (종족 색)
    public void SetShape(object source, Vector2Int[] offsets, Color? markerColor = null)
    {
        shapes[source] = offsets ?? new Vector2Int[0];
        if (markerColor.HasValue)
            this.markerColor = markerColor.Value;
        RebuildOffsets();
    }

    public void RemoveShape(object source)
    {
        if (shapes.Remove(source))
            RebuildOffsets();
    }

    void RebuildOffsets()
    {
        var list = new List<Vector2Int>();
        foreach (var shape in shapes.Values)
            foreach (var o in shape)
                if (!list.Contains(o))
                    list.Add(o);
        offsets = list.ToArray();
        ClearApplied();
        Refresh();
    }

    public void SetEliteBuffs(object source, IEnumerable<Buff> buffs)
    {
        sources[source] = new List<Buff>(buffs);
        ClearApplied(); // 값이 바뀌었을 수 있으니 전부 다시 걸기
        Refresh();
    }

    // ---- (2026-11-21) 버프 칸 정보 (빈 버프 칸·버프 칸 미니언을 누르면 룬 정보 자리에 표시, TileRuneInfoPanel)
    public static EliteArea Current => Slime.Instance != null ? Slime.Instance.GetComponent<EliteArea>() : null;

    // 지금 슬라임 버프 칸인지 (버프가 하나라도 걸려 있을 때만)
    public static bool IsEliteTile(Tile tile)
    {
        EliteArea area = Current;
        return tile != null && area != null && area.isActiveAndEnabled && area.sources.Count > 0 && area.GetEliteTiles().Contains(tile);
    }

    // 출처(종족·직업·패시브)마다 한 줄: "오크 : 공격력 +10%". 칸 버프 배율이 걸려 있으면 실제 값 + 배율 줄
    public string GetEliteDescription()
    {
        var lines = new List<string>();
        foreach (var pair in sources)
        {
            if (pair.Value.Count == 0)
                continue;
            string name = pair.Key is SlimeAbility ability && ability.data != null ? ability.data.title
                : pair.Key is Item item ? item.Name : pair.Key is ItemBuff ib ? ib.owner?.Name : ""; // (2026-12-14) 상점 아이템 = 아이템 이름
            var parts = new List<string>();
            foreach (Buff b in pair.Value)
                parts.Add(FormatBuff(b.statType, b.value, b.opType));
            // (2026-12-21 사용자) 용사가 주는 버프는 이름 없이 버프만 ("공격력 +10%")
            lines.Add(pair.Key is HeroSlimeAbility || string.IsNullOrEmpty(name)
                ? string.Join(", ", parts)
                : $"{name}:{string.Join(", ", parts)}"); // (2026-12-06 사용자) 굵게 없이, ":" 앞뒤 공백 없이
        }
        return string.Join("\n", lines);
    }

    // 버프 하나 글씨: Multiply = 증가분 %, Add = 사거리만 값 그대로, 나머지는 %
    public static string FormatBuff(StatType statType, float value, StatOpType opType)
    {
        string title = TranslateManager.GetText($"{statType}_title");
        if (title.StartsWith("*")) // 번역 시트에 없는 스탯 이름 (임시)
            title = statType switch
            {
                StatType.EliteBossDamage => "강적 피해", // 강적 = 엘리트·보스
                StatType.SkillCooldownSpeed => "스킬 충전 속도",
                StatType.DoubleShotChance => "2발 공격 확률",
                StatType.SlowOnHitChance => "공격 시 슬로우 확률",
                StatType.BleedOnHitChance => "공격 시 출혈 확률",
                StatType.DamageToLight => "경갑 상대 피해",
                StatType.DamageToNormal => "중갑 상대 피해",
                StatType.DamageToArmored => "중장갑 상대 피해",
                StatType.DamageToEthereal => "영체 상대 피해",
                _ => statType.ToString(),
            };
        if (opType == StatOpType.Multiply)
        {
            float pct = (value - 1f) * 100f;
            return $"{title} {(pct >= 0 ? "+" : "")}{pct:0.##}%";
        }
        string sign = value >= 0 ? "+" : "";
        return statType == StatType.AttackRange ? $"{title} {sign}{StatData.ToDisplay(statType, value):0.##}" : $"{title} {sign}{value:0.##}%";
    }

    // 버프 목록 글씨 "공격력 +10%, 공속 +5%"
    public static string GetBuffText(IEnumerable<Buff> list)
    {
        var parts = new List<string>();
        if (list != null)
            foreach (Buff b in list)
                parts.Add(FormatBuff(b.statType, b.value, b.opType));
        return string.Join(", ", parts);
    }

    // 지금 버프 칸 위 미니언
    // (2026-12-14) 지금 정예 칸 버프를 받고 있는 미니언인지 (상점 아이템 Target Elite 판정, 매 적중마다 → 목록을 만들지 않음)
    public bool IsEliteMinion(Minion minion) => minion != null && applied.ContainsKey(minion);

    public List<Minion> GetEliteMinions()
    {
        var result = new List<Minion>();
        foreach (Tile tile in GetEliteTiles())
            if (tile.tileObject is Minion minion && minion != null)
                result.Add(minion);
        return result;
    }

    public void RemoveEliteBuffs(object source)
    {
        if (!sources.Remove(source))
            return;
        ClearApplied();
        Refresh();
    }

    // 지금 버프 칸 (막힌 칸·판 밖 제외). 슬라임이 칸 위에 없으면 빈 목록
    public List<Tile> GetEliteTiles()
    {
        var result = new List<Tile>();
        if (TileManager.Instance == null || slime == null)
            return result;
        Tile center = TileManager.Instance.GetTile(slime);
        if (center == null)
            return result;
        return TileManager.Instance.GetTilesAround(center, offsets);
    }

    public void Refresh()
    {
        if (!isActiveAndEnabled)
            return;
        RefreshInternal();
        AnyRefreshed?.Invoke();
    }

    void RefreshInternal()
    {
        List<Tile> tiles = GetEliteTiles();
        UpdateMarkers(tiles);

        var targets = new List<IBuffable>();
        foreach (Tile tile in tiles)
        {
            // 미니언만 (슬라임 자신 제외)
            if (tile.tileObject is Minion minion && minion is IBuffable target)
                targets.Add(target);
        }

        // 범위에서 빠진 대상 해제
        var removed = new List<IBuffable>();
        foreach (var pair in applied)
            if (!targets.Contains(pair.Key))
                removed.Add(pair.Key);
        foreach (IBuffable target in removed)
        {
            if (!IsDestroyed(target))
                foreach (Buff b in applied[target])
                    target.RemoveBuff(b);
            applied.Remove(target);
        }

        // 새로 들어온 대상에 버프
        foreach (IBuffable target in targets)
        {
            if (applied.ContainsKey(target))
                continue;
            var list = new List<Buff>();
            foreach (var pair in sources)
                foreach (Buff template in pair.Value)
                {
                    var buff = new Buff(template.statType, template.value, template.opType)
                    {
                        effectType = CrossBuffMinion.GetBuffEffectType(template.statType)
                    };
                    list.Add(buff);
                    target.AddBuff(buff);
                }
            applied.Add(target, list);
        }
    }

    void ClearApplied()
    {
        foreach (var pair in applied)
        {
            if (IsDestroyed(pair.Key))
                continue;
            foreach (Buff b in pair.Value)
                pair.Key.RemoveBuff(b);
        }
        applied.Clear();
    }

    static bool IsDestroyed(IBuffable target) => target == null || (target is Object obj && obj == null);

    // ---- 버프 칸 표시: 대상 타일의 자식으로 마커 프리팹 복사 (터치는 막지 않음)
    void UpdateMarkers(List<Tile> tiles)
    {
        bool show = sources.Count > 0 && offsets.Length > 0;
        int count = show ? tiles.Count : 0;
        while (markers.Count < count)
        {
            EliteTileMarker created = CreateMarker();
            if (created == null)
            {
                count = markers.Count;
                break;
            }
            markers.Add(created);
        }
        for (int i = 0; i < markers.Count; i++)
        {
            EliteTileMarker marker = markers[i];
            if (marker == null)
                continue;
            bool active = i < count;
            marker.gameObject.SetActive(active);
            if (!active)
                continue;
            var rt = (RectTransform)marker.transform;
            rt.SetParent(tiles[i].transform, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            rt.localScale = Vector3.one;
            rt.SetAsFirstSibling(); // 타일 아이템(룬) 그림보다 아래
            marker.SetColor(markerColor);
        }
    }

    EliteTileMarker CreateMarker()
    {
        if (markerPrefab == null)
            markerPrefab = Resources.Load<EliteTileMarker>(MARKER_PREFAB_PATH);
        if (markerPrefab == null)
        {
            if (!markerPrefabMissingLogged)
                Debug.LogWarning($"[EliteArea] 정예 칸 마커 프리팹이 없음: Resources/{MARKER_PREFAB_PATH} (Tools/UI/Create Elite Tile Marker Prefab)");
            markerPrefabMissingLogged = true;
            return null;
        }
        EliteTileMarker marker = Instantiate(markerPrefab);
        marker.name = "EliteTileMarker";
        return marker;
    }

    void OnDestroy()
    {
        foreach (EliteTileMarker m in markers)
            if (m != null)
                Destroy(m.gameObject);
    }
}
