using TMPro;
using UnityEngine;

// (2026-12-23 사용자) 왼쪽 하단 아주 작은 글씨로 앱 버전 + 게임 수치(GameData) 버전 표시 (문의·확인용)
//   예) "v1.10 | Data 0.0.12" / 서버 값을 안 쓰면(에디터 기본) "Data -"
//   오브젝트 = 메뉴 Tools/UI/Add Version Label To Open Scene (Title 씬 TitleCanvas · Lobby 씬 SettingCanvas). 위치·크기·색은 씬에서 직접 수정
//   게임 수치는 Title에서 받거나 로비에서 다시 받으면 바뀌므로 잠깐마다 다시 확인
public class VersionLabel : MonoBehaviour
{
    const float REFRESH_SEC = 1f;

    public TMP_Text text;

    string shownData;
    float nextRefresh;

    void OnEnable()
    {
        if (text == null)
            Debug.LogWarning("[VersionLabel] text 연결 없음 → 메뉴 Tools/UI/Add Version Label To Open Scene");
        shownData = null;
        Refresh();
    }

    void Update()
    {
        if (Time.unscaledTime < nextRefresh)
            return;
        Refresh();
    }

    void Refresh()
    {
        nextRefresh = Time.unscaledTime + REFRESH_SEC;
        if (text == null)
            return;
        string data = RemoteGameData.DisplayVersion ?? "-";
        if (data == shownData)
            return;
        shownData = data;
        text.text = $"v{Application.version} | Data {data}";
    }
}
