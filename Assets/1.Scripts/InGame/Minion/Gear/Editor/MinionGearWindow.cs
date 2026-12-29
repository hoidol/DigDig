using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

// (2026-12-29 사용자) 미니언 장비 보기·편집 창 (Item Recipe 창처럼): Tools/Data/Minion Gear
// - 위 드롭다운으로 장비 고르기 → 그림 · 이름 · 계열 · 효과 · (속성석) 노릴 방어 타입·잘 맞는 공격 타입 · Values · 설명
//   + 잘 맞음: 태그(여러 개 = 하나라도) · ResonanceValues · 잘 맞음 설명 · "잘 맞는 미니언" 목록(전체 미니언 중)
// - 미리보기 = 게임 카드와 같은 글씨 (설명 + "잘 맞음: …")
// - [저장] = Json/MinionGearData.csv + Json/Translate.csv(MinionGear_{Key}_Name/_Desc/_Res, 6개 언어)에 쓰고 바로 임포트
// - [새 장비] = 지금 장비를 복사해 새 Key로 추가 (Key는 저장 전까지 창에서 바꿈, 저장해야 CSV에 들어감)
//   효과 종류(Effect)는 코드에 있는 것만 (MinionGearEffect, 새 효과는 MinionGearSystem에 코드 추가)
public class MinionGearWindow : EditorWindow
{
    const string ASSET_PATH = "Assets/Resources/" + MinionGearDataTable.RESOURCE_PATH + ".asset";
    const string MINION_DATA_FOLDER = "Assets/AddressableResources/MinionData/Data";
    static readonly string[] LANGS = { "Kr", "En", "Ja", "ZhHans", "ZhHant", "Vi" };
    static readonly string[] LANG_LABELS = { "한국어", "English", "日本語", "简体中文", "繁體中文", "Tiếng Việt" };

    class Edit
    {
        public string key;
        public bool isNew;
        public MinionGearKind kind;
        public MinionGearEffect effect;
        public AttackType attackType;
        public DefenceType defenceType;
        public string valuesText = "";
        public string resValuesText = "";
        public MinionTag resTags;
        public Sprite icon;
        public string memo = "";
        public string[] names = new string[LANGS.Length];
        public string[] descs = new string[LANGS.Length];
        public string[] resDescs = new string[LANGS.Length];
        public bool dirty;
    }

    [NonSerialized] List<Edit> edits = new List<Edit>();
    [NonSerialized] List<MinionData> minions = new List<MinionData>();
    int selected;
    bool showOtherLangs;
    Vector2 scroll;
    static GUIStyle titleLabel, previewBox, wrapMini;

    [MenuItem("Tools/Data/Minion Gear", priority = 61)]
    public static void Open()
    {
        var w = GetWindow<MinionGearWindow>("Minion Gear");
        w.minSize = new Vector2(520, 520);
        w.Reload();
    }

    void OnEnable()
    {
        if (edits.Count == 0)
            Reload();
    }

    void OnDestroy()
    {
        if (edits.Any(e => e.dirty)
            && EditorUtility.DisplayDialog("Minion Gear", "저장 안 한 수정이 있어요. 저장할까요?", "저장", "버리기"))
            Save();
    }

    static string CsvPath => TableReader.GetFullPath(MinionGearDataTable.CSV_PATH);
    static string TranslatePath => TableReader.GetFullPath("Translate.csv");

    // ───────────── 데이터 읽기 ─────────────

