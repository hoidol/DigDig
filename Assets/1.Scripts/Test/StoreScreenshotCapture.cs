#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;

// (2026-12-25 사용자) 스토어 스크린샷: 에디터 Play 중 원하는 순간을 6개 언어로 찍기 (에디터 전용, 저절로 생김)
//   F8  = 캡처 모드 켜기/끄기 (미션·데미지 측정·배속 버튼·테스트 버튼/패널 숨김 → 찍힐 화면 그대로 보면서 플레이)
//   F10 = 게임 멈춤/재개 (장면 고르기용)
//   F9  = 지금 화면을 6개 언어로 찍기 (찍는 동안 게임 멈춤, 숨길 UI는 캡처 모드가 꺼져 있어도 숨기고 찍음)
//   저장 = 프로젝트 폴더/StoreCaptures/Play/{언어 코드}/{시각}.png (git 제외), 크기 = Game 뷰 해상도
//          → Game 뷰를 스토어 크기(예: 1290x2796, 1080x1920)로 맞추고 찍기
// 글씨 바꾸는 방법 (코드가 GetText로 넣은 글씨는 언어를 바꿔도 그대로라서):
//   1. 언어 변경(조용히) → TranslateText·언어 변경 구독 UI·폰트(베트남어·CJK)가 바뀜
//   2. 찍기 전 글씨 → 그 언어 번역문을 거꾸로 찾아 대상 언어로
//      - 글씨 전체가 번역문 하나(서식 {0} 포함)와 같으면 그 key의 대상 언어 문구 (서식 값도 번역문이면 같이 번역)
//      - 아니면 줄마다 / 색 태그 사이마다, 그래도 아니면 글씨 안의 번역문 조각을 긴 것부터 (예: "Lv.3 플릭")
//   찍는 동안 글씨 튀는 효과(UiTextPunch)는 끔. 찍고 나면 원래 글씨·언어로 되돌림. 못 바꾼 글씨(닉네임·Update에서 매 프레임 쓰는 글씨 등)가 있을 수 있으니 그림 확인
public class StoreScreenshotCapture : MonoBehaviour
{
    static readonly (LanguageType lang, string code)[] LANGS =
    {
        (LanguageType.kr, "ko-KR"),
        (LanguageType.en, "en-US"),
        (LanguageType.ja, "ja-JP"),
        (LanguageType.zh, "zh-CN"),
        (LanguageType.zhTw, "zh-TW"),
        (LanguageType.vi, "vi"),
    };
    const string OUT_DIR = "StoreCaptures/Play";

    // 찍을 때 숨기는 UI (미션 · 데미지 측정 · 배속 버튼)
    static readonly Type[] HIDE_TYPES =
    {
        typeof(InGameMissionButton), typeof(InGameMissionPanel),
        typeof(DamageMeterSystemButton), typeof(DamageMeterSystemContainer), typeof(DamageMeterSystemPanel),
        typeof(SpeedUpButton), typeof(HudMenuButton),
    };
    // 테스트 UI (씬 TestCanvas · 코드로 만드는 테스트 패널) = 자기 캔버스를 통째로 끔
    static readonly Type[] HIDE_CANVAS_TYPES = { typeof(TestCanvas), typeof(TestPanelUI) };
    readonly List<Canvas> hiddenCanvases = new List<Canvas>();

    static StoreScreenshotCapture instance;
    bool hideMode;
    bool capturing;
    bool paused;
    float pausedTimeScale = 1f;
    float nextHideScan;

