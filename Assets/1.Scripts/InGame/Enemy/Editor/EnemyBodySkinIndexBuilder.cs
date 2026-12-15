using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

// (2026-12-15) 적 그림 경로 목록(Resources/Enemy/EnemyBodySkinIndex.asset)을 만듦 — 게임 중 폴더 전체 LoadAll 대신 그림 1개만 읽기 위함 (EnemyBodySkin)
// 자동: Resources/Enemy 아래 프리팹을 추가·삭제·이동할 때, 빌드 전. 수동: Tools/Enemy/Rebuild Enemy Body Skin Index
// 폴더 = Enemy/Normal/{방어 타입}, Enemy/Elite/{방어 타입}, Enemy/Boss (하위 폴더 포함 = 예전 LoadAll과 같은 범위)
public class EnemyBodySkinIndexBuilder : AssetPostprocessor, IPreprocessBuildWithReport
{
    const string RESOURCES = "Assets/Resources/";
    const string ENEMY_ROOT = RESOURCES + "Enemy/";
    const string ASSET_PATH = RESOURCES + EnemyBodySkin.INDEX_PATH + ".asset";

    public int callbackOrder => 0;
    public void OnPreprocessBuild(BuildReport report) => Rebuild(false);

    static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
    {
        if (!TouchesSkin(imported) && !TouchesSkin(deleted) && !TouchesSkin(moved) && !TouchesSkin(movedFrom))
            return;
        // 임포트 도중에 에셋을 저장하지 않게 다음 틱에
        EditorApplication.delayCall -= RebuildQuiet;
        EditorApplication.delayCall += RebuildQuiet;
    }

    static bool TouchesSkin(string[] paths)
    {
        foreach (string p in paths)
            if (p.StartsWith(ENEMY_ROOT, StringComparison.Ordinal) && p.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
                return true;
        return false;
    }

    static void RebuildQuiet() => Rebuild(false);

    [MenuItem("Tools/Enemy/Rebuild Enemy Body Skin Index")]
    static void RebuildMenu() => Rebuild(true);

    // 폴더를 다시 읽어 목록을 만듦. 바뀐 게 있을 때만 저장
    public static EnemyBodySkinIndex Rebuild(bool log)
    {
        var folders = new List<EnemyBodySkinIndex.Folder>();
        foreach (DefenceType type in Enum.GetValues(typeof(DefenceType)))
        {
            folders.Add(BuildFolder(EnemyBodySkin.RESOURCE_DIR + type));
            folders.Add(BuildFolder(EnemyBodySkin.ELITE_RESOURCE_DIR + type));
        }
        folders.Add(BuildFolder(EnemyBodySkin.BOSS_RESOURCE_DIR));

        var asset = AssetDatabase.LoadAssetAtPath<EnemyBodySkinIndex>(ASSET_PATH);
        bool created = asset == null;
        if (created)
        {
            asset = ScriptableObject.CreateInstance<EnemyBodySkinIndex>();
            AssetDatabase.CreateAsset(asset, ASSET_PATH);
        }
        bool changed = created || !Same(asset.folders, folders);
        if (changed)
        {
            asset.folders = folders;
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssetIfDirty(asset);
        }
        if (log || changed)
        {
            int count = 0;
            foreach (var f in folders)
                count += f.paths.Count;
            Debug.Log($"[EnemyBodySkinIndex] {(changed ? "갱신" : "변경 없음")}: 폴더 {folders.Count}개, 그림 {count}개 → {ASSET_PATH}");
        }
        return asset;
    }

    // dir = Resources 기준 (예: Enemy/Normal/Armored). 폴더가 없으면 빈 목록 (게임 중 LoadAll로 대신하지 않고 그림 없음)
    static EnemyBodySkinIndex.Folder BuildFolder(string dir)
    {
        var folder = new EnemyBodySkinIndex.Folder { dir = dir };
        string assetDir = RESOURCES + dir;
        if (!AssetDatabase.IsValidFolder(assetDir))
            return folder;
        var entries = new List<(int start, string path)>();
        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { assetDir }))
        {
            string assetPath = AssetDatabase.GUIDToAssetPath(guid);
            string name = System.IO.Path.GetFileNameWithoutExtension(assetPath);
            if (!EnemyBodySkin.TryParseStartWave(name, out int start))
            {
                Debug.LogWarning($"[EnemyBodySkinIndex] 이름이 '번호_이름'이 아님 → 건너뜀: {assetPath}");
                continue;
            }
            string resPath = assetPath.Substring(RESOURCES.Length);
            resPath = resPath.Substring(0, resPath.Length - ".prefab".Length);
            entries.Add((start, resPath));
        }
        entries.Sort((a, b) => a.start != b.start ? a.start.CompareTo(b.start) : string.CompareOrdinal(a.path, b.path));
        foreach (var e in entries)
            folder.paths.Add(e.path);
        return folder;
    }

    static bool Same(List<EnemyBodySkinIndex.Folder> a, List<EnemyBodySkinIndex.Folder> b)
    {
        if (a == null || a.Count != b.Count)
            return false;
        for (int i = 0; i < a.Count; i++)
        {
            if (a[i] == null || a[i].dir != b[i].dir || a[i].paths.Count != b[i].paths.Count)
                return false;
            for (int j = 0; j < a[i].paths.Count; j++)
                if (a[i].paths[j] != b[i].paths[j])
                    return false;
        }
        return true;
    }
}
