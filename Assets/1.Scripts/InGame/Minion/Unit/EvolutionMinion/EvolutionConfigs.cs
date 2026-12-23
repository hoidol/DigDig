using System;
using UnityEngine;

// (2026-11-26) 5성 진화 수치. 종마다 Config 하나 = MinionEvolutionSetting 에셋(Resources/MinionEvolutionSetting) 인스펙터 한 칸
// - 수치를 바꾸려면 에셋 인스펙터에서 (실행 중에도 바로 반영: 동작 클래스가 매번 Config를 읽음)
// - 새 종 진화 = ① 여기 Config 클래스(수치 + BehaviourType + GetDescArgs) ② 동작 클래스(MinionEvolution 상속, Behaviours/) ③ MinionEvolutionSetting에 칸 추가
// - 이름·설명 = MinionData.csv EvolutionMinionName / EvolutionMinionDesc(패시브, GetDescArgs) + EvolutionSkillDesc(스킬, GetSkillDescArgs) ({0}{1}… 순서, 확률은 % 숫자로 넘김, 2026-12-01 설명에 안 쓰는 쿨타임·범위는 넣지 않음 = 0부터 이어지게)
// - 확률은 0~1 (0.05 = 5%), 시간은 초, 피해 배율은 미니언 공격력 기준 (1 = 100%)
[Serializable]
public abstract class EvolutionConfig
{
    [Tooltip("진화하면 공격력 배율 (1 = 그대로)")] public float attackPowerMul = 1f;
    [Tooltip("진화하면 공속 배율 (1 = 그대로)")] public float attackSpeedMul = 1f;

    public abstract Type BehaviourType { get; }
    // (2026-12-08 사용자) 진화 설명 = 패시브 줄 + 스킬 줄
    //   패시브 = MinionData.csv EvolutionMinionDesc {0}{1}… = GetDescArgs ← EvolutionValues
    //   스킬   = EvolutionSkillDesc {0}{1}… = GetSkillDescArgs ← EvolutionSkillValues (+ EvolutionCooltime)
    public virtual object[] GetDescArgs() => Array.Empty<object>();
    public virtual object[] GetSkillDescArgs() => Array.Empty<object>();

    // (2026-12-08) MinionData.csv EvolutionValues(p) · EvolutionSkillValues(s) · EvolutionCooltime → 이 칸 수치 (MinionData 임포트 때 MinionEvolutionSettingSync가 부름)
    // 값 규칙: 피해 배율 = 배율 그대로(0.7 = 70%), 확률 = % 숫자(20 = 20%), 시간 = 초. 칸이 비면 지금 값 유지
    public virtual void ApplySheet(float[] p, float[] s, float cooltime) { }

    protected static float At(float[] v, int i, float cur) => v != null && i < v.Length && !float.IsNaN(v[i]) ? v[i] : cur;
    protected static int AtInt(float[] v, int i, int cur) => v != null && i < v.Length && !float.IsNaN(v[i]) ? Mathf.RoundToInt(v[i]) : cur;
    // (2026-12-12) 시트 확률은 % (35) 또는 0~1 (0.5) 둘 다 받음: 1보다 크면 %로 보고 ÷100
    protected static float AtChance(float[] v, int i, float cur01) => v != null && i < v.Length && !float.IsNaN(v[i]) ? (v[i] > 1f ? v[i] / 100f : v[i]) : cur01;
    protected static float Cool(float cooltime, float cur) => cooltime > 0f ? cooltime : cur;

    protected static object Pct(float chance01) => Mathf.RoundToInt(chance01 * 100f);
    protected static object Num(float v) => v.ToString("0.##");
}

