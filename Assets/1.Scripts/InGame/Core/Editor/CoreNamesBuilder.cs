using System.Text.RegularExpressions;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// (2026-12-20 사용자) 보급품 → 슬라임 코어: 열린 씬마다
//   1. 오브젝트 이름 Supply* → Core* (SupplyCanvas → CoreCanvas, SupplyCard → CoreCard …)
//   2. CoreCanvas.titleText 연결 (제목 글씨 = TranslateText key Supply_Title) → 실행 중 단계별 제목 (코어 개방·연마·개화·초월)
//   3. 하단 다시 열기 버튼(CoreReopenButton) 글씨 key Supply_Title → Core_ReopenButton ("코어")
//   4. 에디터에서 보이는 글씨도 코어 컨셉으로: 번역 글씨 새로 그림(내 코어·슬라임 코어 선택), 카드 자리 글씨(개방·코어 이름·코어 설명),
//      내 코어 칸 wave 10·20·30·40, 제목 자동 크기(한 줄, "코어 초월 Wave 40"·"Choose a Slime Core"가 안 넘치게)
//   씬 저장은 직접 (InGame·MultiGame·MultiGameUI·Ad1)
public static class CoreNamesBuilder
{
    static readonly Regex OLD = new Regex(@"^Supply(Canvas|Card|OpenButton|OwnedInfo|OwnedPanel|OwnedRow|ReopenButton|Slot)");

    [MenuItem("Tools/InGame/Apply Slime Core Names")]
    static void Apply()
    {
        int renamed = 0, titles = 0, buttons = 0, texts = 0;
        ReloadTranslate();
        for (int s = 0; s < SceneManager.sceneCount; s++)
        {
            Scene scene = SceneManager.GetSceneAt(s);
            if (!scene.isLoaded)
                continue;
            bool dirty = false;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                {
                    if (!OLD.IsMatch(t.name))
                        continue;
                    Undo.RecordObject(t.gameObject, "Slime Core Names");
                    t.name = OLD.Replace(t.name, "Core$1");
                    renamed++;
                    dirty = true;
                }
                foreach (CoreCanvas c in root.GetComponentsInChildren<CoreCanvas>(true))
                {
                    if (c.titleText != null)
                        continue;
                    TMP_Text title = FindKeyText(c.transform, "Supply_Title");
                    if (title == null)
                    {
                        Debug.LogWarning($"[CoreNames] {scene.name}/{c.name}: 제목 글씨(TranslateText key Supply_Title)를 못 찾음 → titleText를 직접 연결");
                        continue;
                    }
                    Undo.RecordObject(c, "Slime Core Names");
                    c.titleText = title;
                    EditorUtility.SetDirty(c);
                    titles++;
                    dirty = true;
                }
                foreach (CoreReopenButton b in root.GetComponentsInChildren<CoreReopenButton>(true))
                {
                    foreach (TranslateText tt in b.GetComponentsInChildren<TranslateText>(true))
                    {
                        if (tt.key != "Supply_Title")
                            continue;
                        Undo.RecordObject(tt, "Slime Core Names");
                        tt.key = "Core_ReopenButton";
                        EditorUtility.SetDirty(tt);
                        buttons++;
                        dirty = true;
                    }
                }
            }
            foreach (GameObject root in scene.GetRootGameObjects())
                foreach (CoreCanvas c in root.GetComponentsInChildren<CoreCanvas>(true))
                {
                    texts += Placeholders(c);
                    dirty = true;
                }
            if (dirty)
                EditorSceneManager.MarkSceneDirty(scene);
        }
        Debug.Log($"[CoreNames] 이름 {renamed}개 · 제목 연결 {titles}개 · 다시 열기 버튼 글씨 {buttons}개 · 글씨 {texts}개 (씬 저장은 직접)");
    }

    static TMP_Text FindKeyText(Transform root, string key)
    {
        foreach (TranslateText tt in root.GetComponentsInChildren<TranslateText>(true))
            if (tt.key == key)
                return tt.text != null ? tt.text : tt.GetComponent<TMP_Text>();
        return null;
    }

    // 에디터는 번역 사전을 한 번만 읽음 → 새 CSV 글씨가 보이게 다시 읽기
    static void ReloadTranslate()
    {
        var f = typeof(TranslateManager).GetField("init", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
        if (f != null)
            f.SetValue(null, false);
        TranslateManager.Init();
    }

    static int Placeholders(CoreCanvas c)
    {
        int n = 0;
        foreach (TranslateText tt in c.GetComponentsInChildren<TranslateText>(true))
        {
            TMP_Text t = tt.text != null ? tt.text : tt.GetComponent<TMP_Text>();
            if (t == null) continue;
            Undo.RecordObject(t, "Slime Core Names");
            tt.UpdatePanel();
            EditorUtility.SetDirty(t);
            n++;
        }
        foreach (TMP_Text t in c.GetComponentsInChildren<TMP_Text>(true))
        {
            if (t.GetComponent<TranslateText>() != null) continue;
            string v = null;
            Transform p = t.transform.parent;
            switch (t.name)
            {
                case "GradeText": v = TranslateManager.GetText("Core_Stage1"); break;
                case "NameText": v = p != null && p.name == "CellTemplate" ? "코어" : "코어 이름"; break;
                case "DescText": v = "코어 설명"; break;
                case "WaveText":
                    Transform slot = p != null ? p.parent : null;
                    if (slot != null && slot.name.StartsWith("Slot") && int.TryParse(slot.name.Substring(4), out int i) && i >= 1 && i <= ItemManager.SUPPLY_WAVES.Length)
                        v = $"wave {ItemManager.SUPPLY_WAVES[i - 1]}";
                    break;
            }
            if (v == null || t.text == v) continue;
            Undo.RecordObject(t, "Slime Core Names");
            t.text = v;
            EditorUtility.SetDirty(t);
            n++;
        }
        if (c.titleText != null)
        {
            Undo.RecordObject(c.titleText, "Slime Core Names");
            c.titleText.textWrappingMode = TextWrappingModes.NoWrap;
            c.titleText.enableAutoSizing = true;
            c.titleText.fontSizeMax = Mathf.Max(c.titleText.fontSizeMax, c.titleText.fontSize > 0 ? c.titleText.fontSize : 76);
            c.titleText.fontSizeMin = 36;
            EditorUtility.SetDirty(c.titleText);
        }
        return n;
    }
}
