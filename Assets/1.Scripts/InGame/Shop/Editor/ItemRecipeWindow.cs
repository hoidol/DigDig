using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

// (2026-12-16 사용자) 아이템 합성 보기·편집 창 (UI Picker처럼): Tools/Data/Item Recipe
// - 위 드롭다운으로 아이템 고르기 → 썸네일 + 이름 + 설명 + 재료 + "될 수 있는 아이템"(이 아이템이 재료인 상위 아이템)
// - 될 수 있는 아이템/재료 카드: 마우스 올리면 설명, 클릭하면 그 아이템으로 이동 (◀ = 이전 아이템)
// - 썸네일·이름·설명·Values 수정 → [저장] = Json/ItemData.csv(Icon·Name·Values 열) + Json/Translate.csv(Item_{Key}_Name/Desc 5개 언어)에 쓰고 바로 임포트
//   설명의 {0}{1}{2} = Values (아래 미리보기에 채워서 보여줌), 줄바꿈은 CSV에 \n으로 저장
// - (2026-12-16 사용자) 재료 편집: 재료 칸마다 [다른 거 선택](드롭다운) · [제거], [+] = 빈칸 추가 → [저장] 때 ItemData.csv Recipe 열 (빈칸은 빠짐)
//   규칙(에픽 = 일반 2 + 레어 1 · 레전드 = 에픽 2 + 레어·일반 1)에 안 맞으면 경고만
public class ItemRecipeWindow : EditorWindow
{
    const string ITEM_ASSET_PATH = "Assets/Resources/" + ItemDataTable.RESOURCE_PATH + ".asset";
    static readonly string[] LANGS = { "Kr", "En", "Ja", "ZhHans", "ZhHant" };
    static readonly string[] LANG_LABELS = { "한국어", "English", "日本語", "简体中文", "繁體中文" };
    const float CARD_W = 104f, CARD_H = 128f, CARD_ICON = 64f;

    // 아이템 하나의 편집 상태 (저장 전까지 여기만 바뀜)
    class Edit
    {
        public string[] names = new string[LANGS.Length];
        public string[] descs = new string[LANGS.Length];
        public Sprite icon;
        public List<float> values = new List<float>();   // (2026-12-16 사용자) Values 수정 → ItemData.csv Values 열
        public string valuesText = "";                   // 한 줄 입력 "20/10/3" (values는 여기서 읽음)
        public string valuesError;                       // 숫자가 아닌 칸
        public string[] valueLabels = new string[0];     // 칸 이름표 (MultiStat = Stat 이름, 그 외 = Memo 끝 "(a/b/c)")
        public List<string> recipe = new List<string>(); // (2026-12-16 사용자) 재료 Key ("" = 빈칸) → ItemData.csv Recipe 열
        public bool dirty;
    }

    [NonSerialized] List<ItemData> items = new List<ItemData>(); // 코드 리로드 때 남지 않게 (edits와 같이 다시 읽음)
    readonly Dictionary<string, ItemData> byKey = new Dictionary<string, ItemData>();
    readonly Dictionary<string, Edit> edits = new Dictionary<string, Edit>();
    readonly Stack<string> history = new Stack<string>();
    string selectedKey;
    bool showOtherLangs;
    Vector2 scroll;

    static GUIStyle wrapLabel, centerLabel, smallCenterLabel, titleLabel, previewBox;

    [MenuItem("Tools/Data/Item Recipe", priority = 60)]
    public static void Open()
    {
        var w = GetWindow<ItemRecipeWindow>("Item Recipe");
        w.minSize = new Vector2(520, 480);
        w.Reload();
    }

    void OnEnable()
    {
        wantsMouseMove = true;
        if (items.Count == 0 || edits.Count == 0)
            Reload();
    }

    void OnDestroy()
    {
        if (edits.Values.Any(e => e.dirty)
            && EditorUtility.DisplayDialog("Item Recipe", "저장 안 한 수정이 있어요. 저장할까요?", "저장", "버리기"))
            Save();
    }

    // ───────────── 데이터 읽기 ─────────────

