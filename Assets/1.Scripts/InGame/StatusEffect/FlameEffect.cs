using System.Collections.Generic;

// 화상: 마법 중첩 지속 피해 (규칙 = StackDotEffect, 최대 3중첩, 1초마다 중첩 피해 합)
// (2026-11-28) 본문은 StackDotEffect로 옮김 (출혈 BleedEffect와 공용)
public class FlameEffect : StackDotEffect
{
    public override string EffectKey => "Flame";

    // source = 화상을 건 아군 (피해 집계용, 없으면 null)
    public FlameEffect(float duration, float dps, IAllyUnit source = null) : base(duration, dps, source, AttackType.Magic) { }

    // dps = 초당 피해 → (2026-12-10 사용자) 1초마다 dps (TICK_INTERVAL = 1, 이전 0.5초마다 절반)
    protected override float TickDamageMul => TICK_INTERVAL;

    // 테스트용 규칙 계산 (씬 없이): 순서대로 걸린 피해 → 남는 중첩 피해 목록 (시간 경과 없이)
    public static List<float> SimulateStacks(IEnumerable<float> dpsList)
    {
        var f = new FlameEffect(10f, 0f);
        foreach (float d in dpsList)
            f.AddStack(d, 10f, null);
        var result = new List<float>();
        foreach (Stack s in f.stacks)
            result.Add(s.dps);
        return result;
    }
}
