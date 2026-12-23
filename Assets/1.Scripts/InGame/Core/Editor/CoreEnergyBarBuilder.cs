using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// (2026-12-23 사용자, 테스트 브랜치) 코어 에너지 바 = 용사 체력바(HealthCanvas/HpBg) 아래 노란 바
//   메뉴 = HpBg를 복사해 아래에 얇게 놓고(CoreEnergyBg/CoreEnergyFill, 글씨 뺌) HealthCanvas에 HeroCoreEnergyBar를 붙여 연결
//   InGame·MultiGame 씬을 열어 고치고 저장 (이미 있으면 다시 만듦). 위치·크기·색은 씬에서 수정
public static class CoreEnergyBarBuilder
{
    static readonly string[] SCENES = { "Assets/4.Scenes/InGame.unity", "Assets/4.Scenes/MultiGame.unity" };
    const string BG_NAME = "CoreEnergyBg", FILL_NAME = "CoreEnergyFill";
    const float HEIGHT = 20f, FILL_HEIGHT = 12f, GAP = 4f;

    [MenuItem("Tools/InGame/Add Core Energy Bar To Slime Health")]
    public static void AddToScenes()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;
        string prev = SceneManager.GetActiveScene().path;
        foreach (string path in SCENES)
        {
            Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            string msg = AddTo(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[CoreEnergyBarBuilder] {path}: {msg}");
        }
        if (!string.IsNullOrEmpty(prev))
            EditorSceneManager.OpenScene(prev, OpenSceneMode.Single);
    }

    static string AddTo(Scene scene)
    {
        SlimeHealthCanvas health = null;
        foreach (GameObject go in scene.GetRootGameObjects())
        {
            health = go.GetComponentInChildren<SlimeHealthCanvas>(true);
            if (health != null)
                break;
        }
        if (health == null || health.hpBar == null)
            return "SlimeHealthCanvas(hpBar) 없음 → 건너뜀";
        RectTransform hpBar = health.hpBar.rectTransform;
        RectTransform hpBg = hpBar.parent as RectTransform;
        if (hpBg == null || hpBg == health.transform)
            return "hpBar 위에 배경(HpBg)이 없음 → 건너뜀";

        Transform old = hpBg.parent.Find(BG_NAME);
        if (old != null)
            Object.DestroyImmediate(old.gameObject);

        var bg = (RectTransform)Object.Instantiate(hpBg.gameObject, hpBg.parent).transform;
        bg.name = BG_NAME;
        bg.SetSiblingIndex(hpBg.GetSiblingIndex() + 1);
        foreach (var t in bg.GetComponentsInChildren<TMPro.TMP_Text>(true))
            Object.DestroyImmediate(t.gameObject); // 체력 숫자 뺌
        bg.sizeDelta = new Vector2(hpBg.sizeDelta.x, HEIGHT);
        bg.anchoredPosition = hpBg.anchoredPosition + Vector2.down * (hpBg.sizeDelta.y * 0.5f + GAP + HEIGHT * 0.5f);

        Image fill = null;
        foreach (Image img in bg.GetComponentsInChildren<Image>(true))
            if (img.transform != bg)
            {
                fill = img;
                break;
            }
        if (fill == null)
            return "복사한 바에 채움 이미지가 없음";
        fill.name = FILL_NAME;
        fill.rectTransform.sizeDelta = new Vector2(hpBar.sizeDelta.x, FILL_HEIGHT);
        fill.type = Image.Type.Filled;
        fill.fillMethod = Image.FillMethod.Horizontal;
        fill.fillOrigin = 0;
        fill.fillAmount = 1f;
        fill.color = ElementHeroCores.ENERGY_COLOR;

        var bar = health.GetComponent<HeroCoreEnergyBar>();
        if (bar == null)
            bar = health.gameObject.AddComponent<HeroCoreEnergyBar>();
        bar.root = bg.gameObject;
        bar.fill = fill;
        bg.gameObject.SetActive(false); // 코어를 받으면 보임
        EditorUtility.SetDirty(bar);
        EditorSceneManager.MarkSceneDirty(scene);
        return $"{BG_NAME} 만듦 (위치 {bg.anchoredPosition}, 크기 {bg.sizeDelta})";
    }
}
