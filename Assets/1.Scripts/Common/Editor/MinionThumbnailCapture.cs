using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

// (2026-12-06 사용자) Capture 씬(4.Scenes/Capture)에서 미니언 썸네일 찍기
//   씬 루트의 SpriteRenderer 오브젝트마다 그것만 켜고 Main Camera 구도 그대로 투명 배경 PNG로 저장
//   저장 = 2.Sprites/Minion/Thum/{Key}.png (Key = 오브젝트 이름 앞쪽 영문·숫자, 예 Berserker_0 → Berserker, "Thunder 복사_0" → Thunder)
//   크기 = 카메라 targetTexture 크기(없으면 SIZE), 카메라 위치·Size로 구도 조정. 다시 찍으면 덮어씀
public static class MinionThumbnailCapture
{
    public const string OUT_FOLDER = "Assets/2.Sprites/Minion/Thum";
    const int SIZE = 256;

    [MenuItem("Tools/Capture/Capture Minion Thumbnails (Capture Scene)")]
    public static string CaptureAll()
    {
        Scene scene = SceneManager.GetActiveScene();
        Camera cam = Camera.main;
        if (cam == null)
            return Log("Main Camera 없음 (Capture 씬을 열고 실행)");

        var targets = new List<SpriteRenderer>();
        foreach (GameObject root in scene.GetRootGameObjects())
            if (root.activeSelf && root.TryGetComponent(out SpriteRenderer sr) && sr.sprite != null) // 켜져 있는 루트만
                targets.Add(sr);
        if (targets.Count == 0)
            return Log("씬 루트에 SpriteRenderer가 없음");

        int w = cam.targetTexture != null ? cam.targetTexture.width : SIZE;
        int h = cam.targetTexture != null ? cam.targetTexture.height : SIZE;
        Directory.CreateDirectory(OUT_FOLDER);

        // 상태 저장
        var wasActive = new Dictionary<SpriteRenderer, bool>();
        foreach (var sr in targets)
            wasActive[sr] = sr.gameObject.activeSelf;
        RenderTexture oldTarget = cam.targetTexture;
        CameraClearFlags oldClear = cam.clearFlags;
        Color oldBg = cam.backgroundColor;

        var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 1 };
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        var saved = new List<string>();
        try
        {
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            cam.targetTexture = rt;
            foreach (var target in targets)
            {
                foreach (var sr in targets)
                    sr.gameObject.SetActive(sr == target);
                cam.Render();
                RenderTexture prev = RenderTexture.active;
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                tex.Apply();
                RenderTexture.active = prev;

                string key = ToKey(target.name);
                string path = $"{OUT_FOLDER}/{key}.png";
                File.WriteAllBytes(path, tex.EncodeToPNG());
                saved.Add(path);
            }
        }
        finally
        {
            cam.targetTexture = oldTarget;
            cam.clearFlags = oldClear;
            cam.backgroundColor = oldBg;
            foreach (var kv in wasActive)
                kv.Key.gameObject.SetActive(kv.Value);
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(tex);
        }