    void Reload()
    {
        edits.Clear();
        var table = AssetDatabase.LoadAssetAtPath<MinionGearDataTable>(ASSET_PATH);
        if (table == null)
        {
            MinionGearDataTable.ImportAsset();
            table = AssetDatabase.LoadAssetAtPath<MinionGearDataTable>(ASSET_PATH);
        }
        Dictionary<string, string[]> tr = ReadRows(TranslatePath, out string[] trHeader);
        Dictionary<string, string[]> csv = ReadRows(CsvPath, out string[] csvHeader);
        if (table != null)
            foreach (MinionGearData d in table.gears)
            {
                if (d == null || string.IsNullOrEmpty(d.key))
                    continue;
                var e = new Edit
                {
                    key = d.key,
                    kind = d.kind,
                    effect = d.effect,
                    attackType = d.attackType,
                    defenceType = d.defenceType,
                    valuesText = Join(d.values),
                    resValuesText = Join(d.resonanceValues),
                    resTags = d.resonanceTags,
                    icon = d.icon,
                    memo = Cell(csv, csvHeader, d.key, "Memo"),
                };
                for (int l = 0; l < LANGS.Length; l++)
                {
                    e.names[l] = Cell(tr, trHeader, $"MinionGear_{d.key}_Name", LANGS[l]);
                    e.descs[l] = Cell(tr, trHeader, $"MinionGear_{d.key}_Desc", LANGS[l]).Replace("\\n", "\n");
                    e.resDescs[l] = Cell(tr, trHeader, $"MinionGear_{d.key}_Res", LANGS[l]).Replace("\\n", "\n");
                }
                if (string.IsNullOrEmpty(e.names[0]))
                    e.names[0] = string.IsNullOrEmpty(d.sheetName) ? d.key : d.sheetName;
                edits.Add(e);
            }
        minions = AssetDatabase.FindAssets("t:MinionData", new[] { MINION_DATA_FOLDER })
            .Select(g => AssetDatabase.LoadAssetAtPath<MinionData>(AssetDatabase.GUIDToAssetPath(g)))
            .Where(m => m != null && GameSetting.IsUsedMinion(m.key)).ToList();
        selected = Mathf.Clamp(selected, 0, Mathf.Max(0, edits.Count - 1));
    }