// 불똥이(부리) → 마그미: 탄이 맞은 자리에 마그마 스플래시 (주변 피해 + 화상) + 확률 스턴
// (2026-12-08) + 발동 스킬(쿨타임 = 시트 EvolutionCooltime): 가까운 적 경로에 마그마 길 → 0.5초마다 공격력 × roadDamageMul
[Serializable]
public class FlameEvolutionConfig : EvolutionConfig
{
    [Tooltip("스플래시 범위")] public float splashRadius = 1.1f;
    [Tooltip("스플래시 피해 (공격력 배율, 맞은 적 주변 적에게)")] public float splashDamageMul = 0.6f;
    [Tooltip("(2026-12-10 사용자) 스플래시 피해를 받는 주변 적 최대 수 (맞은 적 제외, 가까운 순, 시트 설명 \"최대 3기\")")] public int splashMaxHit = 3;
    [Tooltip("스플래시(폭발)에 맞은 적도 화상 = 부리 기본 화상과 같음 (2026-12-08 사용자: 켬)")] public bool splashBurn = true;
    [Tooltip("스턴 확률 0~1 (맞은 적·스플래시 적마다)")] public float stunChance = 0.05f;
    [Tooltip("스턴 시간(초)")] public float stunDuration = 2f;
    [Header("(2026-12-08) 발동 스킬: 마그마 길")]
    [Tooltip("쿨타임(초, 시트 EvolutionCooltime) — 마그마 길이 사라진 뒤부터 다시 참")] public float cooldown = 20f;
    [Tooltip("마그마 길 유지 시간(초)")] public float roadDuration = 8f;
    [Tooltip("마그마 길 길이 (경로를 따라, 가장 가까운 지점 기준 양쪽 절반씩)")] public float roadLength = 3f;
    [Tooltip("마그마 길 판정 폭")] public float roadWidth = 0.8f;
    [Tooltip("(2026-12-10 사용자) 피해 간격(초) = 1 (초당 피해, 이전 0.5)")] public float roadTickInterval = 1f;
    [Tooltip("간격마다 피해 (공격력 배율, 0.1 = 10%)")] public float roadDamageMul = 0.1f;
    [Tooltip("(2026-12-08 사용자) 지옥불 Hellfire 프리팹 = 그대로 한 개를 길 가운데에 (크기·모양은 프리팹 값, 방향만 길 방향 가로/세로). 비면 없음")] public GameObject roadFirePrefab;
    [Tooltip("화염 이펙트 = 화염술사 불길 이펙트(FireMage zoneEffectPrefab, 반경 1 기준)를 길을 따라 늘어놓음. 비면 없음")] public GameObject roadZoneEffectPrefab;
    [Tooltip("화염 이펙트 사이 간격")] public float roadZoneSpacing = 0.8f;
    [Tooltip("화염 이펙트 크기 (반경 배율, 1 = 화염술사 반경 1 불길)")] public float roadZoneScale = 0.5f;
    [Tooltip("끝날 때 남은 불꽃이 사라지는 시간(초)")] public float fadeOutTime = 0.8f;
    public override Type BehaviourType => typeof(FlameEvolution);
    // 패시브 = 스플래시 피해·스턴 확률(%)·스턴 시간 / 스킬 = (2026-12-10 사용자) 마그마 길 유지 시간(초)·피해 배율
    public override object[] GetDescArgs() => new[] { Pct(splashDamageMul), Pct(stunChance), Num(stunDuration) };
    public override object[] GetSkillDescArgs() => new[] { Num(roadDuration), Pct(roadDamageMul) };
    public override void ApplySheet(float[] p, float[] s, float cooltime)
    {
        splashDamageMul = At(p, 0, splashDamageMul);
        stunChance = AtChance(p, 1, stunChance);
        stunDuration = At(p, 2, stunDuration);
        roadDuration = At(s, 0, roadDuration);
        roadDamageMul = At(s, 1, roadDamageMul);
        cooldown = Cool(cooltime, cooldown);
    }
}

// 뭉치: 발동 스킬 (2026-12-02 단일 적 폭딜) — 쿨타임마다 duration초 동안 공속 × skillAttackSpeedMul + 공격마다 탄 fanCount발 좁은 부채꼴 동시 발사
// 시트 EvolutionValues = 지속·공속 배율·탄 수·탄 피해, EvolutionCooltime = 쿨타임. 진화하면 기본 뭉치 스킬은 안 씀
[Serializable]
public class RandomEvolutionConfig : EvolutionConfig
{
    [Tooltip("쿨타임(초)")] public float cooldown = 15f;
    [Tooltip("발동 시간(초)")] public float duration = 4f;
    [Tooltip("발동 중 공속 배율 (2 = +100%, 시트에는 증가 비율 1로 적음)")] public float skillAttackSpeedMul = 2f; // 부모 attackSpeedMul(진화 상시 배율)과 이름이 겹치면 직렬화 에러
    [Tooltip("발동 중 한 번에 쏘는 탄 수 (부채꼴, 가운데 = 원래 탄)")] public int fanCount = 4;
    [Tooltip("부채꼴 탄 사이 각도(도) — 좁을수록 한 적에게 몰림")] public float fanAngle = 8f;
    [Tooltip("발동 중 탄 피해 배율")] public float fanDamageMul = 1f;
    public override Type BehaviourType => typeof(RandomEvolution);
    // (2026-12-02) 시트 순서 = 지속·탄 수·공속 배율·탄 피해 (시트 "4,4" = 4초 동안 4발, 나머지는 에셋 값)
    // 스킬 = 지속·탄 수·공속 배율·탄 피해
    // (2026-12-20 사용자) 설명 {2} = 공속 증가 % (배율 2.5 → "+150%"). 시트 값은 증가 비율 (2026-12-23)
    public override object[] GetSkillDescArgs() => new[] { Num(duration), (object)fanCount, Pct(skillAttackSpeedMul - 1f), Pct(fanDamageMul) };
    public override void ApplySheet(float[] p, float[] s, float cooltime)
    {
        duration = At(s, 0, duration);
        fanCount = AtInt(s, 1, fanCount);
        skillAttackSpeedMul = 1f + At(s, 2, skillAttackSpeedMul - 1f); // (2026-12-23 사용자) 시트 = 공속 증가 비율 (1 = +100% = ×2), 기본 뭉치 스킬(RandomMinionData)과 같은 방식. 이전: 배율 그대로 (2.5 = +150%)
        fanDamageMul = At(s, 3, fanDamageMul);
        cooldown = Cool(cooltime, cooldown);
    }
}