        AssetDatabase.Refresh();
        foreach (string path in saved)
        {
            if (AssetImporter.GetAtPath(path) is TextureImporter ti && ti.textureType != TextureImporterType.Sprite)
            {
                ti.textureType = TextureImporterType.Sprite;
                ti.spriteImportMode = SpriteImportMode.Single;
                ti.alphaIsTransparency = true;
                ti.mipmapEnabled = false;
                ti.SaveAndReimport();
            }
        }
        return Log($"{saved.Count}개 저장 → {OUT_FOLDER} ({w}x{h}) : {string.Join(", ", saved.ConvertAll(Path.GetFileNameWithoutExtension))}");
    }

    // (2026-12-06 사용자) 하나씩 맞춰 찍기: 미니언마다 보이는 그림(투명 아닌 부분)을 찾아 가운데 + 꽉 차게(여백 FIT_PADDING) 찍음
    //   1차 = 그림 전체가 들어오게 찍어 투명 아닌 영역 계산 → 2차 = 그 영역 중심·크기에 카메라를 맞춰 찍음. 카메라 원래 값은 되돌림
    const float FIT_PADDING = 0.08f; // 한쪽 여백 (썸네일 크기 비율)

    [MenuItem("Tools/Capture/Capture Minion Thumbnails (Fit Each)")]
    public static string CaptureFitEach()
    {
        Scene scene = SceneManager.GetActiveScene();
        Camera cam = Camera.main;
        if (cam == null)
            return Log("Main Camera 없음 (Capture 씬을 열고 실행)");
        var targets = new List<SpriteRenderer>();
        foreach (GameObject root in scene.GetRootGameObjects())
            if (root.activeSelf && root.TryGetComponent(out SpriteRenderer sr) && sr.sprite != null) // 켜져 있는 루트만
                targets.Add(sr);
        if (targets.Count == 0)
            return Log("씬 루트에 SpriteRenderer가 없음");

        int w = cam.targetTexture != null ? cam.targetTexture.width : SIZE;
        int h = cam.targetTexture != null ? cam.targetTexture.height : SIZE;
        Directory.CreateDirectory(OUT_FOLDER);

        var wasActive = new Dictionary<SpriteRenderer, bool>();
        foreach (var sr in targets)
            wasActive[sr] = sr.gameObject.activeSelf;
        RenderTexture oldTarget = cam.targetTexture;
        CameraClearFlags oldClear = cam.clearFlags;
        Color oldBg = cam.backgroundColor;
        Vector3 oldPos = cam.transform.position;
        float oldSize = cam.orthographicSize;
        bool oldOrtho = cam.orthographic;

        var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 1 };
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        var saved = new List<string>();
        try
        {
            cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            cam.targetTexture = rt;
            float aspect = (float)w / h;
            foreach (var target in targets)
            {
                foreach (var sr in targets)
                    sr.gameObject.SetActive(sr == target);
                Bounds b = target.bounds;

                // 1차: 그림 전체
                float size1 = Mathf.Max(b.size.y, b.size.x / aspect) * 0.5f * 1.05f;
                Vector3 c1 = new Vector3(b.center.x, b.center.y, oldPos.z);
                Grab(cam, rt, tex, c1, size1, w, h);
                if (!AlphaRect(tex, out RectInt px))
                    continue;
                // 픽셀 영역 → 월드
                float unit = size1 * 2f / h; // 1픽셀 = 월드
                Vector2 bottomLeft = new Vector2(c1.x - size1 * aspect, c1.y - size1);
                Vector2 min = bottomLeft + new Vector2(px.xMin * unit, px.yMin * unit);
                Vector2 max = bottomLeft + new Vector2(px.xMax * unit, px.yMax * unit);
                Vector2 center = (min + max) * 0.5f;
                Vector2 sizeW = max - min;

                // 2차: 보이는 그림에 맞춰 가운데 + 꽉 차게
                float size2 = Mathf.Max(sizeW.y, sizeW.x / aspect) * 0.5f / (1f - FIT_PADDING * 2f);
                Grab(cam, rt, tex, new Vector3(center.x, center.y, oldPos.z), size2, w, h);

                string path = GetOutPath(target);
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllBytes(path, tex.EncodeToPNG());
                saved.Add(path);
            }
        }
        finally
        {
            cam.targetTexture = oldTarget;
            cam.clearFlags = oldClear;
            cam.backgroundColor = oldBg;
            cam.transform.position = oldPos;
            cam.orthographicSize = oldSize;
            cam.orthographic = oldOrtho;
            foreach (var kv in wasActive)
                kv.Key.gameObject.SetActive(kv.Value);
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(tex);
        }
        ImportAsSprites(saved);
        return Log($"하나씩 맞춰 {saved.Count}개 저장 ({w}x{h}) : {string.Join(", ", saved.ConvertAll(p => p.Substring(OUT_FOLDER.Length + 1)))}");
    }

    static void Grab(Camera cam, RenderTexture rt, Texture2D tex, Vector3 pos, float orthoSize, int w, int h)
    {
        cam.transform.position = pos;
        cam.orthographicSize = orthoSize;
        cam.Render();
        RenderTexture prev = RenderTexture.active;
        RenderTexture.active = rt;
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        tex.Apply();
        RenderTexture.active = prev;
    }

    // 투명이 아닌 픽셀 영역 (아래가 y 0). 그림 밖의 흐린 점·외톨이 점은 무시 (알파 ALPHA_MIN 이하 무시 + 줄마다 진한 픽셀이 LINE_MIN개 이상인 줄만)
    const byte ALPHA_MIN = 60;
    const int LINE_MIN = 3;
    static bool AlphaRect(Texture2D tex, out RectInt rect)
    {
        Color32[] px = tex.GetPixels32();
        int w = tex.width, h = tex.height;
        var cols = new int[w];
        var rows = new int[h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                if (px[y * w + x].a > ALPHA_MIN)
                {
                    cols[x]++;
                    rows[y]++;
                }
        int xMin = 0, xMax = w - 1, yMin = 0, yMax = h - 1;
        while (xMin < w && cols[xMin] < LINE_MIN) xMin++;
        while (xMax >= 0 && cols[xMax] < LINE_MIN) xMax--;
        while (yMin < h && rows[yMin] < LINE_MIN) yMin++;
        while (yMax >= 0 && rows[yMax] < LINE_MIN) yMax--;
        bool ok = xMin <= xMax && yMin <= yMax;
        rect = ok ? new RectInt(xMin, yMin, xMax - xMin + 1, yMax - yMin + 1) : default;
        return ok;
    }

    static void ImportAsSprites(List<string> paths)
    {
        AssetDatabase.Refresh();
        foreach (string path in paths)
            if (AssetImporter.GetAtPath(path) is TextureImporter ti && ti.textureType != TextureImporterType.Sprite)
            {
                ti.textureType = TextureImporterType.Sprite;
                ti.spriteImportMode = SpriteImportMode.Single;
                ti.alphaIsTransparency = true;
                ti.mipmapEnabled = false;
                ti.SaveAndReimport();
            }
    }

    // (2026-12-06) key = 그림 파일 이름 (오브젝트 이름이 달라도 됨, 예 Hail_0 오브젝트에 Evolution/Ice 그림 → Ice)
    //   진화 그림(2.Sprites/Minion/Evolution) = Thum/Evolution/{Key}.png, 그 밖 = Thum/{Key}.png. 그림 파일이 없으면 오브젝트 이름
    public static string GetOutPath(SpriteRenderer sr)
    {
        string spritePath = AssetDatabase.GetAssetPath(sr.sprite);
        string key = string.IsNullOrEmpty(spritePath) ? ToKey(sr.name) : Path.GetFileNameWithoutExtension(spritePath);
        bool evolved = spritePath.Replace('\\', '/').Contains("/Minion/Evolution/");
        return evolved ? $"{OUT_FOLDER}/Evolution/{key}.png" : $"{OUT_FOLDER}/{key}.png";
    }

    // (2026-12-06 사용자) Thum 그림을 게임 그림으로 쓰기 전에 한 번: 이전 그림(Minion/Base · Minion/Evolution)과 게임 속 보이는 크기·발 위치가 같게
    //   Thum 그림마다 Pixels Per Unit = 보이는 높이가 이전과 같게, 피벗 = 보이는 그림의 발·가운데가 이전과 같은 자리에 오게 (meta에 저장)
    //   이전 그림이 없는 Thum은 건너뜀. 이전 그림을 지운 뒤엔 다시 못 돌림 (설정은 이미 meta에 남음)
    const string OLD_BASE = "Assets/2.Sprites/Minion/Base";
    const string OLD_EVOLVED = "Assets/2.Sprites/Minion/Evolution";

    [MenuItem("Tools/Capture/Match Thum Sprites To Old In-Game Size")]
    public static string MatchThumToOld()
    {
        var log = new List<string>();
        foreach (bool evolved in new[] { false, true })
        {
            string thumFolder = evolved ? $"{OUT_FOLDER}/Evolution" : OUT_FOLDER;
            string oldFolder = evolved ? OLD_EVOLVED : OLD_BASE;
            if (!AssetDatabase.IsValidFolder(thumFolder))
                continue;
            foreach (string guid in AssetDatabase.FindAssets("t:Sprite", new[] { thumFolder }))
            {
                string thumPath = AssetDatabase.GUIDToAssetPath(guid);
                if (Path.GetDirectoryName(thumPath).Replace('\\', '/') != thumFolder)
                    continue;
                string key = Path.GetFileNameWithoutExtension(thumPath);
                Sprite old = LoadMainSprite($"{oldFolder}/{key}.png");
                Sprite thum = LoadMainSprite(thumPath);
                if (old == null || thum == null)
                    continue;
                RectInt ob = SpriteAlphaRect(old);
                RectInt tb = SpriteAlphaRect(thum);
                if (ob.height <= 0 || tb.height <= 0)
                    continue;
                float oldPpu = old.pixelsPerUnit;
                float visH = ob.height / oldPpu;
                float feet = (ob.y - old.pivot.y) / oldPpu;              // 보이는 그림 아래 끝 - 피벗 (월드)
                float cx = (ob.x + ob.width * 0.5f - old.pivot.x) / oldPpu; // 보이는 그림 가운데 - 피벗 (월드)
                float ppu = tb.height / visH;
                float pivX = tb.x + tb.width * 0.5f - cx * ppu;
                float pivY = tb.y - feet * ppu;
                var ti = (TextureImporter)AssetImporter.GetAtPath(thumPath);
                var settings = new TextureImporterSettings();
                ti.ReadTextureSettings(settings);
                settings.spriteAlignment = (int)SpriteAlignment.Custom;
                ti.SetTextureSettings(settings);
                ti.spritePixelsPerUnit = Mathf.Round(ppu * 10f) / 10f;
                ti.spritePivot = new Vector2(pivX / thum.rect.width, pivY / thum.rect.height);
                ti.SaveAndReimport();
                log.Add($"{(evolved ? "Evolution/" : "")}{key} ppu {ti.spritePixelsPerUnit} pivot ({ti.spritePivot.x:F2},{ti.spritePivot.y:F2})");
            }
        }
        return Log($"이전 그림과 크기·발 위치 맞춤 {log.Count}개 : {string.Join(" · ", log)}");
    }

    static Sprite LoadMainSprite(string path)
    {
        Sprite best = null;
        foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(path))
            if (o is Sprite sp && (best == null || sp.rect.width * sp.rect.height > best.rect.width * best.rect.height))
                best = sp;
        return best;
    }

    // 스프라이트 rect 안에서 보이는 영역 (rect 기준 픽셀, 아래가 y 0). 텍스처가 읽기 불가여도 되게 RenderTexture로 복사해 읽음
    static RectInt SpriteAlphaRect(Sprite sp)
    {
        Texture2D t = sp.texture;
        var rt = RenderTexture.GetTemporary(t.width, t.height, 0, RenderTextureFormat.ARGB32);
        Graphics.Blit(t, rt);
        RenderTexture prev = RenderTexture.active;
        RenderTexture.active = rt;
        var tex = new Texture2D(t.width, t.height, TextureFormat.RGBA32, false);
        tex.ReadPixels(new Rect(0, 0, t.width, t.height), 0, 0);
        tex.Apply();
        RenderTexture.active = prev;
        RenderTexture.ReleaseTemporary(rt);
        Color32[] px = tex.GetPixels32();
        Rect r = sp.rect;
        int x0 = (int)r.x, y0 = (int)r.y, x1 = (int)r.xMax, y1 = (int)r.yMax;
        int xMin = int.MaxValue, yMin = int.MaxValue, xMax = -1, yMax = -1;
        for (int y = y0; y < y1; y++)
            for (int x = x0; x < x1; x++)
                if (px[y * t.width + x].a > ALPHA_MIN)
                {
                    if (x < xMin) xMin = x;
                    if (x > xMax) xMax = x;
                    if (y < yMin) yMin = y;
                    if (y > yMax) yMax = y;
                }
        Object.DestroyImmediate(tex);
        return xMax < 0 ? default : new RectInt(xMin - x0, yMin - y0, xMax - xMin + 1, yMax - yMin + 1);
    }

    public static string ToKey(string objectName)
    {
        // 앞쪽 영문·숫자만 (예 "Thunder 복사_0" → Thunder, 맥 한글 자모 분리 이름도 안전)
        Match m = Regex.Match(objectName, @"^[A-Za-z][A-Za-z0-9]*");
        return m.Success ? m.Value : objectName.Trim();
    }

    static string Log(string msg)
    {
        Debug.Log($"[MinionThumbnailCapture] {msg}");
        return msg;
    }
}
