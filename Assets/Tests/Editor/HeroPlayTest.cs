using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

// (2026-11-25) 용사 자동 테스트 (미니언 MinionPlayTest처럼): SlimeGrowthSetting.heroAbilities의 모든 용사 × (스킬 강화 없음 / 있음)
// Lv.8로 장착(스킬 3단계 해방) → 슬라임 주변에 적 → 기본 공격 + 스킬 1·2·3을 모두 써 보고 싸우게 해 에러가 없는지, 피해가 들어가는지 본다
// 새 용사는 heroAbilities에 넣기만 하면 자동으로 대상. 피해량 비교는 Tools/Test/Minion Test 창의 "용사 테스트 > 피해 측정"
public class HeroPlayTest : InGamePlayTestBase
{
    const float FIGHT_TIME = 2.5f; // 실제 시간(초)

    [UnityTest]
    public IEnumerator AllHeroes_SkillsAndFight_NoErrors()
    {
        if (!Application.isPlaying) { BeforeEnterPlayMode(); yield return new EnterPlayMode(); }
        yield return WaitGameStart();
        yield return Body();
        AssertNoErrors();
    }

    IEnumerator Body()
    {
        Slime slime = Slime.Instance;
        AbilityData[] heroes = SlimeGrowthSetting.Instance.heroAbilities.Where(h => h != null).ToArray();
        Assert.IsNotEmpty(heroes);
        var failed = new List<string>();
        foreach (AbilityData data in heroes)
        {
            foreach (bool enhanced in new[] { false, true })
            {
                current = $"{data.key}{(enhanced ? "/강화" : "")}";
                int errorsBefore = errors.Count;
                HeroSlimeAbility hero = HeroDamageBenchmark.EquipHero(data, GameSetting.SLIME_MAX_LEVEL, enhanced);
                Assert.IsNotNull(hero, current);
                Assert.AreEqual(HeroSlimeAbility.SKILL_COUNT, hero.UnlockedSkillCount, $"{current}: Lv.8 = 스킬 3단계 해방");
                for (int i = 0; i < 2; i++)
                    Assert.AreEqual(enhanced, hero.IsSkillEnhanced(i), $"{current}: {i + 1}단계 스킬 강화");
                // (2026-11-28) 앞 용사가 적을 지운 뒤 몇 프레임 뒤에 wave 클리어 → 브레이크타임이 될 수 있음 → 기다린 뒤 다시 확인 (에너지는 wave 중에만 씀)
                for (int tries = 0; tries < 5; tries++)
                {
                    if (GameManager.Instance.isBreakTime)
                        GameManager.Instance.EndBreakTime();
                    yield return WaitFrames(2);
                    if (!GameManager.Instance.isBreakTime)
                        break;
                }

                // 슬라임 주변 적 (경로를 따라 움직이지 않게 매 프레임 제자리로)
                Vector2 slimePos = slime.transform.position;
                var spots = new List<Vector2>();
                for (int i = 0; i < 6; i++)
                    spots.Add(slimePos + (Vector2)(Quaternion.Euler(0, 0, i * 60f) * Vector2.right) * (0.8f + (i % 2) * 0.6f));
                var enemies = spots.Select(PlaceEnemy).ToList();
                DamageMeterSystem.Clear();

                // 스킬 1·2·3 (위치 지정 = 슬라임 오른쪽 적 자리)
                for (int idx = 0; idx < HeroSlimeAbility.SKILL_COUNT; idx++)
                {
                    // (2026-12-29) 제일검 검기 질주 중엔 다른 스킬 불가(BlockingSkillIndex, 의도된 규칙) → 질주가 끝난 뒤 다음 스킬 (최대 10초)
                    if (hero is SwordmasterHero dashBlock)
                        for (double end = UnityEditor.EditorApplication.timeSinceStartup + 10; dashBlock.IsDashing && UnityEditor.EditorApplication.timeSinceStartup < end;)
                        {
                            if (enemies[0] != null && enemies[0].CurHp > 0 && dashBlock.DashPosition.HasValue)
                                enemies[0].transform.position = dashBlock.DashPosition.Value;
                            yield return WaitFrames(1);
                        }
                    hero.FillChargesForTest();
                    HeroSlimeAbility.UseResult r = idx != HeroSlimeAbility.COMMON_SKILL_INDEX && hero.NeedsTargetPosition(idx)
                        ? hero.TryUseSkillAt(idx, spots[0])
                        : hero.TryUseSkill(idx);
                    if (r != HeroSlimeAbility.UseResult.Used)
                        errors.Add($"[{current}] {hero.GetSkillName(idx)} 사용 실패: {r} (playing {GameManager.Instance.isPlaying}, break {GameManager.Instance.isBreakTime}, wave {GameManager.Instance.waveIdx})");
                }

                for (double end = UnityEditor.EditorApplication.timeSinceStartup + FIGHT_TIME; UnityEditor.EditorApplication.timeSinceStartup < end;)
                {
                    for (int i = 0; i < enemies.Count; i++)
                        if (enemies[i] != null && enemies[i].CurHp > 0)
                            enemies[i].transform.position = spots[i];
                    // 제일검 검기 질주는 경로 위를 달림 → 첫 적을 용사 자리에 (슬라임 주변 적과 경로가 멀 수 있음)
                    if (hero is SwordmasterHero dashing && dashing.DashPosition.HasValue && enemies[0] != null && enemies[0].CurHp > 0)
                        enemies[0].transform.position = dashing.DashPosition.Value;
                    // (2026-12-29) 화염술사 불길도 경로 위를 거슬러 감 → 첫 적을 불길 머리 자리에 (닿은 횟수 확인용)
                    if (hero is FireMageHero && enemies[0] != null && enemies[0].CurHp > 0)
                    {
                        HeroFireTrail fire = Object.FindFirstObjectByType<HeroFireTrail>();
                        if (fire != null)
                            enemies[0].transform.position = fire.Position;
                    }
                    // 가디언 쉴드 방패 돌진도 경로 위 → 첫 적을 용사 자리에 (붙잡히면 그다음부터는 돌진이 옮김)
                    if (hero is OrcGuardianHero orcRun && orcRun.AvatarPosition.HasValue && orcRun.PinnedCount == 0 && enemies[0] != null && enemies[0].CurHp > 0)
                        enemies[0].transform.position = orcRun.AvatarPosition.Value;
                    if (slime.health.curHp < slime.MaxHp)
                        slime.health.curHp = slime.MaxHp;
                    yield return WaitFrames(1);
                }

                // 가디언 쉴드 방패 돌진이 끝날 때까지 (최대 10초)
                if (hero is OrcGuardianHero waitOrc)
                    for (double end = UnityEditor.EditorApplication.timeSinceStartup + 10; waitOrc.IsCharging && UnityEditor.EditorApplication.timeSinceStartup < end;)
                    {
                        if (slime.health.curHp < slime.MaxHp)
                            slime.health.curHp = slime.MaxHp;
                        yield return WaitFrames(1);
                    }
                // 제일검 검기 질주가 끝날 때까지 (최대 10초)
                if (hero is SwordmasterHero waitDash)
                    for (double end = UnityEditor.EditorApplication.timeSinceStartup + 10; waitDash.IsDashing && UnityEditor.EditorApplication.timeSinceStartup < end;)
                    {
                        if (slime.health.curHp < slime.MaxHp)
                            slime.health.curHp = slime.MaxHp;
                        yield return WaitFrames(1);
                    }
                yield return WaitFrames(2);
                if (DamageMeterSystem.SlimeTotalDamage <= 0)
                    errors.Add($"[{current}] 슬라임 피해 없음");
                if (DamageMeterSystem.GetSlimeDamage(HeroSlimeAbility.TAG_BASIC) <= 0)
                    errors.Add($"[{current}] 기본 공격 피해 없음");
                // 슬라임 주변·지정 위치에 바로 피해를 주는 스킬 (망령은 적 경로를 돌아서 제외, 매의 눈·저주는 피해 없는 스킬)
                // (2026-12-29) 화염술사 불길 = 직접 피해 없이 화상·감속만(FireMageHero.TrailHit) → 닿은 횟수로 확인
                if (hero is KnightHero || hero is RangerHero || hero is DragonSlayerHero || hero is SwordmasterHero)
                {
                    if (DamageMeterSystem.GetSlimeDamage(HeroSlimeAbility.TAG_SKILL1) <= 0)
                        errors.Add($"[{current}] {hero.GetSkillName(0)} 피해 없음");
                }
                if (hero is FireMageHero trailMage && trailMage.TrailHitCount <= 0)
                    errors.Add($"[{current}] {hero.GetSkillName(0)} 닿은 적 없음");
                if ((hero is KnightHero || hero is GunslingerHero || hero is FireMageHero || hero is DragonSlayerHero) && DamageMeterSystem.GetSlimeDamage(HeroSlimeAbility.TAG_SKILL2) <= 0)
                    errors.Add($"[{current}] {hero.GetSkillName(1)} 피해 없음");
                // (2026-11-28) 화염술사 화염 폭발 = 공격 범위 2배 안 화상 적 (불길이 화상을 걸어 둠)
                if (hero is FireMageHero mage && mage.ExplodeCount <= 0)
                    errors.Add($"[{current}] 화염 폭발 대상 없음");
                // (2026-12-08) 드래곤 슬라이어: 1단계 비검 / 2단계 드래곤 슬래시 = 큰 휘두르기 (비검 = 도착에 가까운 적부터 N기
                if (hero is DragonSlayerHero dragon)
                {
                    if (dragon.LastSlashHitCount <= 0)
                        errors.Add($"[{current}] 드래곤 슬래시 맞은 적 없음");
                    if (dragon.LastFlyingSwordCount <= 0)
                        errors.Add($"[{current}] 비검 대상 없음");
                }
                // (2026-11-28) 제일검: 검기 질주 동안 용사가 경로에 나감 → 끝나면 돌아옴 (칸의 몸 다시 보임), 출혈이 걸렸는지
                if (hero is SwordmasterHero sword)
                {
                    if (sword.IsDashing || HeroSlimeAbility.IsSlimeAway)
                        errors.Add($"[{current}] 검기 질주가 끝났는데 용사가 안 돌아옴");
                    SpriteRenderer body = hero.FindBodyRenderer();
                    if (body == null || !body.enabled)
                        errors.Add($"[{current}] 검기 질주 뒤 슬라임 몸이 숨겨진 채");
                }
                // (2026-11-28) 가디언 쉴드: 회전 방패 타격 · 돌진이 적을 붙잡음 · 끝나면 놓고 돌아옴
                if (hero is OrcGuardianHero orc)
                {
                    if (orc.ShieldHitCount <= 0)
                        errors.Add($"[{current}] 회전 방패 타격 없음");
                    if (orc.MaxPinnedCount <= 0)
                        errors.Add($"[{current}] 방패 돌진이 붙잡은 적 없음");
                    if (orc.IsCharging || orc.PinnedCount > 0 || HeroSlimeAbility.IsSlimeAway)
                        errors.Add($"[{current}] 방패 돌진이 끝났는데 안 놓음/안 돌아옴 (charging {orc.IsCharging}, pinned {orc.PinnedCount}, away {HeroSlimeAbility.IsSlimeAway}, break {GameManager.Instance.isBreakTime})");
                    if (enemies.Any(x => x != null && x.IsPinned))
                        errors.Add($"[{current}] 붙잡힌 채 남은 적");
                }
                // (2026-11-28) 총잡이 보안관 속사 = 탄마다 한 발 더
                if (hero is GunslingerHero gun && gun.RapidExtraShotCount <= 0)
                    errors.Add($"[{current}] 속사 추가 탄 없음");
                // (2026-11-28) 임시 그림 = 슬라임 몸에 에너지 색
                if (hero.tintBodyWithEnergy)
                {
                    SpriteRenderer body = hero.FindBodyRenderer();
                    Color c = hero.energyColor;
                    if (body == null || Mathf.Abs(body.color.r - c.r) > 0.01f || Mathf.Abs(body.color.g - c.g) > 0.01f || Mathf.Abs(body.color.b - c.b) > 0.01f)
                        errors.Add($"[{current}] 슬라임 몸 색이 에너지 색이 아님");
                }

                EnemyFieldController.Instance.ClearAllEnemies();
                yield return WaitFrames(2);
                if (errors.Count > errorsBefore)
                    failed.Add(current);
            }
        }
        AssertNoErrors($"에러 난 용사: {string.Join(", ", failed)}");
    }

    static Enemy PlaceEnemy(Vector2 pos)
    {
        var before = new HashSet<Enemy>(EnemyFieldController.Instance.activeEnemies);
        MinionTestWindow.SpawnEnemies(EnemyType.Normal, DefenceType.Normal, 1);
        Enemy e = EnemyFieldController.Instance.activeEnemies.First(x => !before.Contains(x));
        e.maxHp = e.curHp = 1e6f;
        e.transform.position = pos;
        return e;
    }
}
