using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// (2026-12-12 사용자) 미니언·슬라임 범위 표시(Range) 모양 후보 — UI Picker로 비교 (월드 그림 후보, 캔버스 없음)
//   Range 루트 크기 = 반지름 (Minion/Slime/MinionDragHandle 코드가 localScale로 맞춤), 그림 반지름 = 1.28 × 크기 (예전 RangeIndicator_256과 같음)
//   1_Current  : 지금 그림 (RangeIndicator_256)
//   (2026-12-12 사용자 "점선 동그라미 말고") 점 후보 = 둘레가 아니라 범위 안을 점으로 채움, 테두리 선 없음
//   2_DotGrid  : 점만 — 바둑판 점 채움 (고르게)
//   3_DotHex   : 점만 — 벌집(엇갈린) 점 채움, 촘촘
//   4_DotEdge  : 점만 — 동심원 점, 가운데 흐리고 가장자리로 갈수록 진하고 큰 점 (원 가장자리가 깔끔)
//   5_DotWave  : 점만 — 동심원 점 + 가운데서 바깥으로 퍼지는 밝기 물결
//   6_RingFill : 얇은 실선 고리 + 가장자리로 갈수록 진한 안쪽
//   점 = RangeIndicatorView (점 크기·간격은 범위 크기와 상관없이 일정, 프리팹 인스펙터에서 수정)
// [적용] = 3.Prefabs/Minion 아래 프리팹 전부(Minion.rangeTr · 손잡이 MinionDragHandle.rangeTr) + 열린 씬 슬라임(Slime.rangeIndicatorTr)의 Range 교체
//   이름·부모·자리·크기·켜짐·레이어·정렬 순서 유지, 그 Range를 가리키던 연결도 새 것으로. 씬은 Undo 가능·저장은 직접, 프리팹은 바로 저장
public static class RangeIndicatorCandidates
{
    public const string FOLDER = "Assets/3.Prefabs/UI/Candidates/RangeIndicator";
    const string SPRITE_DIR = "Assets/2.Sprites/RangeIndicator";
    const string MINION_PREFAB_DIR = "Assets/3.Prefabs/Minion";
    const string OLD_SPRITE = "Assets/2.Sprites/RangeIndicator_256.png";
    const string SAMPLE_MINION = "Assets/3.Prefabs/Minion/IceMinion.prefab";
    const float RADIUS = 1.28f; // 루트 크기 1일 때 그림 반지름 (예전 그림 가장자리)

    static readonly (string file, string label)[] FILES =
    {
        ("Range_1_Current", "1. 지금 그림"),
        ("Range_2_DotGrid", "2. 점 채움 (바둑판)"),
        ("Range_3_DotHex", "3. 점 채움 (벌집, 촘촘)"),
        ("Range_4_DotEdge", "4. 점 채움 (가장자리 진하게)"),
        ("Range_5_DotWave", "5. 점 채움 + 퍼지는 물결"),
        ("Range_6_RingFill", "6. 얇은 고리 + 안쪽 빛"),
    };

    public static readonly UiPickerWindow.Target Target = new()
    {
        title = "범위 표시 (미니언·슬라임 Range)",
        id = "RangeIndicator",
        folder = FOLDER,
        candidates = FILES,
        build = BuildAll,
        fillSample = FillSample,
        world = true,
        worldViewSize = 5f,
        apply = Apply,
        applyLabel = "적용",
        applyHelp = "[적용] = 미니언 프리팹 전부 + 손잡이(깃발·피뢰침) + 열린 씬 슬라임의 Range를 이 후보로 교체 (프리팹은 바로 저장, 씬 저장은 직접).",
    };

