using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

// Tools/Build/Release Build: Tools/build-release.sh를 버튼으로 실행 (빌드 = 빌드 전용 복사본 ~/KingSlime-Build, 이 에디터는 계속 써도 됨).
// 진행 중 여부 = 스크립트가 만드는 ~/.kingslime-release/build.lock (터미널에서 돌린 빌드도 보임).
public class ReleaseBuildWindow : EditorWindow
{
    static readonly string Home = Environment.GetEnvironmentVariable("HOME");
    static string ReleaseDir => Path.Combine(Home, ".kingslime-release");
    static string LockPath => Path.Combine(ReleaseDir, "build.lock");
    static string OutPath => Path.Combine(ReleaseDir, "release-window.out");
    static string ConfigPath => Path.Combine(ReleaseDir, "config.sh");
    static string BuildDir => Path.Combine(Home, "KingSlime-Build");
    static string ScriptPath => Path.GetFullPath(Path.Combine(Application.dataPath, "../Tools/build-release.sh"));

    const string WAS_RUNNING_KEY = "ReleaseBuildWindow.wasRunning";
    const string LABEL_KEY = "ReleaseBuildWindow.label";
    const string START_KEY = "ReleaseBuildWindow.start";
    const float START_GRACE = 15f; // 시작 직후 잠금 파일이 생기기 전엔 끝난 걸로 보지 않음

    string notes = "";
    Vector2 logScroll;
    double nextPoll;
    string logTail = "";

    [MenuItem("Tools/Build/Release Build", priority = 0)]
    static void Open() => GetWindow<ReleaseBuildWindow>("Release Build").minSize = new Vector2(420, 480);

    void OnEnable() => ReadLog();

    void Update()
    {
        if (EditorApplication.timeSinceStartup < nextPoll) return;
        nextPoll = EditorApplication.timeSinceStartup + 1;

        bool running = IsRunning(out _);
        bool wasRunning = SessionState.GetBool(WAS_RUNNING_KEY, false);
        if (running || wasRunning) { ReadLog(); Repaint(); }
        if (wasRunning && !running)
        {
            if (EditorApplication.timeSinceStartup - SessionState.GetFloat(START_KEY, 0) < START_GRACE) return;
            OnFinished();
        }
        SessionState.SetBool(WAS_RUNNING_KEY, running);
    }

    void OnGUI()
    {
        bool running = IsRunning(out int pid);

        EditorGUILayout.LabelField("릴리스 노트 (비우면 마지막 커밋 메시지)", EditorStyles.boldLabel);
        notes = EditorGUILayout.TextArea(notes, GUILayout.Height(48));
        EditorGUILayout.HelpBox("빌드는 메인 프로젝트의 커밋 + 작업 중 변경을 ~/KingSlime-Build로 복사해서 합니다. 빌드 중에도 이 에디터는 계속 써도 됩니다.", MessageType.None);

        using (new EditorGUI.DisabledScope(running))
        {
            Section("Android → Firebase App Distribution (APK)");
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("빌드만")) Run("android", "Android APK 빌드", noUpload: true);
                if (GUILayout.Button("빌드 + Firebase 배포")) Run("android", "Android 빌드 + Firebase 배포");
                if (GUILayout.Button("마지막 빌드 Firebase 배포")) Run("android", "Android Firebase 배포", uploadOnly: true);
            }

