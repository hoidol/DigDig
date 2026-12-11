public class SlimeBulletSpec : AllyBulletSpec
{
    public SlimeBulletSpec()
    {
        key = "Slime";
    }

    // (2026-12-11 사용자) 장착한 용사의 탄 프리팹(HeroSlimeAbility.bulletPrefab)이 있으면 그걸로, 없으면 슬라임 기본 탄(key "Slime")
    public override AllyBulletObject Instantiate(IAllyUnit allyUnit)
    {
        HeroSlimeAbility hero = Slime.Instance != null && Slime.Instance.abilityInventory != null
            ? Slime.Instance.abilityInventory.Get<HeroSlimeAbility>() : null;
        if (hero == null || hero.bulletPrefab == null)
            return base.Instantiate(allyUnit);
        AllyBulletObject bulletObject = BulletSpawner.Instance.GetBulletObject(hero.bulletPrefab);
        bulletObject.SetBullet(this, allyUnit);
        return bulletObject;
    }
}
