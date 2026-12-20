using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// (2026-11-25) 테스트 공용 동작 (기기 테스트 패널 MobileTestPanel · 에디터 Minion Test 창 · 용사 피해 측정 · 자동 테스트가 같이 씀)
public static class GameTestUtil
{
    // ---- 미니언
    // 게임에 로드된 미니언 key (표시 순서)
    public static List<string> MinionKeys() => MinionManager.Instance == null ? new List<string>()
        : MinionManager.Instance.minionDataDic.Values.OrderBy(d => GameSetting.GetMinionOrder(d.key)).ThenBy(d => d.key).Select(d => d.key).ToList();

    // 빈 칸(막힘 X, 유닛 X)에 소환. 칸을 주면 그 칸 (비어 있어야 함)
    public static Minion SpawnMinion(string key, int mergeLevel, bool evolve, Tile tile = null)
    {
        if (string.IsNullOrEmpty(key) || Slime.Instance == null || TileManager.Instance == null)
            return null;
        tile ??= TileManager.Instance.tiles.FirstOrDefault(t => t != null && !t.isBlocked && t.IsEmpty);
        if (tile == null || tile.isBlocked || !tile.IsEmpty)
            return null;
        Minion minion = Slime.Instance.AddMinion(key, Mathf.Clamp(mergeLevel, 0, MinionData.MAX_MERGE_LEVEL));
        tile.SetTileObject(minion);
        if (evolve && minion.CanEvolve && mergeLevel >= MinionData.MAX_MERGE_LEVEL)
            minion.Evolve();
        return minion;
    }

    public static void ClearFieldMinions()
    {
        if (MinionFieldController.Instance == null)
            return;
        foreach (Minion m in MinionFieldController.Instance.activeminions.ToList())
            if (m != null && TileManager.Instance.GetTile(m) != null)
                MinionFieldController.Instance.RemoveFieldMinion(m);
    }