// 눈송이: 발동 스킬 — 큰 눈이 내 칸 묶음 주변 경로를 돌며 맞은 적 100% 빙결 + 확률 스턴
[Serializable]
public class IceEvolutionConfig : EvolutionConfig
{
    [Tooltip("쿨타임(초)")] public float cooldown = 10f;
    [Tooltip("눈 하나가 사라질 때까지 부딪히는 적 수, 0 = 제한 없음 (2026-12-03 사용자: 제한 없이 출발 지점까지)")] public int maxHits = 0;
    [Tooltip("눈 개수")] public int hailCount = 1;
    [Tooltip("눈이 여럿일 때 뒤따라 나오는 간격 (거리)")] public float hailSpacing = 1.5f;
    [Tooltip("눈 피해 (공격력 배율)")] public float hailDamageMul = 1.5f;
    [Tooltip("(2026-12-08 사용자) 같은 적을 다시 때리는 간격(초) — 눈과 겹쳐 있는 동안 이 간격마다 피해·빙결 판정")] public float rehitInterval = 0.5f;
    [Tooltip("눈 이동 속도 (초당 거리)")] public float hailSpeed = 7.5f; // (2026-12-12 사용자) 3 → 7.5 (2.5배)
    [Tooltip("빙결 확률 0~1")] public float iceChance = 1f;
    [Tooltip("빙결 시간(초)")] public float iceDuration = 1.5f;
    [Tooltip("스턴 확률 0~1 (2026-12-12 사용자 시트 0.5)")] public float stunChance = 0.5f;
    [Tooltip("스턴 시간(초)")] public float stunDuration = 2f;
    [Tooltip("(2026-12-02) 켜면 얼릴 때만 스턴 (빙결 확률·시간 = 스턴 확률·시간, 한 번 판정)")] public bool stunWithIce = true;
    [Tooltip("눈 프리팹 (HailStone)")] public HailStone hailPrefab;
    [Tooltip("(2026-12-22 사용자) 스킬 쓰는 동안 빅예티에게도 눈덩이를 휘감은 이펙트(hailPrefab 안 파티클)를 붙임. 크기 = 눈덩이에서의 크기 × 이 값 (0 = 안 붙임)")] public float casterAuraScale = 1f;
    [Tooltip("빅예티에게 붙는 이펙트 높이 (미니언 발밑 기준)")] public float casterAuraOffsetY = 0.3f;
    public override Type BehaviourType => typeof(IceEvolution);
    // (2026-12-02) 설명 = {0}% 피해 · {1}% 확률로 얼려 {2}초 스턴
    public override object[] GetSkillDescArgs() => new[] { Pct(hailDamageMul), Pct(stunChance), Num(stunDuration) };
    public override void ApplySheet(float[] p, float[] s, float cooltime)
    {
        hailDamageMul = At(s, 0, hailDamageMul);
        stunChance = AtChance(s, 1, stunChance);
        stunDuration = At(s, 2, stunDuration);
        if (stunWithIce)
        {
            iceChance = stunChance;
            iceDuration = stunDuration;
        }
        cooldown = Cool(cooltime, cooldown);
    }
}

