using System.Collections.Generic;
using TMPro;
using UnityEngine;

// (2026-11-30) 일본어·중국어 글자 보조 폰트 (게임 폰트 Main_Regular·hippie엔 한글·영문만 있음)
// Resources/Font/CJK/NotoSans{JP,SC,TC}-Medium SDF (Dynamic) → TMP Settings 전역 Fallback 목록
// 같은 한자라도 나라마다 모양이 달라서, 지금 언어의 폰트를 목록 맨 앞에 둠 (일본어 = JP, 간체 = SC, 번체 = TC)
// 폰트 에셋 만들기 = 메뉴 Tools/Translate/Create CJK Fallback Fonts
public static class CjkFontFallback
{
    public const string RESOURCE_DIR = "Font/CJK/";
    public static readonly string[] FONT_NAMES = { "NotoSansJP-Medium SDF", "NotoSansSC-Medium SDF", "NotoSansTC-Medium SDF" };

    static TMP_FontAsset[] fonts;

    static void Load()
    {
        if (fonts != null)
            return;
        fonts = new TMP_FontAsset[FONT_NAMES.Length];
        for (int i = 0; i < FONT_NAMES.Length; i++)
        {
            fonts[i] = Resources.Load<TMP_FontAsset>(RESOURCE_DIR + FONT_NAMES[i]);
            if (fonts[i] == null)
                Debug.LogWarning($"[CjkFontFallback] {RESOURCE_DIR}{FONT_NAMES[i]} 없음 → 메뉴 Tools/Translate/Create CJK Fallback Fonts 실행");
        }
    }

    // 언어별 첫 폰트 index (0 = JP, 1 = SC, 2 = TC)
    public static int GetFirstFontIndex(LanguageType type)
    {
        switch (type)
        {
            case LanguageType.zh: return 1;
            case LanguageType.zhTw: return 2;
            default: return 0;
        }
    }

    public static void Apply(LanguageType type)
    {
        Load();
        List<TMP_FontAsset> list = TMP_Settings.fallbackFontAssets;
        if (list == null)
            return;
        foreach (TMP_FontAsset f in fonts)
            if (f != null)
                list.Remove(f);
        int first = GetFirstFontIndex(type);
        var ordered = new List<TMP_FontAsset>();
        if (fonts[first] != null)
            ordered.Add(fonts[first]);
        for (int i = 0; i < fonts.Length; i++)
            if (i != first && fonts[i] != null)
                ordered.Add(fonts[i]);
        list.InsertRange(0, ordered);
        TMPro_EventManager.ON_FONT_PROPERTY_CHANGED(true, null);
    }
}
