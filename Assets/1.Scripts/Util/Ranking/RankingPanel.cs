using TMPro;
using UnityEngine;
using UnityEngine.Serialization;

public class RankingPanel : MonoBehaviour
{
    // (2026-12-05) RankingNumText = "우승 N 클리어 N" (번역 Ranking_Record). 이전엔 순위 숫자
    [FormerlySerializedAs("numText")]
    public TMP_Text recordText;
    [Tooltip("순위 숫자 (선택, 비우면 표시 안 함)")]
    public TMP_Text rankNumText;
    public TMP_Text nicknameText;
    [FormerlySerializedAs("waveText")]
    public TMP_Text scoreText; // (2026-11-30) 멀티 승점 (이전 wave)
    public GameObject myHighlight; // 내 줄 강조 (선택)

    // 머리글에 승점이 있으므로 숫자만. 승점 없음은 "-"
    public static string GetScoreText(int score) => score > 0 ? score.ToString() : "-";

    public static string GetRecordText(int champion, int clear)
        => string.Format(TranslateManager.GetText("Ranking_Record"), Mathf.Max(0, champion), Mathf.Max(0, clear));

    // numOverride : 순위 대신 표시할 문자열 (목록 밖 "100+" 등)
    public void SetRanking(RankData data, bool isMine, string numOverride = null)
    {
        if (rankNumText != null)
            rankNumText.text = numOverride ?? data.num.ToString();
        if (recordText != null)
            recordText.text = GetRecordText(data.champion, data.clear);
        nicknameText.text = data.nickname;
        scoreText.text = GetScoreText(data.score);
        if (myHighlight != null)
            myHighlight.SetActive(isMine);
    }
}
