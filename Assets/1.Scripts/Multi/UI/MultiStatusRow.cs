using TMPro;
using UnityEngine;
using UnityEngine.UI;

// (2026-11-27) 다른 유저 한 줄 (MultiPlayersPanel이 템플릿을 복사): 닉네임(순위 표시 없음) · WAVE N · 슬라임 레벨·용사 · [보기]
// (2026-12-17 사용자) + 슬라임 체력 막대(hpFill) · 탈락 표시(outMark + 흐리게). 씬 오브젝트 = 메뉴 Tools/Multi/Add Hp And Out Mark To Player Rows
// (2026-12-19 사용자) WAVE 글씨·진행 막대 빼고 그 자리에 체력 "HP 85%" + 굵은 체력 막대(남은 체력에 따라 초록→노랑→빨강). 메뉴 Tools/Multi/Player Rows Show Hp Instead Of Wave
// 연결이 빈 글씨는 건너뜀 (지금 씬 템플릿엔 미니언 글씨가 없음 → 미니언은 [보기] 화면에서)
public class MultiStatusRow : MonoBehaviour
{
    public TMP_Text rankText;
    public TMP_Text nicknameText;
    public TMP_Text waveText;
    public TMP_Text minionsText;
    public TMP_Text slimeText;
    public Button viewButton;
    public GameObject reachedMark; // 도착 (선택)
    public GameObject outMark;     // (2026-12-17 사용자) 탈락 표시 (어두운 덮개 + "탈락", 꺼 둠). 2026-11-27엔 항상 꺼 뒀음
    public Image hpFill;           // (2026-12-17 사용자) 슬라임 체력 막대 (선택, Filled): hp ÷ 100, 탈락이면 0
    public TMP_Text hpText;        // 체력 % 글씨 (선택)
    public CanvasGroup canvasGroup; // 탈락이면 줄을 흐리게 (선택)
    [Range(0f, 1f)] public float outAlpha = 0.55f;
    [Tooltip("(2026-12-19) 체력 막대·글씨 색을 남은 체력에 따라 (초록 > 50% > 노랑 > 25% > 빨강)")]
    public bool colorHpByAmount = true;
    public Image waveFill;         // (2026-12-11) 진행 막대 (선택, Filled): wave ÷ 목표 wave, 도착이면 가득
    public MultiChatBubble chatBubble; // (2026-12-13 사용자) 이 유저의 빠른 채팅 말풍선 (선택, 꺼 둠)
    // (2026-12-28 사용자) 닉네임을 누르면 신고·숨기기 창 (UserSafetyCanvas, 선택). 버튼 = NicknameText에 붙임. 메뉴 Tools/Multi/Make Nickname Open Report In Player Rows
    //   AI 봇은 닉네임이 터치를 안 받음 → 줄 전체 버튼([보기])으로 넘어감
    public Button nicknameButton;

    public string Uid { get; private set; }
    System.Action<string> onView;
    string nickname;

    void Awake()
    {
        if (viewButton != null)
            viewButton.onClick.AddListener(() => onView?.Invoke(Uid));
        if (nicknameButton != null)
            nicknameButton.onClick.AddListener(() => UserSafetyCanvas.TryOpenForUser(Uid, nickname, null, UserReport.SOURCE_MULTI));
    }

    public void Set(MultiPlayerState p, System.Action<string> view)
    {
        Uid = p.uid;
        onView = view;
        nickname = p.nickname;
        if (nicknameButton != null && nicknameText != null) nicknameText.raycastTarget = !p.ai;
        if (rankText != null) rankText.gameObject.SetActive(false); // (2026-11-27) 순위 표시 없음
        if (nicknameText != null) nicknameText.text = MultiGame.DisplayName(p);
        if (waveText != null) waveText.text = MultiUiText.Wave(p);
        if (minionsText != null) minionsText.text = MultiUiText.Minions(p.minions, 6);
        if (slimeText != null) slimeText.text = MultiUiText.Slime(p);
        if (reachedMark != null) reachedMark.SetActive(p.HasReached);
        bool isOut = p.IsOut;
        if (outMark != null) outMark.SetActive(isOut);
        int hp = isOut ? 0 : p.HpPercent; // (2026-12-20) 체력량(현재/최대), 봇·예전 앱은 %
        if (hpFill != null) hpFill.fillAmount = hp / 100f;
        if (hpText != null) hpText.text = isOut ? "HP 0%" : $"HP {hp}%";
        if (hpFill != null && colorHpByAmount) hpFill.color = HpColor(hp);
        if (canvasGroup != null) canvasGroup.alpha = isOut ? outAlpha : 1f;
        if (hpText != null && colorHpByAmount) hpText.color = HpColor(hp);
        if (waveFill != null) waveFill.fillAmount = p.HasReached ? 1f : Mathf.Clamp01((float)p.wave / MultiGame.GOAL_WAVE);
    }

    static Color HpColor(int hp) =>
        hp > 50 ? new Color(0.36f, 0.86f, 0.38f) : hp > 25 ? new Color(1f, 0.8f, 0.25f) : new Color(1f, 0.33f, 0.3f);
}