    // ---- 적
    // 적 소환 (일반 = 경로 번갈아, 엘리트·보스 = 주 경로, 엘리트 = 고른 방어 타입(2026-11-30), 보너스 엘리트·보스 = Normal). 체력 = 지금 wave 기준
    // (2026-12-05) 보스 방어 타입 = bossDefence가 있으면 그것, 없으면 스테이지 시트 BossDefenceType
    public static int SpawnEnemies(EnemyType enemyType, DefenceType defenceType, int count, DefenceType? bossDefence = null)
    {
        GameManager gm = GameManager.Instance;
        EnemyFieldController field = EnemyFieldController.Instance;
        StageData stage = gm != null ? gm.stageData : null;
        if (stage == null || field == null)
            return 0;
        // 보스는 스테이지 데이터의 boss로 따로 생성 (BossWave와 같은 방식, 풀 밖)
        if (enemyType == EnemyType.Boss)
        {
            if (stage.boss == null)
                return 0;
            for (int i = 0; i < count; i++)
            {
                Boss b = Object.Instantiate(stage.boss);
                b.SetDefenceType(bossDefence ?? stage.bossDefenceType);
                b.Spawn(field.GetSpawnPosition(), gm.waveIdx);
            }
            return count;
        }
        DefenceType def = enemyType == EnemyType.Normal || enemyType == EnemyType.Elite ? defenceType : DefenceType.Normal;
        Enemy prefab = stage.GetEnemyPrefab(enemyType, def);
        if (prefab == null)
        {
            Debug.LogWarning($"[GameTestUtil] 적 프리팹 없음: {enemyType} / {def}");
            return 0;
        }
        int spawned = 0;
        for (int i = 0; i < count; i++)
        {
            Enemy enemy = field.Instantiate(prefab);
            if (enemy == null)
                continue;
            if (enemyType == EnemyType.Normal)
            {
                Transform[] route = field.NextNormalRoute();
                enemy.Spawn(route[0].position, gm.waveIdx);
                enemy.SetRoute(route);
            }
            else
                enemy.Spawn(field.GetSpawnPosition(), gm.waveIdx);
            spawned++;
        }
        return spawned;
    }

#if UNITY_EDITOR
    // (2026-12-05 사용자) 에디터 테스트 키: E를 누른 채 1 = 일반 적, 2 = 엘리트, 3 = 보스 한 마리
    // 같은 종류를 누를 때마다 방어 타입 Normal → Armored → Ethereal 순서로 돌아감 (Slime.Update에서 부름)
    static readonly DefenceType[] DEBUG_DEFENCE_ORDER = { DefenceType.Normal, DefenceType.Armored, DefenceType.Ethereal };
    static readonly int[] debugSpawnCounts = new int[3];
    public static void UpdateDebugSpawnKeys()
    {
        if (!Input.GetKey(KeyCode.E))
            return;
        int kind = Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1) ? 0
            : Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2) ? 1
            : Input.GetKeyDown(KeyCode.Alpha3) || Input.GetKeyDown(KeyCode.Keypad3) ? 2 : -1;
        if (kind < 0)
            return;
        debugEComboUsed = true; // E+숫자를 썼으면 E를 떼도 용사 3번 스킬을 안 씀
        DefenceType def = DEBUG_DEFENCE_ORDER[debugSpawnCounts[kind] % DEBUG_DEFENCE_ORDER.Length];
        debugSpawnCounts[kind]++;
        EnemyType type = kind == 0 ? EnemyType.Normal : kind == 1 ? EnemyType.Elite : EnemyType.Boss;
        int n = SpawnEnemies(type, def, 1, def);
        Debug.Log($"[TestKey] E+{kind + 1} → {type} / {def} ({n}마리)");
    }

    // (2026-12-05 사용자) 에디터 테스트 키 (두 키를 같이 누름, 순서 상관없음):
    //   M+N = 랜덤 빈 칸에 미니언 소환 (불똥이(Flame)부터, 누를 때마다 다음 미니언, 머지 Lv.1)
    //   (2026-12-12 사용자) M+N = 다음 미니언 · M+P = 이전 미니언, 바로 전에 M+N/M+P로 나온 미니언은 지우고 그 칸에 (그 미니언이 이미 없으면 랜덤 빈 칸)
    //   M+C = 필드 미니언 전부 제거 · M+L = 필드 미니언 전부 머지 레벨 +1 (최대 레벨은 그대로)
    //   M+R+숫자(1~9, 0 = 10) = 서로 다른 미니언 그 수만큼 랜덤 빈 칸에
    //   M+L+숫자 = 필드 미니언 전부 표시 Lv.N으로 (1~5)
    //   (2026-12-12 사용자) M+S = 필드 미니언 전부 스킬 즉시 충전 (기본 스킬 + 진화 발동 스킬, 처치·공격 횟수형은 1회 남김)
    const string DEBUG_FIRST_MINION = "Flame";
    static int debugMinionIdx = -1;
    static bool Combo(KeyCode a, KeyCode b) => (Input.GetKey(a) && Input.GetKeyDown(b)) || (Input.GetKey(b) && Input.GetKeyDown(a));

    public static void UpdateDebugMinionKeys()
    {
        if (!Input.GetKey(KeyCode.M) && !Input.GetKeyDown(KeyCode.M))
            return;
        if (Input.GetKey(KeyCode.R))
        {
            int n = PressedDigit();
            if (n > 0)
                DebugSpawnRandomMinions(n);
            return;
        }
        if (Input.GetKey(KeyCode.L) && !Input.GetKey(KeyCode.H))
        {
            int lv = PressedDigit(); // M+L+숫자 = 필드 미니언 전부 그 레벨(표시 Lv.N)로
            if (lv > 0)
            {
                DebugSetMergeLevelAll(lv);
                return;
            }
        }
        if (Combo(KeyCode.M, KeyCode.N))
            DebugSwapMinion(1);
        else if (Combo(KeyCode.M, KeyCode.P))
            DebugSwapMinion(-1);
        else if (Combo(KeyCode.M, KeyCode.C))
        {
            ClearFieldMinions();
            Debug.Log("[TestKey] M+C → 필드 미니언 전부 제거");
        }
        else if (Combo(KeyCode.M, KeyCode.L) && !Input.GetKey(KeyCode.H)) // H+L+M = 용사 최대 레벨 (아래 UpdateDebugHeroKeys)
            DebugMergeLevelUpAll();
        else if (Combo(KeyCode.M, KeyCode.S))
            DebugFillMinionSkills();
    }

    // (2026-12-12 사용자) M+S = 필드 미니언 전부 스킬 쿨타임 채우기 (진화했으면 진화 발동 스킬도, 도는 중인 스킬은 그대로)
    static void DebugFillMinionSkills()
    {
        if (MinionFieldController.Instance == null)
            return;
        int count = 0;
        foreach (Minion m in MinionFieldController.Instance.activeminions.ToList())
        {
            if (m == null || TileManager.Instance.GetTile(m) == null)
                continue;
            m.FillSkillForTest();
            if (m.EvolutionAbility is ActiveSkillEvolution evo && !evo.IsActiveSkillRunning)
                evo.FillCooldownForTest();
            count++;
        }
        Debug.Log($"[TestKey] M+S → 미니언 {count}마리 스킬 충전");
    }

    // 이번 프레임에 누른 숫자 1~9 (0 = 10), 없으면 0
    static int PressedDigit()
    {
        for (int d = 0; d <= 9; d++)
            if (Input.GetKeyDown(KeyCode.Alpha0 + d) || Input.GetKeyDown(KeyCode.Keypad0 + d))
                return d == 0 ? 10 : d;
        return 0;
    }

    // (2026-12-05 사용자) M+R+숫자 = 서로 다른 미니언 N종을 랜덤 빈 칸에 하나씩 (머지 Lv.1, 종이 모자라면 있는 만큼, 칸이 모자라면 칸 수만큼)
    static void DebugSpawnRandomMinions(int n)
    {
        if (TileManager.Instance == null)
            return;
        List<string> keys = MinionKeys().OrderBy(_ => Random.value).ToList();
        List<Tile> empty = TileManager.Instance.tiles.Where(t => t != null && !t.isBlocked && t.IsEmpty).OrderBy(_ => Random.value).ToList();
        int count = Mathf.Min(n, keys.Count, empty.Count);
        var spawned = new List<string>();
        for (int i = 0; i < count; i++)
            if (SpawnMinion(keys[i], 0, false, empty[i]) != null)
                spawned.Add(keys[i]);
        Debug.Log($"[TestKey] M+R+{n} → {spawned.Count}종 소환 ({string.Join(", ", spawned)})" + (spawned.Count < n ? $" · 빈 칸 {empty.Count} / 종 {keys.Count}" : ""));
    }

    // (2026-12-12 사용자) M+N / M+P: 지금 보여 주는 미니언(debugShownMinion)을 지우고 다음/이전 미니언을 그 칸에 (debugMinionIdx = 지금 보여 주는 미니언 번호)
    static Minion debugShownMinion;
    static string debugShownKey;
    static void DebugSwapMinion(int step)
    {
        List<string> keys = MinionKeys();
        if (keys.Count == 0 || TileManager.Instance == null || MinionFieldController.Instance == null)
            return;
        if (debugMinionIdx < 0)
            debugMinionIdx = Mathf.Max(0, keys.IndexOf(DEBUG_FIRST_MINION)) - step; // 처음 = 불똥이(Flame)
        int idx = ((debugMinionIdx + step) % keys.Count + keys.Count) % keys.Count;
        string key = keys[idx];
        string combo = step > 0 ? "M+N" : "M+P";

        // 바로 전에 나온 미니언이 아직 그 모습으로 필드에 있으면 지우고 그 칸 재사용 (풀 재사용·머지로 바뀌었으면 안 건드림)
        Tile tile = null;
        string removed = null;
        if (debugShownMinion != null && debugShownMinion.gameObject.activeInHierarchy && debugShownMinion.key == debugShownKey)
        {
            tile = TileManager.Instance.GetTile(debugShownMinion);
            if (tile != null)
            {
                MinionFieldController.Instance.RemoveFieldMinion(debugShownMinion);
                removed = debugShownKey;
            }
        }
        debugShownMinion = null;
        if (tile == null || tile.isBlocked || !tile.IsEmpty)
        {
            List<Tile> empty = TileManager.Instance.tiles.Where(t => t != null && !t.isBlocked && t.IsEmpty).ToList();
            if (empty.Count == 0)
            {
                Debug.Log($"[TestKey] {combo} → 빈 칸 없음");
                return;
            }
            tile = empty[Random.Range(0, empty.Count)];
        }
        Minion m = SpawnMinion(key, 0, false, tile);
        if (m == null)
            return;
        debugMinionIdx = idx;
        debugShownMinion = m;
        debugShownKey = key;
        Debug.Log($"[TestKey] {combo} → {key} 소환" + (removed != null ? $" ({removed} 지움)" : ""));
    }

    static void DebugMergeLevelUpAll()
    {
        MinionFieldController field = MinionFieldController.Instance;
        if (field == null || TileManager.Instance == null)
            return;
        int count = 0;
        foreach (Minion m in field.activeminions.ToList())
        {
            if (m == null || TileManager.Instance.GetTile(m) == null || m.mergeLevel >= MinionData.MAX_MERGE_LEVEL)
                continue;
            field.ReplaceMinion(m, m.key, m.mergeLevel + 1);
            count++;
        }
        Debug.Log($"[TestKey] M+L → 미니언 {count}마리 머지 레벨 +1");
    }

    // (2026-12-08 사용자) M+L+숫자 = 필드 미니언 전부 표시 Lv.N으로 (머지 레벨 N-1, 최대 Lv.5, 낮출 수도 있음)
    static void DebugSetMergeLevelAll(int displayLv)
    {
        MinionFieldController field = MinionFieldController.Instance;
        if (field == null || TileManager.Instance == null)
            return;
        int target = Mathf.Clamp(displayLv - 1, 0, MinionData.MAX_MERGE_LEVEL);
        int count = 0;
        foreach (Minion m in field.activeminions.ToList())
        {
            if (m == null || TileManager.Instance.GetTile(m) == null || m.mergeLevel == target)
                continue;
            field.ReplaceMinion(m, m.key, target);
            count++;
        }
        Debug.Log($"[TestKey] M+L+{displayLv} → 미니언 {count}마리 Lv.{target + 1}");
    }
