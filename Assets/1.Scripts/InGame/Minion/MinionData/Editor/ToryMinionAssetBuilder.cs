using UnityEditor;
using UnityEngine;

// (2026-12-02) 잎새(Vine) 미니언 에셋 만들기: 메뉴 Tools/Minion/Create Tory Minion Assets
// ① 그림 2.Sprites/Minion/Base/Tory.png 를 미니언 그림 설정(Ice와 같게, Single)으로
// ② 씨앗탄 프리팹 AddressableResources/BulletObject/Minion/Tory.prefab = Ice 탄 복사 + key Vine + 초록
// ③ 미니언 프리팹 3.Prefabs/Minion/ToryMinion.prefab = IceMinion 복사 → IceMinion 컴포넌트를 VineMinion으로 교체, 몸 그림 Vine
// ④ 데이터 에셋 AddressableResources/MinionData/Data/Tory.asset (ToryMinionData) → LoadData (MinionData.csv Vine 행)
// 이미 있는 것은 건너뜀 (다시 만들려면 지우고 실행)
public static class ToryMinionAssetBuilder
{
    const string SPRITE_PATH = "Assets/2.Sprites/Minion/Base/Tory.png";
    const string ICE_SPRITE_PATH = "Assets/2.Sprites/Minion/Base/Ice.png";
    const string ICE_BULLET_PATH = "Assets/AddressableResources/BulletObject/Minion/Ice.prefab";
    const string BULLET_PATH = "Assets/AddressableResources/BulletObject/Minion/Tory.prefab";
    const string ICE_MINION_PATH = "Assets/3.Prefabs/Minion/IceMinion.prefab";
    const string MINION_PATH = "Assets/3.Prefabs/Minion/ToryMinion.prefab";
    const string ICE_DATA_PATH = "Assets/AddressableResources/MinionData/Data/Ice.asset";
    const string DATA_PATH = "Assets/AddressableResources/MinionData/Data/Tory.asset";
    static readonly Color SEED_COLOR = new Color(0.45f, 0.85f, 0.3f, 1f);

    [MenuItem("Tools/Minion/Create Tory Minion Assets")]
    public static void Build()
    {
        Sprite sprite = SetupSprite();
        BuildBullet();
        BuildMinionPrefab(sprite);
        BuildData();
        AssetDatabase.SaveAssets();
        Debug.Log("[ToryMinionAssetBuilder] 완료");
    }

    static Sprite SetupSprite()
    {
        var dst = AssetImporter.GetAtPath(SPRITE_PATH) as TextureImporter;
        var src = AssetImporter.GetAtPath(ICE_SPRITE_PATH) as TextureImporter;
        if (dst == null)
        {
            Debug.LogWarning($"[ToryMinionAssetBuilder] 그림 없음: {SPRITE_PATH}");
            return null;
        }
        if (dst.textureType != TextureImporterType.Sprite || dst.spriteImportMode != SpriteImportMode.Single)
        {
            if (src != null)
            {
                var settings = new TextureImporterSettings();
                src.ReadTextureSettings(settings);
                dst.SetTextureSettings(settings);
            }
            dst.textureType = TextureImporterType.Sprite;
            dst.spriteImportMode = SpriteImportMode.Single;
            dst.alphaIsTransparency = true;
            dst.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(SPRITE_PATH);
    }

    static void BuildBullet()
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(BULLET_PATH) != null)
            return;
        if (!AssetDatabase.CopyAsset(ICE_BULLET_PATH, BULLET_PATH))
        {
            Debug.LogError("[ToryMinionAssetBuilder] 탄 복사 실패");
            return;
        }
        GameObject root = PrefabUtility.LoadPrefabContents(BULLET_PATH);
        root.name = "Tory";
        foreach (AllyBulletObject b in root.GetComponentsInChildren<AllyBulletObject>(true))
        {
            var so = new SerializedObject(b);
            SerializedProperty key = so.FindProperty("key");
            if (key != null)
            {
                key.stringValue = "Tory";
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }
        foreach (SpriteRenderer sr in root.GetComponentsInChildren<SpriteRenderer>(true))
            sr.color = SEED_COLOR;
        PrefabUtility.SaveAsPrefabAsset(root, BULLET_PATH);
        PrefabUtility.UnloadPrefabContents(root);
    }

    static void BuildMinionPrefab(Sprite sprite)
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(MINION_PATH) != null)
            return;
        if (!AssetDatabase.CopyAsset(ICE_MINION_PATH, MINION_PATH))
        {
            Debug.LogError("[ToryMinionAssetBuilder] 미니언 프리팹 복사 실패");
            return;
        }
        GameObject root = PrefabUtility.LoadPrefabContents(MINION_PATH);
        root.name = "ToryMinion";
        IceMinion old = root.GetComponent<IceMinion>();
        ToryMinion vine = root.AddComponent<ToryMinion>();
        if (old != null)
        {
            // Minion 공용 필드(rangeTr·statePoint 등 참조 포함)를 그대로 옮김 (EditorJsonUtility는 프리팹 안 참조를 놓침)
            var src = new SerializedObject(old);
            var dst = new SerializedObject(vine);
            SerializedProperty it = src.GetIterator();
            if (it.NextVisible(true))
                do
                {
                    if (it.name == "m_Script")
                        continue;
                    if (dst.FindProperty(it.propertyPath) != null)
                        dst.CopyFromSerializedProperty(it);
                } while (it.NextVisible(false));
            dst.ApplyModifiedPropertiesWithoutUndo();
            // 다른 컴포넌트가 옛 IceMinion을 가리키면 VineMinion으로
            foreach (Component c in root.GetComponentsInChildren<Component>(true))
            {
                if (c == null || c == old || c == vine)
                    continue;
                var so = new SerializedObject(c);
                SerializedProperty p = so.GetIterator();
                bool changed = false;
                while (p.Next(true))
                    if (p.propertyType == SerializedPropertyType.ObjectReference && p.objectReferenceValue == old)
                    {
                        p.objectReferenceValue = vine;
                        changed = true;
                    }
                if (changed)
                    so.ApplyModifiedPropertiesWithoutUndo();
            }
            Object.DestroyImmediate(old, true);
        }
        vine.key = "Tory";
        if (sprite != null)
            foreach (SpriteRenderer sr in root.GetComponentsInChildren<SpriteRenderer>(true))
                if (sr.name == "Body")
                    sr.sprite = sprite;
        PrefabUtility.SaveAsPrefabAsset(root, MINION_PATH);
        PrefabUtility.UnloadPrefabContents(root);
    }

    static void BuildData()
    {
        var data = AssetDatabase.LoadAssetAtPath<ToryMinionData>(DATA_PATH);
        if (data == null)
        {
            data = ScriptableObject.CreateInstance<ToryMinionData>();
            data.key = "Tory";
            var ice = AssetDatabase.LoadAssetAtPath<MinionData>(ICE_DATA_PATH);
            if (ice != null)
                data.attackSfx = ice.attackSfx;
            AssetDatabase.CreateAsset(data, DATA_PATH);
        }
        // (2026-12-07) growth 0이면 합성 결과가 장착 미니언 중 랜덤 + 레벨 그대로가 됨 → 다른 미니언처럼 1
        data.growth = 1;
        EditorUtility.SetDirty(data);
        data.LoadData();
        EditorUtility.SetDirty(data);
    }
}
