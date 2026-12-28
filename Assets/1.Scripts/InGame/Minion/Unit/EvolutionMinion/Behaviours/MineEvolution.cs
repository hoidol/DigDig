using System.Collections.Generic;
using UnityEngine;

// 발비마 (2026-11-30) 발동 스킬(쿨타임이 차면 자동): 폭탄 하나가 적 경로 도착 지점 → 출발 지점으로 거꾸로 굴러감 (주 경로, ReverseRoute)
// 굴러가다 적에 닿으면(triggerRadius) 그 자리 폭발 = 범위(explodeRadius) 안 적 최대 explodeMaxHit기 공격력 × explodeDamageMul 피해
// (2026-12-08 사용자, 최신) 부딪힐 때마다 폭발 = 범위 안 적 전부 피해 (이미 맞은 적도 또, 같은 적과의 부딪힘은 rebumpInterval 0.5초마다 한 번, 한 프레임에 여럿이면 각각)
// (2026-12-03 사용자) 터지는 횟수 제한 없이 출발 지점에 닿으면 사라짐 (maxExplodes > 0이면 그 수에서 사라짐). 굴러가는 동안 발동 중 = 쿨타임 안 참. 경로가 없으면 발동 안 함. 수치 = MinionEvolutionSetting.mine
// (이전 2026-11-27: 내 칸 묶음 주변 경로를 한 바퀴)
// (2026-12-08) 폭탄 = 프리팹 MineEvolutionConfig.bombPrefab(3.Prefabs/Minion/Parts/RollingBomb, 그림 = 하위 Body, 비우면 지뢰 그림을 빌림)
// 폭발 = 이펙트 Resources/Effect/MineRollExplosion (하위 Image에 그림·프레임). 다시 만들기 = 메뉴 Tools/Minion/Create Mine Evolution Bomb · Explosion Prefabs
public class MineEvolution : ActiveSkillEvolution
{
    MineEvolutionConfig Cfg => Config<MineEvolutionConfig>();
    protected override float Cooldown => Cfg != null ? Cfg.cooldown : 10f;
    protected override float Duration => rollDuration;
    protected override bool UseSkillAura => true; // (2026-12-28 사용자) 발동 중 표시가 따로 없음 → 잔잔한 오로라
    protected override Color SkillColor => new Color(1f, 0.55f, 0.2f); // 주황
    protected override bool IsRunFinished => finished;

    float rollDuration = 1f;
    float travel;
    int explodes;
    bool finished;
    ReverseRoute route;
    Transform bomb;
    Transform bombBody; // 돌리고 뒤집는 대상 (프리팹 하위 Body, 없으면 bomb)
    Vector3 bodyScale = Vector3.one;
    float faceSign = 1f; // 1 = 왼쪽 봄(그림 그대로), -1 = 오른쪽
    // (2026-12-08 사용자) 폭탄이 적에 부딪힐 때마다 폭발 = 범위 안 적 전부 피해 (이미 맞은 적도 또). 같은 적과의 부딪힘은 rebumpInterval초마다 한 번
    readonly Dictionary<IHittable, float> lastBump = new Dictionary<IHittable, float>(); // 적 → 마지막으로 부딪혀 터진 시각 (게임 시간)
    float runTime;
    // (2026-12-18 사용자) 횟수를 다 쓰면 멈춰서 빨갛게 깜빡이다(점점 빠르게) 큰 폭발
    bool fusing;
    float fuseTime, blinkPhase;
    SpriteRenderer[] bombRenderers;
    Color[] bombColors;

    protected override bool TryStart()
    {
        MineEvolutionConfig cfg = Cfg;
        route = ReverseRoute.FromMainRoute();
        if (cfg == null || route == null || cfg.rollSpeed <= 0f)
            return false;
        rollDuration = route.Length / cfg.rollSpeed + 0.5f; // 안전 시간 (출발 지점 도착 = 끝)
        travel = 0f;
        explodes = 0;
        finished = false;
        lastBump.Clear();
        runTime = 0f;
        fusing = false;
        EnsureBomb(cfg);
        SetBombTint(false);
        bomb.position = route.GetPoint(0f);
        faceSign = 1f;
        if (bombBody != null)
            bombBody.localRotation = Quaternion.identity; // (2026-12-12) 이전에 돌던 각도 지움
        bomb.gameObject.SetActive(true);
        if (Has(EffectType.FalloutSpawn)) // (2026-12-22 사용자) 폴아웃 전용
            EffectManager.Instance.Play(EffectType.FalloutSpawn, bomb.position);
        else
            HeroSkillVisual.PlayRing(bomb.position, 0.7f, SkillColor, 0.4f, 0.08f); // 폭탄이 나타나는 자리
        trailFx = Follow(EffectType.FalloutTrail);
        return true;
    }