#endif

    // (2026-11-30) 적 그림 전부 보기: 종류·방어 타입의 그림(Resources/Enemy/…)마다 적 한 마리씩 주 경로 도착 지점 쪽부터 줄지어 세우고 멈춤
    // 머리 위에 그림 이름·쓰이는 구간 글씨(잠깐). 일반·엘리트 = 방어 타입 폴더, 보스 = 스테이지 번호 폴더, 보너스 엘리트 = 그림 교체 없음
    // 반환 = 세운 그림 설명 목록 (없으면 빈 목록)
    public const float GALLERY_SPACING = 1.8f;
    public static List<string> SpawnSkinGallery(EnemyType enemyType, DefenceType defenceType)
    {
        var result = new List<string>();
        GameManager gm = GameManager.Instance;
        EnemyFieldController field = EnemyFieldController.Instance;
        StageData stage = gm != null ? gm.stageData : null;
        ReverseRoute route = ReverseRoute.FromMainRoute();
        if (stage == null || field == null || route == null)
            return result;
        List<EnemyBodySkin.Entry> entries = enemyType switch
        {
            EnemyType.Normal => EnemyBodySkin.GetEntries(defenceType),
            EnemyType.Elite => EnemyBodySkin.GetEliteEntries(defenceType),
            EnemyType.Boss => EnemyBodySkin.GetBossEntries(),
            _ => new List<EnemyBodySkin.Entry>(),
        };
        Enemy prefab = enemyType == EnemyType.Boss ? stage.boss : stage.GetEnemyPrefab(enemyType, defenceType);
        if (prefab == null || entries.Count == 0)
            return result;
        for (int i = 0; i < entries.Count; i++)
        {
            EnemyBodySkin.Entry e = entries[i];
            Enemy enemy = enemyType == EnemyType.Boss ? Object.Instantiate((Boss)prefab) : field.Instantiate(prefab);
            if (enemy == null)
                continue;
            Vector2 pos = route.GetPoint(Mathf.Min(route.Length, GALLERY_SPACING * (i + 1)));
            enemy.Spawn(pos, gm.waveIdx);
            enemy.ForceBodySkin(e.prefab);
            string range = enemyType == EnemyType.Boss ? $"스테이지 {e.startWave + 1}"
                : i + 1 < entries.Count ? $"wave {e.startWave + 1}~{entries[i + 1].startWave}" : $"wave {e.startWave + 1}~";
            EffectManager.PlayPopText(pos + Vector2.up * 1.2f, $"{e.prefab.name}\n{range}", Color.white);
            result.Add($"{e.prefab.name} ({range})");
        }
        Enemy.FreezeAll(9999f);
        return result;
    }

    // 적 체력 (wave = waveIdx, 0부터). 종류별 배율 = 적 프리팹 EnemyData.hpMultiplier
    public static float GetEnemyHp(StageData stage, int waveIdx, EnemyType type)
    {
        if (stage == null)
            return 0f;
        Enemy prefab = type == EnemyType.Boss ? stage.boss : stage.GetEnemyPrefab(type, DefenceType.Normal);
        float mul = prefab != null && prefab.enemyData != null ? prefab.enemyData.hpMultiplier : 1f;
        return Enemy.CalcWaveHp(stage, waveIdx) * mul;
    }