// (2026-11-27) 발비(Mine) → 발비마: 발동 스킬 — 폭탄이 내 칸 묶음 주변 적 경로를 한 바퀴 굴러가며 닿는 적마다 폭발 (같은 적은 한 번)
[Serializable]
public class MineEvolutionConfig : EvolutionConfig
{
    [Tooltip("쿨타임(초)")] public float cooldown = 10f;
    [Tooltip("굴러가는 속도 (초당 거리)")] public float rollSpeed = 3.5f;
    [Tooltip("사라질 때까지 터지는 횟수, 0 = 제한 없음 (2026-12-10 사용자: 10번 후 사라짐 = 시트 EvolutionSkillValues {2}, 이전 제한 없음)")] public int maxExplodes = 10;
    [Tooltip("(2026-12-08 사용자) 같은 적과 다시 부딪혀 터지는 간격(초) — 폭발마다 범위 안 적 전부 피해")] public float rebumpInterval = 0.5f;
    [Tooltip("적에 닿는 거리")] public float triggerRadius = 0.45f;
    [Tooltip("폭발 범위")] public float explodeRadius = 1.1f;
    [Tooltip("폭발 피해 (공격력 배율)")] public float explodeDamageMul = 2f;
    [Tooltip("폭발 한 번에 최대 적 수 (2026-12-18 사용자: 4 = 부딪힌 적 + 가까운 적 3기, 이전 6)")] public int explodeMaxHit = 4;
    [Tooltip("폭탄 크기")] public float bombScale = 0.9f;
    [Tooltip("(2026-12-08) 굴러가는 폭탄 프리팹 (3.Prefabs/Minion/Parts/RollingBomb, 그림 = 하위 Body). 비우면 지뢰 그림을 빌려 씀")] public GameObject bombPrefab;
    [Tooltip("굴러가는 회전 속도(도/초, 0 = 안 돎 — 바퀴 달린 그림이면 0). (2026-12-12 사용자) 0 = 안 돌고 시동 떨림만")] public float bombSpinSpeed = 0f;
    [Tooltip("(2026-12-12 사용자) 시동 걸린 차처럼 납작해지는 정도 (0.06 = 세로 6% 줄고 가로 3% 늘어남, 0 = 안 떪)")] public float bombRumbleSquash = 0.06f;
    [Tooltip("(2026-12-12 사용자) 시동 떨림 빠르기 (초당 횟수)")] public float bombRumbleRate = 14f;
    [Tooltip("가는 방향을 보게 좌우 뒤집기 (그림은 왼쪽을 보게)")] public bool bombFaceMoveDir = true;
    [Tooltip("폭발 이펙트 크기 배율 (Resources/Effect/MineRollExplosion 프리팹 크기 ×)")] public float explodeEffectScale = 1f;
    // (2026-12-18 사용자) 터지는 횟수(maxExplodes)를 모두 쓰면 그 자리에서 큰 폭발 = 범위 안 적 최대 finalMaxHit기 피해 + 기절
    [Tooltip("큰 폭발 범위 (2026-12-18 사용자 1)")] public float finalExplodeRadius = 1f;
    [Tooltip("큰 폭발 피해 (공격력 배율, 시트 EvolutionSkillValues {3}) (2026-12-18 사용자 50%, 설명 글씨에도 50% 직접 적혀 있음)")] public float finalDamageMul = 0.5f;
    [Tooltip("큰 폭발 최대 적 수")] public int finalMaxHit = 10;
    [Tooltip("큰 폭발 기절 시간(초, 시트 EvolutionSkillValues {4})")] public float finalStunDuration = 2f;
    [Tooltip("큰 폭발 이펙트 크기 배율 (2026-12-18 사용자: 시즈 스킬 폭탄과 같은 EffectType.RobExplosion)")] public float finalEffectScale = 1f;
    // (2026-12-18 사용자) 큰 폭발 직전: 폭탄이 그 자리에 멈춰 빨갛게 깜빡임 (비상 경보처럼 점점 빠르게) → fuseDuration초 뒤 큰 폭발
    [Tooltip("큰 폭발 전 깜빡이는 시간(초)")] public float fuseDuration = 2f;
    [Tooltip("깜빡임 빠르기 시작 (초당 횟수)")] public float fuseBlinkStartRate = 2.5f;
    [Tooltip("깜빡임 빠르기 끝 (초당 횟수)")] public float fuseBlinkEndRate = 14f;
    [Tooltip("깜빡일 때 색")] public Color fuseColor = new Color(1f, 0.15f, 0.1f, 1f);
    public override Type BehaviourType => typeof(MineEvolution);
    // 스킬 = 폭발 범위·피해 배율·(터지는 횟수, 0 = 제한 없음)
    // (2026-12-18) + 큰 폭발 피해 배율 {3} · 최대 적 수 {4} · 기절 시간 {5}
    public override object[] GetSkillDescArgs() => new[] { Num(explodeRadius), Pct(explodeDamageMul), (object)maxExplodes, Pct(finalDamageMul), (object)finalMaxHit, Num(finalStunDuration) };
    public override void ApplySheet(float[] p, float[] s, float cooltime)
    {
        explodeRadius = At(s, 0, explodeRadius);
        explodeDamageMul = At(s, 1, explodeDamageMul);
        maxExplodes = AtInt(s, 2, maxExplodes);
        finalDamageMul = At(s, 3, finalDamageMul);       // 시트에 없으면 위 기본값
        finalStunDuration = At(s, 4, finalStunDuration);
        cooldown = Cool(cooltime, cooldown);
    }
}

// 전디 → 전도니 (2026-12-02): 피뢰침 rodCount개를 세우고 전디와 피뢰침마다 번개 선 → 선에 닿은 적 피해 (감속 없음)
// 피뢰침은 드래그로 옮김 (전디 공격 범위 안), 그림·번개 닿는 자리 = rodPrefab 프리팹
[Serializable]
public class LightningEvolutionConfig : EvolutionConfig
{
    [Tooltip("(2026-12-10 사용자) 선 피해 간격(초) = 1 (초당, 시트에서 안 읽음, 이전 0.5)")] public float tickInterval = 1f;
    [Tooltip("선 피해 (공격력 배율, 초당)")] public float lineDamageMul = 0.3f;
    [Tooltip("선 판정 두께")] public float lineWidth = 0.35f;
    [Tooltip("선 색")] public Color lineColor = new Color(1f, 0.95f, 0.35f, 0.9f);
    [Tooltip("피뢰침 수")] public int rodCount = 2; // (2026-12-03 사용자) 1 → 2, 자리 = 경로를 가장 많이 덮는 곳
    [Tooltip("피뢰침 프리팹 (3.Prefabs/Minion/Parts/LightningRod, 메뉴 Tools/Minion/Create LightningRod Prefab)")] public LightningRod rodPrefab;
    public override Type BehaviourType => typeof(LightningEvolution);
    // (2026-12-10 사용자) 설명 "초당 공격력 {1}%" · 시트 EvolutionValues = 피해 배율 하나 (이전 2026-12-03: 간격(초) · 배율)
    public override object[] GetDescArgs() => new[] { Num(tickInterval), Pct(lineDamageMul) };
    public override void ApplySheet(float[] p, float[] s, float cooltime)
    {
        lineDamageMul = At(p, 0, lineDamageMul);
    }
}

