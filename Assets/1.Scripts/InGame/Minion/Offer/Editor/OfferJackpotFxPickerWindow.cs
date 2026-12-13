using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// (2026-12-12 사용자) 같은 종 3장(잭팟) 축하 연출 5가지를 직접 보고 고르는 창 (Sound Picker처럼)
// - 창 = Tools/UI/Offer Jackpot Fx Picker. InGame 씬을 Play한 상태에서 [▶ 연출만] / [▶ 슬롯부터](카드 다시 지급, 3장 같음) 로 보기
// - [선택] = 씬 MinionOfferPanel/JackpotFx(OfferJackpotFx.style)에 저장. Play 중에 고르면 Play를 끝낼 때 씬에 반영 → 씬 저장은 직접
[InitializeOnLoad]
public class OfferJackpotFxPickerWindow : EditorWindow
{
    const string PENDING_KEY = "OfferJackpotFxPicker.Pending";

    static readonly (OfferJackpotFxStyle style, string name, string desc)[] STYLES =
    {
        (OfferJackpotFxStyle.Pop, "1. 팝", "\"대박!\"이 통통 튀어나오며 흔들 + 별이 사방으로 터짐 (가볍고 빠름)"),
        (OfferJackpotFxStyle.Sunburst, "2. 금빛 후광", "글씨 뒤에서 금빛 줄기가 돌며 펼쳐지고 둥근 빛이 숨 쉼 (보상 획득 느낌)"),
        (OfferJackpotFxStyle.Confetti, "3. 색종이 폭발", "세 카드에서 색종이가 위로 터져 팔랑팔랑 떨어짐 + 글씨가 위에서 떨어져 통통"),
        (OfferJackpotFxStyle.FlashStamp, "4. 섬광 도장", "하얀 섬광 + 큰 글씨가 '쾅' 찍히고 충격파 + 카드 줄 흔들림 (가장 강렬)"),
        (OfferJackpotFxStyle.GoldRain, "5. 황금 비", "위에서 금 조각이 쏟아짐 + 글자마다 무지개색 물결 (피버 느낌)"),
    };

    Vector2 scroll;

    static OfferJackpotFxPickerWindow()
    {
        EditorApplication.playModeStateChanged += s =>
        {
            if (s == PlayModeStateChange.EnteredEditMode && EditorPrefs.HasKey(PENDING_KEY))
            {
                int v = EditorPrefs.GetInt(PENDING_KEY);
                EditorPrefs.DeleteKey(PENDING_KEY);
                SaveToScene((OfferJackpotFxStyle)v);
            }
        };
    }

    [MenuItem("Tools/UI/Offer Jackpot Fx Picker")]
    public static void Open() => GetWindow<OfferJackpotFxPickerWindow>("잭팟 연출 고르기");

    static OfferJackpotFx FindFx()
    {
        var offer = Object.FindFirstObjectByType<MinionOfferSystem>(FindObjectsInactive.Include);
        return offer != null ? offer.jackpotFx : null;
    }

    void OnGUI()
    {
        OfferJackpotFx fx = FindFx();
        EditorGUILayout.HelpBox("같은 미니언 3장이 나오면: 마지막 칸이 멈출 때 세 칸 모두 Lv.2 + 축하 연출.\n" +
            "InGame 씬을 Play한 상태에서 보기. [선택]은 씬 JackpotFx에 저장(Play 중이면 Play를 끝낼 때) → 씬 저장은 직접.", MessageType.Info);
        if (fx == null)
        {
            EditorGUILayout.HelpBox("씬에 JackpotFx가 없음 → InGame 씬을 열고 메뉴 Tools/InGame/Add Offer Jackpot Fx 실행", MessageType.Warning);
            if (GUILayout.Button("Tools/InGame/Add Offer Jackpot Fx 실행"))
                OfferJackpotFxBuilder.Build();
            return;
        }
        OfferJackpotFxStyle saved = EditorPrefs.HasKey(PENDING_KEY) ? (OfferJackpotFxStyle)EditorPrefs.GetInt(PENDING_KEY) : fx.style;
        EditorGUILayout.LabelField("현재 선택", STYLES[(int)saved].name, EditorStyles.boldLabel);
        bool playing = Application.isPlaying && MinionOfferSystem.Instance != null;
        if (!playing)
            EditorGUILayout.HelpBox("보기 버튼은 Play 중에만 동작", MessageType.None);

        scroll = EditorGUILayout.BeginScrollView(scroll);
        foreach (var s in STYLES)
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                GUIStyle title = new GUIStyle(EditorStyles.boldLabel);
                if (s.style == saved)
                    title.normal.textColor = new Color(1f, 0.8f, 0.2f);
                EditorGUILayout.LabelField(s.name + (s.style == saved ? "  ✔ 선택됨" : ""), title);
                EditorGUILayout.LabelField(s.desc, EditorStyles.wordWrappedMiniLabel);
                using (new EditorGUILayout.HorizontalScope())
                {
                    using (new EditorGUI.DisabledScope(!playing))
                    {
                        if (GUILayout.Button("▶ 연출만"))
                            MinionOfferSystem.Instance.PreviewJackpotFx(s.style);
                        if (GUILayout.Button("▶ 슬롯부터"))
                        {
                            MinionOfferSystem.Instance.jackpotFx.style = s.style;
                            MinionOfferSystem.Instance.DealJackpotForTest();
                        }
                    }
                    if (GUILayout.Button("선택", GUILayout.Width(70)))
                        Select(s.style);
                }
            }
        }
        EditorGUILayout.EndScrollView();
    }

    static void Select(OfferJackpotFxStyle style)
    {
        if (Application.isPlaying)
        {
            EditorPrefs.SetInt(PENDING_KEY, (int)style);
            OfferJackpotFx fx = FindFx();
            if (fx != null)
                fx.style = style;
            Debug.Log($"[OfferJackpotFxPicker] {style} 선택 → Play를 끝내면 씬에 반영 (씬 저장은 직접)");
        }
        else
            SaveToScene(style);
    }

    static void SaveToScene(OfferJackpotFxStyle style)
    {
        OfferJackpotFx fx = FindFx();
        if (fx == null)
        {
            Debug.LogWarning("[OfferJackpotFxPicker] 씬에 JackpotFx 없음 → 선택 반영 못 함");
            return;
        }
        Undo.RecordObject(fx, "Jackpot Fx Style");
        fx.style = style;
        EditorUtility.SetDirty(fx);
        EditorSceneManager.MarkSceneDirty(fx.gameObject.scene);
        Debug.Log($"[OfferJackpotFxPicker] 씬 JackpotFx.style = {style} (씬 저장은 직접)");
    }
}
