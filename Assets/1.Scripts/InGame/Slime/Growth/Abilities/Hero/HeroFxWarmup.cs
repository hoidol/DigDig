using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using Object = UnityEngine.Object;

// (2026-12-22 사용자) 스킬을 처음 쓸 때 이펙트 때문에 버벅임 → 용사를 고른 순간(HeroSlimeAbility.OnEquip) 그 용사의 이펙트를 미리 준비
// 원인 = 이펙트 프리팹을 처음 만들고 처음 그릴 때 셰이더·파티클 준비(GPU 파이프라인 컴파일)로 한 프레임이 길어짐 (FeelWarmup과 같은 이유)
// 모으는 것 (리플렉션, 따로 등록 안 해도 새 스킬·새 필드가 자동으로 들어감):
//   - 용사 클래스 필드 + 스킬 수치 프리팹(HeroSkillConfig) 필드 중 프리팹(GameObject·Component, 배열·List 포함)
//   - 그 프리팹 안 스크립트가 가진 프리팹(한 단계 더, 예: 투사체 → 적중 이펙트)
//   - EffectType 필드(EffectManager 풀) + 공용 HeroCast
// 미리 그리기 = 꺼 둔 부모 아래 복사 → 스크립트·충돌체·소리 지움(게임에 영향 X) → 화면 가운데, 가장 뒤 정렬(맵 뒤)·아주 작게 2프레임 그림 → 지움
// EffectType 이펙트는 풀도 PREWARM_POOL개 채움
public static class HeroFxWarmup
{
    const int SCAN_DEPTH = 2;
    const int PREWARM_POOL = 2;
    const float DRAW_SCALE = 0.02f;
    const BindingFlags FIELD_FLAGS = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    static readonly HashSet<string> warmedHeroes = new HashSet<string>(); // 판마다 용사 한 번만

    public static void Run(HeroSlimeAbility hero)
    {
        if (hero == null || !Application.isPlaying)
            return;
        MonoBehaviour host = EffectManager.Instance != null ? EffectManager.Instance : (hero.isActiveAndEnabled ? hero : null);
        if (host == null)
            return;
        string key = hero.GetType().Name;
        if (!warmedHeroes.Add(key))
            return;
        var prefabs = new HashSet<GameObject>();
        var effects = new HashSet<EffectType> { EffectType.HeroCast };
        Collect(hero, prefabs, effects, 0, new HashSet<object>());
        PrewarmSkillNameGlyphs(hero);
        host.StartCoroutine(Draw(prefabs, effects));
    }

    // (2026-12-28 사용자: 첫 스킬 버벅임) 스킬 이름 글씨(PlayPopText "{이름}!")의 글자를 동적 폰트에 미리 추가
    //   폰트가 동적(빌드 때 비움)이라 처음 보는 글자는 그 순간 글자 그림을 만들고 텍스처를 올림 → 한 프레임이 길어짐
    static void PrewarmSkillNameGlyphs(HeroSlimeAbility hero)
    {
        EffectManager em = EffectManager.Instance;
        Effect pop = em != null ? em.GetEffectPrefab(EffectType.PopText) : null;
        TMPro.TMP_Text tmp = pop != null ? pop.GetComponentInChildren<TMPro.TMP_Text>(true) : null;
        if (tmp == null || tmp.font == null)
            return;
        var sb = new System.Text.StringBuilder("!");
        for (int i = 0; i < HeroSlimeAbility.SKILL_COUNT; i++)
        {
            try { sb.Append(hero.GetSkillName(i)); }
            catch (Exception e) { Debug.LogWarning($"[HeroFxWarmup] 스킬 이름 글자 준비 못 함: {e.Message}"); }
        }
        tmp.font.HasCharacters(sb.ToString(), out uint[] _, true, true);
    }

    // 씬이 바뀌면(새 판) 다시 준비 (EffectManager 풀이 새로 만들어짐)
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatic()
    {
        warmedHeroes.Clear();
        UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
    }
    static void OnSceneLoaded(UnityEngine.SceneManagement.Scene s, UnityEngine.SceneManagement.LoadSceneMode mode)
    {
        if (mode == UnityEngine.SceneManagement.LoadSceneMode.Single)
            warmedHeroes.Clear();
    }

