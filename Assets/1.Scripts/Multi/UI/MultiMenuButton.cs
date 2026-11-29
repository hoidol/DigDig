// (2026-11-28) 로비 하단 메뉴 바 [멀티플레이](MultiButton, 이전 TownButton) → 멀티 메뉴 창(MultiMenuCanvas)
// 다른 하단 버튼과 달리 로비 화면(LobbyState)을 바꾸지 않고 창만 띄움
public class MultiMenuButton : ButtonUI
{
    public override void OnClickedBtn()
    {
        if (MultiMenuCanvas.Instance != null)
            MultiMenuCanvas.Instance.OpenCanvas();
        else
            UnityEngine.Debug.LogWarning("[MultiMenuButton] MultiMenuCanvas 없음 — 메뉴 Tools/Lobby/Setup Multi Menu Popup");
    }
}