    // ================= 만들기 =================
    [MenuItem("Tools/UI/RangeIndicator/Create Candidates (6)")]
    public static void BuildAll()
    {
        if (!AssetDatabase.IsValidFolder(FOLDER))
        {
            Directory.CreateDirectory(FOLDER);
            AssetDatabase.Refresh();
        }
        Sprite dot = MakeSprite("RangeDot", 64, DotAlpha);
        Sprite disc = MakeSprite("RangeDisc", 256, DiscAlpha);
        Sprite line = MakeSprite("RangeRing", 256, RingAlpha);
        Sprite old = AssetDatabase.LoadAssetAtPath<Sprite>(OLD_SPRITE);
        GetOldRenderer(out Material mat, out int layerId);

        Save(FILES[0].file, root => AddSprite(root, "Line", old, Color.white, mat, layerId, 0, 1f));
        Save(FILES[1].file, root => AddDots(root, dot, mat, layerId, v =>
        {
            v.layout = RangeIndicatorView.Layout.Grid;
            v.dotColor = new Color(1, 1, 1, 0.6f);
            v.dotSize = 0.09f;
            v.dotSpacing = 0.28f;
        }));
        Save(FILES[2].file, root => AddDots(root, dot, mat, layerId, v =>
        {
            v.layout = RangeIndicatorView.Layout.Hex;
            v.dotColor = new Color(1, 1, 1, 0.55f);
            v.dotSize = 0.07f;
            v.dotSpacing = 0.2f;
        }));
        Save(FILES[3].file, root => AddDots(root, dot, mat, layerId, v =>
        {
            v.layout = RangeIndicatorView.Layout.Rings;
            v.dotColor = new Color(1, 1, 1, 0.95f);
            v.dotSize = 0.08f;
            v.dotSpacing = 0.24f;
            v.centerAlpha = 0.12f;
            v.edgePower = 2.5f;
            v.edgeSizeMul = 1.6f;
        }));
        Save(FILES[4].file, root => AddDots(root, dot, mat, layerId, v =>
        {
            v.layout = RangeIndicatorView.Layout.Rings;
            v.dotColor = new Color(1, 1, 1, 0.85f);
            v.dotSize = 0.09f;
            v.dotSpacing = 0.26f;
            v.centerAlpha = 0.35f;
            v.edgePower = 1.5f;
            v.waveSpeed = 0.6f;
            v.waveCount = 1.5f;
            v.waveDepth = 0.7f;
        }));
        Save(FILES[5].file, root =>
        {
            AddSprite(root, "Fill", disc, new Color(1, 1, 1, 0.22f), mat, layerId, 0, 1f);
            AddSprite(root, "Line", line, new Color(1, 1, 1, 0.9f), mat, layerId, 1, 1f);
        });
        AssetDatabase.SaveAssets();
        Debug.Log($"[RangeIndicator] 후보 {FILES.Length}개 → {FOLDER} (비교·적용 = Tools/UI/UI Picker \"범위 표시\")");
    }