    static Dictionary<string, string[]> ReadRows(string path, out string[] header)
    {
        var dic = new Dictionary<string, string[]>();
        header = new string[0];
        if (!File.Exists(path))
            return dic;
        string[] lines = File.ReadAllLines(path, Encoding.UTF8);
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

    static string Cell(Dictionary<string, string[]> rows, string[] header, string key, string column)
    {
        int c = Array.IndexOf(header, column);
        string v = c >= 0 && rows.TryGetValue(key, out string[] cells) && c < cells.Length ? cells[c] : "";
        return v.Length > 0 && v[0] == '\'' ? v.Substring(1) : v;
    }

    // ───────────── 그리기 ─────────────

    void OnGUI()
    {
        if (titleLabel == null)
        {
            titleLabel = new GUIStyle(EditorStyles.boldLabel) { fontSize = 16 };
            previewBox = new GUIStyle(EditorStyles.helpBox) { wordWrap = true, fontSize = 12, richText = true, padding = new RectOffset(8, 8, 6, 6) };
            wrapMini = new GUIStyle(EditorStyles.miniLabel) { wordWrap = true };
        }
        DrawToolbar();
        if (edits.Count == 0)
        {
            EditorGUILayout.HelpBox("장비 데이터가 없어요. Json/MinionGearData.csv 확인 후 [새로고침].", MessageType.Info);
            return;
        }
        Edit e = edits[selected];
        scroll = EditorGUILayout.BeginScrollView(scroll);
        DrawMain(e);
        EditorGUILayout.Space(6);
        DrawResonance(e);
        EditorGUILayout.Space(6);
        DrawPreview(e);
        EditorGUILayout.Space(6);
        DrawOtherLangs(e);
        EditorGUILayout.EndScrollView();
    }

    void DrawToolbar()
    {
        using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
        {
            string[] labels = edits.Select(x => $"{KindLabel(x.kind)}/{x.names[0]} ({x.key}){(x.dirty ? " *" : "")}").ToArray();
            int next = EditorGUILayout.Popup(selected, labels, EditorStyles.toolbarPopup, GUILayout.MinWidth(200));
            if (next != selected && next >= 0)
            {
                selected = next;
                GUI.FocusControl(null);
            }
            if (GUILayout.Button(new GUIContent("새 장비", "지금 장비를 복사해 새 Key로 추가"), EditorStyles.toolbarButton))
                AddNew();
            GUILayout.FlexibleSpace();
            if (GUILayout.Button(new GUIContent("새로고침", "CSV에서 다시 읽기 (저장 안 한 수정은 사라짐)"), EditorStyles.toolbarButton))
                if (!edits.Any(x => x.dirty) || EditorUtility.DisplayDialog("Minion Gear", "저장 안 한 수정을 버리고 다시 읽을까요?", "다시 읽기", "취소"))
                    Reload();
            int dirtyCount = edits.Count(x => x.dirty);
            using (new EditorGUI.DisabledScope(dirtyCount == 0))
                if (GUILayout.Button(dirtyCount > 0 ? $"저장 ({dirtyCount})" : "저장", EditorStyles.toolbarButton, GUILayout.Width(70)))
                    Save();
        }
    }

    void DrawMain(Edit e)
    {
        using (new EditorGUILayout.HorizontalScope())
        {
            using (new EditorGUILayout.VerticalScope(GUILayout.Width(140)))
            {
                Rect r = GUILayoutUtility.GetRect(128, 128, GUILayout.Width(128), GUILayout.Height(128));
                r.x += 6;
                Sprite shown = e.icon != null ? e.icon : e.effect == MinionGearEffect.DefenceHunter ? AttackInfo.GetSprite(e.attackType) : null;
                DrawIcon(r, shown, e.kind);
                EditorGUI.BeginChangeCheck();
                var sprite = (Sprite)EditorGUILayout.ObjectField(e.icon, typeof(Sprite), false, GUILayout.Width(136));
                if (EditorGUI.EndChangeCheck())
                {
                    e.icon = sprite;
                    e.dirty = true;
                }
                if (e.icon == null && e.effect == MinionGearEffect.DefenceHunter)
                    EditorGUILayout.LabelField("비우면 공격 타입 아이콘", EditorStyles.miniLabel);
            }
            using (new EditorGUILayout.VerticalScope())
            {
                EditorGUILayout.LabelField($"{e.names[0]}  ({e.key}){(e.isNew ? "  · 새 장비" : "")}", titleLabel, GUILayout.Height(22));
                EditorGUI.BeginChangeCheck();
                if (e.isNew)
                {
                    string key = EditorGUILayout.DelayedTextField(new GUIContent("Key", "영문·공백 없이 (저장 전까지만 바꿀 수 있음)"), e.key).Replace(" ", "");
                    if (key != e.key && key.Length > 0 && !edits.Any(x => x != e && x.key == key))
                        e.key = key;
                }
                e.names[0] = EditorGUILayout.TextField("이름", e.names[0]);
                e.kind = (MinionGearKind)EditorGUILayout.Popup("계열", (int)e.kind, new[] { "변환 (Transform)", "상성 (Affinity)", "대응 (Counter)" });
                e.effect = (MinionGearEffect)EditorGUILayout.EnumPopup(new GUIContent("효과", EffectHelp(e.effect)), e.effect);
                if (e.effect == MinionGearEffect.DefenceHunter)
                {
                    e.defenceType = (DefenceType)EditorGUILayout.EnumPopup(new GUIContent($"노릴 방어 타입 ({DefenceTitle(e.defenceType)})", "이 방어 타입인 적에게 피해 +Values{0}%"), e.defenceType);
                    e.attackType = (AttackType)EditorGUILayout.EnumPopup(new GUIContent("잘 맞는 공격 타입", "공격 타입이 이것인 미니언 = 잘 맞음 (그림 비우면 이 공격 타입 아이콘)"), e.attackType);
                }
                e.valuesText = EditorGUILayout.TextField(new GUIContent("Values", "\"/\"로 구분 → 설명의 {0}{1}{2}…"), e.valuesText);
                EditorGUILayout.LabelField(EffectHelp(e.effect), wrapMini);
                EditorGUILayout.LabelField("설명 ({0}{1}… = Values)");
                e.descs[0] = EditorGUILayout.TextArea(e.descs[0], GUILayout.MinHeight(40));
                e.memo = EditorGUILayout.TextField(new GUIContent("메모", "CSV Memo 열 (게임에선 안 씀)"), e.memo);
                if (EditorGUI.EndChangeCheck())
                    e.dirty = true;
                ValueWarning(e.valuesText, e.descs[0], "Values");
            }
        }
    }

    void DrawResonance(Edit e)
    {
        EditorGUILayout.LabelField("잘 맞음 (공명)", EditorStyles.boldLabel);
        EditorGUI.BeginChangeCheck();
        if (e.effect == MinionGearEffect.DefenceHunter)
            EditorGUILayout.LabelField("속성석 = 공격 타입이 '잘 맞는 공격 타입'인 미니언이면 잘 맞음 (태그 안 씀)", EditorStyles.miniLabel);
        else
            e.resTags = (MinionTag)EditorGUILayout.EnumFlagsField(new GUIContent("태그 (하나라도)", "미니언이 이 태그 중 하나라도 있으면 잘 맞음"), e.resTags);
        e.resValuesText = EditorGUILayout.TextField(new GUIContent("ResonanceValues", "잘 맞을 때 Values 대신 쓰는 값 (\"/\"로 구분, 잘 맞음 설명의 {0}{1}…)"), e.resValuesText);
        EditorGUILayout.LabelField("잘 맞음 설명 (카드에 \"잘 맞음: …\"으로 붙음, {0}… = ResonanceValues)");
        e.resDescs[0] = EditorGUILayout.TextArea(e.resDescs[0], GUILayout.MinHeight(30));
        if (EditorGUI.EndChangeCheck())
            e.dirty = true;
        ValueWarning(e.resValuesText, e.resDescs[0], "ResonanceValues");

        var fits = minions.Where(m => Fits(m, e)).Select(m => TranslateManager.GetTextOr($"Minion.{m.key}", m.key)).ToList();
        EditorGUILayout.LabelField(fits.Count > 0 ? $"잘 맞는 미니언 ({fits.Count}/{minions.Count}): {string.Join(", ", fits)}" : "잘 맞는 미니언 없음", wrapMini);
    }

    static bool Fits(MinionData m, Edit e) => e.effect == MinionGearEffect.DefenceHunter
        ? m.attackType == e.attackType
        : e.resTags != MinionTag.None && (m.tags & e.resTags) != 0;

    void DrawPreview(Edit e)
    {
        EditorGUILayout.LabelField("미리보기 (게임 카드 글씨)", EditorStyles.miniLabel);
        string text = $"<b>[{KindLabel(e.kind)}] {e.names[0]}</b>\n{Format(e.descs[0], Parse(e.valuesText))}";
        if (!string.IsNullOrEmpty(e.resDescs[0]))
            text += $"\n<color=#FFD54A>잘 맞음: {Format(e.resDescs[0], Parse(e.resValuesText))}</color>";
        EditorGUILayout.LabelField(text, previewBox);
    }

    void DrawOtherLangs(Edit e)
    {
        showOtherLangs = EditorGUILayout.Foldout(showOtherLangs, "다른 언어 (5개 언어 모두 채우기, 베트남어는 짧게)", true);
        if (showOtherLangs)
        {
            EditorGUI.BeginChangeCheck();
            using (new EditorGUI.IndentLevelScope())
                for (int l = 1; l < LANGS.Length; l++)
                {
                    EditorGUILayout.LabelField(LANG_LABELS[l], EditorStyles.boldLabel);
                    e.names[l] = EditorGUILayout.TextField("이름", e.names[l]);
                    EditorGUILayout.PrefixLabel("설명");
                    e.descs[l] = EditorGUILayout.TextArea(e.descs[l], GUILayout.MinHeight(30));
                    EditorGUILayout.PrefixLabel("잘 맞음 설명");
                    e.resDescs[l] = EditorGUILayout.TextArea(e.resDescs[l], GUILayout.MinHeight(24));
                }
            if (EditorGUI.EndChangeCheck())
                e.dirty = true;
        }
        int empty = Enumerable.Range(1, LANGS.Length - 1).Count(l => string.IsNullOrWhiteSpace(e.names[l]) || string.IsNullOrWhiteSpace(e.descs[l])
            || (!string.IsNullOrWhiteSpace(e.resDescs[0]) && string.IsNullOrWhiteSpace(e.resDescs[l])));
        if (empty > 0)
            EditorGUILayout.HelpBox($"비어 있는 언어 {empty}개 → '다른 언어'에서 채워 주세요.", MessageType.Warning);
    }

    static void ValueWarning(string valuesText, string desc, string label)
    {
        List<float> values = Parse(valuesText, out string bad);
        if (bad != null)
            EditorGUILayout.HelpBox($"{label}에 숫자가 아닌 칸: {bad} (저장 때 빠짐)", MessageType.Error);
        int used = MaxPlaceholder(desc) + 1;
        if (used > values.Count)
            EditorGUILayout.HelpBox($"설명에 {{{used - 1}}}까지 있는데 {label}는 {values.Count}개", MessageType.Warning);
    }

    static string EffectHelp(MinionGearEffect effect) => effect switch
    {
        MinionGearEffect.SplitShot => "탄을 쏠 때 {0}% 확률로 한 발 더 (탄 쏘는 미니언만)",
        MinionGearEffect.Shrapnel => "적중 시 반경 {1} 안 다른 적 최대 {2}명에게 이번 피해 {0}%",
        MinionGearEffect.Warhead => "이 미니언이 처치한 적이 {2}% 확률로 터짐: 공격력 {0}%, 반경 {1}",
        MinionGearEffect.StatusHunter => "상태 이상(화상·냉기·슬로우·기절·독 등, 적 보호막·무적 제외)에 걸린 적에게 피해 +{0}%",
        MinionGearEffect.DefenceHunter => "'노릴 방어 타입'인 적에게 피해 +{0}% (공격 타입은 안 바뀜)",
        MinionGearEffect.WeakEye => "약점인 적에게 피해 +{0}%",
        MinionGearEffect.GuardBreaker => "강적 면역 쉴드의 피해 감소를 {0}% 무시 (100 = 쉴드 없을 때와 같음), 잘 맞음 = 엘리트·보스 피해 +{1}%",
        MinionGearEffect.GiantSlayer => "엘리트·보스 피해 +{0}%",
        MinionGearEffect.Executioner => "체력 {0}% 이하인 적에게 피해 +{1}%",
        MinionGearEffect.FrostNeedle => "적중 시 {0}% 확률로 냉기: {1}초 동안 이동속도 {2}% 감소 (다른 냉기와는 강한 쪽 유지)",
        _ => "효과 없음",
    };

    static string DefenceTitle(DefenceType d) => d switch
    {
        DefenceType.Normal => "중갑",
        DefenceType.Armored => "중장갑",
        DefenceType.Ethereal => "영체",
        DefenceType.Light => "경갑",
        _ => d.ToString(),
    };

    static string KindLabel(MinionGearKind k) => k switch
    {
        MinionGearKind.Transform => "변환",
        MinionGearKind.Affinity => "상성",
        _ => "대응",
    };

    static void DrawIcon(Rect r, Sprite sprite, MinionGearKind kind)
    {
        EditorGUI.DrawRect(r, MinionGearData.KindColor(kind));
        Rect inner = new Rect(r.x + 3, r.y + 3, r.width - 6, r.height - 6);
        EditorGUI.DrawRect(inner, new Color(0.13f, 0.13f, 0.15f));
        if (sprite == null || sprite.texture == null)
        {
            GUI.Label(inner, "그림 없음", EditorStyles.centeredGreyMiniLabel);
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

    void AddNew()
    {
        Edit src = edits.Count > 0 ? edits[selected] : null;
        string baseKey = "NewGear";
        int n = 1;
        while (edits.Any(x => x.key == baseKey + n))
            n++;
        var e = new Edit
        {
            key = baseKey + n,
            isNew = true,
            dirty = true,
            kind = src?.kind ?? MinionGearKind.Transform,
            effect = src?.effect ?? MinionGearEffect.None,
            attackType = src?.attackType ?? AttackType.Physic,
            defenceType = src?.defenceType ?? DefenceType.Normal,
            valuesText = src?.valuesText ?? "",
            resValuesText = src?.resValuesText ?? "",
            resTags = src?.resTags ?? MinionTag.None,
            icon = src?.icon,
        };
        for (int l = 0; l < LANGS.Length; l++)
        {
            e.names[l] = src != null ? src.names[l] + " 2" : "";
            e.descs[l] = src?.descs[l] ?? "";
            e.resDescs[l] = src?.resDescs[l] ?? "";
        }
        edits.Add(e);
        selected = edits.Count - 1;
    }

    // ───────────── 값 도우미 ─────────────

    static List<float> Parse(string text) => Parse(text, out _);

    static List<float> Parse(string text, out string bad)
    {
        var list = new List<float>();
        var badList = new List<string>();
        foreach (string raw in (text ?? "").Split('/'))
        {
            string t = raw.Trim();
            if (t.Length == 0)
                continue;
            if (float.TryParse(t, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float v))
                list.Add(v);
            else
                badList.Add($"'{t}'");
        }
        bad = badList.Count > 0 ? string.Join(", ", badList) : null;
        return list;
    }

    static string Join(float[] values) => values == null ? "" :
        string.Join("/", values.Select(v => v.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture)));

    static string Join(List<float> values) =>
        string.Join("/", values.Select(v => v.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture)));

    static int MaxPlaceholder(string format)
    {
        int max = -1;
        if (string.IsNullOrEmpty(format))
            return max;
        foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(format, @"\{(\d+)(?:[:,][^}]*)?\}"))
            max = Mathf.Max(max, int.Parse(m.Groups[1].Value));
        return max;
    }

