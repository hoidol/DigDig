#if UNITY_IOS
using System;
using System.IO;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditor.iOS.Xcode;
using UnityEngine;

// (2026-12-26 사용자) 에디터에서 바로 iOS 빌드할 때 Info.plist 빌드 번호(CFBundleVersion) 자동 입력
// - 번호 = ~/.kingslime-release/build-number + 1 (Tools/build-release.sh와 같은 파일, 넣은 뒤 기록. 지우거나 줄이지 말 것)
//   PlayerSettings에 더 큰 번호를 적어 두면 그 번호
// - 배치 빌드(build-release.sh)는 스크립트가 번호를 넣고 기록하므로 건드리지 않음
// 앱 이름·추적 문구 = AppLocalizationBuildStep, 광고 ID = GMA PListProcessor, 페이스북 = FBXcodePostProcess
public static class IosInfoBuildStep
{
    static string BuildNumberFile => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".kingslime-release", "build-number");

    [PostProcessBuild(210)] // AppLocalizationBuildStep(200) 뒤
    public static void OnPostProcessBuild(BuildTarget target, string path)
    {
        if (target != BuildTarget.iOS || Application.isBatchMode)
            return;

        int last = 0;
        if (File.Exists(BuildNumberFile) && !int.TryParse(File.ReadAllText(BuildNumberFile).Trim(), out last))
        {
            Debug.LogError($"[IosInfo] 빌드 번호 파일을 읽을 수 없음 → 번호를 넣지 않음 : {BuildNumberFile}");
            return;
        }
        int.TryParse(PlayerSettings.iOS.buildNumber, out int manual);
        int number = Math.Max(last + 1, manual);

        string plistPath = Path.Combine(path, "Info.plist");
        var plist = new PlistDocument();
        plist.ReadFromFile(plistPath);
        plist.root.SetString("CFBundleVersion", number.ToString());
        plist.WriteToFile(plistPath);

        Directory.CreateDirectory(Path.GetDirectoryName(BuildNumberFile));
        File.WriteAllText(BuildNumberFile, number + "\n");
        Debug.Log($"[IosInfo] iOS 빌드 번호 {number}");
    }
}
#endif
