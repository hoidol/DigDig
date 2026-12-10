using System.Collections.Generic;
using UnityEngine;

// (2026-12-10 사용자) UI 이펙트 재생·풀 (static). 프리팹 = Resources/UIEffect (UIEffect.effectType으로 찾음)
//   Play(종류, 대상) = 대상 RectTransform의 맨 앞 자식으로 붙여 가운데(+offset)에서 재생 → 대상 UI와 같은 캔버스·Mask·순서로 그려짐
//   끝나면 꺼지고 다음 Play 때 다시 씀. 대상이 지워지면 같이 지워지고 풀에서 빠짐
public static class UIEffectSystem
{
    public const string RESOURCES_PATH = "UIEffect";

    static Dictionary<UIEffectType, UIEffect> prefabs;
    static readonly Dictionary<UIEffectType, List<UIEffect>> pool = new Dictionary<UIEffectType, List<UIEffect>>();

    static void LoadPrefabs()
    {
        if (prefabs != null)
            return;
        prefabs = new Dictionary<UIEffectType, UIEffect>();
        foreach (UIEffect e in Resources.LoadAll<UIEffect>(RESOURCES_PATH))
        {
            if (e.effectType == UIEffectType.None)
                continue;
            if (prefabs.ContainsKey(e.effectType))
                Debug.LogWarning($"[UIEffectSystem] {e.effectType} 프리팹이 둘 이상 ({e.name})");
            else
                prefabs.Add(e.effectType, e);
        }
    }

    public static UIEffect Play(UIEffectType type, RectTransform target) => Play(type, target, Vector2.zero, 1f);

    // offset = 대상 가운데 기준 위치(UI 단위), scale = 프리팹 크기 배율
    public static UIEffect Play(UIEffectType type, RectTransform target, Vector2 offset, float scale = 1f)
    {
        if (target == null)
            return null;
        UIEffect e = Get(type);
        if (e == null)
            return null;
        UIEffect prefab = prefabs[type];
        RectTransform rt = (RectTransform)e.transform;
        rt.SetParent(target, false);
        rt.SetAsLastSibling();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = offset;
        rt.localRotation = Quaternion.identity;
        rt.localScale = prefab.transform.localScale * scale;
        e.Play();
        return e;
    }

    static UIEffect Get(UIEffectType type)
    {
        LoadPrefabs();
        if (!prefabs.TryGetValue(type, out UIEffect prefab))
        {
            Debug.LogWarning($"[UIEffectSystem] Resources/{RESOURCES_PATH}에 {type} 프리팹이 없음");
            return null;
        }
        if (!pool.TryGetValue(type, out List<UIEffect> list))
            pool.Add(type, list = new List<UIEffect>());
        list.RemoveAll(x => x == null); // 붙어 있던 UI와 같이 지워진 것
        foreach (UIEffect x in list)
            if (!x.gameObject.activeSelf)
                return x;
        UIEffect made = Object.Instantiate(prefab);
        made.name = prefab.name;
        made.gameObject.SetActive(false);
        list.Add(made);
        return made;
    }

    // 그 종류 재생 중인 것을 모두 멈춤 (반복 이펙트 끄기용)
    public static void StopAll(UIEffectType type, bool immediate = false)
    {
        if (!pool.TryGetValue(type, out List<UIEffect> list))
            return;
        foreach (UIEffect x in list)
            if (x != null && x.gameObject.activeSelf)
                x.Stop(immediate);
    }
}
