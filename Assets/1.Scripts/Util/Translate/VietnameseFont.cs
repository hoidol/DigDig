using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

// (2026-12-24 사용자) 베트남어일 때 화면 글씨 폰트를 통째로 Be Vietnam Pro(SemiBold)로 바꿈
//   게임 폰트(Main_Regular·hippie·AfacadFlux·LTAvocado)엔 베트남어 성조 글자(ế ư đ …)가 없어 보조 폰트와 섞여 보였음
//   폰트 에셋 = Resources/Font/VI/BeVietnamPro-SemiBold SDF (메뉴 Tools/Translate/Create Vietnamese Font)
// 바꾸는 방법: 글씨마다 font = 베트남어 폰트, 재질 = 원래 재질(외곽선·그림자 등) 복사본에 베트남어 아틀라스만 바꿔 끼운 것
//   - 언어를 바꿀 때·씬을 불러올 때 = 열린 씬의 모든 글씨(꺼진 것 포함)
//   - 그 뒤 새로 생긴 글씨(프리팹·풀) = 글씨가 처음 그려질 때(TEXT_CHANGED) 모아 다음 LateUpdate에 바꿈
//   - 다른 언어로 바꾸면 원래 폰트·재질로 되돌림
//   CJK 보조 폰트(일·중 닉네임 등)는 바꾸지 않음. 실행 중에만 (에디터에서 씬 오브젝트를 바꾸지 않음)
public static class VietnameseFont
{
    public const string RESOURCE_PATH = "Font/VI/BeVietnamPro-SemiBold SDF";

    static TMP_FontAsset viFont;
    static bool active;
    static Runner runner;
    static readonly HashSet<TMP_Text> pending = new HashSet<TMP_Text>();
    // 원래 재질 → 베트남어 재질 / 베트남어 재질 → (원래 폰트, 원래 재질)
    static readonly Dictionary<Material, Material> viMats = new Dictionary<Material, Material>();
    static readonly Dictionary<Material, (TMP_FontAsset font, Material mat)> originals = new Dictionary<Material, (TMP_FontAsset, Material)>();

    // 에디터에서 도메인 다시 읽기 없이 Play할 때 지난 Play 상태 지움
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        if (active)
        {
            TMPro_EventManager.TEXT_CHANGED_EVENT.Remove(OnTextChanged);
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }
        active = false;
        runner = null;
        pending.Clear();
        viMats.Clear();
        originals.Clear();
    }

    public static void Apply(LanguageType type)
    {
        if (!Application.isPlaying)
            return;
        bool want = type == LanguageType.vi;
        if (want && viFont == null)
        {
            viFont = Resources.Load<TMP_FontAsset>(RESOURCE_PATH);
            if (viFont == null)
            {
                Debug.LogWarning($"[VietnameseFont] Resources/{RESOURCE_PATH} 없음 → 메뉴 Tools/Translate/Create Vietnamese Font 실행");
                return;
            }
        }
        if (want == active)
        {
            if (active)
                SwapAllLoaded();
            return;
        }
        active = want;
        if (active)
        {
            EnsureRunner();
            TMPro_EventManager.TEXT_CHANGED_EVENT.Add(OnTextChanged);
            SceneManager.sceneLoaded += OnSceneLoaded;
            SwapAllLoaded();
        }
        else
        {
            TMPro_EventManager.TEXT_CHANGED_EVENT.Remove(OnTextChanged);
            SceneManager.sceneLoaded -= OnSceneLoaded;
            pending.Clear();
            RevertAllLoaded();
        }
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => SwapAllLoaded();

    static void OnTextChanged(Object obj)
    {
        if (obj is TMP_Text t && t.font != viFont && ShouldSwap(t.font))
            pending.Add(t);
    }

    static void FlushPending()
    {
        if (pending.Count == 0)
            return;
        foreach (TMP_Text t in pending)
            if (t != null)
                Swap(t);
        pending.Clear();
    }

    static void SwapAllLoaded()
    {
        foreach (TMP_Text t in Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            Swap(t);
    }

    static void RevertAllLoaded()
    {
        foreach (TMP_Text t in Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (t.font != viFont || t.fontSharedMaterial == null || !originals.TryGetValue(t.fontSharedMaterial, out var o))
                continue;
            t.font = o.font;
            t.fontSharedMaterial = o.mat;
        }
    }

    // 게임 폰트만 (베트남어 폰트·CJK 보조 폰트 제외)
    static bool ShouldSwap(TMP_FontAsset font)
    {
        if (font == null || font == viFont)
            return false;
        foreach (string n in CjkFontFallback.FONT_NAMES)
            if (font.name == n)
                return false;
        return true;
    }

    static void Swap(TMP_Text t)
    {
        if (t == null || !ShouldSwap(t.font))
            return;
        TMP_FontAsset oldFont = t.font;
        Material oldMat = t.fontSharedMaterial != null ? t.fontSharedMaterial : oldFont.material;
        Material mat = GetViMaterial(oldFont, oldMat);
        t.font = viFont;
        t.fontSharedMaterial = mat;
    }

    // 원래 재질의 효과(외곽선·밑그림자·색 등)는 그대로, 아틀라스·SDF 값만 베트남어 폰트 것으로
    static Material GetViMaterial(TMP_FontAsset oldFont, Material oldMat)
    {
        if (oldMat == null)
            return viFont.material;
        if (viMats.TryGetValue(oldMat, out Material m) && m != null)
            return m;
        m = new Material(oldMat) { name = oldMat.name + " (VI)" };
        Material src = viFont.material;
        foreach (int id in new[] { ShaderUtilities.ID_MainTex, ShaderUtilities.ID_TextureWidth, ShaderUtilities.ID_TextureHeight, ShaderUtilities.ID_GradientScale })
        {
            if (!m.HasProperty(id) || !src.HasProperty(id))
                continue;
            if (id == ShaderUtilities.ID_MainTex)
                m.SetTexture(id, src.GetTexture(id));
            else
                m.SetFloat(id, src.GetFloat(id));
        }
        viMats[oldMat] = m;
        originals[m] = (oldFont, oldMat);
        return m;
    }

    static void EnsureRunner()
    {
        if (runner != null)
            return;
        var go = new GameObject("[VietnameseFont]");
        go.hideFlags = HideFlags.HideInHierarchy;
        Object.DontDestroyOnLoad(go);
        runner = go.AddComponent<Runner>();
    }

    // 새로 생긴 글씨를 프레임 끝에 바꿈 (TEXT_CHANGED는 캔버스 다시 그리는 중이라 거기서 바로 바꾸지 않음)
    class Runner : MonoBehaviour
    {
        void LateUpdate() => FlushPending();
    }
}
