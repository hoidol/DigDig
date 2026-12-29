using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using UnityEditor;
using UnityEngine;

// (2026-12-17) 서버 게임 수치(RemoteGameData) 올리기 창: 메뉴 Tools/Data/Remote Game Data
//   지금 에셋 값(바뀐 CSV 먼저 임포트) → CSV 열 이름 JSON → Realtime Database gameData 노드에 통째로 넣음(REST PUT)
//   [개발 DB에 올리기]   gamedata-dev  : 로그인 없음 (규칙 firebase/gamedata-dev.rules.json)
//   [프로덕션에 올리기]  gamedata-prod : 관리자 키(콘솔 → 프로젝트 설정 → 서비스 계정 → 데이터베이스 비밀번호) 필요. 키는 이 컴퓨터 EditorPrefs에만 저장
//   [개발 → 프로덕션 복사] 개발 DB에서 확인한 값을 그대로 프로덕션으로 (키 필요). 키 없이 옮기려면 콘솔에서 개발 DB JSON 내보내기 → 프로덕션 가져오기
//   [JSON 파일] firebase/gameData.json (콘솔에서 직접 가져오기용)
// 바꿀 값만 남겨도 되지만 이 창은 전체를 넣음 (서버에 없는 값 = 앱 값)
// (2026-12-17 사용자) gameData/version = "0.0.0"부터. 앱은 버전만 먼저 읽고 저장해 둔 값과 같으면 전체를 안 받음
//   → 값을 바꿔 올릴 땐 버전을 꼭 올릴 것 (같은 버전이면 경고). memo = 올린 시각 + 메모
public class RemoteGameDataWindow : EditorWindow
{
    const string OUTPUT = "firebase/gameData.json";
    const string SECRET_PREFS = "RemoteGameData_ProdSecret";
    static readonly string[] ASSET_ROOTS = { "Assets/AddressableResources", "Assets/Resources" };

    const string MEMO_KEY = RemoteGameData.MEMO_KEY;
    const string FIRST_VERSION = GameDataVersion.FIRST;

    string secret;
    string memo = "";
    string version = FIRST_VERSION;
    string devVersion, prodVersion; // 서버에 있는 버전 (null = 없음·못 읽음)
    string log = "";
    Vector2 scroll;
    // (2026-12-19 사용자) 앱 버전 체크 (AppVersionCheck, appVersion 칸)
    string appMin = "", appLatest = "", appAndroidUrl = "", appIosUrl = "", appDiscordUrl = "";
    string appDevNow, appProdNow;

    [MenuItem("Tools/Data/Remote Game Data")]
    static void Open() => GetWindow<RemoteGameDataWindow>("Remote Game Data");

    [MenuItem("Tools/Data/Remote Game Data - Upload To Dev DB")]
    static void UploadDevMenu() => GetWindow<RemoteGameDataWindow>("Remote Game Data").UploadDev();

    void OnEnable()
    {
        secret = EditorPrefs.GetString(SECRET_PREFS, "");
        RefreshVersions();
        ReadAppVersion();
    }

    void RefreshVersions()
    {
        devVersion = ReadVersion(FirebaseDatabaseConfig.GAMEDATA_DEV_URL, null);
        prodVersion = ReadVersion(FirebaseDatabaseConfig.GAMEDATA_PROD_URL, secret);
        string max = GameDataVersion.Max(devVersion, prodVersion);
        version = max == null ? FIRST_VERSION : GameDataVersion.Bump(max);
        Repaint();
    }

    public static string ReadVersion(string dbUrl, string auth)
    {
        if (!Send(HttpMethod.Get, dbUrl, auth, null, out string body, out _, RemoteGameData.VERSION_KEY))
            return null;
        object v = string.IsNullOrWhiteSpace(body) ? null : Google.MiniJSON.Json.Deserialize(body);
        return v == null ? null : Convert.ToString(v);
    }