    static void Save(string file, System.Action<GameObject> build)
    {
        var root = new GameObject("Range");
        try
        {
            build(root);
            if (root.TryGetComponent(out RangeIndicatorView view))
                view.Refresh(); // 크기 1 기준으로 점을 깔아 둠 (프리팹에서 바로 보이게)
            PrefabUtility.SaveAsPrefabAsset(root, $"{FOLDER}/{file}.prefab");
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    static SpriteRenderer AddSprite(GameObject root, string name, Sprite sprite, Color color, Material mat, int layerId, int order, float scale)
    {
        var go = new GameObject(name);
        go.transform.SetParent(root.transform, false);
        go.transform.localScale = Vector3.one * scale;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.color = color;
        if (mat != null)
            sr.sharedMaterial = mat;
        sr.sortingLayerID = layerId;
        sr.sortingOrder = order;
        return sr;
    }

    static void AddDots(GameObject root, Sprite dot, Material mat, int layerId, System.Action<RangeIndicatorView> setup)
    {
        var ring = new GameObject("Ring");
        ring.transform.SetParent(root.transform, false);
        SpriteRenderer d = AddSprite(ring, "Dot", dot, Color.white, mat, layerId, 1, 1f);
        var view = root.AddComponent<RangeIndicatorView>();
        view.dotTemplate = d;
        view.ring = ring.transform;
        view.radius = RADIUS;
        setup(view);
    }

    // 예전 Range 그림의 재질·정렬 레이어 (없으면 기본 + UnderDefault)
    static void GetOldRenderer(out Material mat, out int layerId)
    {
        mat = null;
        layerId = SortingLayer.NameToID("UnderDefault");
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SAMPLE_MINION);
        Minion m = prefab != null ? prefab.GetComponent<Minion>() : null;
        SpriteRenderer sr = m != null && m.rangeTr != null ? m.rangeTr.GetComponentInChildren<SpriteRenderer>(true) : null;
        if (sr == null)
            return;
        mat = sr.sharedMaterial;
        layerId = sr.sortingLayerID;
    }

    // ---------- 그림 만들기 (없을 때만, 2.Sprites/RangeIndicator) ----------
    // 256 그림 = 100 PPU → 2.56 월드 = 반지름 1.28 (루트 크기 1)
    static float DotAlpha(float r, float px) => Edge(r, 1f, px);
    static float DiscAlpha(float r, float px) => Edge(r, 1f, px) * Mathf.Lerp(0.25f, 1f, Mathf.Pow(r, 4f));
    static float RingAlpha(float r, float px) => Mathf.Clamp01(1f - Mathf.Abs(r - (1f - 3f * px)) / (2f * px));
    static float Edge(float r, float edge, float px) => Mathf.Clamp01((edge - r) / px + 0.5f);

    static Sprite MakeSprite(string name, int size, System.Func<float, float, float> alpha)
    {
        string path = $"{SPRITE_DIR}/{name}.png";
        if (!File.Exists(path))
        {
            Directory.CreateDirectory(SPRITE_DIR);
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float half = size / 2f, px = 1f / half;
            var cols = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f - half) / half, dy = (y + 0.5f - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    cols[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha(r, px) * 255f));
                }
            tex.SetPixels32(cols);
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.spritePixelsPerUnit = 100;
            ti.mipmapEnabled = false;
            ti.alphaIsTransparency = true;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    // ================= 미리보기 예시 =================
    // 풀밭 색 배경 + 미니언 2마리 (범위 1.7 · 1.1)
    public static void FillSample(GameObject go)
    {
        Scene scene = go.scene;
        foreach (GameObject r in scene.GetRootGameObjects())
            if (r.TryGetComponent(out Camera cam))
                cam.backgroundColor = new Color(0.33f, 0.45f, 0.27f, 1f);
        // Sprite-Lit 재질 → 조명 없는 미리보기 씬에선 까맣게 나옴: 전체 조명 하나
        var lightGo = new GameObject("GlobalLight2D");
        SceneManager.MoveGameObjectToScene(lightGo, scene);
        var light = lightGo.AddComponent<UnityEngine.Rendering.Universal.Light2D>();
        light.lightType = UnityEngine.Rendering.Universal.Light2D.LightType.Global;
        light.intensity = 1f;

        GameObject copy = Object.Instantiate(go);
        SceneManager.MoveGameObjectToScene(copy, scene);
        Place(go, new Vector2(0f, 2.4f), 1.7f);
        Place(copy, new Vector2(0f, -2.7f), 1.1f);
    }

    static void Place(GameObject range, Vector2 pos, float scale)
    {
        range.transform.position = pos;
        range.transform.localScale = new Vector3(scale, scale, 1f);
        if (range.TryGetComponent(out RangeIndicatorView view))
            view.Refresh();

        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SAMPLE_MINION);
        Minion m = prefab != null ? prefab.GetComponent<Minion>() : null;
        SpriteRenderer body = prefab == null ? null : prefab.GetComponentsInChildren<SpriteRenderer>(true)
            .FirstOrDefault(s => s.sprite != null && (m == null || m.rangeTr == null || !s.transform.IsChildOf(m.rangeTr)));
        if (body == null)
            return;
        var go = new GameObject("SampleMinion");
        SceneManager.MoveGameObjectToScene(go, range.scene);
        go.transform.position = pos;
        go.transform.localScale = body.transform.lossyScale;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = body.sprite;
        sr.sharedMaterial = body.sharedMaterial;
        sr.sortingLayerName = "Default";
        sr.sortingOrder = 10;
    }

    // ================= 적용 =================
    public static void Apply(string file)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{FOLDER}/{file}.prefab");
        if (prefab == null)
        {
            Debug.LogWarning($"[RangeIndicator] 후보 프리팹 없음: {file}");
            return;
        }
        string[] paths = AssetDatabase.FindAssets("t:Prefab", new[] { MINION_PREFAB_DIR }).Select(AssetDatabase.GUIDToAssetPath).ToArray();
        if (!EditorUtility.DisplayDialog("범위 표시 적용",
                $"{file}\n\n{MINION_PREFAB_DIR} 아래 프리팹의 Range(미니언·깃발·피뢰침)와 열린 씬 슬라임의 Range를 이 후보로 바꿉니다.\n프리팹은 바로 저장됩니다.",
                "적용", "취소"))
            return;

