using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-09) 설정 창 [언어] 버튼 → 언어 선택 팝업
// 모양 = MultiMenuCanvas(작은 창) 복사, 언어 칸 = 탭 버튼 모양(Tab_03, 지금 언어만 Focus)
// 씬에 만들기 = 메뉴 Tools/Lobby/Add LanguageSelectCanvas To Lobby Scene (다시 실행하면 지우고 새로)
// 언어 칸은 템플릿(buttonTemplate) 1개를 TranslateManager.SUPPORTED 수만큼 복사 → 템플릿 모양을 고치면 전부 바뀜
public class LanguageSelectCanvas : CanvasUI<LanguageSelectCanvas>
{
    public Transform listRoot;              // 언어 칸이 놓이는 곳 (세로 레이아웃)
    public LanguageTapButton buttonTemplate; // 꺼 둔 템플릿
    public Button closeButton;
    public Button dimButton;                // 바깥(어두운 바탕) 누르면 닫힘 (선택)

    readonly List<LanguageTapButton> buttons = new List<LanguageTapButton>();

    void Awake()
    {
        if (closeButton != null)
            closeButton.onClick.AddListener(CloseCanvas);
        if (dimButton != null)
            dimButton.onClick.AddListener(CloseCanvas);
    }

    void OnEnable()
    {
        EnsureButtons();
        RefreshSelection();
    }

    void EnsureButtons()
    {
        if (buttons.Count > 0)
            return;
        if (buttonTemplate == null || listRoot == null)
        {
            Debug.LogWarning("[LanguageSelectCanvas] buttonTemplate/listRoot 연결 없음 → 메뉴 Tools/Lobby/Add LanguageSelectCanvas To Lobby Scene");
            return;
        }
        buttonTemplate.gameObject.SetActive(false);
        LanguageType[] langs = TranslateManager.SUPPORTED;
        for (int i = 0; i < langs.Length; i++)
        {
            LanguageTapButton b = Instantiate(buttonTemplate, listRoot);
            b.name = $"Language_{langs[i]}";
            b.gameObject.SetActive(true);
            b.Setup(this, langs[i]);
            buttons.Add(b);
        }
    }

    public void RefreshSelection()
    {
        LanguageType cur = TranslateManager.GetLanguageType();
        foreach (LanguageTapButton b in buttons)
            b.SetSelected(b.language == cur);
    }

    public void Select(LanguageType language)
    {
        if (language != TranslateManager.GetLanguageType())
            TranslateManager.ChangeLanguage(language);
        RefreshSelection();
        CloseCanvas(); // closeCallback = SettingCanvas.Refresh
    }
}