    static string Format(string format, List<float> values)
    {
        if (string.IsNullOrEmpty(format))
            return "(설명 없음)";
        var args = new object[Mathf.Max(8, values.Count)];
        for (int i = 0; i < args.Length; i++)
            args[i] = i < values.Count ? values[i].ToString("0.##") : $"{{{i}?}}";
        try { return string.Format(format, args); }
        catch (FormatException) { return format + "\n(⚠ { } 형식 오류)"; }
    }

    // ───────────── 저장 ─────────────

    void Save()
    {
        var dirty = edits.Where(x => x.dirty).ToList();
        if (dirty.Count == 0)
            return;
        try
        {
            SaveTranslate(dirty);
            SaveCsv(dirty);
        }
        catch (Exception ex)
        {
            Debug.LogError($"[MinionGearWindow] 저장 실패: {ex}");
            return;
        }
        TranslateDataTable.ImportAsset();
        MinionGearDataTable.ImportAsset();
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log($"[MinionGearWindow] {dirty.Count}개 저장 + 임포트: {string.Join(", ", dirty.Select(x => x.key))}");
        string keep = edits[selected].key;
        Reload();
        selected = Mathf.Max(0, edits.FindIndex(x => x.key == keep));
    }

    static string Clean(string s) => (s ?? "").Replace("\t", " ").Replace("\r", "").Replace("\n", "\\n").Trim();

