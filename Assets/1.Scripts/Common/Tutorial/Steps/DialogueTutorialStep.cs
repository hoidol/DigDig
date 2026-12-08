using UnityEngine;

// 대화 블록: 화면 중앙 대화창에 대사를 하나씩 보여 주고, 화면을 터치하면 다음 대사. 마지막 대사 뒤에 다음 단계
public class DialogueTutorialStep : TutorialStep
{
    [Header("화자 (TutorialCanvas.speakers의 key). 이름·초상화가 대화창에 나옴")]
    public string speakerKey = "Slime";

    [Header("대사 목록 (번역 key면 번역문, 아니면 적은 글씨 그대로)")]
    [TextArea(2, 5)]
    public string[] lines;

    [Header("(2026-12-08) 대화 동안 게임 시간 멈춤 (wave 중 대화용, 끝나면 이전 속도로)")]
    public bool pauseGame;

    int lineIdx;
    float prevTimeScale = -1f;

    protected override void OnEnter()
    {
        if (pauseGame)
        {
            HitStop.Cancel();
            prevTimeScale = Time.timeScale;
            Time.timeScale = 0f;
        }
        if (lines == null || lines.Length == 0 || Canvas == null)
        {
            Complete();
            return;
        }

        lineIdx = 0;
        ShowLine();
    }

    protected override void OnExit()
    {
        if (prevTimeScale >= 0f && Time.timeScale == 0f)
            Time.timeScale = prevTimeScale > 0f ? prevTimeScale : 1f;
        prevTimeScale = -1f;
        if (Canvas != null)
            Canvas.HideDialogue();
    }

    void ShowLine()
    {
        Canvas.ShowDialogue(speakerKey, GetText(lines[lineIdx]), OnTouched);
    }

    void OnTouched()
    {
        lineIdx++;
        if (lineIdx >= lines.Length)
        {
            Complete();
            return;
        }
        ShowLine();
    }

    public static string GetText(string line)
    {
        if (string.IsNullOrEmpty(line))
            return "";
        return TranslateManager.HasKey(line) ? TranslateManager.GetText(line) : line;
    }
}