    void Reload()
    {
        items.Clear();
        byKey.Clear();
        edits.Clear();
        var table = AssetDatabase.LoadAssetAtPath<ItemDataTable>(ITEM_ASSET_PATH);
        if (table == null)
        {
            Debug.LogWarning($"[ItemRecipeWindow] {ITEM_ASSET_PATH} 없음 → Tools/Data/Import ItemData 먼저");
            return;
        }
        items = table.items.Where(d => d != null && !string.IsNullOrEmpty(d.key))
            .OrderBy(d => d.grade).ThenBy(d => table.items.IndexOf(d)).ToList();
        foreach (ItemData d in items)
            byKey[d.key] = d;

        Dictionary<string, string[]> tr = ReadTranslateRows(out string[] header);
        Dictionary<string, string> memos = ReadItemMemos();
        foreach (ItemData d in items)
        {
            var e = new Edit { icon = d.icon, values = (d.values ?? new float[0]).ToList(), recipe = (d.recipe ?? new string[0]).ToList() };
            e.valuesText = JoinValues(e.values);
            e.valueLabels = d.statTypes != null && d.statTypes.Length > 0
                ? d.statTypes.Select(t => t.ToString()).ToArray()
                : MemoLabels(memos.TryGetValue(d.key, out string memo) ? memo : null);
            for (int l = 0; l < LANGS.Length; l++)
            {
                e.names[l] = GetCell(tr, header, d.NameKey, LANGS[l]);
                e.descs[l] = GetCell(tr, header, d.DescKey, LANGS[l]).Replace("\\n", "\n");
            }
            if (string.IsNullOrEmpty(e.names[0]))
                e.names[0] = string.IsNullOrEmpty(d.sheetName) ? d.key : d.sheetName;
            edits[d.key] = e;
        }
        if (selectedKey == null || !byKey.ContainsKey(selectedKey))
            selectedKey = items.Count > 0 ? items[0].key : null;
    }

    // ItemData.csv Key → Memo (값 이름표용)
    static Dictionary<string, string> ReadItemMemos()
    {
        var dic = new Dictionary<string, string>();
        if (!File.Exists(ItemCsvPath))
            return dic;
        string[] lines = File.ReadAllLines(ItemCsvPath, Encoding.UTF8);
        if (lines.Length == 0)
            return dic;
        string[] header = lines[0].Split('\t');
        int keyCol = Array.IndexOf(header, "Key"), memoCol = Array.IndexOf(header, "Memo");
        if (keyCol < 0 || memoCol < 0)
            return dic;
        for (int i = 1; i < lines.Length; i++)
        {
            string[] cells = lines[i].Split('\t');
            if (keyCol < cells.Length && memoCol < cells.Length)
                dic[cells[keyCol]] = cells[memoCol];
        }
        return dic;
    }

    // Memo 끝 괄호 "(확률/초/감소%)" → ["확률", "초", "감소%"]
    static string[] MemoLabels(string memo)
    {
        if (string.IsNullOrEmpty(memo))
            return new string[0];
        memo = memo.Trim();
        int open = memo.LastIndexOf('(');
        if (!memo.EndsWith(")") || open < 0)
            return new string[0];
        return memo.Substring(open + 1, memo.Length - open - 2).Split('/').Select(x => x.Trim()).ToArray();
    }

    static string TranslatePath => TableReader.GetFullPath("Translate.csv");
    static string ItemCsvPath => TableReader.GetFullPath(ItemDataTable.CSV_PATH);

    static Dictionary<string, string[]> ReadTranslateRows(out string[] header)
    {
        var dic = new Dictionary<string, string[]>();
        header = new string[0];
        if (!File.Exists(TranslatePath))
            return dic;
        string[] lines = File.ReadAllLines(TranslatePath, Encoding.UTF8);
        if (lines.Length == 0)
            return dic;
        header = lines[0].Split('\t');
        for (int i = 1; i < lines.Length; i++)
        {
            string[] cells = lines[i].Split('\t');
            if (cells.Length > 0 && cells[0].Length > 0)
                dic[cells[0]] = cells;
        }
        return dic;
    }

    static string GetCell(Dictionary<string, string[]> rows, string[] header, string key, string column)
    {
        int c = Array.IndexOf(header, column);
        string v = c >= 0 && rows.TryGetValue(key, out string[] cells) && c < cells.Length ? cells[c] : "";
        return v.Length > 0 && v[0] == '\'' ? v.Substring(1) : v; // 시트 수식 방지용 맨 앞 ' (TranslateDataTable.Cell과 같음)
    }

    // ───────────── 그리기 ─────────────

