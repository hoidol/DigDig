using UnityEngine;

// (2026-12-14 사용자) 용사 기본 공격마다 Values[0]% 확률로 한 번 더 공격 (두번 베기 = 검 용사 / 연속 샷 = 원거리 용사, 진열 조건은 CSV HeroTags 등)
//   추가 공격 = Weapon.QueueExtraAttack (잠깐 뒤 같은 기본 공격 한 번, 추가 공격은 다시 추가 공격을 부르지 않음, 공격 타이머는 그대로)
public class ExtraAttackItem : Item
{
    public const float DELAY = 0.15f;

    public override void OnSlimeAttack(Weapon weapon)
    {
        if (weapon != null && Random.Range(0f, 100f) < Value(0))
        {
            weapon.QueueExtraAttack(DELAY);
            Proc();
        }
    }
}