    // 같은 버전이면 앱이 새로 받지 않음 → 버전 올리기 / 그대로 / 취소. 계속하면 true
    bool ConfirmVersion(string target, string serverVersion)
    {
        if (!GameDataVersion.IsValid(version))
        {
            EditorUtility.DisplayDialog("버전", $"버전은 0.0.0 형식이어야 합니다: '{version}'", "확인");
            return false;
        }
        if (serverVersion != version)
            return true;
        int pick = EditorUtility.DisplayDialogComplex("같은 버전", $"{target}에 이미 버전 {version}이 있습니다.\n같은 버전으로 올리면 이 버전을 받아 둔 앱은 새 값을 받지 않습니다.", $"{GameDataVersion.Bump(version)}로 올리기", "취소", "그대로 올리기");
        if (pick == 1)
            return false;
        if (pick == 0)
            version = GameDataVersion.Bump(version);
        return true;
    }

    void OnGUI()
    {
        EditorGUILayout.LabelField("서버 게임 수치 (경험치·적·스테이지·미니언·용사)", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("지금 에셋 값(바뀐 CSV는 먼저 임포트)을 gameData 노드에 통째로 넣습니다. 앱은 프로덕션 DB를 읽습니다 (BuildSetting 테스트 모드 '개발 DB' 체크 시 개발 DB).", MessageType.Info);
        using (new EditorGUILayout.HorizontalScope())
        {
            EditorGUILayout.LabelField($"서버 버전  개발 {devVersion ?? "없음"} · 프로덕션 {prodVersion ?? "없음"}");
            if (GUILayout.Button("다시 읽기", GUILayout.Width(70)))
                RefreshVersions();
        }
        using (new EditorGUILayout.HorizontalScope())
        {
            version = EditorGUILayout.TextField(new GUIContent("올릴 버전", "0.0.0부터. 값을 바꿔 올릴 땐 꼭 올림 (같으면 앱이 안 받음)"), version);
            if (GUILayout.Button("+0.0.1", GUILayout.Width(70)))
                version = GameDataVersion.Bump(version);
        }
        memo = EditorGUILayout.TextField(new GUIContent("메모 (memo, 올린 시각 뒤에 붙음)"), memo);

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("개발 DB", FirebaseDatabaseConfig.GAMEDATA_DEV_URL, EditorStyles.miniLabel);
        if (GUILayout.Button("개발 DB에 올리기", GUILayout.Height(30)))
            UploadDev();

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("프로덕션 DB", FirebaseDatabaseConfig.GAMEDATA_PROD_URL, EditorStyles.miniLabel);
        EditorGUI.BeginChangeCheck();
        secret = EditorGUILayout.PasswordField(new GUIContent("관리자 키", "콘솔 → 프로젝트 설정 → 서비스 계정 → 데이터베이스 비밀번호 (gamedata-prod). 이 컴퓨터에만 저장"), secret);
        if (EditorGUI.EndChangeCheck())
            EditorPrefs.SetString(SECRET_PREFS, secret ?? "");
        using (new EditorGUI.DisabledScope(string.IsNullOrEmpty(secret)))
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("프로덕션에 올리기 (지금 에셋 값)", GUILayout.Height(30)))
                UploadProd();
            if (GUILayout.Button("개발 → 프로덕션 복사", GUILayout.Height(30)))
                CopyDevToProd();
        }

        EditorGUILayout.Space();
        if (GUILayout.Button("JSON 파일로 저장 (" + OUTPUT + ")"))
            SaveFile();
        if (GUILayout.Button("빌드 준비: 앱 기본값(Resources) 갱신 + 개발 DB (빌드할 때 자동)"))
        {
            Log(RemoteGameDataBuildStep.Run());
            RefreshVersions();
        }

        EditorGUILayout.Space();
        AppVersionGUI();

