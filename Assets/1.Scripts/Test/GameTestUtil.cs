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
    public static int SpawnEnemies(EnemyType enemyType, DefenceType defenceType, int count)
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
                Object.Instantiate(stage.boss).Spawn(field.GetSpawnPosition(), gm.waveIdx);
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
            return hero.TryUseSkillAt(idx, pos);
        }
        return hero.TryUseSkill(idx);
    }
}
