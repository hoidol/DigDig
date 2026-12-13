using System.Collections.Generic;
using UnityEngine;

// (2026-12-08 사용자) 적 경로 위에 까는 진화 스킬 그림·범위를 씬에서 직접 배치 (지금 = 토리 진화 트리 넝쿨, key "ToryVine")
// - InGame 씬에 템플릿 하나(sceneTemplate 체크)를 두면 시작 때 숨기고, 스킬을 쓸 때마다 복사해 길 가운데에 놓음
// - 자식 Hor(가로 길) / Ver(세로 길) 중 길 방향 하나만 켬, 각자의 BoxCollider2D(Trigger) = 피해·효과 범위
// - 그림(넝쿨 타일 등)은 Hor·Ver 아래에 직접 배치 → 모양·크기·개수는 씬에서 수정
// (2026-12-12 사용자) 프리팹으로도 씀: Spawn(prefab, …) — 프리팹이 있으면 씬 템플릿보다 먼저
// 마그미 마그마 길은 같은 방식의 Hellfire(별도 스크립트) 사용
public class PathSkillArea : MonoBehaviour
{
    [Tooltip("스킬 구분 (코드가 이 key로 템플릿을 찾음)")] public string key;
    [Tooltip("씬에 놓은 템플릿 (시작 때 숨기고 복사해서 씀)")] public bool sceneTemplate;
    public Transform hor, ver;

    static readonly Dictionary<string, PathSkillArea> templates = new Dictionary<string, PathSkillArea>();

    public static PathSkillArea GetTemplate(string key) =>
        key != null && templates.TryGetValue(key, out PathSkillArea t) && t != null ? t : null;

    void Awake()
    {
        if (!sceneTemplate)
            return;
        if (GetTemplate(key) == null)
        {
            templates[key] = this;
            gameObject.SetActive(false);
        }
        else if (GetTemplate(key) != this)
            sceneTemplate = false; // 복사본
    }

    // 템플릿을 복사해 center에 놓고 길 방향 범위만 켬 (템플릿이 없으면 null)
    public static PathSkillArea Spawn(string key, Vector2 center, bool vertical)
    {
        PathSkillArea template = GetTemplate(key);
        if (template == null)
            return null;
        PathSkillArea area = Instantiate(template, center, template.transform.rotation);
        area.sceneTemplate = false;
        area.Box = area.UseAxis(vertical);
        area.gameObject.SetActive(true);
        return area;
    }

    // (2026-12-12 사용자) 프리팹에서 바로 복사 (토리 넝쿨 = 3.Prefabs/Minion/Parts/ToryVine, ToryEvolutionConfig.areaPrefab)
    public static PathSkillArea Spawn(GameObject prefab, Vector2 center, bool vertical)
    {
        if (prefab == null || prefab.GetComponent<PathSkillArea>() == null)
            return null;
        GameObject go = Instantiate(prefab, center, prefab.transform.rotation);
        PathSkillArea area = go.GetComponent<PathSkillArea>();
        area.sceneTemplate = false;
        area.Box = area.UseAxis(vertical);
        go.SetActive(true);
        return area;
    }

    public BoxCollider2D Box { get; private set; }

    BoxCollider2D UseAxis(bool vertical)
    {
        Transform h = hor != null ? hor : transform.Find("Hor");
        Transform v = ver != null ? ver : transform.Find("Ver");
        if (h != null) h.gameObject.SetActive(!vertical);
        if (v != null) v.gameObject.SetActive(vertical);
        Transform use = vertical ? v : h;
        return use != null ? use.GetComponent<BoxCollider2D>() : null;
    }

    // 적 몸통(충돌 범위)이 상자와 겹치면 true
    public static bool Overlaps(BoxCollider2D box, Enemy e)
    {
        Vector2 p = e.transform.position;
        if (box.OverlapPoint(p))
            return true;
        Vector2 c = box.ClosestPoint(p);
        return (e.ClosestBodyPoint(c) - c).sqrMagnitude < 0.0001f;
    }
}