    static bool Has(EffectType t) => EffectManager.Instance != null && EffectManager.Instance.HasEffect(t);

    // (2026-12-22 사용자) 발동 = 폴아웃 전용 이펙트 (없으면 공용 원 두 개)
    protected override void PlayCastEffect()
    {
        if (Has(EffectType.FalloutCast))
            EffectManager.Instance.Play(EffectType.FalloutCast, minion.transform.position);
        else
            base.PlayCastEffect();
    }

    // (2026-12-22 사용자) 굴러가는 꼬리 · 큰 폭발 전 불꽃 = 폭탄을 따라다님
    FxEffect trailFx, fuseFx;
    FxEffect Follow(EffectType t)
    {
        if (!Has(t) || bomb == null || !(EffectManager.Instance.GetEffect(t) is FxEffect fx))
            return null;
        fx.PlayFollow(bomb, 0f);
        return fx;
    }

    void StopFx(ref FxEffect fx)
    {
        if (fx != null && bomb != null && fx.FollowTarget == bomb)
            fx.StopFollow();
        fx = null;
    }

    void EnsureBomb(MineEvolutionConfig cfg)
    {
        if (bomb != null)
        {
            bomb.localScale = Vector3.one * cfg.bombScale;
            return;
        }
        if (cfg.bombPrefab != null)
        {
            GameObject inst = Instantiate(cfg.bombPrefab, transform);
            inst.name = "RollingBomb";
            bomb = inst.transform;
            bomb.localScale = Vector3.one * cfg.bombScale;
            Transform body = bomb.Find("Body");
            bombBody = body != null ? body : bomb;
            bodyScale = bombBody.localScale;
            inst.SetActive(false);
            return;
        }
        var go = new GameObject("RollingBomb");
        go.transform.SetParent(transform, false);
        var sr = go.AddComponent<SpriteRenderer>();
        Sprite sprite = null;
        if (minion is MineMinion mm && mm.minePrefab != null)
        {
            SpriteRenderer src = mm.minePrefab.GetComponentInChildren<SpriteRenderer>(true);
            if (src != null)
            {
                sprite = src.sprite;
                sr.sortingLayerID = src.sortingLayerID;
                sr.sortingOrder = src.sortingOrder + 1;
            }
        }
        sr.sprite = sprite;
        if (sprite == null)
            sr.color = SkillColor;
        go.transform.localScale = Vector3.one * cfg.bombScale;
        bomb = go.transform;
        bombBody = bomb;
        bodyScale = Vector3.one;
        go.SetActive(false);
    }

    protected override void RunTick(float dt)
    {
        MineEvolutionConfig cfg = Cfg;
        if (cfg == null || bomb == null || route == null || finished)
            return;
        bool show = !minion.IsBeingDragged;
        if (bomb.gameObject.activeSelf != show)
            bomb.gameObject.SetActive(show);
        if (!show || (GameManager.Instance != null && !GameManager.Instance.isPlaying))
            return;
        runTime += dt;
        if (fusing)
        {
            Rumble(cfg);
            TickFuse(cfg, dt);
            return;
        }
        travel += cfg.rollSpeed * dt;
        if (travel >= route.Length)
        {
            finished = true; // 출발 지점 도착
            return;
        }
        Vector2 prev = bomb.position;
        bomb.position = route.GetPoint(travel);
        if (cfg.bombFaceMoveDir)
        {
            float dx = bomb.position.x - prev.x;
            if (Mathf.Abs(dx) > 0.0001f) // 그림은 왼쪽을 봄 → 오른쪽으로 갈 때 뒤집음
                faceSign = dx > 0f ? -1f : 1f;
        }
        Rumble(cfg);

        foreach (IHittable touched in FindEnemies(minion, bomb.position, cfg.triggerRadius, 4))
        {
            if (lastBump.TryGetValue(touched, out float t) && runTime - t < cfg.rebumpInterval)
                continue;
            lastBump[touched] = runTime;
            Explode(cfg, touched.Transform.position);
            if (++explodes >= cfg.maxExplodes && cfg.maxExplodes > 0) // 0 = 제한 없음 (출발 지점까지)
            {
                StartFuse(cfg); // (2026-12-18 사용자) 횟수를 다 쓰면 그 자리에 멈춰 깜빡이다 큰 폭발 + 기절
                break;
            }
        }
    }

