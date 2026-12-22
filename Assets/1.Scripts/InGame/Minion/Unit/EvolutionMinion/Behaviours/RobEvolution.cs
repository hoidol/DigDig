using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using UnityEngine;

// 달그락 (2026-11-26) 발동 스킬(쿨타임 cooldown): 깃발 자리부터 적이 오는 쪽(경로 반대 방향)으로 bombCount발 폭탄 (간격 = 폭발 범위 × spacingMul)
// 폭탄 피해 = 공격력 × bombDamageMul, 맞은 적 stunChance 확률 stunDuration초 스턴 (시트 = 폭탄 수·피해·스턴 확률·시간·간격·폭탄 사이 시간, 쿨타임 = EvolutionCooltime). 수치 = MinionEvolutionSetting.rob
// (2026-12-17 사용자) 폭격 자리 = 깃발 범위 안 가장 가까운 적(타겟) 자리부터 적 경로를 따라 입구 쪽으로 이어서 (경로가 꺾이면 같이 꺾임, 간격 = 경로 위 거리)
//   경로가 없으면 예전처럼 깃발 자리부터 경로 반대 방향 직선
// (2026-11-30) 쿨타임이 차면 자동 발동, 단 깃발 폭발 범위 안에 적이 있을 때만 (없으면 찬 채로 대기 = 기본 박격포 공격과 같은 조건)
public class RobEvolution : ActiveSkillEvolution
{
    RobEvolutionConfig Cfg => Config<RobEvolutionConfig>();
    protected override float Cooldown => Cfg != null ? Cfg.cooldown : 15f;
    protected override Color SkillColor => new Color(1f, 0.6f, 0.25f); // 주황
    protected override float Duration => Cfg != null ? Mathf.Max(0.2f, Cfg.dropInterval * Cfg.bombCount) : 0.6f; // 폭탄이 다 떨어질 때까지 발동 중

    protected override bool TryStart()
    {
        RobEvolutionConfig cfg = Cfg;
        if (cfg == null || !(minion is RobMinion rob))
            return false;
        // 깃발 폭발 범위 안 = 깃발과 가장 가까운 적 (미니언 타겟 방식과 상관없이)
        Transform target = rob.FindTarget() != null ? InGameUtil.FindTarget(rob.FlagPos, rob.boomRange, rob.targetLayerMask, FindTargetType.Closest) : null;
        if (target == null) // 깃발 범위에 적 없음 → 대기
            return false;
        DropBombs(rob, cfg, target.position).Forget();
        return true;
    }

    static bool Has(EffectType t) => EffectManager.Instance != null && EffectManager.Instance.HasEffect(t);

    // (2026-12-22 사용자) 발동 = 시즈 전용 이펙트 (없으면 공용 원 두 개)
    protected override void PlayCastEffect()
    {
        if (Has(EffectType.SiegeCast))
            EffectManager.Instance.Play(EffectType.SiegeCast, minion.transform.position);
        else
            base.PlayCastEffect();
    }

    // 폭탄 자리 count개: start에서 가장 가까운 경로 지점부터 경로를 거슬러(입구 쪽) spacing 간격 (입구를 넘으면 입구에서 멈춤)
    public static List<Vector2> GetBombPositions(Vector2 start, float spacing, int count)
    {
        var list = new List<Vector2>(count);
        if (SnapEvolution.FindNearestOnRoutes(start, out List<Vector2> route, out float along))
        {
            for (int i = 0; i < count; i++)
                list.Add(SnapEvolution.PointAt(route, Mathf.Max(0f, along - spacing * i), out _));
            return list;
        }
        Vector2 back = -GetPathDirection(start);
        for (int i = 0; i < count; i++)
            list.Add(start + back * spacing * i);
        return list;
    }

    async UniTaskVoid DropBombs(RobMinion rob, RobEvolutionConfig cfg, Vector2 start)
    {
        float spacing = rob.boomRange * cfg.spacingMul;
        var stun = new StunOnHitBehavior(cfg.stunDuration, cfg.stunChance);
        var token = this.GetCancellationTokenOnDestroy();
        int bombs = Mathf.Max(1, cfg.bombCount);
        List<Vector2> spots = GetBombPositions(start, spacing, bombs);
        bool mark = Has(EffectType.SiegeMark);
        for (int i = 0; i < bombs; i++) // 떨어질 자리 경고 원 (폭발 범위) = (2026-12-09 사용자) 용사 스킬 조준 원과 같은 모양
        {
            float time = 0.35f + cfg.dropInterval * i;
            if (mark && EffectManager.Instance.GetEffect(EffectType.SiegeMark) is FxEffect fx) // (2026-12-22 사용자) 시즈 전용 경고 (반경 1 = 크기 1)
            {
                fx.transform.localScale = Vector3.one * rob.boomRange;
                fx.PlayFor(spots[i], time);
            }
            else
                HeroSkillVisual.PlayAimRing(spots[i], rob.boomRange, SkillColor, time);
        }
        for (int i = 0; i < bombs; i++)
        {
            if (i > 0 && cfg.dropInterval > 0f
                && await UniTask.Delay(System.TimeSpan.FromSeconds(cfg.dropInterval), cancellationToken: token).SuppressCancellationThrow())
                return;
            if (rob == null || !rob.gameObject.activeInHierarchy)
                return;
            if (rob.FireBombAt(spots[i], stun, cfg.bombDamageMul) && Has(EffectType.SiegeLaunch)) // (2026-12-22 사용자) 쏠 때마다
            {
                Vector2 from = rob.FirePosition;
                Vector2 dir = spots[i] - from;
                EffectManager.Instance.PlayDir(EffectType.SiegeLaunch, from, dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector2.up);
            }
        }
    }

    // 깃발 근처 적 이동 방향 (모든 경로 중 깃발과 가장 가까운 구간의 진행 방향). 경로가 없으면 아래쪽
    // (2026-12-05) 이전엔 주 경로만 봐서 입구가 여럿인 맵에선 깃발 옆 경로와 다른 쪽으로 떨어졌음
    public static Vector2 GetPathDirection(Vector2 pos)
    {
        EnemyFieldController field = EnemyFieldController.Instance;
        float best = float.MaxValue;
        Vector2 dir = Vector2.down;
        if (field == null)
            return dir;
        if (field.Routes != null && field.Routes.Count > 0)
            foreach (Transform[] r in field.Routes)
                Nearest(r, pos, ref best, ref dir);
        else
            Nearest(field.MainRoute, pos, ref best, ref dir);
        return dir;
    }

    static void Nearest(Transform[] route, Vector2 pos, ref float best, ref Vector2 dir)
    {
        if (route == null || route.Length < 2)
            return;
        for (int i = 0; i < route.Length - 1; i++)
        {
            if (route[i] == null || route[i + 1] == null)
                continue;
            Vector2 a = route[i].position, b = route[i + 1].position;
            Vector2 ab = b - a;
            float len2 = ab.sqrMagnitude;
            if (len2 < 0.0001f)
                continue;
            float t = Mathf.Clamp01(Vector2.Dot(pos - a, ab) / len2);
            float d = (a + ab * t - pos).sqrMagnitude;
            if (d < best)
            {
                best = d;
                dir = ab.normalized;
            }
        }
    }
}
