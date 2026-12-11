using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

public class EffectManager : MonoSingleton<EffectManager>//, ILuckyMineListener
{
    public Effect[] effectPrefabs;
    Dictionary<EffectType, List<Effect>> effectDic = new Dictionary<EffectType, List<Effect>>();
    public Transform effectCanvasTr;
    public void Awake()
    {
        effectPrefabs = Resources.LoadAll<Effect>("Effect");
    }

    public Effect Instantiate(EffectType type)
    {
        return GetEffect(type);
    }

    public Effect GetEffect(EffectType type)
    {
        if (effectDic.ContainsKey(type))
        {
            for (int i = 0; i < effectDic[type].Count; i++)
            {
                if (effectDic[type][i] == null)
                {
                    effectDic[type].RemoveAt(i);
                    i--;
                    continue;
                }
                if (effectDic[type][i].gameObject.activeSelf)
                    continue;

                effectDic[type][i].gameObject.SetActive(true);
                return effectDic[type][i];
            }
        }
        else
        {
            effectDic.Add(type, new List<Effect>());
        }



        Effect prefab = GetEffectPrefab(type);
        if (prefab == null)
        {
            Debug.LogWarning($"[EffectManager] Resources/Effect에 {type} 이펙트 프리팹이 없음");
            return null;
        }
        Effect effect = Instantiate(prefab);
        effectDic[type].Add(effect);
        return effect;

    }
    public void Play(EffectType type, Vector2 pos) => Play(type, pos, 1f);

    // (2026-12-05) 크기 지정 재생: 프리팹 크기 × scale. 풀에서 꺼낼 때마다 프리팹 크기로 되돌리므로 다른 곳에서 쓸 땐 원래 크기
    // (파티클은 Scaling Mode = Hierarchy여야 크기가 반영됨)
    public void Play(EffectType type, Vector2 pos, float scale)
    {
        Effect e = GetEffect(type);
        if (e == null)
            return;
        Effect prefab = GetEffectPrefab(type);
        e.transform.localScale = (prefab != null ? prefab.transform.localScale : Vector3.one) * scale;
        e.Play(pos);
    }
    // (2026-12-09) 공용 이펙트(CommonSplash·CommonWave 등) 크기 + 색 지정 재생: 루트 FxTint에 색을 입힌 뒤 재생
    // tint = null이면 프리팹 FxTint 색 (다른 곳에서 바꾼 색이 풀에 남지 않게 매번 넣음)
    public void Play(EffectType type, Vector2 pos, float scale, Color? tint)
    {
        Effect e = GetEffect(type);
        if (e == null)
            return;
        Effect prefab = GetEffectPrefab(type);
        e.transform.localScale = (prefab != null ? prefab.transform.localScale : Vector3.one) * scale;
        if (e.TryGetComponent(out FxTint fx))
        {
            Color c = Color.white;
            if (tint.HasValue)
                c = tint.Value;
            else if (prefab != null && prefab.TryGetComponent(out FxTint baseTint))
                c = baseTint.color;
            fx.SetColor(c);
        }
        e.Play(pos);
    }

    // 위치에 튀어나오는 글씨 (Resources/Effect/PopTextEffect, 머지 "레벨업!"과 같은 연출). 글씨·색은 부를 때마다 지정
    public static void PlayPopText(Vector2 pos, string text, Color color) => PlayPopText(pos, text, color, 1f);

    // (2026-12-08) showTimeMul = 글씨가 떠 있는 시간 배율 (2 = 2배 오래)
    public static void PlayPopText(Vector2 pos, string text, Color color, float showTimeMul)
    {
        if (Instance == null)
            return;
        Effect effect = Instance.GetEffect(EffectType.PopText);
        if (effect == null)
            return;
        TMPro.TMP_Text tmp = effect.GetComponentInChildren<TMPro.TMP_Text>(true);
        if (tmp != null)
        {
            tmp.text = text;
            tmp.color = color;
        }
        PopTextEffect pop = effect.GetComponentInChildren<PopTextEffect>(true);
        if (pop != null)
            pop.showTimeMul = showTimeMul;
        effect.Play(pos);
        if (effect is ParticleEffect particle)
            particle.ScaleTimer(showTimeMul);
    }

    // 자주 쓰는 글씨·색 프리셋 ("성공!" / "실패.."). 글씨 = 번역 key PopText_{종류}
    // 색은 회색 금지(밝은 타일 위에서 안 보임)
    public static readonly Color POP_TEXT_SUCCESS_COLOR = new Color(1f, 0.85f, 0.2f);
    public static readonly Color POP_TEXT_FAIL_COLOR = new Color(0.45f, 0.5f, 0.95f);
    public static readonly Color POP_TEXT_EVOLVE_COLOR = new Color(1f, 0.6f, 0.95f);

    public static Color GetPopTextColor(PopTextType type) => type switch
    {
        PopTextType.Success => POP_TEXT_SUCCESS_COLOR,
        PopTextType.Fail => POP_TEXT_FAIL_COLOR,
        PopTextType.Evolve => POP_TEXT_EVOLVE_COLOR,
        _ => Color.white,
    };

    public static void PlayPopText(Vector2 pos, PopTextType type)
    {
        PlayPopText(pos, TranslateManager.GetText($"PopText_{type}"), GetPopTextColor(type));
    }

    Effect GetEffectPrefab(EffectType effectType)
    {
        for (int i = 0; i < effectPrefabs.Length; i++)
        {
            if (effectPrefabs[i].effectType == effectType)
            {
                return effectPrefabs[i];
            }
        }
        return null;
    }




}