    void InitStyles()
    {
        if (wrapLabel != null)
            return;
        wrapLabel = new GUIStyle(EditorStyles.label) { wordWrap = true, richText = false };
        centerLabel = new GUIStyle(EditorStyles.boldLabel) { alignment = TextAnchor.UpperCenter, wordWrap = true };
        smallCenterLabel = new GUIStyle(EditorStyles.miniLabel) { alignment = TextAnchor.UpperCenter, wordWrap = true };
        titleLabel = new GUIStyle(EditorStyles.boldLabel) { fontSize = 16 };
        previewBox = new GUIStyle(EditorStyles.helpBox) { wordWrap = true, fontSize = 12, padding = new RectOffset(8, 8, 6, 6) };
    }

    void OnGUI()
    {
        InitStyles();
        if (Event.current.type == EventType.MouseMove)
            Repaint();

        DrawToolbar();
        if (selectedKey == null || !byKey.TryGetValue(selectedKey, out ItemData item))
        {
            EditorGUILayout.HelpBox("아이템 데이터가 없어요. Tools/Data/Import ItemData 후 [새로고침].", MessageType.Info);
            return;
        }

        scroll = EditorGUILayout.BeginScrollView(scroll);
        DrawHeader(item);
        EditorGUILayout.Space(8);
        DrawRecipe(item);
        EditorGUILayout.Space(8);
        DrawUpgrades(item);
        EditorGUILayout.EndScrollView();
    }

    void DrawToolbar()
    {
        using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
        {
            using (new EditorGUI.DisabledScope(history.Count == 0))
                if (GUILayout.Button(new GUIContent("◀", "이전에 보던 아이템"), EditorStyles.toolbarButton, GUILayout.Width(26)))
                    selectedKey = history.Pop();

            int index = items.FindIndex(d => d.key == selectedKey);
            string[] labels = items.Select(d => $"{GradeLabel(d.grade)}/{GetName(d)} ({d.key}){(edits[d.key].dirty ? " *" : "")}").ToArray();
            int next = EditorGUILayout.Popup(index, labels, EditorStyles.toolbarPopup, GUILayout.MinWidth(200));
            if (next != index && next >= 0)
                Select(items[next].key);

            GUILayout.FlexibleSpace();
            if (GUILayout.Button(new GUIContent("새로고침", "CSV에서 다시 읽기 (저장 안 한 수정은 사라짐)"), EditorStyles.toolbarButton))
            {
                if (!edits.Values.Any(e => e.dirty) || EditorUtility.DisplayDialog("Item Recipe", "저장 안 한 수정을 버리고 다시 읽을까요?", "다시 읽기", "취소"))
                    Reload();
            }
            int dirtyCount = edits.Values.Count(e => e.dirty);
            using (new EditorGUI.DisabledScope(dirtyCount == 0))
                if (GUILayout.Button(dirtyCount > 0 ? $"저장 ({dirtyCount})" : "저장", EditorStyles.toolbarButton, GUILayout.Width(70)))
                    Save();
        }
    }

    void DrawHeader(ItemData item)
    {
        Edit e = edits[item.key];
        using (new EditorGUILayout.HorizontalScope())
        {
            // 썸네일 + 그림 바꾸기
            using (new EditorGUILayout.VerticalScope(GUILayout.Width(140)))
            {
                Rect r = GUILayoutUtility.GetRect(128, 128, GUILayout.Width(128), GUILayout.Height(128));
                r.x += 6;
                DrawIconFrame(r, e.icon, item.grade);
                EditorGUI.BeginChangeCheck();
                var sprite = (Sprite)EditorGUILayout.ObjectField(e.icon, typeof(Sprite), false, GUILayout.Width(136));
                if (EditorGUI.EndChangeCheck())
                {
                    e.icon = sprite;
                    e.dirty = true;
                }
            }

            using (new EditorGUILayout.VerticalScope())
            {
                EditorGUILayout.LabelField(GetName(item), titleLabel, GUILayout.Height(22));
                var old = GUI.contentColor;
                GUI.contentColor = GradeColor(item.grade);
                EditorGUILayout.LabelField($"{GradeLabel(item.grade)} · {item.key} · {item.className} · {item.target}", EditorStyles.miniBoldLabel);
                GUI.contentColor = old;
                EditorGUILayout.Space(4);
                EditorGUI.BeginChangeCheck();
                e.names[0] = EditorGUILayout.TextField("이름", e.names[0]);
                EditorGUILayout.LabelField("설명 ({0}{1}… = Values)");
                e.descs[0] = EditorGUILayout.TextArea(e.descs[0], GUILayout.MinHeight(44));
                if (EditorGUI.EndChangeCheck())
                    e.dirty = true;
                DrawValues(e, e.descs[0]);

                EditorGUILayout.LabelField("미리보기", EditorStyles.miniLabel);
                EditorGUILayout.LabelField(FormatDesc(e.values, e.descs[0]), previewBox);
            }
        }

        showOtherLangs = EditorGUILayout.Foldout(showOtherLangs, "다른 언어 (5개 언어 모두 채우기)", true);
        if (showOtherLangs)
        {
            EditorGUI.BeginChangeCheck();
            using (new EditorGUI.IndentLevelScope())
                for (int l = 1; l < LANGS.Length; l++)
                {
                    e.names[l] = EditorGUILayout.TextField($"{LANG_LABELS[l]} 이름", e.names[l]);
                    EditorGUILayout.PrefixLabel($"{LANG_LABELS[l]} 설명");
                    e.descs[l] = EditorGUILayout.TextArea(e.descs[l], GUILayout.MinHeight(36));
                }
            if (EditorGUI.EndChangeCheck())
                e.dirty = true;
        }
        int empty = Enumerable.Range(1, LANGS.Length - 1).Count(l => string.IsNullOrWhiteSpace(e.names[l]) || string.IsNullOrWhiteSpace(e.descs[l]));
        if (empty > 0)
            EditorGUILayout.HelpBox($"비어 있는 언어 {empty}개 → '다른 언어'에서 채워 주세요.", MessageType.Warning);
    }

