// Firebase 이벤트 이름 모음. 같은 이벤트를 여러 곳에서 찍을 때 이름이 어긋나지 않도록 여기에 추가해서 쓴다.
// 규칙: 소문자 snake_case, 40자 이하 (FirebaseEvent 주석 참고)
// (2026-12-21) 실제로 찍는 곳 = GameAnalytics (이벤트별 파라미터·의도도 거기 주석)
public static class FirebaseEventName
{
    // 1. 어디서 그만두나
    public const string TUTORIAL_BEGIN = "tutorial_begin";       // Firebase 권장 이벤트 이름
    public const string TUTORIAL_STEP = "tutorial_step";
    public const string TUTORIAL_COMPLETE = "tutorial_complete"; // Firebase 권장 이벤트 이름
    public const string STAGE_START = "stage_start";

    // 2·3. 어디가 어렵나 / 무엇이 세고 안 쓰이나
    public const string WAVE_REACH = "wave_reach";   // 5 wave마다
    public const string STAGE_FAIL = "stage_fail";   // 슬라임 사망 (부활 전 포함, 죽을 때마다)
    public const string STAGE_END = "stage_end";     // 판을 떠날 때 (clear/dead/quit)
    public const string REVIVE_CHOICE = "revive_choice"; // 부활 창에서 고른 것 (revive/ad_fail/giveup)

    // 4. 용사 선택
    public const string HERO_PICK = "hero_pick";

    // 5. 결제
    public const string IAP_CLICK = "iap_click";
    public const string IAP_SUCCESS = "iap_success";
    public const string IAP_FAIL = "iap_fail";

    // 6·7. 광고 / 광고 뒤 이탈
    public const string AD_SHOW = "ad_show";         // 광고 결과 (성공/실패)
    public const string AD_LEAVE = "ad_leave";       // 광고를 본 뒤 60초 안에 앱을 내림·판을 나감

    // 8. 멀티 대기
    public const string MULTI_JOIN = "multi_join";       // 참여 누름
    public const string MULTI_MATCHED = "multi_matched"; // 방이 차서 판 시작
    public const string MULTI_CANCEL = "multi_cancel";   // 기다리다 취소
    public const string MULTI_WAIT_LEAVE = "multi_wait_leave"; // 기다리다 앱을 내림
    public const string MULTI_JOIN_FAIL = "multi_join_fail";

    // 9. 싱글·멀티 중 무엇을 많이 하나 (2026-12-29, 새 판 시작 때만·이어하기 제외)
    public const string SINGLE_START = "single_start";
    public const string MULTI_START = "multi_start";
}