        int prefabCount = 0;
        foreach (string path in paths)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                int n = 0;
                foreach (Minion m in root.GetComponentsInChildren<Minion>(true))
                    if (m.rangeTr != null && Replace(root, m.rangeTr, prefab, false) != null)
                        n++;
                foreach (MinionDragHandle h in root.GetComponentsInChildren<MinionDragHandle>(true))
                    if (h.rangeTr != null && Replace(root, h.rangeTr, prefab, false) != null)
                        n++;
                if (n > 0)
                {
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                    prefabCount++;
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        int sceneCount = 0;
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene s = SceneManager.GetSceneAt(i);
            if (!s.isLoaded)
                continue;
            foreach (GameObject r in s.GetRootGameObjects())
                foreach (Slime slime in r.GetComponentsInChildren<Slime>(true))
                {
                    if (slime.rangeIndicatorTr == null)
                        continue;
                    if (PrefabUtility.IsPartOfPrefabInstance(slime.rangeIndicatorTr))
                    {
                        Debug.LogWarning($"[RangeIndicator] {s.name} 슬라임 Range가 프리팹 안이라 건너뜀 (그 프리팹에서 직접 교체)");
                        continue;
                    }
                    if (Replace(r, slime.rangeIndicatorTr, prefab, true) != null)
                    {
                        sceneCount++;
                        EditorSceneManager.MarkSceneDirty(s);
                    }
                }
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"[RangeIndicator] {file} 적용: 프리팹 {prefabCount}개 · 열린 씬 슬라임 {sceneCount}개 (씬 저장은 직접)");
    }

    // old 자리에 후보 복사본을 놓고, root 안에서 old를 가리키던 연결(Transform·GameObject·SpriteRenderer)을 새 것으로
    static Transform Replace(GameObject root, Transform old, GameObject candidate, bool undo)
    {
        GameObject go = Object.Instantiate(candidate);
        if (old.gameObject.scene.IsValid())
            SceneManager.MoveGameObjectToScene(go, old.gameObject.scene);
        if (undo)
            Undo.RegisterCreatedObjectUndo(go, "Range 교체");
        Transform t = go.transform;
        t.SetParent(old.parent, false);
        t.SetSiblingIndex(old.GetSiblingIndex());
        t.localPosition = old.localPosition;
        t.localRotation = old.localRotation;
        t.localScale = old.localScale;
        go.name = old.name;
        foreach (Transform c in go.GetComponentsInChildren<Transform>(true))
            c.gameObject.layer = old.gameObject.layer;
        SpriteRenderer oldSr = old.GetComponentInChildren<SpriteRenderer>(true);
        SpriteRenderer[] newSrs = go.GetComponentsInChildren<SpriteRenderer>(true);
        if (oldSr != null)
            foreach (SpriteRenderer sr in newSrs)
            {
                sr.sortingLayerID = oldSr.sortingLayerID;
                sr.sortingOrder += oldSr.sortingOrder; // 후보 안 순서(0·1)는 상대값
            }
        if (go.TryGetComponent(out RangeIndicatorView view))
            view.Refresh();

        var map = new Dictionary<Object, Object> { [old] = t, [old.gameObject] = go };
        if (oldSr != null && newSrs.Length > 0)
            map[oldSr] = newSrs[newSrs.Length - 1];
        foreach (Component c in root.GetComponentsInChildren<Component>(true))
        {
            if (c == null || c is Transform || c.transform.IsChildOf(old) || c.transform.IsChildOf(t))
                continue;
            var so = new SerializedObject(c);
            SerializedProperty it = so.GetIterator();
            bool changed = false;
            while (it.Next(true))
                if (it.propertyType == SerializedPropertyType.ObjectReference && it.objectReferenceValue != null
                    && map.TryGetValue(it.objectReferenceValue, out Object to))
                {
                    it.objectReferenceValue = to;
                    changed = true;
                }
            if (!changed)
                continue;
            if (undo)
                so.ApplyModifiedProperties();
            else
                so.ApplyModifiedPropertiesWithoutUndo();
        }
        go.SetActive(old.gameObject.activeSelf);
        if (undo)
            Undo.DestroyObjectImmediate(old.gameObject);
        else
            Object.DestroyImmediate(old.gameObject);
        return t;
    }
}