// 빙빙이: 발동 스킬 — 일정 시간 회전체가 스플래시 피해 + 감속
[Serializable]
public class OrbitEvolutionConfig : EvolutionConfig
{
    [Tooltip("쿨타임(초)")] public float cooldown = 30f; // (2026-12-01) 60 → 30
    [Tooltip("발동 시간(초)")] public float duration = 3f; // (2026-12-01) 4 → 3
    [Tooltip("스플래시 범위")] public float splashRadius = 0.6f;
    [Tooltip("스플래시 폭발 이펙트 크기 (SmallExplosion 배율)")] public float splashEffectScale = 0.6f;
    [Tooltip("스플래시 피해 (회전체 피해 배율)")] public float splashDamageMul = 0.4f; // (2026-12-01) 0.6 → 0.4
    [Tooltip("(2026-12-12 사용자) 평소(스킬 아닐 때) 회전체가 적에 닿는 소리 = 오빗과 같은 OrbitHit, 볼륨만 이만큼 더함")] public float hitVolumeAdd = 0.1f;
    [Tooltip("감속 시간(초)")] public float slowDuration = 2f;
    [Tooltip("(2026-12-17 사용자) 회전체 하나의 공격 간격(초): 한 번 맞히면 이 시간 동안 그 회전체는 어떤 적도 안 맞힘 (오빗 = OrbitMinion.ORB_HIT_INTERVAL 0.1)")] public float orbHitInterval = OrbitMinion.ORB_HIT_INTERVAL;
    [Header("(2026-12-08) 패시브: 회전체에 맞은 적 고정 둔화")]
    [Tooltip("패시브 둔화 시간(초, 0 = 없음)")] public float passiveSlowDuration = 1f;
    [Tooltip("패시브 둔화 느려지는 양 (0.3 = 30% 느려짐)")] public float passiveSlowAmount = 0.3f; // (2026-12-14 사용자 시트 설명) 20% → 30%
    public override Type BehaviourType => typeof(OrbitEvolution);
    // 패시브 = 둔화 시간·느려지는 양(%) / 스킬 = 지속·스플래시 피해
    public override object[] GetDescArgs() => new object[] { Num(passiveSlowDuration), Pct(passiveSlowAmount) };
    public override object[] GetSkillDescArgs() => new object[] { Num(duration), Pct(splashDamageMul) };
    public override void ApplySheet(float[] p, float[] s, float cooltime)
    {
        passiveSlowDuration = At(p, 0, passiveSlowDuration);
        passiveSlowAmount = AtChance(p, 1, passiveSlowAmount);
        duration = At(s, 0, duration);
        splashDamageMul = At(s, 1, splashDamageMul);
        cooldown = Cool(cooltime, cooldown);
    }
}

// 콩콩이: 맞으면 확률 스턴 + 발동 스킬(2026-11-26, 2026-11-30 자동 발동) = buffDuration초 공속 버프
[Serializable]
public class BounceEvolutionConfig : EvolutionConfig
{
    [Tooltip("(2026-12-08) 스킬 동안 탄이 맞은 자리 스플래시 피해 (공격력 배율, 직접 맞은 적 제외)")] public float splashDamageMul = 0.5f;
    [Tooltip("스플래시 범위")] public float splashRadius = 1f;
    [Tooltip("(2026-12-08) 패시브: 첫 타격(연쇄 전)에 맞은 적 스턴 확률 0~1")] public float stunChance = 0.3f;
    [Tooltip("(2026-12-11 사용자) 강적(엘리트·보스) 스턴 확률 0~1")] public float bigEnemyStunChance = 0.1f;
    [Tooltip("스턴 시간(초). 강적은 절반 (StatusEffectHandler 공통 규칙)")] public float stunDuration = 1f; // (2026-12-11 사용자) 30% 1초 / 강적 10% 0.5초
    [Tooltip("공속 버프 쿨타임(초)")] public float buffCooldown = 7f;
    [Tooltip("공속 버프 시간(초)")] public float buffDuration = 4f;
    [Tooltip("공속 버프 배율 (2026-12-17 사용자: 스킬 동안 공속 30% 상승 = 1.3, 시트 설명에 고정 문구. 이전 2026-12-12 = 1 없음)")] public float buffAttackSpeedMul = SKILL_ATTACK_SPEED_MUL;
    public const float SKILL_ATTACK_SPEED_MUL = 1.3f;
    [Tooltip("(2026-12-12 사용자 시트) 스킬 동안 맞은 적 스턴 확률 0~1 (EvolutionSkillValues {2})")] public float skillStunChance = 0.6f;
    [Tooltip("(2026-12-12 사용자 시트) 스킬 스턴 시간(초) (EvolutionSkillValues {3}). 강적은 절반")] public float skillStunDuration = 2f;
    [Tooltip("(2026-12-12 사용자) 튈 때마다 스킬 스턴 확률 감소 (0.1 = 10%p씩: 60→50→40…)")] public float skillStunChanceDecay = 0.1f;
    public override Type BehaviourType => typeof(BounceEvolution);
    // (2026-12-08 사용자) 패시브 = 첫 타격 스턴 확률(%)·스턴 시간 / 스킬 = 지속·스플래시 피해·공속 배율
    // (2026-12-11) {2}·{3} = 강적 확률(%)·강적 스턴 시간(절반)
    public override object[] GetDescArgs() => new[] { Pct(stunChance), Num(stunDuration), Pct(bigEnemyStunChance), Num(stunDuration * 0.5f) };
    // (2026-12-12 사용자 시트) 스킬 = {0}초 동안 맞은 적 범위 피해 {1}% + {2}% 확률 {3}초 스턴 (튈 때마다 확률 10%p 감소)
    public override object[] GetSkillDescArgs() => new[] { Num(buffDuration), Pct(splashDamageMul), Pct(skillStunChance), Num(skillStunDuration) };
    public override void ApplySheet(float[] p, float[] s, float cooltime)
    {
        stunChance = AtChance(p, 0, stunChance);
        stunDuration = At(p, 1, stunDuration);
        buffDuration = At(s, 0, buffDuration);
        splashDamageMul = At(s, 1, splashDamageMul);
        skillStunChance = At(s, 2, skillStunChance); // (2026-12-12) {2} = 스턴 확률 (시트 0.6 = 60%, 1보다 크면 % 숫자로 봄). 이전 = 공속 배율
        if (skillStunChance > 1f) skillStunChance /= 100f;
        skillStunDuration = At(s, 3, skillStunDuration);
        buffAttackSpeedMul = SKILL_ATTACK_SPEED_MUL; // (2026-12-17 사용자) 스킬 동안 공속 30% 상승 (이전 2026-12-12: 없음)
        buffCooldown = Cool(cooltime, buffCooldown);
    }
}

