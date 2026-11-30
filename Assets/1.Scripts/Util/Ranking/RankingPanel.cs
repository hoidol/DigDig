using TMPro;
using UnityEngine;
using UnityEngine.Serialization;

public class RankingPanel : MonoBehaviour
{
    public TMP_Text numText;
    public TMP_Text nicknameText;
    [FormerlySerializedAs("waveText")]
    public TMP_Text scoreText; // (2026-11-30) 멀티 점수 (이전 wave)
    public GameObject myHighlight; // 내 줄 강조 (선택)

    // 머리글에 점수가 있으므로 숫자만. 점수 없음은 "-"
    public static string GetScoreText(int score) => score > 0 ? score.ToString() : "-";

    // numOverride : 순위 대신 표시할 문자열 (목록 밖 "100+" 등)
    public void SetRanking(RankData data, bool isMine, string numOverride = null)
    {
        numText.text = numOverride ?? data.num.ToString();
        nicknameText.text = data.nickname;
        scoreText.text = GetScoreText(data.score);
        if (myHighlight != null)
            myHighlight.SetActive(isMine);
    }
}
