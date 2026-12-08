using UnityEditor;
using UnityEngine;

// (2026-12-08 사용자) 발비마 진화 스킬 그림을 에디터에서 바꿀 수 있게 프리팹으로
//   폭발 = Resources/Effect/MineRollExplosion (MortarExplosion 복사 + effectType MineRollExplosion + 하위 Image = 그림·프레임 칸)
//   폭탄 = 3.Prefabs/Minion/Parts/RollingBomb (하위 Body = 그림·프레임 칸, 처음 그림 = 발비 지뢰 그림) → MinionEvolutionSetting.mine.bombPrefab
//   이미 있는 프리팹은 건드리지 않음 (연결만 다시)
public static class MineEvolutionPrefabBuilder
{
    const string MORTAR_EXPLOSION = "Assets/Resources/Effect/MortarExplosion.prefab";
    const string EXPLOSION_PATH = "Assets/Resources/Effect/MineRollExplosion.prefab";
    const string BOMB_PATH = "Assets/3.Prefabs/Minion/Parts/RollingBomb.prefab";
    const string MINE_MINION = "Assets/3.Prefabs/Minion/MineMinion.prefab";
    const string SETTING_PATH = "Assets/Resources/MinionEvolutionSetting.asset";

    [MenuItem("Tools/Minion/Create Mine Evolution Bomb · Explosion Prefabs")]
    public static void Build()
    {
        string log = "";
        if (AssetDatabase.LoadAssetAtPath<GameObject>(EXPLOSION_PATH) == null)
        {
            if (!AssetDatabase.CopyAsset(MORTAR_EXPLOSION, EXPLOSION_PATH))
            {
                Debug.LogError($"[MineEvolutionPrefabBuilder] {MORTAR_EXPLOSION} 복사 실패");
                return;
            }
            GameObject root = PrefabUtility.LoadPrefabContents(EXPLOSION_PATH);
            root.name = "MineRollExplosion";
            if (root.TryGetComponent(out Effect effect))
                effect.effectType = EffectType.MineRollExplosion;
            if (effect is ParticleEffect pe)
                pe.duration = Mathf.Max(pe.duration, 1f); // 그림 프레임이 끝날 시간
            var image = new GameObject("Image");
            image.transform.SetParent(root.transform, false);
            var sr = image.AddComponent<SpriteRenderer>();
            sr.sortingLayerName = "OverDefault";
            sr.sortingOrder = 50;
            var player = image.AddComponent<SpriteFramePlayer>();
            player.fps = 16f;
            player.loop = false;
            player.hideOnEnd = true;
            PrefabUtility.SaveAsPrefabAsset(root, EXPLOSION_PATH);
            PrefabUtility.UnloadPrefabContents(root);
            log += "폭발 프리팹 생성 · ";
        }

        GameObject bombAsset = AssetDatabase.LoadAssetAtPath<GameObject>(BOMB_PATH);
        if (bombAsset == null)
        {
            var root = new GameObject("RollingBomb");
            var body = new GameObject("Body");
            body.transform.SetParent(root.transform, false);
            var sr = body.AddComponent<SpriteRenderer>();
            var mineMinion = AssetDatabase.LoadAssetAtPath<GameObject>(MINE_MINION);
            MineMinion mm = mineMinion != null ? mineMinion.GetComponent<MineMinion>() : null;
            SpriteRenderer src = mm != null && mm.minePrefab != null ? mm.minePrefab.GetComponentInChildren<SpriteRenderer>(true) : null;
            if (src != null)
            {
                sr.sprite = src.sprite;
                sr.sortingLayerID = src.sortingLayerID;
                sr.sortingOrder = src.sortingOrder + 1;
            }
            var player = body.AddComponent<SpriteFramePlayer>();
            player.fps = 12f;
            player.loop = true;
            player.hideOnEnd = false;
            bombAsset = PrefabUtility.SaveAsPrefabAsset(root, BOMB_PATH);
            Object.DestroyImmediate(root);
            log += $"폭탄 프리팹 생성(그림 = {(src != null ? src.sprite.name : "없음")}) · ";
        }

        var setting = AssetDatabase.LoadAssetAtPath<MinionEvolutionSetting>(SETTING_PATH);
        if (setting != null && setting.mine != null && setting.mine.bombPrefab != bombAsset)
        {
            setting.mine.bombPrefab = bombAsset;
            EditorUtility.SetDirty(setting);
            log += "MinionEvolutionSetting.mine.bombPrefab 연결 · ";
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"[MineEvolutionPrefabBuilder] {(log.Length > 0 ? log : "이미 다 있음")}");
    }
}
