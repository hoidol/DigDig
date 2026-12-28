using System.Collections.Generic;
using UnityEngine;
#if UNITY_EDITOR
using System.IO;
using UnityEditor;
#endif

[CreateAssetMenu(fileName = "StageData", menuName = "StageData")]
public class StageData : ScriptableObject
{
    public EnemySpawnerContainer enemySpawnerContainerPrefab;
    //Key	Order	Difficulty	Stage	BossName	EnemyHp	AddHpRatioPerWave	MultiHpPerWave	EnemyTypes	EnemySpawnOrder
    // 스테이지 order(0부터, 화면 표시 = order + 1) × 난이도 = 스테이지 하나. key = "{난이도}_{order}" (예: Normal_0 = 스테이지 1 보통)
    public int order;
    // (2026-12-13 사용자) 멀티 판 전용 데이터 = StageData.csv Key "MultiGame" 행 (에셋 MultiGame.asset). 스테이지 목록·업적엔 안 들어감
    public const string MULTI_KEY = "MultiGame";
    public bool isMultiGame;
    public string key => isMultiGame ? MULTI_KEY : MakeKey(order, difficulty);
    public string Title => key;
    public int DisplayNumber => order + 1;
    public static string MakeKey(int order, DifficultyType difficulty) => $"{difficulty}_{order}";
    public const int FIRST_STAGE_ORDER = 0;
    // public int stage; //Mode
    public DifficultyType difficulty;
    public StageRewardData[] rewardDatas;

    public float enemyHp;
    public float addHpRatioPerWave;
    public float multiHpPerWave = 1f;
    // (2026-12-03) (2026-12-06 → 5 wave) 구간별 체력 배율(GameSetting.HP_CYCLE_WAVE_INTERVAL). [0] = wave 1~5, [1] = 6~10 … 칸이 모자라면 마지막 값.
    // StageData.csv CycleHpMuls("1/1.1/1.21/1.33"). 비우면 GameSetting.HP_MUL_PER_BOSS_CYCLE을 구간마다 곱함
    public float[] cycleHpMuls;

    public float GetCycleHpMul(int waveIdx)
    {
        int cycle = Mathf.Max(0, waveIdx) / GameSetting.HP_CYCLE_WAVE_INTERVAL;
        if (cycleHpMuls == null || cycleHpMuls.Length == 0)
            return Mathf.Pow(GameSetting.HP_MUL_PER_BOSS_CYCLE, cycle);
        return cycleHpMuls[Mathf.Min(cycle, cycleHpMuls.Length - 1)];
    }
    // (2026-12-13 사용자) 일반 적 방어 타입 순서 = 판마다 4종(중갑 Normal·중장갑 Armored·경갑 Light·영체 Ethereal)을 무작위로 한 번 섞은 순서
    //   wave 1부터 그 순서대로 한 칸씩, 끝나면 처음부터 반복 (예: Normal → Armored → Light → Ethereal → Normal …)
    //   섞기 = GameManager가 판 시작(씬 로드) 때 MakeRandomDefenceOrder. 이전 StageData.csv DefenceWaveTypes 열은 삭제
    public static readonly DefenceType[] DEFENCE_ORDER_TYPES =
    {
        DefenceType.Normal, DefenceType.Armored, DefenceType.Light, DefenceType.Ethereal,
    };

    public static DefenceType[] MakeRandomDefenceOrder(System.Random rng)
    {
        var order = (DefenceType[])DEFENCE_ORDER_TYPES.Clone();
        for (int i = order.Length - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            (order[i], order[j]) = (order[j], order[i]);
        }
        return order;
    }

    // order가 비면 DEFENCE_ORDER_TYPES 순서
    public static DefenceType GetDefenceType(DefenceType[] order, int waveIdx)
    {
        if (order == null || order.Length == 0)
            order = DEFENCE_ORDER_TYPES;
        return order[Mathf.Max(0, waveIdx) % order.Length];
    }

    public Enemy[] enemyPrefabs; //해당 스테이지의 적들    
    Dictionary<KeyValuePair<EnemyType, DefenceType>, Enemy> enemyPrefabDic = new Dictionary<KeyValuePair<EnemyType, DefenceType>, Enemy>();
    // public EventData[] eventDatas;
    public Boss boss;
    // (2026-12-05 사용자) 보스 방어 타입 = StageData.csv BossDefenceType 열 (비우면 Normal). 보스 프리팹은 하나, 소환 때 이 타입으로 바꿈 (Enemy.SetDefenceType)
    public DefenceType bossDefenceType = DefenceType.Normal;

