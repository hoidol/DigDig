using UnityEngine;

using System.Collections.Generic;
using Unity.VisualScripting;

public class SlimeBulletObject : AllyBulletObject
{
    bool mustCrit;

    // [field: SerializeField] public float damageMultiplier { get; set; } = 1f;


    public override void Shoot(Vector2 dir, float damage)
    {
        base.Shoot(dir, damage);
        if (dir != Vector2.zero)
            transform.right = dir; // (2026-12-08) 탄 그림(레인저 화살 = 오른쪽이 화살촉)이 쏜 방향을 보게

        this.damage = damage;
        lifetimeTimer = 5; //Player.Instance.statMgr.AmmoDuration;

        // 캐릭터 치명타 스탯 (타일 치명타는 이후 OnFired에서 확률이 더해짐)
        allyUnitDamageData.critChance = mustCrit ? 100f : Slime.Instance.statMgr.CritChance;
        allyUnitDamageData.critPower = Slime.Instance.statMgr.CritPower;
    }

    public override void SetBullet(BulletSpec bullet, IAllyUnit allyUnit)
    {
        base.SetBullet(bullet, allyUnit);
        allyUnitDamageData.damage = (bullet as SlimeBulletSpec).damage;
        allyUnitDamageData.hitFxStyle = HitFxStyle.Spark; // (2026-12-06 사용자) 슬라임 탄 적중 = 스파크만 (공용 적중·폭발 없음)
        allyUnitDamageData.attackType = allyUnit.AttackType; // (2026-11-21) 슬라임 공격 타입 = 무기 설정(Weapon.attackType, 지금 카오스). 이전: 물리 고정

        damageMultiplier = 1;
        mustCrit = bullet.mustCrit;
        ApplyHeroSprite();
    }

    // (2026-12-08 사용자) 용사마다 탄 그림 (레인저 = 화살). 풀에서 재사용되므로 용사 그림이 없으면 원래 그림으로 되돌림
    SpriteRenderer bodySr;
    Sprite originalSprite;
    void ApplyHeroSprite()
    {
        if (bodySr == null)
        {
            bodySr = GetComponentInChildren<SpriteRenderer>(true);
            if (bodySr == null)
                return;
            originalSprite = bodySr.sprite;
        }
        HeroSlimeAbility hero = Slime.Instance != null && Slime.Instance.abilityInventory != null
            ? Slime.Instance.abilityInventory.Get<HeroSlimeAbility>() : null;
        Sprite s = hero != null ? hero.BulletSprite : null;
        bodySr.sprite = s != null ? s : originalSprite;
    }

    public override void Update()
    {
        lifetimeTimer -= Time.deltaTime;
        if (lifetimeTimer <= 0)
        {
            Release();
            return;
        }

        Move();
        if (direction != Vector3.zero && (Vector2)direction != Vector2.zero)
            transform.right = direction; // 연쇄·반사로 방향이 바뀌어도 진행 방향을 봄
        CheckHit();
    }
}
