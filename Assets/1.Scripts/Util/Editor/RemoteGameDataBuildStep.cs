using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

// (2026-12-17 사용자) 빌드 전: 지금 데이터(바뀐 CSV 임포트 → 에셋 값)로 앱 기본값 Resources/RemoteGameData/gameData.bytes(암호화) 갱신 + 개발 DB에 올림
//   버전 = 내용이 개발 DB와 같으면 개발 DB 버전 그대로(안 올림), 프로덕션과 같으면 프로덕션 버전(개발 DB에도 그 버전으로 올림),
//          둘 다 다르면 (개발·프로덕션·기본값 중 큰 버전) +0.0.1로 개발 DB에 올림
//   개발 DB에 못 붙으면: 내용이 지금 기본값과 같으면 그 버전, 다르면 기본값 버전 +0.0.1 (개발 DB엔 안 올라감 → 경고). 빌드는 멈추지 않음
//   앱은 이 기본값 버전과 서버 버전이 다를 때만 서버에서 받음 → 출시 전 같은 버전을 프로덕션에도 올릴 것(창 [개발 → 프로덕션 복사])
//   손으로 = 창 Tools/Data/Remote Game Data [빌드 준비] 또는 메뉴 Tools/Data/Remote Game Data - Prepare Build
public class RemoteGameDataBuildStep : IPreprocessBuildWithReport
{
    public const string ASSET_PATH = "Assets/Resources/" + RemoteGameData.BUILTIN_RESOURCE + ".bytes";

    public int callbackOrder => -100;

    public void OnPreprocessBuild(BuildReport report) => Run();

    [MenuItem("Tools/Data/Remote Game Data - Prepare Build")]
    static void RunMenu() => Debug.Log("[RemoteGameData] " + Run());

    // 결과 한 줄 반환 (로그에도 남김)
    public static string Run()
    {
        var data = RemoteGameDataWindow.BuildData(out string summary);
        string content = GameDataVersion.Content(data);

        var builtIn = ReadBuiltIn();
        string builtInVersion = Version(builtIn);

        bool devReachable = RemoteGameDataWindow.Get(FirebaseDatabaseConfig.GAMEDATA_DEV_URL, null, out string devJson, out string devError);
        var dev = devReachable ? GameDataJson.Parse(devJson) : null;
        string devVersion = Version(dev);
        var prod = RemoteGameDataWindow.Get(FirebaseDatabaseConfig.GAMEDATA_PROD_URL, null, out string prodJson, out _) ? GameDataJson.Parse(prodJson) : null;
        string prodVersion = Version(prod);

        string version;
        string result;
        if (dev != null && GameDataVersion.IsValid(devVersion) && GameDataVersion.Content(dev) == content)
        {
            version = devVersion;
            result = $"개발 DB와 같은 값 → 버전 {version} 그대로";
        }
        else if (prod != null && GameDataVersion.IsValid(prodVersion) && GameDataVersion.Content(prod) == content)
        {
            version = prodVersion;
            data[RemoteGameData.VERSION_KEY] = version;
            if (prod.TryGetValue(RemoteGameData.MEMO_KEY, out object prodMemo))
                data[RemoteGameData.MEMO_KEY] = prodMemo;
            result = $"프로덕션과 같은 값 → 버전 {version} 그대로";
            if (devReachable)
                result += RemoteGameDataWindow.Put(FirebaseDatabaseConfig.GAMEDATA_DEV_URL, null, GameDataJson.Serialize(data), out string putError)
                    ? ", 개발 DB에도 같은 버전으로 올림" : $", ⚠ 개발 DB 올리기 실패({putError})";
            else
                result += $", ⚠ 개발 DB에 못 붙음({devError})";
        }
        else if (devReachable)
        {
            version = GameDataVersion.Bump(GameDataVersion.Max(GameDataVersion.Max(devVersion, prodVersion), builtInVersion));
            data[RemoteGameData.VERSION_KEY] = version;
            data[RemoteGameData.MEMO_KEY] = $"{data[RemoteGameData.MEMO_KEY]} build";
            result = RemoteGameDataWindow.Put(FirebaseDatabaseConfig.GAMEDATA_DEV_URL, null, GameDataJson.Serialize(data), out string putError)
                ? $"값이 바뀜 → 개발 DB에 버전 {version}으로 올림"
                : $"⚠ 개발 DB 올리기 실패({putError}) → 기본값만 버전 {version}";
        }
        else if (builtIn != null && GameDataVersion.Content(builtIn) == content && GameDataVersion.IsValid(builtInVersion))
        {
            version = builtInVersion;
            result = $"⚠ 개발 DB에 못 붙음({devError}) → 기본값과 같은 값, 버전 {version} 그대로";
        }
        else
        {
            version = GameDataVersion.Bump(GameDataVersion.Max(builtInVersion, prodVersion));
            result = $"⚠ 개발 DB에 못 붙음({devError}) → 기본값만 버전 {version} (개발 DB에 직접 올릴 것)";
        }

        data[RemoteGameData.VERSION_KEY] = version;
        if (dev != null && version == devVersion && dev.TryGetValue(RemoteGameData.MEMO_KEY, out object devMemo))
            data[RemoteGameData.MEMO_KEY] = devMemo; // 개발 DB와 같은 내용이면 기본값도 개발 DB 그대로
        bool changed = builtIn == null || builtInVersion != version || GameDataVersion.Content(builtIn) != content;
        if (changed)
            WriteBuiltIn(data);
        result += changed ? $", 기본값(Resources) 갱신 ({summary})" : ", 기본값(Resources) 그대로";
        if (prodVersion != version)
            result += $" · 프로덕션 버전 {prodVersion ?? "없음"} ≠ {version} → 출시 전 [개발 → 프로덕션 복사]";
        if (result.Contains("⚠") || prodVersion != version)
            Debug.LogWarning("[RemoteGameData] 빌드 준비: " + result);
        else
            Debug.Log("[RemoteGameData] 빌드 준비: " + result);
        return result;
    }

    static string Version(Dictionary<string, object> data) =>
        data != null && data.TryGetValue(RemoteGameData.VERSION_KEY, out object v) && v != null ? System.Convert.ToString(v) : null;

    static Dictionary<string, object> ReadBuiltIn()
    {
        string path = Path.Combine(Path.GetDirectoryName(Application.dataPath), ASSET_PATH);
        return File.Exists(path) ? GameDataJson.Parse(SaveManager.DecryptText(File.ReadAllText(path))) : null;
    }

    static void WriteBuiltIn(Dictionary<string, object> data)
    {
        string path = Path.Combine(Path.GetDirectoryName(Application.dataPath), ASSET_PATH);
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllText(path, SaveManager.EncryptText(GameDataJson.Serialize(data)));
        AssetDatabase.ImportAsset(ASSET_PATH, ImportAssetOptions.ForceUpdate);
    }
}