    static void SaveTranslate(List<Edit> dirty)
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
            if (values.All(string.IsNullOrWhiteSpace) && !rowIndex.ContainsKey(key))
                return;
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
        foreach (Edit e in dirty)
        {
            Put($"MinionGear_{e.key}_Name", e.names);
            Put($"MinionGear_{e.key}_Desc", e.descs);
            Put($"MinionGear_{e.key}_Res", e.resDescs);
        }
        File.WriteAllText(TranslatePath, string.Join("\n", lines) + "\n", new UTF8Encoding(false));
    }

    static void SaveCsv(List<Edit> dirty)
    {
        var lines = File.ReadAllLines(CsvPath, Encoding.UTF8).ToList();
        string[] header = lines[0].Split('\t');
        int Col(string name) => Array.IndexOf(header, name);
        var map = dirty.ToDictionary(e => e.key);
        var written = new HashSet<string>();
        string[] Fill(string[] cells, Edit e)
        {
            if (cells.Length < header.Length)
                Array.Resize(ref cells, header.Length);
            void Set(string col, string v) { int c = Col(col); if (c >= 0) cells[c] = v; }
            Set("Key", e.key);
            Set("Kind", e.kind.ToString());
            Set("Effect", e.effect.ToString());
            Set("AttackType", e.effect == MinionGearEffect.DefenceHunter ? e.attackType.ToString() : "");
            Set("DefenceType", e.effect == MinionGearEffect.DefenceHunter ? e.defenceType.ToString() : "");
            Set("Values", Join(Parse(e.valuesText)));
            Set("ResonanceTags", e.effect == MinionGearEffect.DefenceHunter ? "" : TagsText(e.resTags));
            Set("ResonanceValues", Join(Parse(e.resValuesText)));
            Set("Icon", IconName(e.icon, e.key));
            Set("Name", Clean(e.names[0]));
            Set("Memo", Clean(e.memo));
            return cells;
        }
        int keyCol = Col("Key");
        for (int i = 1; i < lines.Count; i++)
        {
            string[] cells = lines[i].Split('\t');
            if (keyCol < 0 || keyCol >= cells.Length || !map.TryGetValue(cells[keyCol], out Edit e))
                continue;
            lines[i] = string.Join("\t", Fill(cells, e).Select(c => c ?? ""));
            written.Add(e.key);
        }
        foreach (Edit e in dirty)
            if (!written.Contains(e.key))
                lines.Add(string.Join("\t", Fill(new string[header.Length], e).Select(c => c ?? "")));
        while (lines.Count > 1 && string.IsNullOrWhiteSpace(lines[lines.Count - 1]))
            lines.RemoveAt(lines.Count - 1);
        File.WriteAllText(CsvPath, string.Join("\n", lines) + "\n", new UTF8Encoding(false));
    }

    // 태그 → "Shooter/Heavy" (MinionTag 이름, 하나라도)
    static string TagsText(MinionTag tags)
    {
        var names = new List<string>();
        foreach (MinionTag t in Enum.GetValues(typeof(MinionTag)))
            if (t != MinionTag.None && (tags & t) == t && Mathf.IsPowerOfTwo((int)t))
                names.Add(t.ToString());
        return string.Join("/", names);
    }

    static string IconName(Sprite sprite, string key)
    {
        if (sprite == null)
            return "";
        string file = Path.GetFileNameWithoutExtension(AssetDatabase.GetAssetPath(sprite));
        if (file != sprite.name)
            Debug.LogWarning($"[MinionGearWindow] {key}: 그림 '{sprite.name}'이 '{file}' 파일 안의 조각이라 임포트에서 못 찾을 수 있어요 (한 장짜리 그림 권장)");
        return file;
    }
}
