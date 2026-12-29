using System;
using System.IO;
using UnityEditor;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

// 테스트 배포용 배치 빌드 (Tools/build-release.sh가 -executeMethod로 호출).
//   -buildNumber N   Android versionCode / iOS buildNumber
//   -outputPath P    결과 경로 (Android = .apk(App Distribution) 또는 .aab(Play 업로드) 파일, iOS = Xcode 프로젝트 폴더)
// Android 서명: 환경 변수 KS_KEYSTORE_PATH / KS_KEYSTORE_PASS / KS_KEY_ALIAS / KS_KEY_PASS가 있으면 그 키, 없으면 디버그 키.
// iOS 서명: 환경 변수 KS_APPLE_TEAM_ID (자동 서명).
// 운영자 빌드(멀티 채팅 자유 입력): 환경 변수 ADMIN_CHAT=1 (예: ADMIN_CHAT=1 NO_UPLOAD=1 Tools/build-release.sh android)
public static class ReleaseBuild
{
    public const string APP_ID = "com.BEI.BeHero";

    public static void BuildAndroid()
    {
        Run(BuildTarget.Android, NamedBuildTarget.Android, () =>
        {
            PlayerSettings.Android.bundleVersionCode = GetBuildNumber();
            // App Distribution은 APK(바로 설치), Play 스토어는 AAB
            bool appBundle = GetArg("-outputPath").EndsWith(".aab", StringComparison.OrdinalIgnoreCase);
            EditorUserBuildSettings.buildAppBundle = appBundle;

            string keystore = Environment.GetEnvironmentVariable("KS_KEYSTORE_PATH");
            if (appBundle && string.IsNullOrEmpty(keystore))
                Fail("Play용 AAB는 업로드 키로 서명해야 함 (KS_KEYSTORE_PATH 없음)");
            if (appBundle)
                ForceReleaseSettings();
            PlayerSettings.Android.useCustomKeystore = !string.IsNullOrEmpty(keystore);
            if (PlayerSettings.Android.useCustomKeystore)
            {
                PlayerSettings.Android.keystoreName = keystore;
                PlayerSettings.Android.keystorePass = Environment.GetEnvironmentVariable("KS_KEYSTORE_PASS");
                PlayerSettings.Android.keyaliasName = Environment.GetEnvironmentVariable("KS_KEY_ALIAS");
                PlayerSettings.Android.keyaliasPass = Environment.GetEnvironmentVariable("KS_KEY_PASS");
            }
        });
    }

    public static void BuildIOS()
    {
        Run(BuildTarget.iOS, NamedBuildTarget.iOS, () =>
        {
            PlayerSettings.iOS.buildNumber = GetBuildNumber().ToString();
            string teamId = Environment.GetEnvironmentVariable("KS_APPLE_TEAM_ID");
            if (!string.IsNullOrEmpty(teamId))
            {
                PlayerSettings.iOS.appleDeveloperTeamID = teamId;
                PlayerSettings.iOS.appleEnableAutomaticSigning = true;
            }
        });
    }

    static void Run(BuildTarget target, NamedBuildTarget named, Action setup)
    {
        string output = GetArg("-outputPath") ?? throw new Exception("-outputPath 없음");

        if (EditorUserBuildSettings.activeBuildTarget != target)
            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildPipeline.GetBuildTargetGroup(target), target);

        PlayerSettings.SetApplicationIdentifier(named, APP_ID);
        setup();

        // Addressables는 플레이어 빌드에 자동 포함되지 않으므로 먼저 빌드
        AddressableAssetSettings.CleanPlayerContent();
        AddressableAssetSettings.BuildPlayerContent(out var addrResult);
        if (!string.IsNullOrEmpty(addrResult.Error))
            Fail("Addressables 빌드 실패: " + addrResult.Error);

        // (2026-12-29 사용자) 운영자 빌드: 환경 변수 ADMIN_CHAT=1 → 정의 기호 ADMIN_CHAT(멀티 채팅 메뉴에 자유 입력 칸, MultiAdminChatInput) + 출시 상태(실서버)
        bool adminChat = Environment.GetEnvironmentVariable("ADMIN_CHAT") == "1";
        if (adminChat)
            ForceReleaseSettings();

        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output)));
        var options = new BuildPlayerOptions
        {
            scenes = Array.ConvertAll(Array.FindAll(EditorBuildSettings.scenes, s => s.enabled), s => s.path),
            locationPathName = output,
            target = target,
            options = BuildOptions.None,
            extraScriptingDefines = adminChat ? new[] { "ADMIN_CHAT" } : null,
        };
        if (adminChat)
            Debug.Log("[ReleaseBuild] 운영자 빌드 (ADMIN_CHAT)");
        BuildReport report = BuildPipeline.BuildPlayer(options);
        if (report.summary.result != BuildResult.Succeeded)
            Fail($"빌드 실패: {report.summary.result} (에러 {report.summary.totalErrors})");

        Debug.Log($"[ReleaseBuild] 성공 {target} v{PlayerSettings.bundleVersion} ({GetBuildNumber()}) → {output}");
        EditorApplication.Exit(0);
    }

    // (2026-12-25 사용자) Play(AAB) = 출시 상태로 강제: BuildSetting 테스트 모드 끔(테스트 패널·치트·테스트 광고·가짜 멀티 서버·개발 DB 전부 꺼짐)
    //   빌드 복사본(~/KingSlime-Build)의 에셋만 바꿈 → 메인 에디터의 테스트 설정은 그대로. Firebase 배포(APK·IPA)는 메인 설정 그대로
    static void ForceReleaseSettings()
    {
        var setting = AssetDatabase.LoadAssetAtPath<BuildSetting>("Assets/Resources/BuildSetting.asset");
        if (setting == null)
            Fail("Assets/Resources/BuildSetting.asset 없음");
        if (setting.isTestMode)
        {
            setting.isTestMode = false;
            EditorUtility.SetDirty(setting);
            AssetDatabase.SaveAssets();
        }
        Debug.Log("[ReleaseBuild] 출시 상태: BuildSetting.isTestMode = false");
    }

    static int GetBuildNumber()
    {
        string arg = GetArg("-buildNumber");
        return arg != null ? int.Parse(arg) : 1;
    }

    static string GetArg(string name)
    {
        string[] args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++)
            if (args[i] == name) return args[i + 1];
        return null;
    }

    static void Fail(string msg)
    {
        Debug.LogError("[ReleaseBuild] " + msg);
        EditorApplication.Exit(1);
    }
}
