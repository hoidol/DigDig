using System.IO;
using UnityEditor;
using UnityEngine;

// (2026-12-10 사용자) 용사 스킬 16개 = 스킬마다 수치 프리팹 하나 → 3.Prefabs/Hero/Skill/{용사 key}/{번호}_{스킬}.prefab
// - 메뉴 Tools/Hero/Create Hero Skill Prefabs: 없는 프리팹만 만들고(같은 이름 값이 용사 프리팹에 남아 있으면 복사) 용사 프리팹(…Hero.{ref})에 연결
//   이미 있는 프리팹은 덮어쓰지 않음 (인스펙터에서 고친 값 유지), 연결만 다시
// - 스킬 이펙트 프리팹(비검·불길·망령)도 그 용사 폴더로 옮김 (guid 유지 = 연결 그대로)
public static class HeroSkillPrefabBuilder
{
    public const string ROOT = "Assets/3.Prefabs/Hero/Skill";
    const string HERO_DIR = "Assets/3.Prefabs/SlimeAbility/Hero";

    // 용사 프리팹 이름, 용사 key, 스킬 컴포넌트, 용사 쪽 참조 필드, 파일 이름
    static readonly (string hero, string key, System.Type type, string field, string file)[] SKILLS =
    {
        ("HeroKnight", "Knight", typeof(KnightGreatswordSkill), "greatswordSkill", "1_Greatsword"),
        ("HeroKnight", "Knight", typeof(KnightSpinSkill), "spinSkill", "2_SpinBlade"),
        ("HeroRanger", "Ranger", typeof(RangerArrowRainSkill), "arrowRainSkill", "1_ArrowRain"),
        ("HeroRanger", "Ranger", typeof(RangerHawkEyeSkill), "hawkEyeSkill", "2_HawkEye"),
        ("HeroNecromancer", "Necromancer", typeof(NecromancerGhostSkill), "ghostSkill", "1_Ghost"),
        ("HeroNecromancer", "Necromancer", typeof(NecromancerCurseSkill), "curseSkill", "2_Curse"),
        ("HeroGunslinger", "Gunslinger", typeof(GunslingerRapidSkill), "rapidSkill", "1_RapidFire"),
        ("HeroGunslinger", "Gunslinger", typeof(GunslingerBarrageSkill), "barrageSkill", "2_Barrage"),
        ("HeroFireMage", "FireMage", typeof(FireMageTrailSkill), "fireTrailSkill", "1_FireTrail"),
        ("HeroFireMage", "FireMage", typeof(FireMageExplodeSkill), "explodeSkill", "2_FireExplosion"),
        ("HeroDragonSlayer", "DragonSlayer", typeof(DragonSlayerFlyingSwordSkill), "flyingSwordSkill", "1_FlyingSword"),
        ("HeroDragonSlayer", "DragonSlayer", typeof(DragonSlayerSlashSkill), "slashSkill", "2_DragonSlash"),
        ("HeroSwordmaster", "Swordmaster", typeof(SwordmasterDashSkill), "dashSkill", "1_SwordDash"),
        ("HeroSwordmaster", "Swordmaster", typeof(SwordmasterStanceSkill), "stanceSkill", "2_SwordStance"),
        ("HeroOrcGuardian", "OrcGuardian", typeof(OrcGuardianWallSkill), "wallSkill", "1_ShieldWall"),
        ("HeroOrcGuardian", "OrcGuardian", typeof(OrcGuardianChargeSkill), "chargeSkill", "2_ShieldCharge"),
    };

    // 옮길 스킬 이펙트 프리팹 (예전 경로 → 새 경로)
    static readonly (string from, string to)[] MOVES =
    {
        ("Assets/3.Prefabs/Effect/HeroSkill/DragonSlayer_FlyingSword.prefab", ROOT + "/DragonSlayer/1_FlyingSword_Fx.prefab"),
        ("Assets/3.Prefabs/Effect/HeroSkill/FireMage_FireTrail.prefab", ROOT + "/FireMage/1_FireTrail_Fx.prefab"),
        ("Assets/3.Prefabs/Effect/HeroSkill/FireMage_FireTrail_Preview.prefab", ROOT + "/FireMage/1_FireTrail_Fx_Preview.prefab"),
        ("Assets/3.Prefabs/SlimeAbility/Hero/HeroGhost.prefab", ROOT + "/Necromancer/1_Ghost_Fx.prefab"),
    };

    public static string SkillPath(string key, string file) => $"{ROOT}/{key}/{file}.prefab";

    [MenuItem("Tools/Hero/Create Hero Skill Prefabs")]
    public static void Create()
    {
        int made = 0;
        foreach (var s in SKILLS)
        {
            EnsureFolder($"{ROOT}/{s.key}");
            string path = SkillPath(s.key, s.file);
            var heroPath = $"{HERO_DIR}/{s.hero}.prefab";
            var heroAsset = AssetDatabase.LoadAssetAtPath<GameObject>(heroPath);
            if (heroAsset == null)
            {
                Debug.LogWarning($"[HeroSkillPrefabBuilder] 용사 프리팹 없음: {heroPath}");
                continue;
            }
            var skillAsset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (skillAsset == null)
            {
                var go = new GameObject(s.file);
                try
                {
                    var comp = (Component)go.AddComponent(s.type);
                    CopyFromHero(heroAsset.GetComponent<HeroSlimeAbility>(), comp);
                    PrefabUtility.SaveAsPrefabAsset(go, path);
                    made++;
                }
                finally { Object.DestroyImmediate(go); }
                skillAsset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            }
            // 용사 프리팹에 연결
            GameObject root = PrefabUtility.LoadPrefabContents(heroPath);
            try
            {
                var hero = root.GetComponent<HeroSlimeAbility>();
                var so = new SerializedObject(hero);
                var prop = so.FindProperty(s.field);
                if (prop == null)
                    Debug.LogWarning($"[HeroSkillPrefabBuilder] {s.hero}에 {s.field} 칸이 없음");
                else
                {
                    prop.objectReferenceValue = skillAsset.GetComponent(s.type);
                    so.ApplyModifiedPropertiesWithoutUndo();
                    PrefabUtility.SaveAsPrefabAsset(root, heroPath);
                }
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
        foreach (var m in MOVES)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(m.from) == null)
                continue;
            EnsureFolder(Path.GetDirectoryName(m.to).Replace('\\', '/'));
            string err = AssetDatabase.MoveAsset(m.from, m.to);
            if (!string.IsNullOrEmpty(err))
                Debug.LogWarning($"[HeroSkillPrefabBuilder] 옮기기 실패 {m.from} → {m.to}: {err}");
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"[HeroSkillPrefabBuilder] 스킬 프리팹 {made}개 새로 만듦 (전체 {SKILLS.Length}) → {ROOT}, 용사 프리팹 연결");
    }

    // 용사 컴포넌트에 같은 이름의 값이 남아 있으면 복사 (스킬 프리팹으로 옮기기 전 값을 이어받음)
    static void CopyFromHero(HeroSlimeAbility hero, Component skill)
    {
        if (hero == null)
            return;
        var from = new SerializedObject(hero);
        var to = new SerializedObject(skill);
        SerializedProperty it = to.GetIterator();
        bool enter = true;
        while (it.NextVisible(enter))
        {
            enter = false;
            if (it.name == "m_Script")
                continue;
            SerializedProperty src = from.FindProperty(it.name);
            if (src != null && src.propertyType == it.propertyType)
                to.CopyFromSerializedProperty(src);
        }
        to.ApplyModifiedPropertiesWithoutUndo();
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