    // (2026-12-28 사용자) 적 특성 = StageData.csv Traits 열 ("FrostResist/FireWeak", 1~2개). 한 판 내내 모든 wave에 그대로 (wave별로 안 바뀜), 로비에 적 그림과 함께 공개
    //   일반 적 전부 + 엘리트·보스는 강적에게도 붙는 특성(EnemyTraitData.csv StrongEnemy 열)만. 엘리트 wave 전용(쌍둥이 엘리트)은 모든 엘리트 wave에
    public const int MAX_TRAITS = 2;
    public EnemyTraitType[] traits = new EnemyTraitType[0];

    // 해금 조건 = 이전 단계 클리어(마지막 wave(표시 번호)까지 깸) (2026-11-19, 이전: wave 100 도달)
    public const int UNLOCK_WAVE = GameSetting.SINGLE_LAST_WAVE; // 난이도 잠금 = 싱글 클리어

    // 스테이지 1 Normal은 항상 열림.
    // 같은 스테이지의 Hard/Hell = 그 스테이지의 한 단계 낮은 난이도 클리어, 스테이지 N(2~) Normal = 스테이지 N-1 Normal 클리어
    public bool ChekcUnlock()
    {
        if (order <= FIRST_STAGE_ORDER && difficulty == DifficultyType.Normal)
            return true;
        return IsUnlocked(GetUnlockPrevStage(order, difficulty));
    }

    // 해금에 필요한 이전 단계 기록 (스테이지 1 Normal은 null)
    static UserStage GetUnlockPrevStage(int order, DifficultyType difficulty)
    {
        UserStageManager userStageManager = UserDataManager.Instance.userStageManager;
        if (difficulty != DifficultyType.Normal)
            return userStageManager.GetUserStage(order, difficulty - 1);
        if (order > FIRST_STAGE_ORDER)
            return userStageManager.GetUserStage(order - 1, DifficultyType.Normal);
        return null;
    }

    // 잠겨 있을 때 안내 문구 (같은 스테이지 낮은 난이도 / 이전 스테이지 Normal)
    public string GetLockedMessage()
    {
        if (difficulty == DifficultyType.Normal && order > FIRST_STAGE_ORDER)
            return string.Format(TranslateManager.GetText("Stage_Locked"), order); // 이전 스테이지 표시 번호 = (order - 1) + 1
        return string.Format(TranslateManager.GetText("Difficulty_Locked"), UNLOCK_WAVE);
    }

    public static bool IsUnlocked(UserStage lowDifficultyUserStage) => lowDifficultyUserStage != null && lowDifficultyUserStage.isClear;
    public void Init()
    {
        enemyPrefabDic.Clear();
        for (int i = 0; i < enemyPrefabs.Length; i++)
        {
            Enemy enemy = enemyPrefabs[i];

            DefenceType defenceType = enemy.defenceType;
            enemy.enemyData = EnemyManager.GetEnemyData(enemy.enemyType, defenceType);
            var dicKey = new KeyValuePair<EnemyType, DefenceType>(enemy.enemyType, defenceType);
            if (!enemyPrefabDic.TryAdd(dicKey, enemy))
                Debug.LogWarning($"[StageData] {key} 중복 적 프리팹 무시: {enemy.name} ({enemy.enemyType}, {defenceType})");
            else
                Debug.Log($"[StageData] {key} 적 프리펩 딕셔너리 등록 : {enemy.name} ({enemy.enemyType}, {defenceType})");
        }
    }

    // 해당 방어 타입 프리팹이 없으면 Normal 방어 타입으로 대체
    public Enemy GetEnemyPrefab(EnemyType enemyType, DefenceType defenceType = DefenceType.Normal)
    {
        if (enemyPrefabDic.TryGetValue(new KeyValuePair<EnemyType, DefenceType>(enemyType, defenceType), out Enemy enemy))
            return enemy;

        Debug.LogWarning($"[StageData] {key} 적 프리팹 없음 ({enemyType}, {defenceType}) → Normal로 대체");
        enemyPrefabDic.TryGetValue(new KeyValuePair<EnemyType, DefenceType>(enemyType, DefenceType.Normal), out enemy);
        return enemy;
    }

    public static StageData GetStageData(int order, DifficultyType difficultyType)
    {
        return StageManager.Instance != null ? StageManager.Instance.GetStageData(order, difficultyType) : null;
    }

#if UNITY_EDITOR
    public void LoadData()
    {
        LoadStageBasic();
        // LoadUndergroundsAndWaves();
        EditorUtility.SetDirty(this);
        // Debug.Log($"[StageData] {key} LoadData 완료 ({undergroundDatas.Length}개 층)");
    }

