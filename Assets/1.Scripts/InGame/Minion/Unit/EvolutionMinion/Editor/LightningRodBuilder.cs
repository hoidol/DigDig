using UnityEditor;
using UnityEngine;

// (2026-12-02) 전도니 피뢰침 프리팹 만들기: 쏘나 깃발(MortarFlag) 프리팹을 복사해 모양을 잡고
//   Body(그림, 지금은 깃발 그림 임시) · Point(번개 선이 닿는 자리) · Range(드래그 중 보이는 공격 범위) → MinionEvolutionSetting.lightning.rodPrefab에 연결
// 이미 있으면 새로 만들지 않고 연결만 (그림·Point 위치는 프리팹에서 직접 수정)
public static class LightningRodBuilder
{
    const string PREFAB_PATH = "Assets/3.Prefabs/Minion/Evolution/LightningRod.prefab";
    const string FLAG_PATH = "Assets/3.Prefabs/Minion/A/MortarFlag.prefab";
    const string SETTING_PATH = "Assets/Resources/" + MinionEvolutionSetting.RESOURCE_PATH + ".asset";

    [MenuItem("Tools/Minion/Create LightningRod Prefab")]
    public static void Create()
    {
        LightningRod rod = AssetDatabase.LoadAssetAtPath<LightningRod>(PREFAB_PATH);
        if (rod == null)
            rod = Build();
        if (rod == null)
            return;
        var setting = AssetDatabase.LoadAssetAtPath<MinionEvolutionSetting>(SETTING_PATH);
        if (setting == null)
        {
            Debug.LogWarning("[LightningRodBuilder] Resources/MinionEvolutionSetting 없음");
            return;
        }
        if (setting.lightning.rodPrefab != rod)
        {
            setting.lightning.rodPrefab = rod;
            EditorUtility.SetDirty(setting);
            AssetDatabase.SaveAssets();
        }
        Selection.activeObject = rod.gameObject;
        Debug.Log($"[LightningRodBuilder] {PREFAB_PATH} → MinionEvolutionSetting.lightning.rodPrefab 연결");
    }

    static LightningRod Build()
    {
        GameObject flagPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(FLAG_PATH);
        if (flagPrefab == null)
        {
            Debug.LogError($"[LightningRodBuilder] {FLAG_PATH} 없음");
            return null;
        }
        GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(flagPrefab);
        PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        go.name = "LightningRod";
        MortarFlag flag = go.GetComponent<MortarFlag>();
        float grab = flag != null ? flag.grabRadius : 0.5f;
        Transform range = flag != null ? flag.rangeTr : null;
        if (flag != null)
            Object.DestroyImmediate(flag);

        Transform body = go.transform.Find("Flag");
        if (body != null)
            body.name = "Body";
        if (range != null)
            range.name = "Range";

        var point = new GameObject("Point").transform;
        point.SetParent(go.transform, false);
        point.localPosition = new Vector3(0f, 0.6f, 0f);

        LightningRod rod = go.AddComponent<LightningRod>();
        rod.grabRadius = grab;
        rod.point = point;
        rod.rangeTr = range;

        GameObject saved = PrefabUtility.SaveAsPrefabAsset(go, PREFAB_PATH);
        Object.DestroyImmediate(go);
        return saved != null ? saved.GetComponent<LightningRod>() : null;
    }
}