// 처령 (2026-12-03 사용자): 엘리트·보스 치명타 배율 bigEnemyCritPower(평소 2 → 3) + 엘리트·보스에게 치명타가 터지면 주변 적에게 그 피해 × bossSplashRatio
// (치명타 확률 2배는 기본 처럴과 같음 = RayMinionData.bigEnemyCritChanceMul. 이전: 엘리트·보스 피해 4배 + 보스를 때릴 때마다 스플래시)
[Serializable]
public class RayEvolutionConfig : EvolutionConfig
{
    [Tooltip("(2026-12-03 사용자) 진화하면 엘리트·보스 치명타 확률 배율 (기본 처럴 = RayMinionData.bigEnemyCritChanceMul 대신)")] public float bigEnemyCritChanceMul = 10f;
    [Tooltip("엘리트·보스에게 치명타가 터질 때 치명타 배율 (평소 2, 시트 밖 = 인스펙터)")] public float bigEnemyCritPower = 3f;
    [Tooltip("엘리트·보스 치명타 때 주변 적 스플래시 = 그 피해 × 이 비율")] public float bossSplashRatio = 0.3f;
    [Tooltip("(안 씀, 2026-12-09) 폭발 범위 = 그림 크기 RayEvolution.CritRadius")] public float bossSplashRadius = 1.5f;
    public override Type BehaviourType => typeof(RayEvolution);
    // (2026-12-08 사용자) 패시브 순서 = 강적 치명타 확률 배율 · 강적 치명타 피해 배율 · 폭발(스플래시) 비율
    public override object[] GetDescArgs() => new[] { Num(bigEnemyCritChanceMul), Num(bigEnemyCritPower), Pct(bossSplashRatio) };
    public override void ApplySheet(float[] p, float[] s, float cooltime)
    {
        bigEnemyCritChanceMul = At(p, 0, bigEnemyCritChanceMul);
        bigEnemyCritPower = At(p, 1, bigEnemyCritPower);
        bossSplashRatio = At(p, 2, bossSplashRatio);
    }
}

// 뾰족이: 탄이 화면 끝에서 반사(관통 횟수 1 소모) + 발동 스킬(2026-11-26, 2026-11-30 자동 발동) = 여러 방향 관통탄
[Serializable]
public class PierceEvolutionConfig : EvolutionConfig
{
    [Tooltip("탄 하나가 화면 끝에서 반사되는 최대 횟수, 0 = 제한 없음 (2026-12-03 사용자, 관통 횟수를 다 쓰면 사라짐)")] public int maxScreenBounce = 0;
    [Tooltip("반사할 때 관통 횟수 소모")] public bool bounceConsumesPierce = true;
    [Tooltip("관통탄 스킬 쿨타임(초)")] public float skillCooldown = 10f;
    [Tooltip("관통탄 스킬 방향 수 (원형)")] public int skillBulletCount = 5;
    [Tooltip("(2026-12-10) 스킬 관통탄에 맞은 적 출혈: 초당 공격력 × 이 배율")] public float skillBleedDamageMul = 0.7f;
    [Tooltip("스킬 출혈 시간(초)")] public float skillBleedDuration = 3f;
    public override Type BehaviourType => typeof(PierceEvolution);
    // (2026-12-08 사용자) 스킬 = 방향 수 · 출혈 피해 배율 (출혈 시간은 설명 글씨 고정 3초 = 인스펙터)
    public override object[] GetSkillDescArgs() => new object[] { skillBulletCount, Pct(skillBleedDamageMul) };
    public override void ApplySheet(float[] p, float[] s, float cooltime)
    {
        skillBulletCount = AtInt(s, 0, skillBulletCount);
        skillBleedDamageMul = At(s, 1, skillBleedDamageMul);
        skillCooldown = Cool(cooltime, skillCooldown);
    }
}

