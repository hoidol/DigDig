using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using Boomlagoon.JSON;
using System;

public class TranslateManager
{
    static bool init = false;

    public static Dictionary<string, TranslateData> translateDic = new Dictionary<string, TranslateData>();


    public static void Init()
    {
        if (init)
            return;
        init = true;
        int idx = PlayerPrefs.GetInt("LanguageType", -1);
        if (idx < 0)
        {
            //2. 시스템 언어로 번역 언어 설정
            curLanguageType = LanguageType.en;

            curLanguageType = FromSystemLanguage(Application.systemLanguage);
        }
        else
        {
            curLanguageType = (LanguageType)idx;
            if (!IsSupported(curLanguageType))
                curLanguageType = FromSystemLanguage(Application.systemLanguage);
        }
        PlayerPrefs.SetInt("LanguageType", (int)curLanguageType);
        CjkFontFallback.Apply(curLanguageType);
        VietnameseFont.Apply(curLanguageType); // (2026-12-24) 베트남어 = 폰트 통째로 Be Vietnam Pro

        // Json/Translate.csv → Resources/TranslateData.asset (DataTableImporter)
        translateDic.Clear();
        TranslateDataTable table = Resources.Load<TranslateDataTable>(TranslateDataTable.RESOURCE_PATH);
        if (table == null)
        {
            Debug.LogWarning("[TranslateManager] Resources/TranslateData 없음 (Tools/Data/Import All 실행 필요)");
            return;
        }
        foreach (TranslateDataTable.Row row in table.rows)
        {
            if (string.IsNullOrEmpty(row.key) || translateDic.ContainsKey(row.key))
                continue;
            translateDic.Add(row.key, new TranslateData
            {
                key = row.key,
                kr = (row.kr ?? "").Replace("\\n", "\n"),
                en = (row.en ?? "").Replace("\\n", "\n"),
                ja = (row.ja ?? "").Replace("\\n", "\n"),
                zhHans = (row.zhHans ?? "").Replace("\\n", "\n"),
                zhHant = (row.zhHant ?? "").Replace("\\n", "\n"),
                vi = (row.vi ?? "").Replace("\\n", "\n"),
            });
        }
    }
    static LanguageType curLanguageType;
    // (2026-11-30) 지원 언어 = 한국어·영어·일본어·중국어 간체·번체 (Translate.csv Kr / En / Ja / ZhHans / ZhHant)
    // (2026-12-24 사용자) + 베트남어 (Translate.csv Vi)
    public static readonly LanguageType[] SUPPORTED = { LanguageType.kr, LanguageType.en, LanguageType.ja, LanguageType.zh, LanguageType.zhTw, LanguageType.vi };
    public static bool IsSupported(LanguageType type) => Array.IndexOf(SUPPORTED, type) >= 0;

    // 기기 언어 → 게임 언어. 중국어(구분 없음)는 간체, 그 외 지원하지 않는 언어는 영어
    public static LanguageType FromSystemLanguage(SystemLanguage lang)
    {
        switch (lang)
        {
            case SystemLanguage.Korean: return LanguageType.kr;
            case SystemLanguage.Japanese: return LanguageType.ja;
            case SystemLanguage.Vietnamese: return LanguageType.vi;
            case SystemLanguage.ChineseTraditional: return LanguageType.zhTw;
            case SystemLanguage.ChineseSimplified:
            case SystemLanguage.Chinese: return LanguageType.zh;
            default: return LanguageType.en;
        }
    }

    // 번역 없음 → "*key" (빠진 번역이 화면에서 보이게)
    // 현재 언어 칸이 비어 있으면: 번체 → 간체 → En → Kr / 그 밖 → En → Kr
    public static string GetText(string key)
    {
        Init();
        if (string.IsNullOrEmpty(key) || !translateDic.TryGetValue(key, out TranslateData data))
            return $"*{key}";
        string text = data.Get(curLanguageType);
        if (string.IsNullOrEmpty(text) && curLanguageType == LanguageType.zhTw)
            text = data.zhHans;
        if (string.IsNullOrEmpty(text))
            text = data.en;
        if (string.IsNullOrEmpty(text))
            text = data.kr;
        return string.IsNullOrEmpty(text) ? $"*{key}" : text;
    }