    // 재료 (이 아이템을 만드는 3개: 에픽 = 일반 2 + 레어 1 · 레전드 = 에픽 2 + 레어·일반 1)
    //   칸마다 카드 + [다른 거 선택] 드롭다운 + [제거], 끝에 [+] = 빈칸 추가
    void DrawRecipe(ItemData item)
    {
        Edit e = edits[item.key];
        int filled = e.recipe.Count(k => !string.IsNullOrEmpty(k));
        EditorGUILayout.LabelField($"재료 ({filled}/{ItemManager.RECIPE_COUNT})", EditorStyles.boldLabel);
        if (e.recipe.Count == 0)
            EditorGUILayout.LabelField(item.grade <= ItemGrade.Rare ? "  재료 없음 (보급 뽑기로만 나옴)" : "  ⚠ 재료 없음 → 합성으로 못 만듦 ([+]로 추가)", EditorStyles.miniLabel);

        List<ItemData> candidates = items.Where(d => d.key != item.key && d.grade < item.grade).ToList();
        // (2026-12-16 사용자) 드롭다운에 "재료로 쓰는 곳 N" 표시 (저장 전 수정 포함, 고르면 한쪽으로 몰리지 않게)
        Dictionary<string, int> usage = UsageCounts();
        string[] candLabels = candidates.Select(d => $"{GradeLabel(d.grade)}/{GetName(d)} ({d.key})  ·  재료 {(usage.TryGetValue(d.key, out int n) ? n : 0)}곳").ToArray();
        int removeAt = -1;
        bool add = false;
        using (new EditorGUILayout.HorizontalScope())
        {
            GUILayout.Space(8);
            for (int i = 0; i < e.recipe.Count; i++)
            {
                if (i > 0)
                    GUILayout.Label(" + ", titleLabel, GUILayout.Height(CARD_H), GUILayout.ExpandWidth(false));
                using (new EditorGUILayout.VerticalScope(GUILayout.Width(CARD_W)))
                {
                    Rect r = GUILayoutUtility.GetRect(CARD_W, CARD_H, GUILayout.Width(CARD_W), GUILayout.Height(CARD_H));
                    if (string.IsNullOrEmpty(e.recipe[i]))
                        DrawEmptyCard(r);
                    else
                        DrawCard(r, e.recipe[i], null);

                    int cur = candidates.FindIndex(d => d.key == e.recipe[i]);
                    int next = EditorGUILayout.Popup(cur, candLabels, GUILayout.Width(CARD_W));
                    if (next != cur && next >= 0)
                    {
                        e.recipe[i] = candidates[next].key;
                        e.dirty = true;
                    }
                    if (GUILayout.Button(new GUIContent("제거", "이 재료 칸 빼기"), GUILayout.Width(CARD_W)))
                        removeAt = i;
                }
            }
            using (new EditorGUI.DisabledScope(candidates.Count == 0))
            {
                if (e.recipe.Count > 0)
                    GUILayout.Space(6);
                if (GUILayout.Button(new GUIContent("+", candidates.Count == 0 ? "일반 아이템은 재료가 없어요" : "재료 빈칸 추가"), GUILayout.Width(36), GUILayout.Height(CARD_H)))
                    add = true;
            }
            GUILayout.FlexibleSpace();
        }
        if (removeAt >= 0)
        {
            e.recipe.RemoveAt(removeAt);
            e.dirty = true;
        }
        if (add)
        {
            e.recipe.Add("");
            e.dirty = true;
        }

        string warn = RecipeWarning(item, e.recipe);
        if (warn != null)
            EditorGUILayout.HelpBox(warn, MessageType.Warning);
    }