// 늑돌이: 발동 스킬 — 일정 시간 공격 범위 안 적 전부를 간격마다 할큄 (강한 피해 + 감속)
[Serializable]
public class BerserkerEvolutionConfig : EvolutionConfig
{
    [Tooltip("(2026-12-11) 쿨타임(초), 시트 EvolutionCooltime (이전: 필요 처치 수)")] public float cooldown = 20f;
    [Tooltip("(2026-12-08) 패시브: 기본 공격 대상 = 1 + 이 값 (2 = 3기씩 동시 공격, 시트 설명 글씨)")] public int extraTargets = 2;
    [Tooltip("발동 시간(초)")] public float duration = 4f;
    [Tooltip("(2026-12-10 사용자) 할퀴는 간격(초) = 1 (초당, 이전 0.5)")] public float interval = 1f;
    [Tooltip("할퀴기 피해 (공격력 배율)")] public float damageMul = 2f;
    [Tooltip("감속 시간(초) — 할퀼 때마다 갱신 → 범위 안에 있는 동안 계속 감속")] public float slowDuration = 1f;
    [Tooltip("(2026-12-05 사용자 시트) 감속 중 이동속도 배율 (0.5 = 50% 감소, 중첩 없음, 이전 0.2)")] public float slowRate = 0.5f;
    [Tooltip("할퀴기 색")] public Color clawColor = new Color(1f, 0.55f, 0.45f, 1f);
    public override Type BehaviourType => typeof(BerserkerEvolution);
    // 설명 "{0}초 동안 초당 … 데미지의 {1}%" → 시트 값 = 지속·피해 배율 (간격 = 에셋 interval, 2026-12-10 1초)
    public override object[] GetSkillDescArgs() => new[] { Num(duration), Pct(damageMul) };
    public override void ApplySheet(float[] p, float[] s, float cooltime)
    {
        duration = At(s, 0, duration);
        damageMul = At(s, 1, damageMul);
        cooldown = Cool(cooltime, cooldown);
    }
}

// 달그락: 발동 스킬(2026-11-26, 2026-11-30 자동 발동) = 깃발에서 적이 오는 쪽(경로 반대)으로 폭탄 여러 발 (확률 스턴)
[Serializable]
public class RobEvolutionConfig : EvolutionConfig
{
    [Tooltip("쿨타임(초)")] public float cooldown = 15f;
    [Tooltip("폭탄 수")] public int bombCount = 3;
    [Tooltip("(2026-12-03) 폭탄 피해 (공격력 배율)")] public float bombDamageMul = 1f;
    [Tooltip("폭탄 간격 (폭발 범위 배율)")] public float spacingMul = 1.2f;
    [Tooltip("폭탄 사이 시간(초)")] public float dropInterval = 0.2f;
    [Tooltip("스턴 확률 0~1")] public float stunChance = 0.5f;
    [Tooltip("스턴 시간(초)")] public float stunDuration = 1f;
    public override Type BehaviourType => typeof(RobEvolution);
    // (2026-12-10 사용자 시트) 순서 = 피해 배율 · 폭탄 수 · 스턴 확률(%) · 스턴 시간 · 폭탄 간격(폭발 범위 배율) · 폭탄 사이 시간(초)
    //   (이전 2026-12-03: 폭탄 수 · 피해 배율 순)
    // 설명 {0}~{3}만 씀 (간격·시간은 설명에 없음)
    public override object[] GetSkillDescArgs() => new[] { Pct(bombDamageMul), (object)bombCount, Pct(stunChance), Num(stunDuration) };
    public override void ApplySheet(float[] p, float[] s, float cooltime)
    {
        bombDamageMul = At(s, 0, bombDamageMul);
        bombCount = AtInt(s, 1, bombCount);
        stunChance = AtChance(s, 2, stunChance);
        stunDuration = At(s, 3, stunDuration);
        spacingMul = At(s, 4, spacingMul);
        dropInterval = At(s, 5, dropInterval);
        cooldown = Cool(cooltime, cooldown);
    }
}