    void LoadStageBasic()
    {
        TableReader table = TableReader.Load("StageData.csv");
        if (table == null || table.rows.Count == 0) return;

        // 에셋 파일명으로 CSV 행을 식별: "{Difficulty}_{order}.asset"(예: Hard_1), 숫자가 없으면 order 0("Normal.asset")
        // (2026-12-13) "MultiGame.asset" = Key 열이 MultiGame인 행. 일반 에셋은 Key 열이 있으면 "{난이도}_{order}"와 같은 행만
        //   (이전엔 난이도·order로만 찾아서 MultiGame 행(Normal, 0)이 Normal_0 값을 덮어썼음)
        string assetPath = AssetDatabase.GetAssetPath(this);
        string fileName = Path.GetFileNameWithoutExtension(assetPath);
        isMultiGame = fileName == MULTI_KEY;
        int expectedOrder = FIRST_STAGE_ORDER;
        DifficultyType expectedDifficulty = DifficultyType.Normal;
        if (!isMultiGame && !TryParseAssetName(fileName, out expectedOrder, out expectedDifficulty))
        {
            Debug.LogWarning($"[StageData] 에셋 파일명에서 스테이지/난이도 파싱 실패: {assetPath} (예: Hard_1)");
            return;
        }

        string bossName = "";
        string expectedKey = isMultiGame ? MULTI_KEY : MakeKey(expectedOrder, expectedDifficulty);
        foreach (TableReader.Row row in table.rows)
        {
            if (!row.TryGetEnum("Difficulty", out DifficultyType dt)) continue;
            int rowOrder = row.TryGetInt("order", out int so) ? so : FIRST_STAGE_ORDER; // order 열이 없거나 비면 0
            string rowKey = row.Get("Key");
            if (!string.IsNullOrEmpty(rowKey))
            {
                if (rowKey.Trim() != expectedKey) continue;
            }
            else if (isMultiGame || dt != expectedDifficulty || rowOrder != expectedOrder) continue;

            order = rowOrder;
            difficulty = dt;
            if (row.TryGetFloat("EnemyHp", out float eh)) enemyHp = eh;
            if (row.TryGetFloat("AddHpRatioPerWave", out float ahr)) addHpRatioPerWave = ahr;
            if (row.TryGetFloat("MultiHpPerWave", out float mh)) multiHpPerWave = mh;
            cycleHpMuls = ParseFloatList(row.Get("CycleHpMuls"), "CycleHpMuls");
            bossName = row.Get("BossName");
            string bdt = row.Get("BossDefenceType");
            if (string.IsNullOrEmpty(bdt))
                bossDefenceType = DefenceType.Normal;
            else if (!System.Enum.TryParse(bdt.Trim(), out bossDefenceType))
            {
                Debug.LogWarning($"[StageData] {key} BossDefenceType 잘못됨: {bdt} → Normal");
                bossDefenceType = DefenceType.Normal;
            }
            traits = ParseTraits(row.Get("Traits"), key);
            break;
        }

        // LoadEventDatas();
        LoadEnemyPrefabs();
        LoadBossPrefab(bossName);
        LoadEnemySpawnerContainerPrefab();
    }

    // "FrostResist/Rush" → 배열 (비면 빈 배열, 모르는 이름은 경고 후 무시)
    public static EnemyTraitType[] ParseTraits(string text, string logKey)
    {
        var list = new List<EnemyTraitType>();
        if (!string.IsNullOrWhiteSpace(text))
            foreach (string part in text.Split('/'))
            {
                if (string.IsNullOrWhiteSpace(part)) continue;
                if (System.Enum.TryParse(part.Trim(), out EnemyTraitType t) && t != EnemyTraitType.None) list.Add(t);
                else Debug.LogWarning($"[StageData] {logKey} 특성 이름 잘못됨: {part}");
            }
        if (list.Count > MAX_TRAITS)
        {
            Debug.LogWarning($"[StageData] {logKey} 특성은 {MAX_TRAITS}개까지 → 앞 {MAX_TRAITS}개만 씀");
            list.RemoveRange(MAX_TRAITS, list.Count - MAX_TRAITS);
        }
        return list.ToArray();
    }