    void DrawEmptyCard(Rect r)
    {
        EditorGUI.DrawRect(r, new Color(0f, 0f, 0f, 0.08f));
        var iconRect = new Rect(r.x + (r.width - CARD_ICON) / 2f, r.y + 6f, CARD_ICON, CARD_ICON);
        EditorGUI.DrawRect(iconRect, new Color(1f, 1f, 1f, 0.06f));
        GUI.Label(iconRect, "?", centerLabel);
        GUI.Label(new Rect(r.x + 2, iconRect.yMax + 2, r.width - 4, 34), "빈칸\n(아래에서 선택)", smallCenterLabel);
    }

    // 규칙 검사 (ItemDataTable.CheckRecipes와 같은 규칙, 경고만)
    string RecipeWarning(ItemData item, List<string> recipe)
    {
        var keys = recipe.Where(k => !string.IsNullOrEmpty(k)).ToList();
        var msgs = new List<string>();
        if (recipe.Count > keys.Count)
            msgs.Add("빈칸은 저장할 때 빠져요.");
        if (item.grade <= ItemGrade.Rare)
        {
            if (keys.Count > 0)
                msgs.Add("일반·레어는 재료를 비워야 해요 (레어는 보급 뽑기로만).");
            return msgs.Count > 0 ? string.Join("\n", msgs) : null;
        }
        if (keys.Count != ItemManager.RECIPE_COUNT)
            msgs.Add($"재료가 {keys.Count}개 → 정확히 {ItemManager.RECIPE_COUNT}개여야 합성돼요.");
        if (keys.Distinct().Count() < keys.Count)
            msgs.Add("같은 재료가 두 번 들어가 있어요 (최대 보유 1개면 못 모아요).");
        var grades = keys.Where(byKey.ContainsKey).Select(k => byKey[k].grade).OrderBy(g => g).ToList();
        if (grades.Count == ItemManager.RECIPE_COUNT)
        {
            bool ok = item.grade switch
            {
                ItemGrade.Epic => grades[0] == ItemGrade.Normal && grades[1] == ItemGrade.Normal && grades[2] == ItemGrade.Rare,
                ItemGrade.Legend => grades[0] <= ItemGrade.Rare && grades[1] == ItemGrade.Epic && grades[2] == ItemGrade.Epic,
                _ => true,
            };
            if (!ok)
                msgs.Add($"재료 등급 {string.Join(" + ", grades.Select(GradeLabel))} → 규칙: 에픽 = 일반 2 + 레어 1, 레전드 = 에픽 2 + 레어·일반 1");
        }
        return msgs.Count > 0 ? string.Join("\n", msgs) : null;
    }

    // 아이템 Key → 재료로 들어가는 레시피 수 (한 레시피에 두 번이면 1곳)
    Dictionary<string, int> UsageCounts()
    {
        var dic = new Dictionary<string, int>();
        foreach (ItemData d in items)
            foreach (string k in RecipeOf(d.key).Distinct())
                dic[k] = (dic.TryGetValue(k, out int n) ? n : 0) + 1;
        return dic;
    }

    // 지금 편집 중인 재료 (빈칸 제외, 저장 전 수정도 반영)
    List<string> RecipeOf(string key) =>
        edits.TryGetValue(key, out Edit e) ? e.recipe.Where(k => !string.IsNullOrEmpty(k)).ToList() : new List<string>();

    // 될 수 있는 아이템 (이 아이템이 재료로 들어가는 상위 아이템)
    void DrawUpgrades(ItemData item)
    {
        var results = items.Where(d => RecipeOf(d.key).Contains(item.key)).ToList();
        EditorGUILayout.LabelField($"될 수 있는 아이템 ({results.Count})", EditorStyles.boldLabel);
        if (results.Count == 0)
        {
            EditorGUILayout.LabelField(item.grade == ItemGrade.Legend ? "  최종 등급" : "  이 아이템을 재료로 쓰는 아이템 없음", EditorStyles.miniLabel);
            return;
        }
        var cards = results.Select(d => (d.key, "+ " + PartnerLabel(d, item.key))).ToList();
        DrawCardGrid(cards);
    }