            Section("iOS → Firebase App Distribution (Ad Hoc IPA, KS_APPLE_TEAM_ID 필요)");
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("빌드만")) Run("ios", "iOS IPA 빌드", noUpload: true);
                if (GUILayout.Button("빌드 + Firebase 배포")) Run("ios", "iOS 빌드 + Firebase 배포");
                if (GUILayout.Button("마지막 빌드 Firebase 배포")) Run("ios", "iOS Firebase 배포", uploadOnly: true);
            }

            Section("Android → Play 내부 테스트 (AAB, PLAY_SERVICE_ACCOUNT_JSON 필요)");
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("빌드만")) Run("play", "AAB 빌드", noUpload: true);
                if (GUILayout.Button("빌드 + Play 업로드")) Run("play", "AAB 빌드 + Play 업로드");
                if (GUILayout.Button("마지막 빌드 Play 업로드")) Run("play", "Play 업로드", uploadOnly: true);
            }
        }

        EditorGUILayout.Space();
        using (new EditorGUILayout.HorizontalScope())
        {
            string label = SessionState.GetString(LABEL_KEY, "");
            GUILayout.Label(running ? $"진행 중: {label} (pid {pid})" : "대기 중", EditorStyles.boldLabel);
            GUILayout.FlexibleSpace();
            if (running && GUILayout.Button("중지", GUILayout.Width(60))
                && EditorUtility.DisplayDialog("빌드 중지", "진행 중인 빌드를 중지할까요?", "중지", "취소"))
                Stop(pid);
        }
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("빌드 폴더 열기")) EditorUtility.RevealInFinder(Path.Combine(BuildDir, "Builds"));
            if (GUILayout.Button("설정 파일 열기")) EditorUtility.OpenWithDefaultApp(ConfigPath);
            if (GUILayout.Button("로그 새로고침")) ReadLog();
        }

        logScroll = EditorGUILayout.BeginScrollView(logScroll, GUILayout.ExpandHeight(true));
        EditorGUILayout.SelectableLabel(logTail, EditorStyles.textArea, GUILayout.ExpandHeight(true),
            GUILayout.MinHeight(EditorStyles.textArea.CalcHeight(new GUIContent(logTail), position.width - 30)));
        EditorGUILayout.EndScrollView();
    }

    static void Section(string title)
    {
        EditorGUILayout.Space(6);
        EditorGUILayout.LabelField(title, EditorStyles.boldLabel);
    }

    void Run(string platform, string label, bool noUpload = false, bool uploadOnly = false)
    {
        if (!File.Exists(ScriptPath)) { Debug.LogError($"[ReleaseBuild] 스크립트 없음: {ScriptPath}"); return; }
        Directory.CreateDirectory(ReleaseDir);
        File.WriteAllText(OutPath, $"▶ {label} ({DateTime.Now:HH:mm:ss})\n");

        string cmd = $"{Q(ScriptPath)} {platform}" + (string.IsNullOrWhiteSpace(notes) ? "" : $" -m {Q(notes.Trim())}")
                     + $" >> {Q(OutPath)} 2>&1";
        // 터미널과 같은 깨끗한 환경 + 로그인 셸(PATH에 firebase·node 등) — 에디터 프로세스 환경 변수를 넘기지 않음
        string env = $"HOME={Q(Home)} USER={Q(Environment.UserName)} LANG=en_US.UTF-8 TERM=dumb"
                     + (noUpload ? " NO_UPLOAD=1" : "") + (uploadOnly ? " UPLOAD_ONLY=1" : "");
        var psi = new ProcessStartInfo("/bin/zsh", $"-c {Q($"/usr/bin/env -i {env} /bin/zsh -lc {Q(cmd)}")}")
        {
            UseShellExecute = false, CreateNoWindow = true,
            WorkingDirectory = Path.GetDirectoryName(Application.dataPath),
        };
        try { Process.Start(psi); }
        catch (Exception e) { Debug.LogError($"[ReleaseBuild] 실행 실패: {e.Message}"); return; }

        SessionState.SetString(LABEL_KEY, label);
        SessionState.SetBool(WAS_RUNNING_KEY, true);
        SessionState.SetFloat(START_KEY, (float)EditorApplication.timeSinceStartup);
        Debug.Log($"[ReleaseBuild] 시작: {label} — 진행은 Tools/Build/Release Build 창");
        ReadLog();
    }

    void OnFinished()
    {
        ReadLog();
        string label = SessionState.GetString(LABEL_KEY, "빌드");
        string last = logTail.TrimEnd().Split('\n').LastOrDefault() ?? "";
        bool ok = last.StartsWith("완료");
        if (ok) Debug.Log($"[ReleaseBuild] {label} 완료: {last}");
        else Debug.LogError($"[ReleaseBuild] {label} 실패 — 로그: {OutPath}\n{last}");
        ShowNotification(new GUIContent(ok ? $"{label} 완료" : $"{label} 실패"));
    }

    static void Stop(int pid)
    {
        // 스크립트 + 빌드 복사본 Unity·Xcode 빌드·업로드 정리
        Process.Start("/bin/zsh", $"-c {Q($"pkill -TERM -P {pid}; kill -TERM {pid}; pkill -f {Q("projectPath " + BuildDir)}; rm -f {Q(LockPath)}")}");
    }

    static bool IsRunning(out int pid)
    {
        pid = 0;
        if (!File.Exists(LockPath) || !int.TryParse(File.ReadAllText(LockPath).Trim(), out pid)) return false;
        try { return !Process.GetProcessById(pid).HasExited; }
        catch { return false; }
    }

    void ReadLog()
    {
        if (!File.Exists(OutPath)) { logTail = ""; return; }
        string text;
        using (var fs = new FileStream(OutPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
        using (var sr = new StreamReader(fs)) text = sr.ReadToEnd();
        // git 진행률(\r로 덮어쓰는 줄)은 마지막 값만
        var lines = text.Replace("\r\n", "\n").Split('\n')
            .Select(l => l.Contains('\r') ? l.Substring(l.LastIndexOf('\r') + 1) : l);
        logTail = string.Join("\n", lines.TakeLast(60));
        logScroll.y = float.MaxValue;
    }

    static string Q(string s) => "'" + s.Replace("'", "'\\''") + "'"; // 셸 작은따옴표 인용
}