    // "Hard_1" → (1, Hard), "Normal" → (0, Normal)
    public static bool TryParseAssetName(string fileName, out int order, out DifficultyType difficulty)
    {
        order = FIRST_STAGE_ORDER;
        difficulty = DifficultyType.Normal;
        string[] split = fileName.Split('_');
        if (split.Length == 2)
            return System.Enum.TryParse(split[0], out difficulty) && int.TryParse(split[1], out order);
        return System.Enum.TryParse(fileName, out difficulty);
    }

    // "A/B/C" → enum 배열 (파싱 실패한 값은 경고 후 제외)
    T[] ParseEnumList<T>(string raw, string column) where T : struct, System.Enum
    {
        var list = new List<T>();
        if (string.IsNullOrEmpty(raw))
            return list.ToArray();

        foreach (var s in raw.Split('/'))
        {
            if (System.Enum.TryParse(s.Trim(), out T v)) list.Add(v);
            else Debug.LogWarning($"[StageData] {key} {column} 파싱 실패: {s}");
        }
        return list.ToArray();
    }

    // "1/1.1/1.2" → float 배열 (파싱 실패한 값은 경고 후 제외)
    float[] ParseFloatList(string raw, string column)
    {
        var list = new List<float>();
        if (string.IsNullOrEmpty(raw))
            return list.ToArray();
        foreach (var s in raw.Split('/'))
        {
            if (float.TryParse(s.Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float v)) list.Add(v);
            else Debug.LogWarning($"[StageData] {key} {column} 파싱 실패: {s}");
        }
        return list.ToArray();
    }

    const string ENEMY_SPAWNER_CONTAINER_PREFAB_PATH = "Assets/3.Prefabs/Stage/EnemySpawnerContainer.prefab";

    // enemySpawnerContainerPrefab이 비어 있으면 기본 프리팹으로 채움 (이미 지정돼 있으면 유지)
    void LoadEnemySpawnerContainerPrefab()
    {
        if (enemySpawnerContainerPrefab != null)
            return;

        var go = AssetDatabase.LoadAssetAtPath<GameObject>(ENEMY_SPAWNER_CONTAINER_PREFAB_PATH);
        var container = go != null ? go.GetComponent<EnemySpawnerContainer>() : null;
        if (container == null)
        {
            Debug.LogWarning($"[StageData] {key} EnemySpawnerContainer 프리팹 없음: {ENEMY_SPAWNER_CONTAINER_PREFAB_PATH}");
            return;
        }

        enemySpawnerContainerPrefab = container;
        Debug.Log($"[StageData] {key} EnemySpawnerContainer 로드 완료");
    }

    const string BOSS_PREFAB_FOLDER = "Assets/3.Prefabs/Boss";

    // StageData.csv의 BossName → Assets/3.Prefabs/Boss/{BossName}.prefab (못 찾으면 기존 값 유지)
    void LoadBossPrefab(string bossName)
    {
        if (string.IsNullOrEmpty(bossName))
        {
            Debug.LogWarning($"[StageData] {key} BossName 비어 있음 (기존 보스 유지: {(boss != null ? boss.name : "없음")})");
            return;
        }

        string prefabPath = $"{BOSS_PREFAB_FOLDER}/{bossName}.prefab";
        var go = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        var b = go != null ? go.GetComponent<Boss>() : null;
        if (b == null)
        {
            Debug.LogWarning($"[StageData] {key} 보스 프리팹 없음: {prefabPath} (기존 보스 유지: {(boss != null ? boss.name : "없음")})");
            return;
        }

        boss = b;
        Debug.Log($"[StageData] {key} BossPrefab 로드 완료: {boss.name}");
    }

    const string ENEMY_PREFAB_FOLDER = "Assets/3.Prefabs/Stage/0/Enemy"; // 모든 난이도 공용 (난이도 차이는 체력 배율로)

    void LoadEnemyPrefabs()
    {
        string folderPath = ENEMY_PREFAB_FOLDER;
        string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { folderPath });
        var list = new List<Enemy>();
        foreach (string guid in guids)
        {
            string p = AssetDatabase.GUIDToAssetPath(guid);
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(p);
            var e = go != null ? go.GetComponent<Enemy>() : null;
            if (e != null) list.Add(e);
        }
        enemyPrefabs = list.ToArray();
        Debug.Log($"[StageData] {key} EnemyPrefabs {list.Count}개 로드 완료");
    }

    public void Edit()
    {

    }
#endif

}


[System.Serializable]
public class StageRewardData : RewardData
{

    public string id; //0-4_reward,0-7_reward,0-10_reward
    public int wave; // 4 ,7, 10(클리어)
}

public enum DifficultyType : int
{
    Normal,
    Hard,
    Hell
}
