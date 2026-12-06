// (2026-12-06 사용자) 빙결 = 얼음으로 얼리는 스턴 (송송 기본 스킬 빙결탄 · 진화 큰 눈송이). 동작은 스턴과 같고(엘리트·보스 시간 절반)
// 표시만 다름: 발밑부터 얼음 결정이 솟아 감쌈 (FrostEncaseView, key "Freeze"). 감속 얼음(ChillEffect)은 몸이 파래지는 표시만
[System.Serializable]
public class FreezeEffect : StunEffect
{
    public const string EFFECT_KEY = "Freeze";
    public override string EffectKey => EFFECT_KEY;

    public FreezeEffect(float duration, bool fullOnBigEnemy = false) : base(duration, fullOnBigEnemy) { }
}