        EditorGUILayout.Space();
        scroll = EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.TextArea(log, GUILayout.ExpandHeight(true));
        EditorGUILayout.EndScrollView();
    }

    void Log(string msg)
    {
        log = $"[{DateTime.Now:HH:mm:ss}] {msg}\n" + log;
        Debug.Log("[RemoteGameData] " + msg);
        Repaint();
    }

    // ---- 동작
    void UploadDev()
    {
        devVersion = ReadVersion(FirebaseDatabaseConfig.GAMEDATA_DEV_URL, null);
        if (!ConfirmVersion("개발 DB", devVersion))
            return;
        var data = Build(out string summary);
        if (Put(FirebaseDatabaseConfig.GAMEDATA_DEV_URL, null, GameDataJson.Serialize(data), out string error))
        {
            devVersion = version;
            Log($"개발 DB에 올림 (버전 {version}, {summary})");
        }
        else
            Log($"개발 DB 올리기 실패: {error}");
    }

    void UploadProd()
    {
        prodVersion = ReadVersion(FirebaseDatabaseConfig.GAMEDATA_PROD_URL, secret);
        if (!ConfirmVersion("프로덕션 DB", prodVersion))
            return;
        var data = Build(out string summary);
        if (!EditorUtility.DisplayDialog("프로덕션에 올리기", $"출시 중인 앱이 받는 값이 바뀝니다.\n\n버전 {prodVersion ?? "없음"} → {version}\n{summary}", "올리기", "취소"))
            return;
        if (Put(FirebaseDatabaseConfig.GAMEDATA_PROD_URL, secret, GameDataJson.Serialize(data), out string error))
        {
            prodVersion = version;
            Log($"프로덕션 DB에 올림 (버전 {version}, {summary})");
        }
        else
            Log($"프로덕션 DB 올리기 실패: {error}");
    }

    void CopyDevToProd()
    {
        if (!Get(FirebaseDatabaseConfig.GAMEDATA_DEV_URL, null, out string json, out string error))
        {
            Log($"개발 DB 받기 실패: {error}");
            return;
        }
        var data = GameDataJson.Parse(json);
        if (data == null)
        {
            Log("개발 DB에 gameData가 없음");
            return;
        }
        string copyVersion = data.TryGetValue(RemoteGameData.VERSION_KEY, out object cv) ? Convert.ToString(cv) : null;
        prodVersion = ReadVersion(FirebaseDatabaseConfig.GAMEDATA_PROD_URL, secret);
        string warn = copyVersion == prodVersion ? "\n\n⚠ 프로덕션과 버전이 같아 이 버전을 받아 둔 앱은 새 값을 받지 않습니다. 개발 DB에 버전을 올려 다시 올린 뒤 복사하세요." : "";
        if (!EditorUtility.DisplayDialog("개발 → 프로덕션 복사", $"개발 DB 값을 프로덕션에 그대로 넣습니다.\n출시 중인 앱이 받는 값이 바뀝니다.\n\n버전 {prodVersion ?? "없음"} → {copyVersion ?? "없음"}\n{Summary(data)}{warn}", "복사", "취소"))
            return;
        if (Put(FirebaseDatabaseConfig.GAMEDATA_PROD_URL, secret, json, out error))
        {
            prodVersion = copyVersion;
            Log($"개발 → 프로덕션 복사 완료 (버전 {copyVersion}, {Summary(data)})");
        }
        else
            Log($"프로덕션 DB 올리기 실패: {error}");
    }

    void SaveFile()
    {
        var data = Build(out string summary);
        string path = Path.Combine(Path.GetDirectoryName(Application.dataPath), OUTPUT);
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllText(path, GameDataJson.Serialize(data, pretty: true) + "\n");
        Log($"{OUTPUT} 저장 ({summary})");
        EditorUtility.RevealInFinder(path);
    }

    // ---- REST (gameData 노드 통째로)
    static string NodeUrl(string dbUrl, string auth, string child = null, string root = null) =>
        dbUrl.TrimEnd('/') + "/" + (root ?? RemoteGameData.ROOT_PATH) + (string.IsNullOrEmpty(child) ? "" : "/" + child) + ".json"
        + (string.IsNullOrEmpty(auth) ? "" : "?auth=" + Uri.EscapeDataString(auth));

    public static bool Put(string dbUrl, string auth, string json, out string error) => Send(HttpMethod.Put, dbUrl, auth, json, out _, out error);
    public static bool Get(string dbUrl, string auth, out string body, out string error) => Send(HttpMethod.Get, dbUrl, auth, null, out body, out error);

    static bool Send(HttpMethod method, string dbUrl, string auth, string json, out string body, out string error, string child = null, string root = null)
    {
        body = null;
        error = null;
        try
        {
            EditorUtility.DisplayProgressBar("Remote Game Data", $"{method} {dbUrl}", 0.5f);
            using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
            using var req = new HttpRequestMessage(method, NodeUrl(dbUrl, auth, child, root));
            if (json != null)
                req.Content = new StringContent(json, Encoding.UTF8, "application/json");
            using HttpResponseMessage res = client.SendAsync(req).GetAwaiter().GetResult();
            body = res.Content.ReadAsStringAsync().GetAwaiter().GetResult();
            if (res.IsSuccessStatusCode)
                return true;
            error = $"{(int)res.StatusCode} {body}" + ((int)res.StatusCode == 401 ? " (규칙 게시·관리자 키 확인)" : "");
            return false;
        }
        catch (Exception e)
        {
            error = e.GetBaseException().Message;
            return false;
        }
        finally
        {
            EditorUtility.ClearProgressBar();
        }
    }

    // ---- 지금 에셋 값 → JSON 데이터
    public static Dictionary<string, object> BuildData(out string summary)
    {
        DataTableImporter.ImportChanged();

        var root = new Dictionary<string, object>
        {
            { RemoteGameData.VERSION_KEY, FIRST_VERSION },
            { MEMO_KEY, DateTime.Now.ToString("yyyy-MM-dd HH:mm") },
        };
        Add(root, UserExpEntry.Instance);
        foreach (EnemyData d in Find<EnemyData>())
            Add(root, new EnemyDataEntry(d));
        foreach (StageData d in Find<StageData>())
            Add(root, new StageDataEntry(d));
        // 미니언 = MinionData.csv에 있는 종만 (안 쓰는 예전 에셋 제외)
        TableReader minionTable = TableReader.Load("MinionData.csv");
        foreach (MinionData d in Find<MinionData>().Where(d => !string.IsNullOrEmpty(d.key) && minionTable?.Find("Key", d.key) != null))
            Add(root, new MinionDataEntry(d));
        HeroDataTable heroTable = HeroDataTable.Instance;
        if (heroTable != null)
            foreach (HeroDataTable.HeroData h in heroTable.heroDatas.Where(h => !string.IsNullOrEmpty(h?.key)))
                Add(root, new HeroDataEntry(h));
        summary = Summary(root);
        return root;
    }

    Dictionary<string, object> Build(out string summary)
    {
        var data = BuildData(out summary);
        data[RemoteGameData.VERSION_KEY] = version;
        if (!string.IsNullOrWhiteSpace(memo))
            data[MEMO_KEY] = $"{data[MEMO_KEY]} {memo.Trim()}";
        return data;
    }

    static string Summary(Dictionary<string, object> root) =>
        string.Join(", ", root.Where(p => p.Value is Dictionary<string, object>).Select(p => $"{p.Key} {((Dictionary<string, object>)p.Value).Count}"));

    static void Add(Dictionary<string, object> root, RemoteDataEntry entry)
    {
        if (!root.TryGetValue(entry.Table, out object t))
            root[entry.Table] = t = new Dictionary<string, object>();
        var rows = (Dictionary<string, object>)t;
        if (entry.Key == null)
        {
            foreach (var pair in entry.Export())
                rows[pair.Key] = pair.Value;
            return;
        }
        if (rows.ContainsKey(entry.Key))
            Debug.LogWarning($"[RemoteGameData] {entry.Table}/{entry.Key} 중복 → 먼저 찾은 에셋 값");
        else
            rows[entry.Key] = entry.Export();
    }

    static IEnumerable<T> Find<T>() where T : ScriptableObject =>
        AssetDatabase.FindAssets($"t:{typeof(T).Name}", ASSET_ROOTS.Where(AssetDatabase.IsValidFolder).ToArray())
            .Select(AssetDatabase.GUIDToAssetPath)
            .OrderBy(p => p, StringComparer.Ordinal)
            .Select(AssetDatabase.LoadAssetAtPath<T>)
            .Where(a => a != null);

    // ---- (2026-12-19 사용자) 앱 버전 (타이틀 업데이트 안내, AppVersionCheck). gameData와 따로 appVersion 칸
    void AppVersionGUI()
    {
        EditorGUILayout.LabelField("앱 버전 (타이틀 업데이트 안내)", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox($"지금 앱 버전 {Application.version}. 최소 버전보다 낮은 앱 = 업데이트해야 들어감(강제), 최신 버전보다 낮은 앱 = [업데이트]/[나중에]. 비우면 체크 안 함.\n프로덕션은 규칙 firebase/gamedata-prod.rules.json(appVersion 읽기)을 콘솔에 게시해야 앱이 읽음.", MessageType.Info);
        EditorGUILayout.LabelField($"서버  개발 {appDevNow ?? "없음"} · 프로덕션 {appProdNow ?? "없음"}", EditorStyles.miniLabel);
        appMin = EditorGUILayout.TextField(new GUIContent("최소 버전 (강제)", "이보다 낮으면 업데이트 전엔 못 들어감"), appMin);
        appLatest = EditorGUILayout.TextField(new GUIContent("최신 버전 (권장)", "이보다 낮으면 [나중에]로 넘길 수 있는 안내"), appLatest);
        appAndroidUrl = EditorGUILayout.TextField(new GUIContent("Android 스토어 주소", "비우면 Play 스토어 기본 주소(번들 ID)"), appAndroidUrl);
        appIosUrl = EditorGUILayout.TextField(new GUIContent("iOS 스토어 주소", "예: https://apps.apple.com/app/id1234567890 (비우면 iOS는 버튼이 아무것도 안 함)"), appIosUrl);
        appDiscordUrl = EditorGUILayout.TextField(new GUIContent("디스코드 초대 주소", "멀티 운영자 채팅에 '디스코드'가 있으면 말풍선을 눌러 여는 주소 (비우면 MultiChat 코드 기본값)"), appDiscordUrl);
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("다시 읽기", GUILayout.Width(70)))
                ReadAppVersion();
            if (GUILayout.Button("개발 DB에 올리기"))
                UploadAppVersion(FirebaseDatabaseConfig.GAMEDATA_DEV_URL, null, "개발 DB");
            using (new EditorGUI.DisabledScope(string.IsNullOrEmpty(secret)))
                if (GUILayout.Button("프로덕션에 올리기 (관리자 키)"))
                    UploadAppVersion(FirebaseDatabaseConfig.GAMEDATA_PROD_URL, secret, "프로덕션");
        }
    }

    static string AppVersionSummary(string body)
    {
        if (string.IsNullOrWhiteSpace(body) || body.Trim() == "null")
            return null;
        var d = Google.MiniJSON.Json.Deserialize(body) as Dictionary<string, object>;
        if (d == null)
            return null;
        d.TryGetValue(AppVersionCheck.MIN_KEY, out object min);
        d.TryGetValue(AppVersionCheck.LATEST_KEY, out object latest);
        return $"최소 {min ?? "-"} / 최신 {latest ?? "-"}";
    }

    void ReadAppVersion()
    {
        string devBody = null, prodBody = null;
        if (Send(HttpMethod.Get, FirebaseDatabaseConfig.GAMEDATA_DEV_URL, null, null, out devBody, out _, null, AppVersionCheck.ROOT_PATH))
            appDevNow = AppVersionSummary(devBody);
        if (Send(HttpMethod.Get, FirebaseDatabaseConfig.GAMEDATA_PROD_URL, secret, null, out prodBody, out _, null, AppVersionCheck.ROOT_PATH))
            appProdNow = AppVersionSummary(prodBody);
        // 입력칸이 비었으면 서버 값(프로덕션 → 개발)으로 채움
        string src = !string.IsNullOrWhiteSpace(prodBody) && prodBody.Trim() != "null" ? prodBody : devBody;
        if (!string.IsNullOrWhiteSpace(src) && Google.MiniJSON.Json.Deserialize(src) is Dictionary<string, object> d)
        {
            string Get(string k) => d.TryGetValue(k, out object v) && v != null ? Convert.ToString(v) : "";
            if (string.IsNullOrEmpty(appMin)) appMin = Get(AppVersionCheck.MIN_KEY);
            if (string.IsNullOrEmpty(appLatest)) appLatest = Get(AppVersionCheck.LATEST_KEY);
            if (string.IsNullOrEmpty(appAndroidUrl)) appAndroidUrl = Get(AppVersionCheck.ANDROID_URL_KEY);
            if (string.IsNullOrEmpty(appIosUrl)) appIosUrl = Get(AppVersionCheck.IOS_URL_KEY);
            if (string.IsNullOrEmpty(appDiscordUrl)) appDiscordUrl = Get(AppVersionCheck.DISCORD_URL_KEY);
        }
        Repaint();
    }

    void UploadAppVersion(string dbUrl, string auth, string target)
    {
        foreach (string v in new[] { appMin, appLatest })
            if (!string.IsNullOrWhiteSpace(v) && !System.Text.RegularExpressions.Regex.IsMatch(v.Trim(), @"^\d+(\.\d+)*$"))
            {
                EditorUtility.DisplayDialog("앱 버전", $"버전은 1.0.3 형식: '{v}'", "확인");
                return;
            }
        if (AppVersionCheck.Compare(appMin, appLatest) > 0)
        {
            EditorUtility.DisplayDialog("앱 버전", "최소 버전이 최신 버전보다 높습니다.", "확인");
            return;
        }
        if (!string.IsNullOrWhiteSpace(appMin) && AppVersionCheck.Compare(Application.version, appMin) < 0
            && !EditorUtility.DisplayDialog("앱 버전", $"지금 앱 버전 {Application.version}이 최소 버전 {appMin}보다 낮습니다.\n이 버전으로 나간 앱은 모두 업데이트 전엔 못 들어갑니다. 올릴까요?", "올리기", "취소"))
            return;
        var data = new Dictionary<string, object>();
        void Put(string k, string v) { if (!string.IsNullOrWhiteSpace(v)) data[k] = v.Trim(); }
        Put(AppVersionCheck.MIN_KEY, appMin);
        Put(AppVersionCheck.LATEST_KEY, appLatest);
        Put(AppVersionCheck.ANDROID_URL_KEY, appAndroidUrl);
        Put(AppVersionCheck.IOS_URL_KEY, appIosUrl);
        Put(AppVersionCheck.DISCORD_URL_KEY, appDiscordUrl);
        string json = data.Count == 0 ? "null" : Google.MiniJSON.Json.Serialize(data);
        if (Send(HttpMethod.Put, dbUrl, auth, json, out _, out string error, null, AppVersionCheck.ROOT_PATH))
            Log($"앱 버전 → {target}: {json}");
        else
            Log($"앱 버전 {target} 올리기 실패: {error}");
        ReadAppVersion();
    }
}
