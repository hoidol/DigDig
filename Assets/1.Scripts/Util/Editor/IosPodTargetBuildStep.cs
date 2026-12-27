#if UNITY_IOS
using System.IO;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEngine;

// (2026-12-27 사용자) iOS 빌드의 모든 CocoaPods 타깃 최소 iOS 버전을 게임(PlayerSettings)과 같게 맞춤
// - 일부 pod(광고 SDK 등)가 12.0을 써서 Xcode가 "IPHONEOS_DEPLOYMENT_TARGET is set to 12.0 ..." 에러를 냄
// - EDM4U가 Podfile을 만든 뒤(40), pod install(50) 전에 post_install을 덧붙임
public static class IosPodTargetBuildStep
{
    [PostProcessBuild(45)]
    public static void OnPostProcessBuild(BuildTarget target, string path)
    {
        if (target != BuildTarget.iOS)
            return;
        string podfile = Path.Combine(path, "Podfile");
        if (!File.Exists(podfile))
            return;
        if (File.ReadAllText(podfile).Contains("post_install"))
        {
            Debug.LogWarning("[IosPodTarget] Podfile에 post_install이 이미 있음 → 최소 iOS 버전을 넣지 않음");
            return;
        }
        string version = PlayerSettings.iOS.targetOSVersionString;
        File.AppendAllText(podfile, $@"
post_install do |installer|
  [installer.pods_project, *installer.pods_project.targets.to_a].each do |t|
    t.build_configurations.each do |config|
      config.build_settings['IPHONEOS_DEPLOYMENT_TARGET'] = '{version}'
    end
  end
end
");
    }
}
#endif
