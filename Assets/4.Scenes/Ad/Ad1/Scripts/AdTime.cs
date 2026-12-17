// (2026-12-17) 광고 전용: 씬에 붙는 스크립트는 Editor 폴더에 둘 수 없어서(Unity가 막음) 파일 전체를 UNITY_EDITOR로 감쌈 → 빌드(플레이어)에는 코드가 없음
#if UNITY_EDITOR
using UnityEngine;

// (2026-12-17 사용자) 광고 연출 시간: 전체 재생 속도(Ad1.gameSpeed)를 UI 연출(손가락·릴·슬롯·띠·대기)에도 적용
//   게임 시간(Time.timeScale)은 Ad1이 따로 맞춤. 여기는 실제 시간 기준 연출용
public static class AdTime
{
    public static float Speed = 1f;
    public static float Delta => Time.unscaledDeltaTime * Speed;
    public static WaitForSecondsRealtime Wait(float seconds) => new WaitForSecondsRealtime(seconds / Mathf.Max(0.01f, Speed));
}
#endif