// 둥둥이 (2026-11-26): 발동 스킬(2026-11-30 자동 발동) — duration초 동안 구름 cloudCount개가 몸 주변을 돌며 strikeInterval초마다 구름 아래로 번개
// 번개 = 구름 자리 반경 strikeRadius 안 적 전부 공격력 × damageMul + stunDuration초 스턴. 구름 모양 = cloudPrefab (에디터에서 그림 교체)
[Serializable]
public class ThunderEvolutionConfig : EvolutionConfig
{
    [Tooltip("쿨타임(초)")] public float cooldown = 10f;
    [Tooltip("발동 시간(초)")] public float duration = 5f;
    [Tooltip("구름 수")] public int cloudCount = 3;
    [Tooltip("구름이 도는 반경 (미니언 중심)")] public float orbitRadius = 1.3f;
    [Tooltip("구름 회전 속도 (도/초)")] public float orbitSpeed = 120f;
    [Tooltip("구름마다 번개 간격(초)")] public float strikeInterval = 1f;
    [Tooltip("번개 피해 (공격력 배율)")] public float damageMul = 2f;
    [Tooltip("번개 범위 (구름 자리 반경)")] public float strikeRadius = 0.7f;
    [Tooltip("스턴 시간(초)")] public float stunDuration = 1f;
    [Tooltip("구름이 땅(번개 떨어지는 자리)보다 위로 떠 있는 높이")] public float cloudHeight = 0.45f;
    [Tooltip("구름 프리팹 (3.Prefabs/Minion/Parts/ThunderCloud)")] public UnityEngine.GameObject cloudPrefab;
    [Header("(2026-12-08) 패시브: 기본 공격(낙뢰)에 맞은 적 확률 스턴")]
    [Tooltip("패시브 스턴 확률 0~1")] public float passiveStunChance = 0.05f;
    [Tooltip("패시브 스턴 시간(초)")] public float passiveStunDuration = 1f;
    public override Type BehaviourType => typeof(ThunderEvolution);
    // 패시브 = 스턴 확률(%)·스턴 시간 / 스킬 = 지속·구름 수·피해·스턴 시간
    // (2026-12-10 사용자) 번개 간격은 시트에서 뺌 = 코드 strikeInterval 1초 고정 (설명 글씨 "1초마다")
    public override object[] GetDescArgs() => new[] { Pct(passiveStunChance), Num(passiveStunDuration) };
    public override object[] GetSkillDescArgs() => new[] { Num(duration), (object)cloudCount, Pct(damageMul), Num(stunDuration) };
    public override void ApplySheet(float[] p, float[] s, float cooltime)
    {
        passiveStunChance = AtChance(p, 0, passiveStunChance);
        passiveStunDuration = At(p, 1, passiveStunDuration);
        duration = At(s, 0, duration);
        cloudCount = AtInt(s, 1, cloudCount);
        strikeInterval = 1f;
        damageMul = At(s, 2, damageMul);
        stunDuration = At(s, 3, stunDuration);
        cooldown = Cool(cooltime, cooldown);
    }
}

// 잎새 → 잎새목 (2026-12-02): 발동 스킬(자동) — 미니언과 가장 가까운 적 경로 위에 duration초 동안 덩굴(경로를 따라 길이 vineLength)
// 덩굴에 닿은 적 = 속박(RootEffect: 이동속도 × rootSlowRate + 초당 공격력 × dpsRatio 피해), 닿아 있는 동안 계속 갱신, 벗어나면 lingerTime초 뒤 풀림
[Serializable]
public class SnapEvolutionConfig : EvolutionConfig
{
    [Tooltip("쿨타임(초) — 덩굴이 사라진 뒤부터 다시 참")] public float cooldown = 40f;
    [Tooltip("덩굴 유지 시간(초)")] public float duration = 15f;
    [Tooltip("덩굴 길이 (경로를 따라, 가장 가까운 지점 기준 양쪽 절반씩)")] public float vineLength = 4f;
    [Tooltip("덩굴 판정 폭")] public float vineWidth = 0.8f;
    [Tooltip("속박 이동속도 배율 (0.5 = 50% 감소)")] public float rootSlowRate = 0.5f;
    [Tooltip("초당 피해 (공격력 배율)")] public float dpsRatio = 0.6f;
    [Tooltip("덩굴을 벗어난 뒤 속박이 남는 시간(초)")] public float lingerTime = 1f;
    [Tooltip("덩굴 색")] public Color vineColor = new Color(0.35f, 0.75f, 0.25f, 0.85f);
    [Tooltip("(2026-12-12 사용자) 넝쿨 프리팹 (3.Prefabs/Minion/Parts/SnapVine, PathSkillArea + Hor/Ver 범위·그림). 비우면 InGame 씬 템플릿 SnapVine → 그것도 없으면 초록 선")] public GameObject areaPrefab;
    public override Type BehaviourType => typeof(SnapEvolution);
    // (2026-12-10 사용자) {2} = 초당 피해 비율 그대로 (이전 2026-12-08: 0.5초당 값 × 2)
    public override object[] GetSkillDescArgs() => new[] { Num(duration), Pct(1f - rootSlowRate), Pct(dpsRatio) };
    public override void ApplySheet(float[] p, float[] s, float cooltime)
    {
        duration = At(s, 0, duration);
        rootSlowRate = 1f - AtChance(s, 1, 1f - rootSlowRate);
        dpsRatio = At(s, 2, dpsRatio);
        cooldown = Cool(cooltime, cooldown);
    }
}
