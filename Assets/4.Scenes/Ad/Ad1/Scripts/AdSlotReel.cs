// (2026-12-17) 광고 전용: 씬에 붙는 스크립트는 Editor 폴더에 둘 수 없어서(Unity가 막음) 파일 전체를 UNITY_EDITOR로 감쌈 → 빌드(플레이어)에는 코드가 없음
#if UNITY_EDITOR
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-17 사용자) 광고 녹화용 슬롯머신 릴 1줄: 세로로 쌓인 칸(cells)이 아래로 흐르며 돌다가 목표 그림이 가운데에 멈춤
//   viewport(RectMask2D) 안에 칸 Image를 위→아래 순서로 cells에 넣음 (홀수 개 권장, 가운데 칸 = 결과). 광고 전용 = UNITY_EDITOR
public class AdSlotReel : MonoBehaviour
{
    public Image[] cells;              // 위 → 아래
    public float cellHeight = 170f;    // 칸 간격 (Canvas 단위)
    public float spinSpeed = 2600f;    // 도는 속도 (Canvas 단위/초)
    public float stopTime = 0.6f;      // 멈출 때 감속 시간
    public float stopOvershoot = 1.2f; // 멈출 때 살짝 지나쳤다 돌아오는 정도 (Ease OutBack, 0 = 없음)
    public GameObject resultGlow;      // 비워도 됨 (멈추면 켜짐)

    Sprite[] pool;
    Sprite queued;                     // 다음에 위로 돌아오는 칸에 넣을 그림 (멈출 때 목표)
    bool queuedPlaced;
    float offset;
    bool spinning;

    int Center => cells.Length / 2;
    public Image ResultCell => cells != null && cells.Length > 0 ? cells[Center] : null;
    public bool IsSpinning => spinning;

    public void Init(Sprite[] spritePool)
    {
        pool = spritePool;
        offset = 0f;
        if (cells == null)
            return;
        foreach (Image c in cells)
            SetSprite(c, RandomSprite());
        if (resultGlow != null)
            resultGlow.SetActive(false);
        Layout();
    }

    public void StartSpin()
    {
        spinning = true;
        queued = null;
        if (resultGlow != null)
            resultGlow.SetActive(false);
    }

    void Update()
    {
        if (spinning)
            Advance(spinSpeed * AdTime.Delta);
    }

    // target이 가운데 칸에 오도록 멈춤 (도는 중이어야 함)
    public IEnumerator StopOn(Sprite target)
    {
        if (cells == null || cells.Length == 0)
            yield break;
        queued = target != null ? target : RandomSprite(); // 결과가 없으면 아무 그림 (멈추지 않는 일 방지)
        queuedPlaced = false;
        while (!queuedPlaced)
            yield return null; // 목표 그림이 맨 위 칸으로 들어올 때까지 그대로 돎
        spinning = false;
        // 맨 위(0번) → 가운데(Center번)까지 남은 거리를 감속하며 이동
        float remain = Center * cellHeight - offset;
        float moved = 0f;
        for (float t = 0f; t < stopTime; t += AdTime.Delta)
        {
            float p = Mathf.Clamp01(t / stopTime);
            float want = remain * EaseOutBack(p);
            Advance(want - moved);
            moved = want;
            yield return null;
        }
        Advance(remain - moved + 0.01f); // 마지막 칸 넘김이 소수점 오차로 빠지지 않게 살짝 더
        offset = 0f;
        Layout();
        if (resultGlow != null)
            resultGlow.SetActive(true);
        RectTransform rc = ResultCell.rectTransform;
        rc.localScale = Vector3.one * 1.15f;
        for (float t = 0f; t < 0.15f; t += AdTime.Delta)
        {
            rc.localScale = Vector3.one * Mathf.Lerp(1.15f, 1f, t / 0.15f);
            yield return null;
        }
        rc.localScale = Vector3.one;
    }

    float EaseOutBack(float x)
    {
        float c1 = stopOvershoot;
        float c3 = c1 + 1f;
        return 1f + c3 * Mathf.Pow(x - 1f, 3f) + c1 * Mathf.Pow(x - 1f, 2f);
    }

    // 칸들을 아래로 d만큼 (음수 = 위로, 멈출 때 지나친 만큼 되돌림). 한 칸 넘게 내려가면 맨 아래 칸이 맨 위로
    void Advance(float d)
    {
        offset += d;
        while (offset >= cellHeight)
        {
            offset -= cellHeight;
            Image bottom = cells[cells.Length - 1];
            for (int i = cells.Length - 1; i > 0; i--)
                cells[i] = cells[i - 1];
            cells[0] = bottom;
            if (queued != null && !queuedPlaced)
            {
                SetSprite(bottom, queued);
                queuedPlaced = true;
            }
            else
                SetSprite(bottom, RandomSprite());
        }
        Layout();
    }

    void Layout()
    {
        for (int i = 0; i < cells.Length; i++)
        {
            if (cells[i] == null)
                continue;
            RectTransform rt = cells[i].rectTransform;
            rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, (Center - i) * cellHeight - offset);
        }
    }

    Sprite RandomSprite() => pool != null && pool.Length > 0 ? pool[Random.Range(0, pool.Length)] : null;

    static void SetSprite(Image img, Sprite s)
    {
        if (img == null)
            return;
        img.sprite = s;
        img.enabled = s != null;
        img.preserveAspect = true;
    }
}
#endif