#if UNITY_EDITOR
    // (2026-12-08 사용자) 에디터 테스트 키 (용사):
    //   H+N = 용사 변경 (기사부터, 누를 때마다 다음 용사, 레벨 유지) · H+L = 용사 레벨 +1 (12 다음은 1)
    //   (2026-12-08 사용자) H+P = 이전 용사 · 브레이크타임에 W+N = 다음 웨이브 · W+P = 이전 웨이브 · W+S = 웨이브 시작 (wave 중엔 W = 2번 스킬(뗄 때) · W+E = wave 종료 = 적 전부 제거)
    //   (2026-12-12 사용자) H+E = 용사 에너지 즉시 최대 충전
    //   (2026-12-08 사용자) H+L+M = 용사 최대 레벨(12) (H+L·M+L은 셋째 키가 눌려 있으면 안 함)
    //   (2026-12-08 사용자) H+숫자 = HeroData.csv 순서(숨김 제외) N번째 용사 (1 기사 · 2 레인저 · 3 네크로멘서 …, 0 = 10번째, 레벨 유지)
    //   Q/W/E = 용사 1·2·3번 스킬 (버튼을 누른 것과 같음) · Shift+Q/W/E = 에너지와 상관없이 발동 (위치 지정 스킬은 마우스 위치)
    //   (2026-12-08 사용자) Ctrl → Shift (Ctrl+Q가 에디터 단축키와 겹침)
    //   E는 E+1/2/3(적 소환)과 겹쳐서 E를 뗄 때 발동 (E를 누른 동안 숫자를 눌렀으면 안 씀)
    const string DEBUG_FIRST_HERO = "Knight";
    static bool debugEComboUsed, debugECtrl, debugWComboUsed, debugWCtrl;

    public static void UpdateDebugHeroKeys()
    {
        bool ctrl = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift); // 이름은 그대로 (= 강제 발동)
        // (2026-12-08 사용자) H+L+M = 용사 최대 레벨(12) (셋을 누른 채, 마지막 키를 누르는 순간)
        bool hlm = Input.GetKey(KeyCode.H) && Input.GetKey(KeyCode.L) && Input.GetKey(KeyCode.M)
            && (Input.GetKeyDown(KeyCode.H) || Input.GetKeyDown(KeyCode.L) || Input.GetKeyDown(KeyCode.M));
        if (hlm)
            DebugHeroMaxLevel();
        else if (Input.GetKey(KeyCode.H) && PressedDigit() is int n && n > 0)
            DebugSelectHero(n);
        else if (Combo(KeyCode.H, KeyCode.N))
            DebugNextHero();
        else if (Combo(KeyCode.H, KeyCode.P))
            DebugNextHero(-1);
        else if (Combo(KeyCode.H, KeyCode.L) && !Input.GetKey(KeyCode.M))
            DebugHeroLevelUp();
        else if (Combo(KeyCode.H, KeyCode.E)) // (2026-12-12 사용자) H+E = 용사 에너지 즉시 최대 충전
        {
            debugEComboUsed = true; // E를 뗄 때 3번 스킬 안 씀
            HeroSlimeAbility hero = CurrentHero();
            if (hero == null)
                Debug.LogWarning("[TestKey] H+E → 용사 없음");
            else
            {
                hero.FillChargesForTest();
                Debug.Log($"[TestKey] H+E → 에너지 충전 {hero.Charges}/{hero.MaxCharges}");
            }
        }
        if (Input.GetKey(KeyCode.H) || Input.GetKey(KeyCode.M))
            return;
        if (Input.GetKeyDown(KeyCode.Q))
            DebugUseHeroSkill(0, ctrl);
        // (2026-12-08 사용자) W: wave 중 = 2번 스킬(W를 뗄 때) · W+E wave 종료 / 브레이크타임 = W+N 다음 웨이브 · W+P 이전 웨이브 · W+S 웨이브 시작
        bool breakTime = GameManager.Instance != null && GameManager.Instance.isBreakTime;
        if (!breakTime)
        {
            // wave 중: W+E = wave 종료(적 전부 제거 → 브레이크타임) / W 단독 = 2번 스킬 (E와 겹쳐서 W를 뗄 때)
            if (Input.GetKeyDown(KeyCode.W))
            {
                debugWComboUsed = false;
                debugWCtrl = ctrl;
            }
            if ((Input.GetKey(KeyCode.W) && Input.GetKeyDown(KeyCode.E)) || (Input.GetKey(KeyCode.E) && Input.GetKeyDown(KeyCode.W)))
            {
                debugWComboUsed = true;
                debugEComboUsed = true; // E 스킬도 안 씀
                StopWaveForTest();
            }
            if (Input.GetKeyUp(KeyCode.W))
            {
                if (!debugWComboUsed)
                    DebugUseHeroSkill(1, ctrl || debugWCtrl);
                debugWComboUsed = false;
            }
        }
        else if (Input.GetKey(KeyCode.W))
        {
            // (2026-12-08 사용자) W+N/W+P = wave 번호만 이동(배치 그대로) / Shift까지 = 그 wave 저장본 복구
            if (Input.GetKeyDown(KeyCode.N))
            {
                if (ctrl) NextWaveForTest();
                else JumpWaveOnlyForTest(CurrentWaveIdxForTest + 1);
            }
            else if (Input.GetKeyDown(KeyCode.P))
            {
                if (ctrl) PrevWaveForTest();
                else JumpWaveOnlyForTest(CurrentWaveIdxForTest - 1);
            }
            else if (Input.GetKeyDown(KeyCode.S))
                StartWaveForTest();
        }
        UpdateDebugWaveNumberInput(ctrl);
        if (Input.GetKeyDown(KeyCode.E))
        {
            debugEComboUsed = false;
            debugECtrl = ctrl;
        }
        if (Input.GetKeyUp(KeyCode.E))
        {
            if (!debugEComboUsed)
                DebugUseHeroSkill(HeroSlimeAbility.COMMON_SKILL_INDEX, ctrl || debugECtrl);
            debugEComboUsed = false;
        }
    }

    // (2026-12-08 사용자) W를 누르고 WAVE_INPUT_TIME초 안에 숫자 → Enter = 그 wave 브레이크타임으로 (숫자마다 시간 연장, Shift = 저장본 복구)
    const float WAVE_INPUT_TIME = 2f;
    static string debugWaveInput = "";
    static float debugWaveInputUntil;

    static void UpdateDebugWaveNumberInput(bool shift)
    {
        if (Input.GetKeyDown(KeyCode.W))
        {
            debugWaveInput = "";
            debugWaveInputUntil = Time.realtimeSinceStartup + WAVE_INPUT_TIME;
        }
        if (Time.realtimeSinceStartup > debugWaveInputUntil)
        {
            debugWaveInput = "";
            return;
        }
        if (Input.GetKey(KeyCode.E) || Input.GetKey(KeyCode.R)) // E+1/2/3 적 소환 · M+R+숫자와 겹치지 않게
            return;
        for (int d = 0; d <= 9; d++)
        {
            if (!Input.GetKeyDown(KeyCode.Alpha0 + d) && !Input.GetKeyDown(KeyCode.Keypad0 + d))
                continue;
            if (debugWaveInput.Length < 3)
                debugWaveInput += d;
            debugWaveInputUntil = Time.realtimeSinceStartup + WAVE_INPUT_TIME;
            debugWComboUsed = true; // wave 중 W를 누른 채 숫자 → 2번 스킬 안 씀
            ToastCanvas.Toast($"Wave {debugWaveInput} (Enter)");
        }
        if (debugWaveInput.Length > 0 && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)))
        {
            int target = int.Parse(debugWaveInput) - 1;
            debugWaveInput = "";
            debugWaveInputUntil = 0;
            if (target < 0 || target >= GameSetting.LAST_WAVE)
            {
                ToastCanvas.Toast($"wave 번호는 1~{GameSetting.LAST_WAVE}");
                return;
            }
            if (shift && WaveSnapshotSystem.Restore(target))
                ToastCanvas.Toast($"Wave {target + 1} 브레이크타임으로 복구");
            else
                JumpWaveOnlyForTest(target);
        }
    }

    static HeroSlimeAbility CurrentHero() => Slime.Instance != null && Slime.Instance.abilityInventory != null
        ? Slime.Instance.abilityInventory.Get<HeroSlimeAbility>() : null;

    static int FirstHeroIndex(AbilityData[] heroes)
    {
        int i = System.Array.FindIndex(heroes, h => h.prefab is HeroSlimeAbility a && a.HeroDataKey == DEBUG_FIRST_HERO);
        return i < 0 ? 0 : i;
    }

    // step 1 = 다음 용사(H+N), -1 = 이전 용사(H+P)
    static void DebugNextHero(int step = 1)
    {
        AbilityData[] heroes = Heroes();
        if (heroes.Length == 0 || Slime.Instance == null)
            return;
        HeroSlimeAbility cur = CurrentHero();
        int idx = cur != null ? System.Array.IndexOf(heroes, cur.data) : -1;
        idx = idx < 0 ? FirstHeroIndex(heroes) : ((idx + step) % heroes.Length + heroes.Length) % heroes.Length;
        int level = cur != null ? Slime.Instance.lv : 1;
        HeroSlimeAbility hero = EquipHero(heroes[idx], level, false);
        Debug.Log($"[TestKey] H+{(step > 0 ? "N" : "P")} → 용사 {(hero != null ? hero.HeroDataKey : heroes[idx].name)} Lv.{Slime.Instance.lv}");
    }

    static void DebugSelectHero(int number)
    {
        AbilityData[] heroes = HeroesInSheetOrder();
        if (heroes.Length == 0 || Slime.Instance == null)
            return;
        if (number > heroes.Length)
        {
            Debug.Log($"[TestKey] H+{number % 10} → 용사가 {heroes.Length}명뿐");
            return;
        }
        HeroSlimeAbility cur = CurrentHero();
        int level = cur != null ? Slime.Instance.lv : 1;
        HeroSlimeAbility hero = EquipHero(heroes[number - 1], level, false);
        Debug.Log($"[TestKey] H+{number % 10} → 용사 {(hero != null ? hero.HeroDataKey : heroes[number - 1].name)} Lv.{Slime.Instance.lv}");
    }

    // HeroData.csv 순서(숨김 제외), 시트에 없는 용사는 뒤에
    static AbilityData[] HeroesInSheetOrder()
    {
        AbilityData[] heroes = Heroes();
        HeroDataTable table = HeroDataTable.Instance;
        if (table == null)
            return heroes;
        var order = table.heroDatas.Where(d => d != null && !d.hidden).Select(d => d.key).ToList();
        return heroes
            .Where(h => !(h.prefab is HeroSlimeAbility a) || !(HeroDataTable.Get(a.HeroDataKey)?.hidden ?? false))
            .OrderBy(h => h.prefab is HeroSlimeAbility a && order.IndexOf(a.HeroDataKey) is int i && i >= 0 ? i : int.MaxValue)
            .ToArray();
    }

    static void DebugHeroMaxLevel()
    {
        AbilityData[] heroes = Heroes();
        if (heroes.Length == 0 || Slime.Instance == null)
            return;
        HeroSlimeAbility cur = CurrentHero();
        AbilityData data = cur != null ? cur.data : heroes[FirstHeroIndex(heroes)];
        Vector2Int[] offsets = cur != null ? (Vector2Int[])cur.eliteOffsets.Clone() : null;
        HeroSlimeAbility hero = EquipHero(data, GameSetting.SLIME_MAX_LEVEL, false, offsets);
        Debug.Log($"[TestKey] H+L+M → 용사 {(hero != null ? hero.HeroDataKey : data.name)} Lv.{Slime.Instance.lv}");
    }

    static void DebugHeroLevelUp()
    {
        AbilityData[] heroes = Heroes();
        if (heroes.Length == 0 || Slime.Instance == null)
            return;
        HeroSlimeAbility cur = CurrentHero();
        AbilityData data = cur != null ? cur.data : heroes[FirstHeroIndex(heroes)];
        Vector2Int[] offsets = cur != null ? (Vector2Int[])cur.eliteOffsets.Clone() : null;
        int level = cur == null ? 1 : Slime.Instance.lv >= GameSetting.SLIME_MAX_LEVEL ? 1 : Slime.Instance.lv + 1;
        HeroSlimeAbility hero = EquipHero(data, level, false, offsets);
        Debug.Log($"[TestKey] H+L → 용사 {(hero != null ? hero.HeroDataKey : data.name)} Lv.{Slime.Instance.lv}");
    }

    static void DebugUseHeroSkill(int idx, bool ignoreEnergy)
    {
        Camera cam = Camera.main;
        Vector2 mouse = cam != null ? (Vector2)cam.ScreenToWorldPoint(Input.mousePosition) : Vector2.zero;
        HeroSkillHud.UseSkillForTestKey(idx, ignoreEnergy, mouse);
    }
