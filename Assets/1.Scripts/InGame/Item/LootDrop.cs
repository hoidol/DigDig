using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

// (2026-12-16 사용자) 전리품 상자: 보급 적을 잡으면 그 자리에 상자가 튀어나와 떨어짐 → 누르거나 3초 뒤 열림 → 전리품 창(LootCanvas)
//   프리팹 = Resources/Item/LootDrop (메뉴 Tools/InGame/Create Loot Drop, 없을 때만 만듦 → 이후엔 프리팹을 직접 고치면 됨)
//   싱글: 전리품 창은 브레이크타임에만 열 수 있음 → wave 중에 떨어진 상자는 기다리다가 브레이크타임이 되면 3초를 셈
//   (2026-12-18 사용자) 멀티: wave 중에도 열 수 있음 → 떨어지고 3초 뒤(또는 누르면) 바로 열림
//     (룬 보상·레벨업 창이 열려 있는 동안은 세지 않음). wave 중에 누르면 "열기 예약" → 열 수 있게 되면 바로 열림
//   상자가 남아 있는 동안 다른 곳의 자동 열기(ItemSupplySystem.TryOpen)는 멈춤 → 상자가 열 때 대신 부름
public class LootDrop : MonoBehaviour
{
    public const string PREFAB_PATH = "Item/LootDrop";
    public const float AUTO_OPEN_DELAY = 3f;

    public Transform body;           // 튀어오르고 흔들리는 그림 (비우면 자기 자신)
    public float tapRadius = 0.7f;   // 누름 판정 반지름 (월드)
    public float jumpPower = 1.2f;   // 떨어질 때 튀어오르는 높이
    public float dropTime = 0.55f;
    public Vector2 dropOffset = new Vector2(0.35f, -0.15f); // 처치 자리에서 옆으로 떨어지는 거리

    static readonly List<LootDrop> active = new List<LootDrop>();
    public static bool HasWaiting
    {
        get
        {
            active.RemoveAll(d => d == null);
            return active.Count > 0;
        }
    }

    float waitTime;
    bool landed, opening, openRequested;
    Vector3 bodyBaseScale;

    public static void Spawn(Vector3 position)
    {
        GameObject prefab = Resources.Load<GameObject>(PREFAB_PATH);
        if (prefab == null)
        {
            Debug.LogWarning($"[LootDrop] Resources/{PREFAB_PATH} 없음 → 메뉴 Tools/InGame/Create Loot Drop. 상자 없이 바로 창 열기");
            return;
        }
        Instantiate(prefab, position, Quaternion.identity).GetComponent<LootDrop>()?.Begin();
    }

    void Begin()
    {
        if (body == null)
            body = transform;
        active.Add(this);
        bodyBaseScale = body.localScale;
        Vector3 target = transform.position + (Vector3)dropOffset;
        body.localScale = bodyBaseScale * 0.3f;
        body.DOScale(bodyBaseScale, dropTime * 0.6f).SetEase(Ease.OutBack).SetLink(gameObject);
        transform.DOJump(target, jumpPower, 1, dropTime).SetEase(Ease.Linear).SetLink(gameObject).OnComplete(() =>
        {
            landed = true;
            body.DOPunchScale(new Vector3(0.25f, -0.2f, 0f), 0.3f, 6, 0.6f).SetLink(gameObject);
        });
    }

    void OnDestroy() => active.Remove(this);

    static bool CanOpenNow => ItemSupplySystem.CanOpenWindow();

    void Update()
    {
        if (!landed || opening)
            return;
        // 기다리는 동안 살짝 통통 (누를 수 있다는 표시)
        float bob = 1f + Mathf.Sin(Time.time * 6f) * 0.05f;
        body.localScale = new Vector3(bodyBaseScale.x * bob, bodyBaseScale.y / bob, bodyBaseScale.z);

        if (Input.GetMouseButtonDown(0) && IsTapped())
        {
            openRequested = true;
            if (!CanOpenNow)
                body.DOPunchRotation(new Vector3(0, 0, 15f), 0.3f, 8, 0.5f).SetLink(gameObject); // 아직 못 엶: 흔들기만
        }
        if (!CanOpenNow)
            return;
        waitTime += Time.deltaTime;
        if (openRequested || waitTime >= AUTO_OPEN_DELAY)
            Open();
    }

    bool IsTapped()
    {
        Camera cam = Camera.main;
        if (cam == null)
            return false;
        if (MinionFieldController.Instance != null && MinionFieldController.Instance.IsPointerOverUI())
            return false;
        Vector3 p = cam.ScreenToWorldPoint(Input.mousePosition);
        p.z = 0f;
        Vector3 c = body.position;
        c.z = 0f;
        return Vector2.Distance(p, c) <= tapRadius;
    }

    void Open()
    {
        opening = true;
        active.Remove(this);
        SoundManager.Play(SFXType.ChestOpen);
        body.DOKill();
        Sequence seq = DOTween.Sequence().SetLink(gameObject);
        seq.Append(body.DOScale(bodyBaseScale * 1.35f, 0.15f).SetEase(Ease.OutQuad));
        seq.Append(body.DOScale(Vector3.zero, 0.15f).SetEase(Ease.InBack));
        seq.OnComplete(() =>
        {
            ItemSupplySystem.TryOpen();
            Destroy(gameObject);
        });
    }
}
