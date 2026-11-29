using TMPro;
using UnityEngine;

// (2026-11-27) 로비 멀티 전적 글씨 "우승 N · 클리어 N" (판수는 저장만, 표시 안 함)
// (2026-11-28) 멀티 메뉴 창(MultiMenuCanvas)의 "현재 전적" 칸. titleKey가 있으면 첫 줄에 그 글씨(번역 key)
[RequireComponent(typeof(TMP_Text))]
public class MultiRecordText : MonoBehaviour
{
    public string titleKey;
    public bool showTotal; // (2026-11-28) "우승 N · 클리어 N · 총 N" (총 = 온라인 판수 multiGames)

    void OnEnable()
    {
        if (UserDataManager.Instance == null)
            return;
        UserData user = UserDataManager.Instance.userData;
        string record = showTotal
            ? string.Format(TranslateManager.GetText("Multi_RecordTotal"), user.multiChampion, user.multiClear, user.multiGames)
            : string.Format(TranslateManager.GetText("Multi_Record"), user.multiChampion, user.multiClear);
        GetComponent<TMP_Text>().text = string.IsNullOrEmpty(titleKey) ? record : $"{TranslateManager.GetText(titleKey)}\n{record}";
    }
}
