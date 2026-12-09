using TMPro;

// (2026-12-09) 언어 선택 팝업의 언어 칸 = 탭 버튼 모양(TapButton: Tab_03, 선택 = Focus)
// TapContainer 없이 LanguageSelectCanvas가 선택 표시를 정함
public class LanguageTapButton : TapButton
{
    public TMP_Text label;
    public LanguageType language;
    LanguageSelectCanvas owner;

    public void Setup(LanguageSelectCanvas owner, LanguageType language)
    {
        this.owner = owner;
        this.language = language;
        if (label != null)
            label.text = TranslateManager.GetTitle(language); // 언어 이름은 그 언어로
    }

    public override void UpdateButton()
    {
        SetSelected(language == TranslateManager.GetLanguageType());
    }

    public override void OnClickedBtn()
    {
        SoundManager.Play(SFXType.TabChange);
        if (owner != null)
            owner.Select(language);
    }
}
