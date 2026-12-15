using TMPro;
using UnityEngine;

// (2026-11-28) 로비 하단 메뉴 바 [멀티 플레이](MultiButton, 이전 TownButton) → 멀티 메뉴 창(MultiMenuCanvas)
// 다른 하단 버튼과 달리 로비 화면(LobbyState)을 바꾸지 않고 창만 띄움
// (2026-12-11 사용자) 유저 레벨 < GameSetting.MULTI_UNLOCK_LEVEL(3)이면 잠금: lockedObject(어둡게 + 자물쇠 + "Lv.3") 켬, 누르면 토스트
//   잠금 UI는 씬에 있음 (메뉴 Tools/Lobby/Apply Multi Entry Changes)
public class MultiMenuButton : ButtonUI
{
    public GameObject lockedObject;   // 잠김일 때만 켜짐 (Dim + 자물쇠 + Lv 글씨)
    public TMP_Text lockLevelText;    // "Lv.3" (코드가 채움)

    int shownLevel = -1;

    public static int UserLevel => UserDataManager.Instance != null ? UserDataManager.Instance.userMyInfoManager.userMyInfoData.lv : 0;
    public static bool IsUnlocked => BuildSetting.MultiIgnoreLevelLock || UserLevel >= GameSetting.MULTI_UNLOCK_LEVEL; // (2026-12-14) 테스트: 레벨 잠금 무시

    void OnEnable() => Refresh();

    // 레벨업은 로비에 있는 동안에도 일어남 → 레벨이 바뀔 때만 다시 그림
    void Update()
    {
        if (UserLevel != shownLevel)
            Refresh();
    }

    void Refresh()
    {
        shownLevel = UserLevel;
        bool locked = !IsUnlocked;
        if (lockedObject != null && lockedObject.activeSelf != locked)
            lockedObject.SetActive(locked);
        if (lockLevelText != null)
            lockLevelText.text = $"Lv.{GameSetting.MULTI_UNLOCK_LEVEL}";
    }

    // 잠김이면 토스트 + 실패 소리, true = 잠김
    public static bool BlockIfLocked()
    {
        if (IsUnlocked)
            return false;
        SoundManager.Play(SFXType.Fail_NotEnough);
        ToastCanvas.Toast(string.Format(TranslateManager.GetText("Multi_UnlockLevel"), GameSetting.MULTI_UNLOCK_LEVEL));
        return true;
    }

    public override void OnClickedBtn()
    {
        if (BlockIfLocked())
            return;
        if (MultiMenuCanvas.Instance != null)
            MultiMenuCanvas.Instance.OpenCanvas();
        else
            Debug.LogWarning("[MultiMenuButton] MultiMenuCanvas 없음");
    }
}