    void Rumble(MineEvolutionConfig cfg)
    {
        if (bombBody != null)
        {
            // (2026-12-12 사용자) 회전 대신 시동 걸린 차처럼 아주 살짝 납작해졌다 돌아오기를 빠르게 반복 (발밑 기준이 아니라 그림 가운데 기준)
            float k = cfg.bombRumbleSquash > 0f ? 0.5f - 0.5f * Mathf.Cos(runTime * cfg.bombRumbleRate * Mathf.PI * 2f) : 0f;
            float sx = 1f + cfg.bombRumbleSquash * 0.5f * k, sy = 1f - cfg.bombRumbleSquash * k;
            bombBody.localScale = new Vector3(Mathf.Abs(bodyScale.x) * sx * faceSign, bodyScale.y * sy, bodyScale.z);
            if (cfg.bombSpinSpeed != 0f) // 굴러가는 모습 (가는 방향으로 돎, 지금 = 0 안 돎)
                bombBody.Rotate(0f, 0f, cfg.bombSpinSpeed * Time.deltaTime * faceSign);
        }
    }

    void StartFuse(MineEvolutionConfig cfg)
    {
        fusing = true;
        StopFx(ref trailFx); // 멈춤
        fuseFx = Follow(EffectType.FalloutFuse);
        fuseTime = 0f;
        blinkPhase = 0f;
        runTimer = Mathf.Max(runTimer, cfg.fuseDuration + 0.5f); // 발동 시간이 먼저 끝나 큰 폭발이 빠지지 않게
        if (cfg.fuseDuration <= 0f)
            TickFuse(cfg, 0f);
    }

    // 빨간색 깜빡임: 빠르기가 fuseBlinkStartRate → fuseBlinkEndRate로 점점 빨라짐 (비상 경보), 다 되면 큰 폭발
    void TickFuse(MineEvolutionConfig cfg, float dt)
    {
        fuseTime += dt;
        float t01 = cfg.fuseDuration > 0f ? Mathf.Clamp01(fuseTime / cfg.fuseDuration) : 1f;
        blinkPhase += dt * Mathf.Lerp(cfg.fuseBlinkStartRate, cfg.fuseBlinkEndRate, t01 * t01);
        SetBombTint(blinkPhase % 1f < 0.5f, cfg.fuseColor);
        if (t01 >= 1f)
        {
            SetBombTint(false);
            finished = true;
            StopFx(ref fuseFx);
            FinalExplode(cfg, bomb.position);
        }
    }

    void SetBombTint(bool on, Color color = default)
    {
        if (bomb == null)
            return;
        if (bombRenderers == null)
        {
            bombRenderers = bomb.GetComponentsInChildren<SpriteRenderer>(true);
            bombColors = new Color[bombRenderers.Length];
            for (int i = 0; i < bombRenderers.Length; i++)
                bombColors[i] = bombRenderers[i].color;
        }
        for (int i = 0; i < bombRenderers.Length; i++)
            if (bombRenderers[i] != null)
                bombRenderers[i].color = on ? bombColors[i] * color : bombColors[i];
    }

    void Explode(MineEvolutionConfig cfg, Vector2 at)
    {
        foreach (IHittable e in FindEnemies(minion, at, cfg.explodeRadius, Mathf.Max(1, cfg.explodeMaxHit)))
            DealDamage(minion, e, minion.AttackPower * cfg.explodeDamageMul); // 폭발마다 범위 안 적 전부
        if (EffectManager.Instance != null)
            EffectManager.Instance.Play(EffectType.SmallExplosion, at, cfg.explodeEffectScale); // (2026-12-09 사용자) 지뢰 폭발과 같은 작은 폭발 (이전 공용 폭발형·MineRollExplosion), 크기 = explodeEffectScale
        SoundManager.Play(SFXType.MineExplosion);
    }

    // (2026-12-18 사용자) 터지는 횟수를 모두 쓰면 그 자리에서 큰 폭발: 범위 안 적 최대 finalMaxHit기 공격력 × finalDamageMul 피해 + finalStunDuration초 기절
    //   (출발 지점에 먼저 닿아 횟수가 남으면 안 터짐)
    void FinalExplode(MineEvolutionConfig cfg, Vector2 at)
    {
        foreach (IHittable e in FindEnemies(minion, at, cfg.finalExplodeRadius, Mathf.Max(1, cfg.finalMaxHit)))
        {
            DealDamage(minion, e, minion.AttackPower * cfg.finalDamageMul);
            if (cfg.finalStunDuration > 0f && e.CurHp > 0)
                ApplyStatus(e, new StunEffect(cfg.finalStunDuration));
        }
        if (EffectManager.Instance != null)
            EffectManager.Instance.Play(EffectType.RobExplosion, at, cfg.finalEffectScale); // (2026-12-18 사용자) 시즈 스킬 폭탄 이펙트
        SoundManager.Play(SFXType.MineExplosion);
    }

    protected override void End()
    {
        StopFx(ref trailFx);
        StopFx(ref fuseFx);
        fusing = false;
        SetBombTint(false);
        if (bomb != null)
            bomb.gameObject.SetActive(false);
        lastBump.Clear();
    }
}
