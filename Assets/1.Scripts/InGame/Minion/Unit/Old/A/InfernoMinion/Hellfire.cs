using System.Collections.Generic;
using UnityEngine;

// 지옥 슬라임의 지옥불 영역: from ~ to 두 점의 가운데에 놓는 직사각형
// - 크기·모양은 프리팹 그대로 (기본 = 가로로 넓은 모양). 스케일은 바꾸지 않음
// - 두 점이 세로로 놓여 있으면(세로 차이가 더 크면) rotation z = 90으로 세로 설치, 아니면 0
// - 피해 판정은 InfernoMinion이 GetEnemies로 그때그때 확인 → 영역을 벗어난 적은 바로 피해 대상에서 빠짐
// 프리팹: SpriteRenderer(자신 또는 자식)의 크기가 피해 영역 (가로 기준)
public class Hellfire : MonoBehaviour
{
    // (2026-12-08 사용자) 마그미(불똥이 진화) 마그마 길 = InGame 씬에 놓인 Hellfire를 템플릿으로 복사해 씀 (FlameEvolution)
    //   씬 템플릿 = 체크한 오브젝트 1개, 시작 때 숨김. 자식 Hor(가로)·Ver(세로) BoxCollider2D = 피해 범위 (길 방향으로 하나만 켬)
    [Tooltip("씬에 놓은 마그미 마그마 길 템플릿 (시작 때 숨기고 복사해서 씀)")] public bool sceneTemplate;
    public static Hellfire SceneTemplate { get; private set; }
    public Transform hor, ver;

    void Awake()
    {
        if (!sceneTemplate)
            return;
        if (SceneTemplate == null)
        {
            SceneTemplate = this;
            gameObject.SetActive(false);
        }
        else if (SceneTemplate != this)
            sceneTemplate = false; // 복사본
    }

    // 길 방향(가로/세로)에 맞는 쪽만 켬. Hor/Ver가 있으면 true (= 돌리지 않음), 범위 = 켠 쪽 BoxCollider2D (없으면 null → 길 폭 판정)
    // (2026-12-12 사용자) Hor/Ver에 BoxCollider2D가 없어도 돌리지 않음 (이전: 상자가 없으면 예전 프리팹으로 보고 세로일 때 90° 돌림)
    public bool UseAxis(bool vertical, out BoxCollider2D box)
    {
        box = null;
        Transform h = hor != null ? hor : transform.Find("Hor");
        Transform v = ver != null ? ver : transform.Find("Ver");
        if (h == null || v == null)
            return false;
        h.gameObject.SetActive(!vertical);
        v.gameObject.SetActive(vertical);
        box = (vertical ? v : h).GetComponent<BoxCollider2D>();
        return true;
    }
    Vector2 center;
    Vector2 baseSize; // 회전 0(가로) 기준 월드 크기
    float angle;
    bool sizeReady;

    void InitSize()
    {
        if (sizeReady)
            return;
        sizeReady = true;

        Quaternion prevRot = transform.rotation;
        transform.rotation = Quaternion.identity;
        SpriteRenderer sr = GetComponentInChildren<SpriteRenderer>(true);
        baseSize = sr != null ? (Vector2)sr.bounds.size : (Vector2)transform.lossyScale;
        transform.rotation = prevRot;
    }

    public void Set(Vector2 from, Vector2 to)
    {
        InitSize();

        Vector2 diff = to - from;
        bool vertical = Mathf.Abs(diff.y) > Mathf.Abs(diff.x);
        center = (from + to) * 0.5f;
        angle = vertical ? 90f : 0f;

        transform.position = center;
        transform.rotation = Quaternion.Euler(0, 0, angle);
        gameObject.SetActive(true);
    }

    public void Hide()
    {
        gameObject.SetActive(false);
    }

    // 지옥불이 보이는 동안 루프 소리 (숨김·삭제 시 OnDisable로 끔)
    void OnEnable()
    {
        SoundManager.SetLoop(SFXType.InfernoLoop, this, true);
    }

    void OnDisable()
    {
        SoundManager.SetLoop(SFXType.InfernoLoop, this, false);
    }

    public List<IHittable> GetEnemies(LayerMask layerMask)
    {
        List<IHittable> result = new List<IHittable>();
        foreach (Collider2D col in Physics2D.OverlapBoxAll(center, baseSize, angle, layerMask))
        {
            if (col.TryGetComponent(out IHittable h))
                result.Add(h);
        }
        return result;
    }
}
