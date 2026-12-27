using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-24 사용자) 스토어용 타이틀 화면 캡처 — Title 씬을 열고 메뉴 실행 (Play 안 함)
//   언어별(게임 번역 6개) 타이틀 글씨 그림으로 바꿔 1080×1920 PNG 저장 → 프로젝트 폴더/StoreCaptures/Title/
//   TitleCanvas(로그인 UI)는 끈 채로 찍음. 찍는 동안만 TitleIntroCanvas를 Screen Space - Camera로 바꿨다가 원래대로 되돌림(씬 값 안 바뀜)
public static class TitleStoreCapture
{
    const int WIDTH = 1080;
    const int HEIGHT = 1920;
    const string OUT_DIR = "StoreCaptures/Title";

    static readonly (SystemLanguage lang, string code)[] LANGS =
    {
        (SystemLanguage.Korean, "ko-KR"),
        (SystemLanguage.English, "en-US"),
        (SystemLanguage.Japanese, "ja-JP"),
        (SystemLanguage.ChineseSimplified, "zh-CN"),
        (SystemLanguage.ChineseTraditional, "zh-TW"),
        (SystemLanguage.Vietnamese, "vi"),
    };

    [MenuItem("Tools/Title/Capture Store Title Screenshots (1080x1920)")]
    public static void Capture()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("[TitleStoreCapture] Play를 끄고 실행");
            return;
        }
        GameObject canvasGo = GameObject.Find("TitleIntroCanvas");
        Camera cam = Camera.main;
        if (canvasGo == null || cam == null)
        {
            Debug.LogWarning("[TitleStoreCapture] Title 씬(TitleIntroCanvas · Main Camera)을 열고 실행");
            return;
        }
        var canvas = canvasGo.GetComponent<Canvas>();
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        var localized = canvasGo.GetComponentInChildren<TitleLocalizedImage>(true);
        Image titleImage = localized != null ? (localized.target != null ? localized.target : localized.GetComponent<Image>()) : null;
        if (canvas == null || titleImage == null)
        {
            Debug.LogWarning("[TitleStoreCapture] TitleIntroCanvas/Title의 TitleLocalizedImage·Image 없음");
            return;
        }

        // 로그인 UI 끄기 (원래 상태 기억)
        GameObject login = FindRoot(canvasGo.scene, "TitleCanvas");
        bool loginWasActive = login != null && login.activeSelf;
        if (login != null) login.SetActive(false);

        // 원래 값 기억
        RenderMode oldMode = canvas.renderMode;
        Camera oldCam = canvas.worldCamera;
        float oldPlane = canvas.planeDistance;
        Sprite oldSprite = titleImage.sprite;
        RenderTexture oldTarget = cam.targetTexture;

        var rt = new RenderTexture(WIDTH, HEIGHT, 24, RenderTextureFormat.ARGB32);
        var tex = new Texture2D(WIDTH, HEIGHT, TextureFormat.RGB24, false);
        string dir = Path.Combine(Directory.GetCurrentDirectory(), OUT_DIR);
        Directory.CreateDirectory(dir);
        int saved = 0;
        try
        {
            cam.targetTexture = rt;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = Mathf.Clamp(1f, cam.nearClipPlane + 0.01f, cam.farClipPlane - 0.01f);

            foreach (var (lang, code) in LANGS)
            {
                Sprite sprite = localized.Find(lang);
                if (sprite == null)
                {
                    Debug.LogWarning($"[TitleStoreCapture] {lang} 그림 없음 → 건너뜀");
                    continue;
                }
                titleImage.sprite = sprite;
                Render(cam, scaler, rt, tex);
                string path = Path.Combine(dir, $"Title_{code}.png");
                File.WriteAllBytes(path, tex.EncodeToPNG());
                saved++;
            }
        }
        finally
        {
            titleImage.sprite = oldSprite;
            canvas.renderMode = oldMode;
            canvas.worldCamera = oldCam;
            canvas.planeDistance = oldPlane;
            cam.targetTexture = oldTarget;
            if (login != null) login.SetActive(loginWasActive);
            RenderTexture.active = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(tex);
            if (scaler != null) { scaler.enabled = false; scaler.enabled = true; }
            Canvas.ForceUpdateCanvases();
        }
        Debug.Log($"[TitleStoreCapture] {saved}장 저장: {dir}");
        EditorUtility.RevealInFinder(dir);
    }

    static void Render(Camera cam, CanvasScaler scaler, RenderTexture rt, Texture2D tex)
    {
        // 캔버스 크기·스케일을 RT 크기로 다시 계산 (두 번 그려서 레이아웃 반영)
        for (int i = 0; i < 2; i++)
        {
            if (scaler != null) { scaler.enabled = false; scaler.enabled = true; }
            Canvas.ForceUpdateCanvases();
            cam.Render();
        }
        RenderTexture.active = rt;
        tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
        tex.Apply();
        RenderTexture.active = null;
    }

    static GameObject FindRoot(UnityEngine.SceneManagement.Scene scene, string name)
    {
        foreach (GameObject go in scene.GetRootGameObjects())
            if (go.name == name)
                return go;
        return null;
    }
}