public enum EffectType
{
    // 프리팹에 번호로 저장되므로 항상 맨 뒤에만 추가할 것
    Hit, Explosion, StoneBreak, SmallExplosion, Thunder,
    PowerUp, // 미니언 스킬 강화(공속 버프 등) 동안 미니언을 따라다님 (Minion.PlayPowerUpEffect)
    Merge, // 미니언 머지 결과 위치 (MinionFieldController.Merge)
    Reinforce, // 인게임 강화(ReinforcePanel) 시 그 종 필드 미니언마다 "강화됨!" (Resources/Effect/ReinforcedEffect)
    Flame, // Flame 미니언 스킬 발동 시 미니언 위치 (Resources/Effect/FlameEffect, FlameMinion)
    // 다른 미니언에게 버프를 받는 동안 따라다님 (Buff.effectType, Minion.RefreshBuffEffects). 십자 버프 미니언(CrossBuffMinion)이 버프 스탯에 맞춰 지정
    AttackSpeedUp, AttackPowerUp, CritChanceUp,
    Stigma, // Stigma 미니언 스킬 발동 시 미니언 위치 (Resources/Effect/StigmaEffect, StigmaMinion)
    MortarExplosion, // Mortar 미니언 폭탄 착탄 지점 (Resources/Effect/MortarExplosion, MortarBulletObject.Explode)
    JokerCard, // Joker 미니언이 뽑은 카드 그림 + 글씨 (Resources/Effect/JokerCardEffect, JokerMinion.ShowCard)
    DarknessReady, // Darkness 미니언 스킬(변신)이 충전된 동안 몸 뒤 검은 연기 (Resources/Effect/DarknessReadyEffect, DarknessMinion)
    PopText, // 글씨만 튀어나오는 공용 이펙트 (Resources/Effect/PopTextEffect, EffectManager.PlayPopText. 다크니스 변환 성공/실패 등)
    Claw, // (2026-12-05) 할퀴기 (Resources/Effect/ClawEffect, ClawEffect. 버서커 기본 공격 BerserkerMinion.PlayClawFx)
    HitSpark, // (2026-12-05) HitEffect의 스파크만 2배 빠르게 (뭉치·처럴 적중, EnemyHitFx HitFxStyle.Spark)
    HitGlow, // (2026-12-05) HitEffect의 빛만 (처럴 적중 빛, HitFxStyle.SparkLight)
    ThunderBlue, // (2026-12-05) 묵천 낙뢰 = Thunder(Spark) 파란색 (ThunderBulletObject)
    ThunderBlueExplosion, // (2026-12-05) 묵천 낙뢰 가운데 = SmallExplosion 파란색 (ThunderBulletObject.PlaySplashFx)
    SnowBurst, // (2026-12-06) 흰 눈송이가 터지듯 퍼짐 (Resources/Effect/SnowBurst, 예찌(Ice) 탄 적중 HitFxStyle.Snow)
    MineRollExplosion, // (2026-12-08) 발비마 진화 스킬 굴러가는 폭탄 폭발 (Resources/Effect/MineRollExplosion, 하위 Image = 그림·프레임 넣는 칸, MineEvolution.Explode)
    CommonSplash, // (2026-12-09 사용자) 공용 폭발형 스플래시 (Resources/Effect/CommonSplash = 예전 슬라임 탄 적중 폭발, 색 FxTint·크기 scale, CommonFxBuilder)
    CommonRange, // (2026-12-09) 공용 범위 원 (Resources/Effect/CommonRange, FxEffect, 반경 1 = scale)
    CommonWave,  // (2026-12-09) 공용 파동형 스플래시 (Resources/Effect/CommonWave, FxShockWave 강도)
    CommonBuff,  // (2026-12-09) 공용 버프 강화 (Resources/Effect/CommonBuff, FxEffect.PlayFollow)
    RandomFrenzy, // (2026-12-09 사용자) 털뭉치(뭉치 진화) 스킬 발동 중 = 빠른 빛 줄 (Resources/Effect/RandomFrenzyEffect = MinionReview/Random/Frenzy_4_SpeedLines, RandomEvolution)
    IronCritFlare, // (2026-12-09 사용자) 처럴·처령 강적 치명타 폭발 = 4갈래 별빛 (Resources/Effect/IronCritFlare = MinionReview/Iron/Hit_6_Flare, 진화 전 2배 · 진화 3배)
    BounceHit,     // (2026-12-09 사용자) 기니 적중 = 아주 작은 흰 고리 하나가 퍼짐 (Resources/Effect/BounceHit)
    BounceFrenzy,  // (2026-12-09 사용자) 티기니 스킬 발동 중 = 빠른 빛 줄 초록 (Resources/Effect/BounceFrenzyEffect)
    HeroCast,      // (2026-12-10 사용자) 용사 스킬 발동 반짝임 = 용사를 따라다님, 색 = 에너지 색 (Resources/Effect/HeroCastEffect, HeroCastFxBuilder, HeroSlimeAbility.PlayCastFx)
    IronCritBurst, // (2026-12-11 사용자) 레이·글린트 강적 치명타 폭발 = 빛 탄 후보 5 Starlight의 닿을 때 번쩍임 (Resources/Effect/IronCritBurst, 진화 전 2배 · 진화 3배). IronCritFlare는 피어 진화 발동이 계속 씀
}
// EffectManager.PlayPopText 프리셋. 새 종류는 번역 key PopText_{종류} + GetPopTextColor에 추가
public enum PopTextType
{
    Success, // 성공!
    Fail,    // 실패..
    Evolve,  // 진화! (5성 진화, 2026-11-24)
}
public enum Icon
{
    Gold,
    Dia,
    LuckyCoin,
    Iron, Exp,
    IronMineTicket,
    GoldMineTicket

}