    // 숨긴 오브젝트 → (CanvasGroup, 새로 붙였는지, 원래 alpha, 원래 blocksRaycasts)
    readonly Dictionary<GameObject, (CanvasGroup group, bool added, float alpha, bool blocks)> hidden =
        new Dictionary<GameObject, (CanvasGroup, bool, float, bool)>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        if (instance != null)
            return;
        var go = new GameObject("[StoreScreenshotCapture]");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<StoreScreenshotCapture>();
        Debug.Log("[StoreCapture] F8 = 캡처 모드(미션·데미지 측정·배속 숨김) · F10 = 멈춤/재개 · F9 = 6개 언어로 찍기");
    }

    void Update()
    {
        if (capturing)
            return;
        if (Input.GetKeyDown(KeyCode.F8))
        {
            hideMode = !hideMode;
            SetHidden(hideMode);
            Debug.Log($"[StoreCapture] 캡처 모드 {(hideMode ? "켬" : "끔")}");
        }
        if (Input.GetKeyDown(KeyCode.F10))
            TogglePause();
        if (Input.GetKeyDown(KeyCode.F9))
            StartCoroutine(CaptureAll());
    }

    void LateUpdate()
    {
        // 씬이 바뀌거나 새로 생긴 UI도 숨김 (0.5초마다)
        if (hideMode && !capturing && Time.realtimeSinceStartup >= nextHideScan)
        {
            nextHideScan = Time.realtimeSinceStartup + 0.5f;
            SetHidden(true);
        }
    }

    void TogglePause()
    {
        paused = !paused;
        if (paused)
        {
            pausedTimeScale = Time.timeScale;
            Time.timeScale = 0f;
        }
        else
        {
            Time.timeScale = pausedTimeScale;
        }
        Debug.Log($"[StoreCapture] 게임 {(paused ? "멈춤" : "재개")}");
    }

    void SetHidden(bool hide)
    {
        if (!hide)
        {
            foreach (var pair in hidden)
            {
                if (pair.Key == null || pair.Value.group == null)
                    continue;
                if (pair.Value.added)
                    Destroy(pair.Value.group);
                else
                {
                    pair.Value.group.alpha = pair.Value.alpha;
                    pair.Value.group.blocksRaycasts = pair.Value.blocks;
                }
            }
            hidden.Clear();
            foreach (Canvas c in hiddenCanvases)
                if (c != null)
                    c.enabled = true;
            hiddenCanvases.Clear();
            return;
        }

        foreach (Type type in HIDE_CANVAS_TYPES)
            foreach (UnityEngine.Object obj in FindObjectsByType(type, FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (obj is Component comp && comp != null)
                    foreach (Canvas c in comp.GetComponentsInChildren<Canvas>(true))
                        if (c.enabled && !hiddenCanvases.Contains(c))
                        {
                            c.enabled = false;
                            hiddenCanvases.Add(c);
                        }

        foreach (Type type in HIDE_TYPES)
        {
            foreach (UnityEngine.Object obj in FindObjectsByType(type, FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                GameObject go = (obj as Component)?.gameObject;
                if (go == null || hidden.ContainsKey(go))
                    continue;
                CanvasGroup group = go.GetComponent<CanvasGroup>();
                bool added = group == null;
                if (added)
                    group = go.AddComponent<CanvasGroup>();
                hidden[go] = (group, added, group.alpha, group.blocksRaycasts);
                group.alpha = 0f;
                group.blocksRaycasts = false;
            }
        }
    }

    IEnumerator CaptureAll()
    {
        capturing = true;
        float oldTimeScale = Time.timeScale;
        Time.timeScale = 0f;
        SetHidden(true);

        // 글씨가 바뀌면 통 튀는 효과(UiTextPunch, 멈춰도 도는 실제 시간 tween)가 찍히면 글씨가 커져 칸을 벗어남
        // → 찍는 동안 끔 (꺼질 때 크기 원래대로·굴리던 숫자는 최종 값). 글씨를 되돌린 뒤 다시 켬
        List<UiTextPunch> punches = FindObjectsByType<UiTextPunch>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
            .Where(p => p.enabled).ToList();
        foreach (UiTextPunch p in punches)
            p.enabled = false;

        LanguageType original = TranslateManager.GetLanguageType();
        var translator = new ReverseTranslator(original);
        List<(Component comp, string text)> originals = SnapshotTexts();
        string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
        string root = Path.Combine(Directory.GetParent(Application.dataPath).FullName, OUT_DIR);
        int saved = 0;
        int untranslated = 0;

        yield return null;
        foreach (var (lang, code) in LANGS)
        {
            TranslateManager.ChangeLanguage(lang, false); // TranslateText·구독 UI·폰트
            yield return null;
            foreach (var (comp, text) in originals)
            {
                if (comp == null)
                    continue;
                string result = lang == original ? text : translator.Translate(text, lang);
                if (result != null)
                    SetText(comp, result);
                else if (lang != original && lang == LanguageType.en && ReverseTranslator.HasLetters(text))
                {
                    untranslated++;
                    Debug.Log($"[StoreCapture] 못 바꾼 글씨: \"{text}\" ({comp.name})", comp);
                }
            }
            // 레이아웃·글씨 그리기가 끝난 뒤 찍기
            yield return null;
            yield return null;
            yield return new WaitForEndOfFrame();
            Texture2D tex = ScreenCapture.CaptureScreenshotAsTexture();
            string dir = Path.Combine(root, code);
            Directory.CreateDirectory(dir);
            File.WriteAllBytes(Path.Combine(dir, $"{stamp}.png"), tex.EncodeToPNG());
            Destroy(tex);
            saved++;
        }

        // 되돌리기
        TranslateManager.ChangeLanguage(original, false);
        yield return null;
        foreach (var (comp, text) in originals)
            if (comp != null)
                SetText(comp, text);
        foreach (UiTextPunch p in punches)
            if (p != null)
                p.enabled = true; // 켜질 때 지금 글씨를 그대로 받아들임 (안 튐)
        if (!hideMode)
            SetHidden(false);
        Time.timeScale = paused ? 0f : oldTimeScale;
        capturing = false;
        Debug.Log($"[StoreCapture] {saved}장 저장 ({Screen.width}x{Screen.height}): {root}/{{언어}}/{stamp}.png" +
                  (untranslated > 0 ? $" — 못 바꾼 글씨 {untranslated}개(위 로그)" : ""));
    }

    // 지금 보이는 글씨 (TMP + 예전 UI Text)
    static List<(Component, string)> SnapshotTexts()
    {
        var list = new List<(Component, string)>();
        foreach (TMP_Text t in FindObjectsByType<TMP_Text>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            if (!string.IsNullOrEmpty(t.text))
                list.Add((t, t.text));
        foreach (UnityEngine.UI.Text t in FindObjectsByType<UnityEngine.UI.Text>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            if (!string.IsNullOrEmpty(t.text))
                list.Add((t, t.text));
        return list;
    }

    static void SetText(Component comp, string text)
    {
        if (comp is TMP_Text tmp)
            tmp.text = text;
        else if (comp is UnityEngine.UI.Text ui)
            ui.text = text;
    }

    // 번역문 → key 거꾸로 찾기 (찍을 때마다 만듦)
    class ReverseTranslator
    {
        static readonly Regex PLACEHOLDER = new Regex(@"\{(\d+)(:[^}]*)?\}");
        static readonly Regex TAG = new Regex(@"(<[^>]+>)");
        const int MAX_ARG_DEPTH = 2;

        readonly Dictionary<string, TranslateData> exact = new Dictionary<string, TranslateData>();
        readonly List<(Regex re, TranslateData data, int literal, int maxIndex)> templates =
            new List<(Regex, TranslateData, int, int)>();
        readonly Regex pieces;
        readonly Dictionary<(string, LanguageType), string> cache = new Dictionary<(string, LanguageType), string>();

        public ReverseTranslator(LanguageType source)
        {
            TranslateManager.Init();
            foreach (TranslateData data in TranslateManager.translateDic.Values)
            {
                string text = Get(data, source);
                if (string.IsNullOrEmpty(text))
                    continue;
                if (PLACEHOLDER.IsMatch(text))
                    AddTemplate(text, data);
                else if (!exact.ContainsKey(text))
                    exact[text] = data;
            }
            // 조각 바꾸기: 2글자 이상 번역문, 긴 것부터 (정규식 | 는 앞의 것을 먼저 고름)
            var alts = exact.Keys.Where(k => k.Trim().Length >= 2 && HasLetters(k))
                .OrderByDescending(k => k.Length).Select(Regex.Escape).ToList();
            if (alts.Count > 0)
                pieces = new Regex(string.Join("|", alts));
        }

        void AddTemplate(string text, TranslateData data)
        {
            var sb = new StringBuilder("^");
            var seen = new HashSet<int>();
            int last = 0;
            int literal = 0;
            int maxIndex = -1;
            foreach (Match m in PLACEHOLDER.Matches(text))
            {
                string lit = text.Substring(last, m.Index - last);
                literal += lit.Length;
                sb.Append(Regex.Escape(lit));
                int idx = int.Parse(m.Groups[1].Value);
                maxIndex = Mathf.Max(maxIndex, idx);
                sb.Append(seen.Add(idx) ? $"(?<a{idx}>.*?)" : $"\\k<a{idx}>");
                last = m.Index + m.Length;
            }
            string tail = text.Substring(last);
            literal += tail.Length;
            sb.Append(Regex.Escape(tail)).Append("$");
            if (literal < 2) // "{0}" · "{0} {1}" 같은 건 아무 글씨나 맞아서 뺌
                return;
            templates.Add((new Regex(sb.ToString(), RegexOptions.Singleline), data, literal, maxIndex));
        }

        // GetText와 같은 빈 칸 대체 (번체 → 간체 → En → Kr)
        static string Get(TranslateData data, LanguageType lang)
        {
            string text = data.Get(lang);
            if (string.IsNullOrEmpty(text) && lang == LanguageType.zhTw)
                text = data.zhHans;
            if (string.IsNullOrEmpty(text))
                text = data.en;
            if (string.IsNullOrEmpty(text))
                text = data.kr;
            return text;
        }

        public static bool HasLetters(string s) => s.Any(char.IsLetter);

        // 바꿀 수 없으면 null
        public string Translate(string text, LanguageType target) => Translate(text, target, 0);

        string Translate(string text, LanguageType target, int depth)
        {
            if (string.IsNullOrEmpty(text))
                return null;
            if (cache.TryGetValue((text, target), out string cached))
                return cached;
            string result = TranslateCore(text, target, depth);
            cache[(text, target)] = result;
            return result;
        }

        string TranslateCore(string text, LanguageType target, int depth)
        {
            if (exact.TryGetValue(text, out TranslateData data))
                return Get(data, target);

            string formatted = MatchTemplate(text, target, depth);
            if (formatted != null)
                return formatted;

            if (text.Contains('\n'))
            {
                string joined = TranslateParts(text.Split('\n'), "\n", target, depth);
                if (joined != null)
                    return joined;
            }
            if (text.Contains('<'))
            {
                string joined = TranslateParts(TAG.Split(text), "", target, depth);
                if (joined != null)
                    return joined;
            }

            if (pieces != null)
            {
                string replaced = pieces.Replace(text, m => Get(exact[m.Value], target));
                if (replaced != text)
                    return replaced;
            }
            return null;
        }

        // 나눈 조각마다 번역 (태그 조각은 그대로). 하나라도 바뀌었으면 다시 합친 글씨
        string TranslateParts(string[] parts, string separator, LanguageType target, int depth)
        {
            bool changed = false;
            for (int i = 0; i < parts.Length; i++)
            {
                if (parts[i].StartsWith("<") && parts[i].EndsWith(">"))
                    continue;
                string t = Translate(parts[i], target, depth);
                if (t != null && t != parts[i])
                {
                    parts[i] = t;
                    changed = true;
                }
            }
            return changed ? string.Join(separator, parts) : null;
        }

        string MatchTemplate(string text, LanguageType target, int depth)
        {
            (Match match, TranslateData data, int maxIndex) best = (null, null, -1);
            int bestLiteral = -1;
            foreach (var (re, data, literal, maxIndex) in templates)
            {
                if (literal <= bestLiteral)
                    continue;
                Match m = re.Match(text);
                if (!m.Success)
                    continue;
                best = (m, data, maxIndex);
                bestLiteral = literal;
            }
            if (best.match == null)
                return null;

            var args = new object[best.maxIndex + 1];
            for (int i = 0; i <= best.maxIndex; i++)
            {
                Group g = best.match.Groups[$"a{i}"];
                string arg = g.Success ? g.Value : "";
                string translated = depth < MAX_ARG_DEPTH ? Translate(arg, target, depth + 1) : null;
                args[i] = translated ?? arg;
            }
            try
            {
                return string.Format(Get(best.data, target), args);
            }
            catch (FormatException)
            {
                return null;
            }
        }
    }
}
#endif
