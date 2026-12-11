using System.IO;
using UnityEditor;
using UnityEngine;

// (2026-12-11 사용자) 용사별 기본 공격 투사체 프리팹 → 3.Prefabs/Hero/Projectile
// - 메뉴 Tools/Hero/Create Hero Projectile Prefabs: 없는 프리팹만 만들고 용사 프리팹 칸에 연결 (이미 있으면 덮어쓰지 않고 연결만 다시)
//   - Ranger_Bullet   = 슬라임 기본 탄(AddressableResources/BulletObject/Slime) 복사 + 그림 = 레인저 arrowSprite → HeroRanger.bulletPrefab
//   - FireMage_Bullet = 슬라임 기본 탄 복사 (그림은 프리팹에서 바꾸면 됨) → HeroFireMage.bulletPrefab
//   - Necromancer_Splash = 카오스 폭발탄 (HeroSplashProjectile + 보라 고리 LineRenderer) → HeroNecromancer.splashPrefab
// - 슬라임(용사 없음)은 그대로 Slime 탄. 총잡이(즉시 적중)·근접 용사·가디언(회전 방패)은 투사체 없음
// - 탄 프리팹 key는 용사마다 달라야 함 (풀을 key로 나눔): Slime_{용사}
public static class HeroProjectilePrefabBuilder
{
    public const string ROOT = "Assets/3.Prefabs/Hero/Projectile";
    const string HERO_DIR = "Assets/3.Prefabs/SlimeAbility/Hero";
    const string SLIME_BULLET = "Assets/AddressableResources/BulletObject/Slime.prefab";

    [MenuItem("Tools/Hero/Create Hero Projectile Prefabs")]
    public static void Create()
    {
        EnsureFolder(ROOT);

        var ranger = LoadHero<RangerHero>("HeroRanger");
        SlimeBulletObject rangerBullet = MakeBulletCopy("Ranger", ranger != null ? ranger.arrowSprite : null);
        Link("HeroRanger", rangerBullet);

        SlimeBulletObject fireBullet = MakeBulletCopy("FireMage", null);
        Link("HeroFireMage", fireBullet);

        var necro = LoadHero<NecromancerHero>("HeroNecromancer");
        HeroSplashProjectile splash = MakeSplash(necro != null ? necro.splashColor : new Color(0.75f, 0.45f, 1f, 0.95f));
        if (necro != null && splash != null)
            EditHero("HeroNecromancer", root =>
            {
                var h = root.GetComponent<NecromancerHero>();
                if (h == null) return false;
                h.splashPrefab = splash;
                return true;
            });

        AssetDatabase.SaveAssets();
        Debug.Log($"[HeroProjectilePrefabBuilder] 완료 → {ROOT}");
    }

    static string BulletPath(string hero) => $"{ROOT}/{hero}_Bullet.prefab";

    static SlimeBulletObject MakeBulletCopy(string hero, Sprite sprite)
    {
        string path = BulletPath(hero);
        if (!File.Exists(path))
        {
            if (!AssetDatabase.CopyAsset(SLIME_BULLET, path))
            {
                Debug.LogWarning($"[HeroProjectilePrefabBuilder] 복사 실패: {SLIME_BULLET} → {path}");
                return null;
            }
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            root.name = $"{hero}_Bullet";
            var b = root.GetComponent<SlimeBulletObject>();
            if (b != null)
                b.key = $"Slime_{hero}";
            if (sprite != null)
            {
                var sr = root.GetComponentInChildren<SpriteRenderer>(true);
                if (sr != null)
                    sr.sprite = sprite;
            }
            PrefabUtility.SaveAsPrefabAsset(root, path);
            PrefabUtility.UnloadPrefabContents(root);
            Debug.Log($"[HeroProjectilePrefabBuilder] 만듦: {path}");
        }
        var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        return go != null ? go.GetComponent<SlimeBulletObject>() : null;
    }

    static HeroSplashProjectile MakeSplash(Color color)
    {
        string path = $"{ROOT}/Necromancer_Splash.prefab";
        if (!File.Exists(path))
        {
            var root = new GameObject("Necromancer_Splash");
            root.AddComponent<HeroSplashProjectile>();
            var orb = new GameObject("Orb");
            orb.transform.SetParent(root.transform, false);
            var lr = orb.AddComponent<LineRenderer>();
            lr.sharedMaterial = AssetDatabase.GetBuiltinExtraResource<Material>("Sprites-Default.mat");
            lr.useWorldSpace = false; // 프리팹이 움직이면 같이 따라감
            lr.loop = true;
            lr.startWidth = lr.endWidth = 0.18f;
            lr.startColor = lr.endColor = color;
            lr.numCapVertices = 3;
            lr.numCornerVertices = 2;
            lr.sortingLayerName = HeroSkillVisual.SORTING_LAYER;
            lr.sortingOrder = HeroSkillVisual.SORTING_ORDER;
            const int SEG = 12;
            const float R = 0.12f;
            lr.positionCount = SEG;
            for (int i = 0; i < SEG; i++)
            {
                float a = i * Mathf.PI * 2f / SEG;
                lr.SetPosition(i, new Vector3(Mathf.Cos(a), Mathf.Sin(a)) * R);
            }
            PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            Debug.Log($"[HeroProjectilePrefabBuilder] 만듦: {path}");
        }
        var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        return go != null ? go.GetComponent<HeroSplashProjectile>() : null;
    }

    static T LoadHero<T>(string hero) where T : Component
    {
        var go = AssetDatabase.LoadAssetAtPath<GameObject>($"{HERO_DIR}/{hero}.prefab");
        return go != null ? go.GetComponent<T>() : null;
    }

    static void Link(string hero, SlimeBulletObject bullet)
    {
        if (bullet == null)
            return;
        EditHero(hero, root =>
        {
            var h = root.GetComponent<HeroSlimeAbility>();
            if (h == null) return false;
            h.bulletPrefab = bullet;
            return true;
        });
    }

    static void EditHero(string hero, System.Func<GameObject, bool> edit)
    {
        string path = $"{HERO_DIR}/{hero}.prefab";
        if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
        {
            Debug.LogWarning($"[HeroProjectilePrefabBuilder] 용사 프리팹 없음: {path}");
            return;
        }
        GameObject root = PrefabUtility.LoadPrefabContents(path);
        if (edit(root))
            PrefabUtility.SaveAsPrefabAsset(root, path);
        PrefabUtility.UnloadPrefabContents(root);
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path))
            return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }
}
