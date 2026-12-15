// (2026-12-14 사용자) 용사 기본 공격 형태. HeroData.csv AttackForm 열 (Projectile/Hitscan/Melee/Orbit)
//   Projectile = 원거리 탄이 날아가 맞음 (Ranger·Necromancer·FireMage)
//   Hitscan    = 원거리 즉시 적중, 탄 없음 (Gunslinger)
//   Melee      = 근거리 범위 휘두르기 (Knight·Swordmaster·DragonSlayer)
//   Orbit      = 용사 주변을 도는 회전체가 공격 (OrcGuardian)
// 프리팹·에셋에 번호로 저장될 수 있으니 새 형태는 맨 뒤에만 추가
public enum HeroAttackForm
{
    Projectile,
    Hitscan,
    Melee,
    Orbit,
}

public static class HeroAttackForms
{
    public static bool IsRanged(HeroAttackForm form) => form == HeroAttackForm.Projectile || form == HeroAttackForm.Hitscan;
    public static bool IsClose(HeroAttackForm form) => form == HeroAttackForm.Melee || form == HeroAttackForm.Orbit;
}
