using System;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-13 사용자) 타이틀 글씨 그림을 기기 언어(Application.systemLanguage)에 맞춰 바꿈 — TitleIntroCanvas/Title
//   그림 = Assets/2.Sprites/Title/Title/Title_{SystemLanguage 이름}.png (예: Title_Korean, Title_ChineseSimplified)
//   목록 연결 = 메뉴 Tools/Title/Setup Title Localized Images (폴더 파일 이름으로 자동 채움). 없는 언어는 fallback(영어)
//   중국어(구분 없음) → 간체
public class TitleLocalizedImage : MonoBehaviour
{
    [Serializable]
    public struct Entry
    {
        public SystemLanguage language;
        public Sprite sprite;
    }

    public Image target;
    public Entry[] entries = Array.Empty<Entry>();
    [Tooltip("목록에 없는 언어일 때 (영어)")]
    public Sprite fallback;

    void Awake()
    {
        if (target == null)
            target = GetComponent<Image>();
        if (target == null)
        {
            Debug.LogWarning("[TitleLocalizedImage] Image 없음");
            return;
        }
        Sprite sprite = Find(Application.systemLanguage);
        if (sprite != null)
            target.sprite = sprite;
    }

    public Sprite Find(SystemLanguage lang)
    {
        if (lang == SystemLanguage.Chinese)
            lang = SystemLanguage.ChineseSimplified;
        foreach (Entry e in entries)
            if (e.language == lang && e.sprite != null)
                return e.sprite;
        return fallback;
    }
}
