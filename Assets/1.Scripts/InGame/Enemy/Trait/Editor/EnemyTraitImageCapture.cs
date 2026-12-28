using System.IO;
using UnityEditor;
using UnityEngine;

// (2026-12-28 사용자) 로비 "이번 판 적 특성" 적 그림 만들기: 첫 wave 일반 적 몸 그림을 찍어 PNG 스프라이트로 저장
//   → Assets/Resources/Icons/EnemyTrait/Enemy.png (스테이지별로 다르게 하려면 Enemy_{order}.png를 직접 넣으면 그게 우선)
// 열린 씬 먼 곳(CAPTURE_POS)에 잠깐 만들어 찍고 지움 (씬 변경 없음)
public static class EnemyTraitImageCapture
{
    const string SAVE_DIR = "Assets/Resources/Icons/EnemyTrait";
    const int SIZE = 512;
    static readonly Vector3 CAPTURE_POS = new Vector3(5000f, 5000f, 0f);

    [MenuItem("Tools/Enemy/Capture Enemy Trait Image")]
    public static void Capture()
    {
        GameObject prefab = EnemyBodySkin.GetPrefab(StageData.GetDefenceType(null, 0), 0);
        if (prefab == null)
        {
            Debug.LogWarning("[EnemyTraitImageCapture] 첫 wave 일반 적 그림 없음 (Resources/Enemy/Normal)");
            return;
        }
        string path = $"{SAVE_DIR}/Enemy.png";
        CaptureTo(prefab, path);
    }

    public static void CaptureTo(GameObject prefab, string path)
    {
        GameObject go = Object.Instantiate(prefab, CAPTURE_POS, Quaternion.identity);
        go.hideFlags = HideFlags.HideAndDontSave;
        var camGo = new GameObject("EnemyTraitCaptureCam") { hideFlags = HideFlags.HideAndDontSave };
        RenderTexture rt = null;
        Texture2D tex = null;
        try
        {
            Renderer[] renderers = go.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0)
            {
                Debug.LogWarning($"[EnemyTraitImageCapture] {prefab.name}: 그림(Renderer) 없음");
                return;
            }
            Bounds b = renderers[0].bounds;
            foreach (Renderer r in renderers)
                b.Encapsulate(r.bounds);

            Camera cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = Mathf.Max(b.extents.x, b.extents.y) * 1.1f;
            cam.transform.position = new Vector3(b.center.x, b.center.y, b.center.z - 10f);
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            cam.nearClipPlane = 0.01f;
            cam.farClipPlane = 50f;
            cam.enabled = false;

            rt = new RenderTexture(SIZE, SIZE, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = rt;
            tex = new Texture2D(SIZE, SIZE, TextureFormat.RGBA32, false);
            tex.ReadPixels(new Rect(0, 0, SIZE, SIZE), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            cam.targetTexture = null;

            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllBytes(path, tex.EncodeToPNG());
            AssetDatabase.ImportAsset(path);
            if (AssetImporter.GetAtPath(path) is TextureImporter ti)
            {
                ti.textureType = TextureImporterType.Sprite;
                ti.spriteImportMode = SpriteImportMode.Single;
                ti.alphaIsTransparency = true;
                ti.mipmapEnabled = false;
                ti.SaveAndReimport();
            }
            Debug.Log($"[EnemyTraitImageCapture] 저장: {path} ({prefab.name})");
        }
        finally
        {
            Object.DestroyImmediate(go);
            Object.DestroyImmediate(camGo);
            if (rt != null) Object.DestroyImmediate(rt);
            if (tex != null) Object.DestroyImmediate(tex);
        }
    }
}
