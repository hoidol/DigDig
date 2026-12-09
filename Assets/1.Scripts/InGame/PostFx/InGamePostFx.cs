using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// (2026-12-09 사용자) 인게임 색 보정: 에셋 팩마다 다른 채도·밝기(Layer Lab 몬스터 · CartoonVFX/Hovl 이펙트 · 직접 그린 미니언)를
//   화면 전체 색 보정으로 한 색 범위에 맞춤 (그림체 통일 1단계). 값은 프로필 Assets/Settings/InGameColorGradingProfile.asset
// InGame 씬 루트 InGamePostFx(Global Volume + 이 컴포넌트), 만들기 = 메뉴 Tools/InGame/Add Color Grading PostFx To InGame Scene
// 켜고 끄기 비교 = 기기 테스트 패널 [기타] [후처리 켜기/끄기] (SetEnabled: 볼륨 + 카메라 Post Processing 같이)
[RequireComponent(typeof(Volume))]
public class InGamePostFx : MonoBehaviour
{
    public static bool IsEnabled
    {
        get
        {
            var fx = FindFirstObjectByType<InGamePostFx>(FindObjectsInactive.Include);
            return fx != null && fx.isActiveAndEnabled && fx.GetComponent<Volume>().enabled;
        }
    }

    public static bool SetEnabled(bool on)
    {
        var fx = FindFirstObjectByType<InGamePostFx>(FindObjectsInactive.Include);
        if (fx == null)
            return false;
        fx.gameObject.SetActive(true);
        fx.GetComponent<Volume>().enabled = on;
        Camera cam = Camera.main;
        if (cam != null)
            cam.GetUniversalAdditionalCameraData().renderPostProcessing = on;
        return true;
    }
}