#endif

    // ---- 웨이브 전환 (2026-12-08: 기기 테스트 패널 [이전/다음 웨이브] · 에디터 키 W+P / W+N 공용)
    // 지금 기준 wave: 브레이크타임 = 다음에 시작할 wave, wave 중 = 진행 중인 wave
    public static int CurrentWaveIdxForTest
    {
        get
        {
            GameManager gm = GameManager.Instance;
            return gm == null ? 0 : gm.isBreakTime ? gm.breakTimeNextWaveIdx : gm.waveIdx;
        }
    }

    // 이전 wave 브레이크타임 저장본으로 복구 (저장은 기기 테스트 패널이 있을 때만 = WaveSnapshotSystem)
    public static void PrevWaveForTest()
    {
        int target = CurrentWaveIdxForTest - 1;
        if (target < 0)
        {
            ToastCanvas.Toast("첫 wave입니다");
            return;
        }
        if (!WaveSnapshotSystem.Restore(target))
            ToastCanvas.Toast($"Wave {target + 1} 저장 없음");
        else
            ToastCanvas.Toast($"Wave {target + 1} 브레이크타임으로 복구");
    }

    // 다음 wave: 저장이 있으면 복구, 없으면 지금 배치 그대로 그 wave 브레이크타임으로
    public static void NextWaveForTest()
    {
        int target = CurrentWaveIdxForTest + 1;
        if (target >= GameSetting.LAST_WAVE)
        {
            ToastCanvas.Toast("마지막 wave입니다");
            return;
        }
        if (WaveSnapshotSystem.Restore(target))
        {
            ToastCanvas.Toast($"Wave {target + 1} 브레이크타임으로 복구");
            return;
        }
        JumpToWaveForTest(target);
        ToastCanvas.Toast($"Wave {target + 1} (저장 없음 → 지금 배치 그대로)");
    }

    // wave 중이면 남은 소환 취소 + 적(보스 포함) 보상 없이 제거 → 다음 wave 브레이크타임 (GameManager.StopWaveForTest)
    public static void StopWaveForTest()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null)
            return;
        if (!gm.StopWaveForTest())
            ToastCanvas.Toast("진행 중인 wave가 없습니다 (브레이크타임)");
        else
            ToastCanvas.Toast("wave 종료 (적 전부 제거)");
    }

    // 브레이크타임이면 다음 wave 시작 (Next 버튼과 같음, 확인 팝업 없음)
    public static void StartWaveForTest()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null)
            return;
        if (!gm.isBreakTime)
        {
            ToastCanvas.Toast("이미 wave 진행 중");
            return;
        }
        gm.EndBreakTime();
    }

    // wave 번호만 이동 (저장본 안 불러옴, 배치 그대로)
    public static void JumpWaveOnlyForTest(int waveIdx)
    {
        if (waveIdx < 0) { ToastCanvas.Toast("첫 wave입니다"); return; }
        if (waveIdx >= GameSetting.LAST_WAVE) { ToastCanvas.Toast("마지막 wave입니다"); return; }
        JumpToWaveForTest(waveIdx);
        ToastCanvas.Toast($"Wave {waveIdx + 1} 브레이크타임 (배치 그대로)");
    }

    // 배치 그대로 그 wave 브레이크타임으로 (카드·주사위 코인 새로 받음)
    public static void JumpToWaveForTest(int waveIdx)
    {
        GameManager gm = GameManager.Instance;
        if (gm == null)
            return;
        MinionOfferSystem.Instance?.ResetDealForTest();
        gm.GoToBreakTimeForTest(waveIdx);
    }

    // ---- 용사
    public static AbilityData[] Heroes() => SlimeGrowthSetting.Instance != null
        ? SlimeGrowthSetting.Instance.heroAbilities.Where(h => h != null).ToArray() : new AbilityData[0];

    // 슬라임 성장 능력 전부 제거 → 슬라임 레벨 → 용사 → 스킬 해방(레벨까지) → 1·2단계 스킬 강화
    // eliteOffsets = 정예 칸(슬라임 기준 칸 차이, y 아래 +)을 고정할 때 (null이면 용사 프리팹 값)
    public static HeroSlimeAbility EquipHero(AbilityData heroData, int level, bool enhanceSkills, Vector2Int[] eliteOffsets = null)
    {
        Slime slime = Slime.Instance;
        if (slime == null || heroData == null)
            return null;
        SlimeAbilityInventory inv = slime.abilityInventory;
        foreach (SlimeAbility a in inv.Abilities.ToList())
            inv.Remove(a.data);
        slime.lv = Mathf.Clamp(level, 1, GameSetting.SLIME_MAX_LEVEL);
        slime.pendingLevelUps = 0;
        inv.Add(heroData, ab =>
        {
            if (eliteOffsets != null && ab is HeroSlimeAbility h)
                h.eliteOffsets = (Vector2Int[])eliteOffsets.Clone();
        });
        HeroSlimeAbility hero = inv.Get<HeroSlimeAbility>();
        if (hero == null)
            return null;
        for (int i = 0; i < HeroSlimeAbility.SKILL_COUNT; i++)
            if (slime.lv >= LevelUpChoiceRule.GetSkillUnlockLevel(i))
                hero.UnlockNextSkill();
        if (enhanceSkills && SlimeGrowthSetting.Instance != null)
            foreach (AbilityData d in SlimeGrowthSetting.Instance.heroBoostAbilities)
                if (d != null && d.prefab is HeroSkillEnhanceSlimeAbility s && s.skillIndex < hero.UnlockedSkillCount)
                    inv.Add(d);
        hero.RefreshHeroLevel();
        GameEventBus.Publish(new ExpChangedEvent(slime.exp, slime.MaxExp, slime.lv)); // 경험치바·HUD 갱신
        return hero;
    }

    // 스킬 바로 쓰기: 브레이크타임이면 wave 시작, 에너지가 모자라면 채움, 위치 지정 스킬 = 적이 가장 몰린 곳 (없으면 슬라임 앞)
    public static HeroSlimeAbility.UseResult UseHeroSkill(HeroSlimeAbility hero, int idx)
    {
        if (GameManager.Instance != null && GameManager.Instance.isBreakTime)
            GameManager.Instance.EndBreakTime();
        if (hero.Charges < hero.GetSkillCost(idx))
            hero.FillChargesForTest();
        if (idx != HeroSlimeAbility.COMMON_SKILL_INDEX && hero.NeedsTargetPosition(idx))
        {
            Vector2 pos = HeroSlimeAbility.FindDensest(1.5f, out Vector2 p) ? p : (Vector2)Slime.Instance.transform.position + Vector2.right * 2f;
            HeroSlimeAbility.UseResult r = hero.TryUseSkillAt(idx, pos);
            hero.UseAllPendingPicksAt(idx, pos); // (2026-12-15) 여러 번 누르는 스킬 (레인저 매의 눈)
            return r;
        }
        return hero.TryUseSkill(idx);
    }

    // ---- (2026-12-20 사용자) 속성(각인) 테스트: 고른 속성·갈래를 N단계까지 보급품 창 없이 바로 장착
    // 속성 이름 목록 (HeroCoreData.csv 1단계 줄 순서)
    public static List<string> HeroCoreElements()
    {
        var list = new List<string>();
        foreach (HeroCoreData d in HeroCoreManager.All)
            if (d.slot == HeroCoreSlot.Element && !string.IsNullOrEmpty(d.element) && !list.Contains(d.element))
                list.Add(d.element);
        return list;
    }

    // 그 속성의 2단계 갈래 (용사 형태와 안 맞는 갈래도 포함 = 테스트로 강제 장착 가능)
    public static List<HeroCoreData> HeroCoreBranches(string element) =>
        HeroCoreManager.All.Where(d => d.slot == HeroCoreSlot.Branch && d.element == element).ToList();

    public static HeroCoreData HeroCoreOfStage(string element, string branch, int stage)
    {
        IReadOnlyList<HeroCoreData> all = HeroCoreManager.All;
        switch (stage)
        {
            case 1: return all.FirstOrDefault(d => d.slot == HeroCoreSlot.Element && d.element == element);
            case 2: return all.FirstOrDefault(d => d.slot == HeroCoreSlot.Branch && d.element == element && d.Branch == branch);
            case 3: return all.FirstOrDefault(d => d.slot == HeroCoreSlot.Infuse && d.element == element);
            case 4:
                return all.FirstOrDefault(d => d.slot == HeroCoreSlot.Awaken && d.element == element && d.HasBranch(branch))
                    ?? all.FirstOrDefault(d => d.slot == HeroCoreSlot.Awaken && d.element == element);
            default: return null;
        }
    }

    // 보급품 칸을 비우고(아이템·진열·남은 보급 포함) 1 ~ stage단계를 받은 wave(10·20·30·40) 그대로 넣음. 결과 = 화면에 띄울 한 줄
    public static string EquipHeroCoresForTest(string element, string branch, int stage)
    {
        Slime slime = Slime.Instance;
        if (slime == null || slime.itemSupply == null)
            return "슬라임 없음";
        slime.itemSupply.ClearForTest();
        HeroSlimeAbility hero = slime.abilityInventory?.Get<HeroSlimeAbility>();
        var names = new List<string>();
        var formWarn = new List<string>();
        int[] waves = ItemManager.SUPPLY_WAVES;
        for (int s = 1; s <= Mathf.Clamp(stage, 0, waves.Length); s++)
        {
            HeroCoreData d = HeroCoreOfStage(element, branch, s);
            ItemData card = d != null ? HeroCoreManager.Get($"{HeroCoreManager.KEY_PREFIX}{waves[s - 1]}:{d.key}") : null;
            if (card == null)
                return $"{s}단계 데이터 없음 ({element} {branch}) → HeroCoreData.csv 확인";
            slime.itemSupply.AddForTest(card);
            names.Add(d.Name);
            if (!ElementHeroCores.FormOk(d, hero))
                formWarn.Add(d.Name);
        }
        string msg = names.Count > 0 ? string.Join(" → ", names) : "코어 모두 뺌";
        if (formWarn.Count > 0)
            msg += $"\n<color=#FF9A5C>지금 용사 형태엔 원래 안 나옴: {string.Join(", ", formWarn)}</color>";
        return msg;
    }
}