    static void Collect(object target, HashSet<GameObject> prefabs, HashSet<EffectType> effects, int depth, HashSet<object> seen)
    {
        if (target == null || !seen.Add(target))
            return;
        for (Type t = target.GetType(); t != null && t != typeof(MonoBehaviour); t = t.BaseType)
        {
            foreach (FieldInfo f in t.GetFields(FIELD_FLAGS | BindingFlags.DeclaredOnly))
            {
                if (!f.IsPublic && f.GetCustomAttribute<SerializeField>() == null)
                    continue;
                object v;
                try { v = f.GetValue(target); }
                catch { continue; }
                if (v == null)
                    continue;
                if (v is EffectType et)
                    effects.Add(et);
                else if (v is IEnumerable<EffectType> ets)
                    foreach (EffectType e in ets) effects.Add(e);
                else if (v is Object o)
                    AddObject(o, prefabs, effects, depth, seen);
                else if (v is IEnumerable list && !(v is string))
                    foreach (object item in list)
                        if (item is Object io)
                            AddObject(io, prefabs, effects, depth, seen);
            }
        }
    }

    static void AddObject(Object o, HashSet<GameObject> prefabs, HashSet<EffectType> effects, int depth, HashSet<object> seen)
    {
        if (o == null)
            return;
        if (o is HeroSkillConfig cfg)
        {
            Collect(cfg, prefabs, effects, depth, seen); // 스킬 수치 프리팹 = 같은 깊이로 필드만
            return;
        }
        GameObject go = o as GameObject;
        if (go == null && o is Component c)
            go = c.gameObject;
        if (go == null || go.scene.IsValid()) // 씬 오브젝트(슬라임 몸 등)는 제외, 프리팹만
            return;
        if (!prefabs.Add(go) || depth + 1 >= SCAN_DEPTH)
            return;
        foreach (MonoBehaviour mb in go.GetComponentsInChildren<MonoBehaviour>(true))
            if (mb != null)
                Collect(mb, prefabs, effects, depth + 1, seen);
    }

    static IEnumerator Draw(HashSet<GameObject> prefabs, HashSet<EffectType> effects)
    {
        yield return null; // 장착이 끝난 다음 프레임
        Camera cam = Camera.main;
        Vector3 center = cam != null ? new Vector3(cam.transform.position.x, cam.transform.position.y, 0f) : Vector3.zero;
        SortingLayer[] layers = SortingLayer.layers;
        int lowestLayer = layers.Length > 0 ? layers[0].id : 0; // 목록 첫 번째 = 가장 먼저(뒤에) 그려짐

        var holder = new GameObject("HeroFxWarmup");
        holder.SetActive(false);
        holder.transform.position = center;
        holder.transform.localScale = Vector3.one * DRAW_SCALE;

        foreach (GameObject p in prefabs)
            if (p != null)
                Object.Instantiate(p, center, Quaternion.identity, holder.transform);
        EffectManager em = EffectManager.Instance;
        if (em != null)
            foreach (EffectType type in effects)
            {
                Effect ep = em.GetEffectPrefab(type);
                if (ep != null)
                    Object.Instantiate(ep.gameObject, center, Quaternion.identity, holder.transform);
            }

        StripLogic(holder);
        foreach (Renderer r in holder.GetComponentsInChildren<Renderer>(true))
        {
            r.sortingLayerID = lowestLayer;
            r.sortingOrder = short.MinValue;
        }
        holder.SetActive(true);
        foreach (ParticleSystem ps in holder.GetComponentsInChildren<ParticleSystem>(true))
        {
            ps.Play(false);
            ps.Emit(1);
        }

        // EffectManager 풀 채우기 (꺼낸 뒤 바로 끔 = 풀에 남음)
        if (em != null)
        {
            var made = new List<Effect>();
            foreach (EffectType type in effects)
                for (int i = 0; i < PREWARM_POOL; i++)
                {
                    Effect e = em.GetEffect(type);
                    if (e != null)
                        made.Add(e);
                }
            foreach (Effect e in made)
                e.gameObject.SetActive(false);
        }

        yield return null;
        yield return null;
        Object.Destroy(holder);
    }

    // 복사본이 게임에 영향을 주지 않게: 스크립트(Awake 전, 부모가 꺼져 있음)·충돌체·물리·소리 지움
    static void StripLogic(GameObject root)
    {
        // 오브젝트마다 뒤에 붙은 것부터 (RequireComponent로 필요한 쪽이 먼저 붙어 있음)
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
        {
            MonoBehaviour[] mbs = t.GetComponents<MonoBehaviour>();
            for (int i = mbs.Length - 1; i >= 0; i--)
                if (mbs[i] != null)
                    Object.DestroyImmediate(mbs[i]);
        }
        foreach (Collider2D c in root.GetComponentsInChildren<Collider2D>(true)) Object.DestroyImmediate(c);
        foreach (Rigidbody2D rb in root.GetComponentsInChildren<Rigidbody2D>(true)) Object.DestroyImmediate(rb);
        foreach (Collider c in root.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
        foreach (AudioSource a in root.GetComponentsInChildren<AudioSource>(true)) Object.DestroyImmediate(a);
    }
}
