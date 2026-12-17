// (2026-12-17) 광고 전용: 씬에 붙는 스크립트는 Editor 폴더에 둘 수 없어서(Unity가 막음) 파일 전체를 UNITY_EDITOR로 감쌈 → 빌드(플레이어)에는 코드가 없음
#if UNITY_EDITOR
using System.Collections;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-17 사용자) 광고 녹화용 슬롯머신: 아래에서 올라옴 → [스핀] → 릴이 왼쪽부터 멈춤 → 결과 그림이 칸으로 날아감 → 내려감
//   진행 순서는 Ad1(감독)이 정함. 여기는 모양·움직임만. 광고 전용 = UNITY_EDITOR. 씬: Ad1 AdCanvas/SlotMachine
public class AdSlotMachine : MonoBehaviour
{
    public RectTransform panel;         // 오르내릴 판 (비우면 자기 자신)
    public float hiddenY = -900f;       // 숨었을 때 판 anchoredPosition.y (화면 아래)
    public float shownY = 260f;         // 보일 때
    public float moveTime = 0.4f;
    public AdSlotReel[] reels;
    public Button spinButton;           // 비워도 됨 (없으면 바로 돎)
    public float reelStartInterval = 0.08f;
    public float reelStopInterval = 0.45f;
    public Image flyIconTemplate;       // 결과 그림이 칸으로 날아갈 때 복사해 쓰는 그림 (꺼 둔 템플릿)
    public float flyTime = 0.55f;
    [Tooltip("손가락으로 끌어 놓을 때 걸리는 시간 (실제 시간)")] public float dragTime = 0.8f;

    bool spinPressed;
    RectTransform Panel => panel != null ? panel : (RectTransform)transform;
    public RectTransform SpinRect => spinButton != null ? (RectTransform)spinButton.transform : null;
    public bool SpinPressed => spinPressed;

    void Awake()
    {
        if (spinButton != null)
            spinButton.onClick.AddListener(PressSpin);
        if (flyIconTemplate != null)
            flyIconTemplate.gameObject.SetActive(false);
        if (!opened)
            gameObject.SetActive(false);
    }

    bool opened;

    public IEnumerator Show(Sprite[] pool)
    {
        opened = true;
        spinPressed = false;
        gameObject.SetActive(true);
        if (spinButton != null)
            spinButton.interactable = true;
        foreach (AdSlotReel r in reels)
            r.Init(pool);
        RectTransform p = Panel;
        p.DOKill();
        p.anchoredPosition = new Vector2(p.anchoredPosition.x, hiddenY);
        SoundManager.Play(SFXType.PopupOpen);
        yield return Fit(p.DOAnchorPosY(shownY, moveTime).SetEase(Ease.OutBack).SetUpdate(true)).WaitForCompletion();
    }

    public void PressSpin()
    {
        if (spinPressed)
            return;
        spinPressed = true;
        if (spinButton != null)
        {
            spinButton.interactable = false;
            spinButton.transform.DOKill();
            spinButton.transform.localScale = Vector3.one;
            Fit(spinButton.transform.DOPunchScale(Vector3.one * -0.12f, 0.25f, 4).SetUpdate(true));
        }
    }

    public IEnumerator Spin(Sprite[] results, float spinHold)
    {
        SoundManager.Play(SFXType.DrawItemRoll);
        for (int i = 0; i < reels.Length; i++)
        {
            reels[i].StartSpin();
            yield return AdTime.Wait(reelStartInterval);
        }
        yield return AdTime.Wait(spinHold);
        for (int i = 0; i < reels.Length; i++)
        {
            Sprite target = results != null && i < results.Length ? results[i] : null;
            if (i < reels.Length - 1)
                StartCoroutine(reels[i].StopOn(target));
            else
                yield return reels[i].StopOn(target);
            SoundManager.Play(SFXType.CardFlip);
            if (i < reels.Length - 1)
                yield return AdTime.Wait(reelStopInterval);
        }
        SoundManager.Play(SFXType.DrawItemSuccess);
    }