    // 같이 들어가는 다른 재료들 ("A + B")
    string PartnerLabel(ItemData result, string material)
    {
        var rest = RecipeOf(result.key);
        rest.Remove(material);
        if (rest.Count == 0)
            return "?";
        return string.Join(" + ", rest.Select(k => byKey.TryGetValue(k, out ItemData p) ? (k == material ? GetName(p) + " (하나 더)" : GetName(p)) : k + " (없는 Key)"));
    }

    void DrawCardGrid(List<(string key, string sub)> cards)
    {
        float width = position.width - 30f;
        int perRow = Mathf.Max(1, Mathf.FloorToInt(width / (CARD_W + 6f)));
        for (int start = 0; start < cards.Count; start += perRow)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Space(8);
                for (int i = start; i < Mathf.Min(start + perRow, cards.Count); i++)
                {
                    Rect r = GUILayoutUtility.GetRect(CARD_W, CARD_H, GUILayout.Width(CARD_W), GUILayout.Height(CARD_H));
                    DrawCard(r, cards[i].key, cards[i].sub);
                    GUILayout.Space(6);
                }
                GUILayout.FlexibleSpace();
            }
            GUILayout.Space(4);
        }
    }

    // 카드 = 썸네일 + 이름 (+ 짝 재료). 마우스 올리면 설명(툴팁), 클릭하면 그 아이템으로 이동
    void DrawCard(Rect r, string key, string sub)
    {
        byKey.TryGetValue(key, out ItemData d);
        bool hover = r.Contains(Event.current.mousePosition);
        EditorGUI.DrawRect(r, hover ? new Color(1f, 1f, 1f, 0.12f) : new Color(0f, 0f, 0f, 0.15f));

        var iconRect = new Rect(r.x + (r.width - CARD_ICON) / 2f, r.y + 6f, CARD_ICON, CARD_ICON);
        if (d == null)
        {
            GUI.Label(new Rect(r.x, r.y + 30, r.width, 40), $"없는 Key\n{key}", smallCenterLabel);
            return;
        }
        DrawIconFrame(iconRect, edits[key].icon, d.grade);
        GUI.Label(new Rect(r.x + 2, iconRect.yMax + 2, r.width - 4, 34), GetName(d), centerLabel);
        if (!string.IsNullOrEmpty(sub))
            GUI.Label(new Rect(r.x + 2, iconRect.yMax + 34, r.width - 4, 26), sub, smallCenterLabel);

        string tip = $"[{GradeLabel(d.grade)}] {GetName(d)}\n{FormatDesc(edits[key].values, edits[key].descs[0])}";
        List<string> recipe = RecipeOf(key);
        if (recipe.Count > 0)
            tip += "\n\n재료: " + string.Join(" + ", recipe.Select(k => byKey.TryGetValue(k, out ItemData m) ? GetName(m) : k));
        if (GUI.Button(r, new GUIContent("", tip), GUIStyle.none))
            Select(key);
        if (hover)
            EditorGUIUtility.AddCursorRect(r, MouseCursor.Link);
    }

    static void DrawIconFrame(Rect r, Sprite sprite, ItemGrade grade)
    {
        EditorGUI.DrawRect(r, GradeColor(grade));
        Rect inner = new Rect(r.x + 3, r.y + 3, r.width - 6, r.height - 6);
        EditorGUI.DrawRect(inner, new Color(0.13f, 0.13f, 0.15f));
        if (sprite == null || sprite.texture == null)
        {
            GUI.Label(inner, "그림 없음", smallCenterLabel);
            return;
        }
        Rect tr = sprite.textureRect;
        Texture2D tex = sprite.texture;
        var uv = new Rect(tr.x / tex.width, tr.y / tex.height, tr.width / tex.width, tr.height / tex.height);
        float aspect = tr.width / tr.height;
        Rect draw = inner;
        if (aspect > 1f) { draw.height = inner.width / aspect; draw.y += (inner.height - draw.height) / 2f; }
        else { draw.width = inner.height * aspect; draw.x += (inner.width - draw.width) / 2f; }
        GUI.DrawTextureWithTexCoords(draw, tex, uv);
    }

    void Select(string key)
    {
        if (key == selectedKey || !byKey.ContainsKey(key))
            return;
        if (selectedKey != null)
            history.Push(selectedKey);
        selectedKey = key;
        scroll = Vector2.zero;
        GUI.FocusControl(null);
    }

    string GetName(ItemData d) => edits.TryGetValue(d.key, out Edit e) && !string.IsNullOrEmpty(e.names[0]) ? e.names[0] : d.key;

    // Values = 한 줄 "20/10/3" ("/"로 구분, 순서대로 설명의 {0}{1}{2}…)
    void DrawValues(Edit e, string desc)
    {
        EditorGUI.BeginChangeCheck();
        string text = EditorGUILayout.TextField(new GUIContent("Values", "\"/\"로 구분 → 설명의 {0}{1}{2}… 순서"), e.valuesText);
        if (EditorGUI.EndChangeCheck())
        {
            e.valuesText = text;
            ParseValues(e);
            e.dirty = true;
        }
        // 칸 이름표·지금 값 한눈에: {0}=20 확률 · {1}=3 초 …
        if (e.values.Count > 0)
        {
            var parts = e.values.Select((v, i) =>
                $"{{{i}}}={v:0.##}" + (i < e.valueLabels.Length && !string.IsNullOrEmpty(e.valueLabels[i]) ? " " + e.valueLabels[i] : ""));
            EditorGUILayout.LabelField(string.Join("  ·  ", parts), EditorStyles.miniLabel);
        }
        if (e.valuesError != null)
            EditorGUILayout.HelpBox($"숫자가 아닌 칸: {e.valuesError} (저장 때 빠짐)", MessageType.Error);
        int used = MaxPlaceholder(desc) + 1;
        if (used > e.values.Count)
            EditorGUILayout.HelpBox($"설명에 {{{used - 1}}}까지 있는데 Values는 {e.values.Count}개 → {used - e.values.Count}개 더 넣어 주세요.", MessageType.Warning);
    }

    static void ParseValues(Edit e)
    {
        e.values.Clear();
        var bad = new List<string>();
        foreach (string raw in (e.valuesText ?? "").Split('/'))
        {
            string t = raw.Trim();
            if (t.Length == 0)
                continue;
            if (float.TryParse(t, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float v))
                e.values.Add(v);
            else
                bad.Add($"'{t}'");
        }
        e.valuesError = bad.Count > 0 ? string.Join(", ", bad) : null;
    }

    static string JoinValues(List<float> values) =>
        string.Join("/", values.Select(v => v.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture)));

    // 설명에 쓴 {n} 중 가장 큰 n (없으면 -1)
    static int MaxPlaceholder(string format)
    {
        int max = -1;
        if (string.IsNullOrEmpty(format))
            return max;
        foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(format, @"\{(\d+)(?:[:,][^}]*)?\}"))
            max = Mathf.Max(max, int.Parse(m.Groups[1].Value));
        return max;
    }

    static string FormatDesc(List<float> values, string format)
    {
        if (string.IsNullOrEmpty(format))
            return "(설명 없음)";
        var args = new object[Mathf.Max(8, values?.Count ?? 0)];
        for (int i = 0; i < args.Length; i++)
            args[i] = values != null && i < values.Count ? values[i].ToString("0.##") : $"{{{i}?}}";
        try { return string.Format(format, args); }
        catch (FormatException) { return format + "\n(⚠ { } 형식 오류)"; }
    }

    static string GradeLabel(ItemGrade g) => g switch
    {
        ItemGrade.Normal => "1 일반",
        ItemGrade.Rare => "2 레어",
        ItemGrade.Epic => "3 에픽",
        ItemGrade.Legend => "4 레전드",
        _ => g.ToString(),
    };

    static Color GradeColor(ItemGrade g) => g switch
    {
        ItemGrade.Normal => new Color(0.55f, 0.75f, 0.55f),
        ItemGrade.Rare => new Color(0.35f, 0.6f, 1f),
        ItemGrade.Epic => new Color(0.72f, 0.42f, 1f),
        ItemGrade.Legend => new Color(1f, 0.65f, 0.2f),
        _ => Color.white,
    };

    // ───────────── 저장 ─────────────

    void Save()
    {
        var dirty = edits.Where(p => p.Value.dirty && byKey.ContainsKey(p.Key)).ToList();
        if (dirty.Count == 0)
            return;
        try
        {
            SaveTranslate(dirty);
            SaveItemCsv(dirty);
        }
        catch (Exception ex)
        {
            Debug.LogError($"[ItemRecipeWindow] 저장 실패: {ex}");
            return;
        }
        foreach (var p in dirty)
            p.Value.dirty = false;

        TranslateDataTable.ImportAsset();
        ItemDataTable.ImportAsset();
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log($"[ItemRecipeWindow] {dirty.Count}개 저장 + 임포트: {string.Join(", ", dirty.Select(p => p.Key))}");
        Reload();
    }

    static string Clean(string s) => (s ?? "").Replace("\t", " ").Replace("\r", "").Replace("\n", "\\n").Trim();

    static void SaveTranslate(List<KeyValuePair<string, Edit>> dirty)
    {
        var lines = File.ReadAllLines(TranslatePath, Encoding.UTF8).ToList();
        string[] header = lines[0].Split('\t');
        int[] cols = LANGS.Select(l => Array.IndexOf(header, l)).ToArray();
        var rowIndex = new Dictionary<string, int>();
        for (int i = 1; i < lines.Count; i++)
        {
            int tab = lines[i].IndexOf('\t');
            string k = tab >= 0 ? lines[i].Substring(0, tab) : lines[i];
            if (k.Length > 0 && !rowIndex.ContainsKey(k))
                rowIndex[k] = i;
        }

        void Put(string key, string[] values)
        {
            string[] cells;
            if (rowIndex.TryGetValue(key, out int i))
                cells = lines[i].Split('\t');
            else
            {
                cells = new string[header.Length];
                cells[0] = key;
                lines.Add("");
                i = lines.Count - 1;
                rowIndex[key] = i;
            }
            if (cells.Length < header.Length)
                Array.Resize(ref cells, header.Length);
            for (int l = 0; l < LANGS.Length; l++)
                if (cols[l] >= 0)
                {
                    string v = Clean(values[l]);
                    cells[cols[l]] = v.Length > 0 && (v[0] == '+' || v[0] == '-' || v[0] == '\'') ? "'" + v : v; // 시트 수식 방지
                }
            lines[i] = string.Join("\t", cells.Select(c => c ?? ""));
        }

        foreach (var p in dirty)
        {
            Put($"Item_{p.Key}_Name", p.Value.names);
            Put($"Item_{p.Key}_Desc", p.Value.descs);
        }
        File.WriteAllText(TranslatePath, string.Join("\n", lines) + "\n", new UTF8Encoding(false));
    }

    // ItemData.csv: Name 열 = 한국어 이름(시트용), Icon 열 = 그림 파일 이름, Values, Recipe 열 = 재료 "A/B/C"
    static void SaveItemCsv(List<KeyValuePair<string, Edit>> dirty)
    {
        var lines = File.ReadAllLines(ItemCsvPath, Encoding.UTF8);
        string[] header = lines[0].Split('\t');
        int keyCol = Array.IndexOf(header, "Key");
        int nameCol = Array.IndexOf(header, "Name");
        int iconCol = Array.IndexOf(header, "Icon");
        int valuesCol = Array.IndexOf(header, "Values");
        int recipeCol = Array.IndexOf(header, "Recipe");
        var map = dirty.ToDictionary(p => p.Key, p => p.Value);
        for (int i = 1; i < lines.Length; i++)
        {
            string[] cells = lines[i].Split('\t');
            if (keyCol < 0 || keyCol >= cells.Length || !map.TryGetValue(cells[keyCol], out Edit e))
                continue;
            if (cells.Length < header.Length)
                Array.Resize(ref cells, header.Length);
            if (nameCol >= 0)
                cells[nameCol] = Clean(e.names[0]);
            if (iconCol >= 0)
                cells[iconCol] = IconName(e.icon, cells[keyCol]);
            if (valuesCol >= 0)
                cells[valuesCol] = JoinValues(e.values);
            if (recipeCol >= 0)
                cells[recipeCol] = string.Join("/", e.recipe.Where(k => !string.IsNullOrEmpty(k))); // 빈칸은 빠짐
            lines[i] = string.Join("\t", cells.Select(c => c ?? ""));
        }
        File.WriteAllText(ItemCsvPath, string.Join("\n", lines) + "\n", new UTF8Encoding(false));
    }

    // 임포트는 "파일 이름 = Icon"으로 그림을 찾음 → 시트 안의 조각 그림(파일 이름 ≠ 그림 이름)은 못 찾으니 경고
    static string IconName(Sprite sprite, string key)
    {
        if (sprite == null)
            return "";
        string path = AssetDatabase.GetAssetPath(sprite);
        string file = Path.GetFileNameWithoutExtension(path);
        if (file != sprite.name)
            Debug.LogWarning($"[ItemRecipeWindow] {key}: 그림 '{sprite.name}'이 '{file}' 파일 안의 조각이라 임포트에서 못 찾을 수 있어요 (한 장짜리 그림 권장)");
        return file;
    }
}
