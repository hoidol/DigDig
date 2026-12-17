// Realtime Database 인스턴스 URL 모음. 서버 주소는 여기 한 곳에서만 관리한다.
//
// 유저 데이터 샤딩
// - 유저마다 처음 저장할 때 샤드(USERDATA_URLS 인덱스)를 배정하고, 랭킹 인스턴스의 shardMap/{uid}에 기록해 고정한다.
//   → 인스턴스를 추가해도 기존 유저는 원래 샤드 그대로. 옮기지 않는다.
// - 새 유저 배정 대상은 ASSIGNABLE_SHARDS. 이 안에서 uid 해시로 골고루 나눈다.
//
// 인스턴스 추가하는 법
// 1. Firebase 콘솔에서 인스턴스 생성 + users 보안 규칙 복사
// 2. USERDATA_URLS **맨 뒤에** URL 추가 (순서/인덱스 절대 변경·삭제 금지: shardMap에 인덱스로 저장됨)
// 3. ASSIGNABLE_SHARDS 조정 (예: 새 인스턴스에만 몰기 { 2 } / 전체에 골고루 { 0, 1, 2 })
// 4. 꽉 찬 인스턴스는 ASSIGNABLE_SHARDS에서 빼면 새 유저가 더 이상 안 들어간다
public static class FirebaseDatabaseConfig
{
#if DEV_SERVER
    // TODO: Dev 인스턴스 생성 후 입력
    public const string RANKING_URL = "";
    public static readonly string[] USERDATA_URLS = { };
    public static readonly int[] ASSIGNABLE_SHARDS = { };
    public const string MULTI_URL = "";
    public const string COMMON_URL = "";
    public const string SHARED_URL = "";
#else
    public const string RANKING_URL = "https://dreamofslime-ranking.asia-southeast1.firebasedatabase.app/";
    public static readonly string[] USERDATA_URLS =
    {
        "https://dreamofslime-userdatas-1.asia-southeast1.firebasedatabase.app/", // 0
        "https://dreamofslime-userdatas-2.asia-southeast1.firebasedatabase.app/", // 1
    };
    public static readonly int[] ASSIGNABLE_SHARDS = { 0, 1 };
    // (2026-11-27) 멀티 게임 데이터 (방·대기열). 방은 시작 5시간 뒤 지움 (FirebaseMultiBackend). 보안 규칙 = firebase/multi.rules.json
    public const string MULTI_URL = "https://dreamofslime-mutlgame-data1.asia-southeast1.firebasedatabase.app/";
    // (2026-11-27) 플레이 기록 (판마다 브레이크타임 상태, 최대 300판 돌려쓰기 → 멀티 AI 봇이 재생). 보안 규칙 = firebase/common.rules.json
    public const string COMMON_URL = "https://dreamofslime-multigame-common-data.asia-southeast1.firebasedatabase.app/";
    // (2026-11-27) 서버 공용 데이터 (닉네임 중복 확인 nicknames/{key} = uid). 보안 규칙 = firebase/shared.rules.json
    public const string SHARED_URL = "https://dreamofslime-37cb2-default-rtdb.firebaseio.com/";
#endif

    // (2026-12-17) 서버 게임 수치(RemoteGameData) 전용 DB. 규칙 = firebase/gamedata-prod.rules.json(누구나 읽기, 쓰기 = 관리자 키만) · gamedata-dev.rules.json(로그인 없이 읽기·쓰기)
    //   에디터 창 Tools/Data/Remote Game Data 에서 개발 DB에 올려 확인 → 프로덕션에 올리기(관리자 키) 또는 콘솔에서 옮김
    //   앱이 읽는 곳 = 프로덕션. DEV_SERVER 또는 BuildSetting '서버 게임 수치 = 개발 DB'(테스트 모드)면 개발 DB
    public const string GAMEDATA_PROD_URL = "https://gamedata-prod.asia-southeast1.firebasedatabase.app/";
    public const string GAMEDATA_DEV_URL = "https://gamedata-dev.asia-southeast1.firebasedatabase.app/";
#if DEV_SERVER
    public static bool UseDevGameData => true;
#else
    public static bool UseDevGameData => BuildSetting.RemoteGameDataUseDev;
#endif
    public static string GameDataUrl => UseDevGameData ? GAMEDATA_DEV_URL : GAMEDATA_PROD_URL;
    public static Firebase.Database.FirebaseDatabase GameData => Firebase.Database.FirebaseDatabase.GetInstance(GameDataUrl);

    // 유저 → 샤드 배정 기록 위치 (따로 인스턴스 두지 않고 랭킹 인스턴스에 둔다)
    public const string SHARD_MAP_URL = RANKING_URL;
    public const string SHARD_MAP_PATH = "shardMap";

    public static Firebase.Database.FirebaseDatabase Ranking => Firebase.Database.FirebaseDatabase.GetInstance(RANKING_URL);
    public static Firebase.Database.FirebaseDatabase ShardMap => Firebase.Database.FirebaseDatabase.GetInstance(SHARD_MAP_URL);
    public static Firebase.Database.FirebaseDatabase Shared => Firebase.Database.FirebaseDatabase.GetInstance(SHARED_URL);
    public static Firebase.Database.FirebaseDatabase Common => Firebase.Database.FirebaseDatabase.GetInstance(COMMON_URL);
    public static Firebase.Database.FirebaseDatabase Multi => Firebase.Database.FirebaseDatabase.GetInstance(MULTI_URL);
    public static Firebase.Database.FirebaseDatabase UserData(int shard) => Firebase.Database.FirebaseDatabase.GetInstance(USERDATA_URLS[shard]);

    // 새 유저 샤드 선택 : ASSIGNABLE_SHARDS 중 uid 해시로 고름.
    // string.GetHashCode()는 런타임마다 값이 달라질 수 있어 고정 해시(FNV-1a) 사용
    public static int PickShardForNewUser(string uid)
    {
        if (ASSIGNABLE_SHARDS.Length == 0)
            return -1;

        uint hash = 2166136261;
        foreach (char c in uid)
        {
            hash ^= c;
            hash *= 16777619;
        }
        return ASSIGNABLE_SHARDS[(int)(hash % (uint)ASSIGNABLE_SHARDS.Length)];
    }
}