    // reelIdx 결과 그림을 게임 월드 위치(칸)로 날림. 도착하면 끝
    public IEnumerator FlyToWorld(int reelIdx, Vector3 worldPos)
    {
        if (flyIconTemplate == null || reelIdx < 0 || reelIdx >= reels.Length || reels[reelIdx].ResultCell == null)
            yield break;
        Image from = reels[reelIdx].ResultCell;
        Canvas canvas = GetComponentInParent<Canvas>().rootCanvas;
        RectTransform canvasRect = (RectTransform)canvas.transform;
        Camera uiCam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        Camera gameCam = Camera.main;

        Image icon = Instantiate(flyIconTemplate, canvasRect);
        icon.gameObject.SetActive(true);
        icon.sprite = from.sprite;
        icon.preserveAspect = true;
        RectTransform rt = icon.rectTransform;
        rt.position = from.rectTransform.position;
        rt.localScale = Vector3.one;

        Vector3 start = rt.position;
        for (float t = 0f; t < flyTime; t += AdTime.Delta)
        {
            Vector3 end = start;
            if (gameCam != null)
            {
                Vector2 screen = gameCam.WorldToScreenPoint(worldPos);
                RectTransformUtility.ScreenPointToWorldPointInRectangle(canvasRect, screen, uiCam, out end);
            }
            float p = t / flyTime;
            float e = p * p * (3f - 2f * p);
            // 위로 살짝 휘며 날아감
            Vector3 pos = Vector3.Lerp(start, end, e);
            pos += Vector3.up * Mathf.Sin(p * Mathf.PI) * canvasRect.lossyScale.y * 220f;
            rt.position = pos;
            rt.localScale = Vector3.one * Mathf.Lerp(1f, 0.6f, e);
            yield return null;
        }
        Destroy(icon.gameObject);
    }

    // (2026-12-17 사용자) reelIdx 결과 그림을 손가락이 눌러 게임 월드 위치(칸)까지 끌고 감 → 손을 떼면 끝
    public IEnumerator DragToWorld(int reelIdx, Vector3 worldPos, AdFinger finger)
    {
        if (finger == null)
        {
            yield return FlyToWorld(reelIdx, worldPos);
            yield break;
        }
        if (flyIconTemplate == null || reelIdx < 0 || reelIdx >= reels.Length || reels[reelIdx].ResultCell == null)
            yield break;
        Image from = reels[reelIdx].ResultCell;
        Canvas canvas = GetComponentInParent<Canvas>().rootCanvas;
        RectTransform canvasRect = (RectTransform)canvas.transform;
        Camera uiCam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        Camera gameCam = Camera.main;

        Image icon = Instantiate(flyIconTemplate, canvasRect);
        icon.gameObject.SetActive(true);
        icon.sprite = from.sprite;
        icon.preserveAspect = true;
        RectTransform rt = icon.rectTransform;
        rt.position = from.rectTransform.position;
        rt.localScale = Vector3.one;
        if (finger.transform.parent == canvasRect)
            rt.SetSiblingIndex(finger.transform.GetSiblingIndex()); // 손가락 바로 아래

        // 누르기: 손가락이 그림을 잡고 그림이 살짝 커짐
        finger.Hold(rt);
        for (float t = 0f; t < 0.3f; t += AdTime.Delta)
        {
            rt.localScale = Vector3.one * Mathf.Lerp(1f, 1.15f, t / 0.3f);
            yield return null;
        }
        SoundManager.Play(SFXType.DragDrop);
        // 끌기: 곧게 칸까지 (카메라가 움직여도 칸을 따라감)
        Vector3 start = rt.position;
        for (float t = 0f; t < dragTime; t += AdTime.Delta)
        {
            Vector3 end = start;
            if (gameCam != null)
            {
                Vector2 screen = gameCam.WorldToScreenPoint(worldPos);
                RectTransformUtility.ScreenPointToWorldPointInRectangle(canvasRect, screen, uiCam, out end);
            }
            float p = t / dragTime;
            float e = p * p * (3f - 2f * p);
            rt.position = Vector3.Lerp(start, end, e);
            rt.localScale = Vector3.one * Mathf.Lerp(1.15f, 0.85f, e);
            yield return null;
        }
        // 놓기
        Destroy(icon.gameObject);
        yield return finger.Release();
    }

    // 슬롯 트윈은 광고 연출 속도(AdTime, 슬롯만 빠르게)를 따름. DOTween 전역 배율(= 게임 속도)을 빼고 맞춤
    static Tween Fit(Tween t)
    {
        t.timeScale = AdTime.Speed / Mathf.Max(0.01f, DOTween.timeScale);
        return t;
    }

    public IEnumerator Hide()
    {
        RectTransform p = Panel;
        p.DOKill();
        yield return Fit(p.DOAnchorPosY(hiddenY, moveTime).SetEase(Ease.InBack).SetUpdate(true)).WaitForCompletion();
        gameObject.SetActive(false);
        opened = false;
    }
}
#endif
