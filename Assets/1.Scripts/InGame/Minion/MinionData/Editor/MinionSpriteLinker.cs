using System.Linq;
using UnityEditor;
using UnityEngine;

// (2026-12-06) 미니언 그림 자동 연결: 2.Sprites/Minion/Thum · Thum/Evolution 에 그림을 넣거나 바꾸면
//   게임에서 쓰는 미니언 데이터(AddressableResources/MinionData/Data)의 thum · 진화 그림 · 갈래별 진화 그림을 파일 이름(key)으로 다시 연결
//   파일 이름 규칙: Base/{Key} = 기본 그림, Evolution/{Key} = 진화 그림, Evolution/{Key}_{갈래 key} = 그 갈래 진화 그림
public class MinionSpriteLinker : AssetPostprocessor
{
    const string DATA_FOLDER = "Assets/AddressableResources/MinionData/Data";
    static bool queued;

    static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
    {
        bool hit = imported.Concat(deleted).Concat(moved).Concat(movedFrom).Any(p =>
            p.StartsWith(MinionData.BASE_SPRITE_FOLDER + "/") || p.StartsWith(MinionData.EVOLVED_SPRITE_FOLDER + "/"));
        if (!hit || queued)
            return;
        queued = true;
        EditorApplication.delayCall += () => { queued = false; LinkAll(); };
    }

    [MenuItem("Tools/Minion/Link Minion Sprites (Base · Evolution)")]
    public static void LinkAll()
    {
        int count = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:MinionData", new[] { DATA_FOLDER }))
        {
            var data = AssetDatabase.LoadAssetAtPath<MinionData>(AssetDatabase.GUIDToAssetPath(guid));
            if (data == null || string.IsNullOrEmpty(data.key))
                continue;
            if (data.LinkSprites())
            {
                count++;
                string branches = string.Join(", ", data.evolvedBranchSprites.Select(b => b.branchKey));
                Debug.Log($"[MinionSpriteLinker] {data.key} 그림 연결: 기본 {(data.thum != null ? data.thum.name : "없음")} / 진화 {(data.evolvedSprite != null ? data.evolvedSprite.name : "없음")}"
                    + (branches.Length > 0 ? $" / 갈래 {branches}" : ""));
            }
        }
        if (count > 0)
            AssetDatabase.SaveAssets();
    }
}
