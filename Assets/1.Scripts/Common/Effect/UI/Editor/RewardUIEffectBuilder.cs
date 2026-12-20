using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// (2026-12-20 사용자) 룬·코어 보상 연출용 UI 이펙트 4개를 Resources/UIEffect에 만듦 (없는 것만 → 만든 뒤엔 프리팹 직접 수정)
//   원본 = CartoonVFX9X/UIEffectCollecion_Megapack. 다른 이펙트로 바꾸려면 프리팹을 지우고 아래 경로를 바꿔 다시 실행
//   반복 파티클(상자·마법진)은 duration으로 끊음
public static class RewardUIEffectBuilder
{
    const string SRC = "Assets/CartoonVFX9X/UIEffectCollecion_Megapack/Prefabs/";
    const string FOLDER = "Assets/Resources/" + UIEffectSystem.RESOURCES_PATH;

    struct Entry
    {
        public UIEffectType type;
        public string source;
        public float duration;
        public Entry(UIEffectType t, string s, float d) { type = t; source = s; duration = d; }
    }

    static readonly Entry[] ENTRIES =
    {
        new Entry(UIEffectType.RewardChestOpen, "OpenBox_FX_1", 1.2f),
        new Entry(UIEffectType.RewardCoreAwaken, "Magic_Circle_FX_1", 1.4f),
        new Entry(UIEffectType.RewardCardAppear, "Appear_FX_1", 0f),
        new Entry(UIEffectType.RewardCardPick, "Open_GiftBox_FX_1", 0f),
    };

    [MenuItem("Tools/Effect/Make Reward UI Effects")]
    public static void Make()
    {
        if (!AssetDatabase.IsValidFolder(FOLDER))
            AssetDatabase.CreateFolder("Assets/Resources", UIEffectSystem.RESOURCES_PATH);
        var made = new List<string>();
        foreach (Entry e in ENTRIES)
        {
            string path = $"{FOLDER}/UI_{e.type}.prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) != null)
                continue;
            GameObject src = AssetDatabase.LoadAssetAtPath<GameObject>(SRC + e.source + ".prefab");
            if (src == null)
            {
                Debug.LogWarning($"[RewardUIEffectBuilder] 원본 없음: {SRC}{e.source}.prefab");
                continue;
            }
            GameObject root = UIEffectBuilder.Build(src);
            root.name = $"UI_{e.type}";
            UIEffect fx = root.GetComponent<UIEffect>();
            fx.effectType = e.type;
            fx.duration = e.duration;
            PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            made.Add(path);
        }
        AssetDatabase.SaveAssets();
        Debug.Log(made.Count > 0 ? $"[RewardUIEffectBuilder] 만듦: {string.Join(", ", made)}" : "[RewardUIEffectBuilder] 이미 다 있음 (바꾸려면 프리팹 직접 수정)");
    }
}