    // (2026-11-30) 데이터 시트 문구(룬·용사·카드 이름·설명): 번역 key가 있으면 번역문, 없으면 시트 문구 그대로
    public static string GetTextOr(string key, string fallback)
        => HasKey(key) ? GetText(key) : fallback;

    public static bool HasKey(string key)
    {
        Init();
        return !string.IsNullOrEmpty(key) && translateDic.ContainsKey(key);
    }

    public static void ChangeLanguage(LanguageType languageType) => ChangeLanguage(languageType, true);

    // notify false = "언어가 변경되었습니다" 팝업·저장 없이 (스토어 캡처 StoreScreenshotCapture가 잠깐 바꿨다 되돌릴 때)
    public static void ChangeLanguage(LanguageType languageType, bool notify)
    {
        curLanguageType = languageType;
        CjkFontFallback.Apply(curLanguageType);
        VietnameseFont.Apply(curLanguageType);
        TranslateText[] translateTexts = GameObject.FindObjectsByType<TranslateText>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < translateTexts.Length; i++)
        {
            translateTexts[i].UpdatePanel();
        }

        if (notify)
        {
            PlayerPrefs.SetInt("LanguageType", (int)curLanguageType);
            if (PopupCanvas.Instance != null)
                PopupCanvas.Instance.OpenCanvas(TranslateManager.GetText("changedLanguage"));
            else
                ToastCanvas.Toast(TranslateManager.GetText("changedLanguage"));
        }

        changedLanguageObs.ForEach(e => e.Invoke());
    }

    static List<Action> changedLanguageObs = new List<Action>();
    public static void AddChangedLanguage(Action action)
    {
        if (!changedLanguageObs.Contains(action))
            changedLanguageObs.Add(action);
    }
    public static void RemoveChangedLanguage(Action action)
    {
        if (changedLanguageObs.Contains(action))
            changedLanguageObs.Remove(action);
    }
    // 언어 이름은 그 언어로 (설정 창 언어 버튼)
    public static string GetTitle(LanguageType languageType)
    {
        switch (languageType)
        {
            case LanguageType.kr: return "한국어";
            case LanguageType.ja: return "日本語";
            case LanguageType.zh: return "简体中文";
            case LanguageType.zhTw: return "繁體中文";
            case LanguageType.vi: return "Tiếng Việt";
            case LanguageType.de: return "Deutsch";
            case LanguageType.es: return "Español";
            case LanguageType.pt: return "Português";
            default: return "English";
        }
    }

    public static LanguageType GetLanguageType()
    {
        return curLanguageType;
    }
}

public class TranslateData
{
    public string key;
    public string en;
    public string kr;
    public string ja;
    public string zhHans;
    public string zhHant;
    public string vi;

    public string Get(LanguageType type)
    {
        switch (type)
        {
            case LanguageType.kr: return kr;
            case LanguageType.ja: return ja;
            case LanguageType.zh: return zhHans;
            case LanguageType.zhTw: return zhHant;
            case LanguageType.vi: return vi;
            default: return en;
        }
    }

}
//0. 열거형에 번역 언어 추가 
public enum LanguageType
{
    kr,
    en,
    vi,
    de,//독일어
    es,// 스페인어
    pt,//포르투칼어
    th,//태국어 
    ru,// 러시아어 (Russian)
    ja,//일본어 (Japanese)	
    zh,//중국어 간체 (Simplified Chinese)
    zhTw,// (2026-11-30) 중국어 번체 (Traditional Chinese, 대만·홍콩). PlayerPrefs에 번호로 저장 → 뒤에만 추가

}
