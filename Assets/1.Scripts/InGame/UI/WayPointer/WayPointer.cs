using UnityEngine.UI;
using UnityEngine;
using Cysharp.Threading.Tasks;
using System;
using TMPro;
public class WayPointer : MonoBehaviour
{
    Camera mainCamera;
    public GameObject rootTr;

    public IWayPointerTarget wayPointerTarget;
    public Transform directionTr;
    public Image thumImage;
    // public Image timerImage;
    public TMP_Text distanceText;

    bool isPlayingEffect;

    [SerializeField] float screenEdgeMargin = 150f;
    [SerializeField] float minScaleDistance = 5f;
    [SerializeField] float maxScaleDistance = 20f;

    void Awake()
    {
        mainCamera = Camera.main;
    }

    public void Show(IWayPointerTarget target, bool effect = false, float delay = 0)
    {
        wayPointerTarget = target;
        rootTr.SetActive(false);
        if (effect)
            PlayEffect(delay).Forget();
    }

    async UniTaskVoid PlayEffect(float delay)
    {
        isPlayingEffect = true;
        rootTr.SetActive(true);

        Vector3 centerScreen = new(mainCamera.pixelRect.center.x, mainCamera.pixelRect.center.y, 1f);
        Vector3 centerWorld = mainCamera.ScreenToWorldPoint(centerScreen);
        centerWorld.z = 0f;
        transform.position = centerWorld;

        var token = this.GetCancellationTokenOnDestroy();
        await UniTask.Delay(TimeSpan.FromSeconds(delay), cancellationToken: token);

        float duration = 0.4f;
        float elapsed = 0f;
        Vector3 fromPos = centerWorld;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            Vector3 toPos = CalcPointerWorldPos();
            transform.position = Vector3.Lerp(fromPos, toPos, elapsed / duration);
            await UniTask.Yield(cancellationToken: token);
        }

        isPlayingEffect = false;
    }

    Vector3 CalcPointerWorldPos()
    {
        Vector3 screenPos = mainCamera.WorldToScreenPoint(wayPointerTarget.Transform.position);
        Rect view = mainCamera.pixelRect; // 넓은 화면은 가운데 9:16 (LetterBoxer)
        screenPos.x = Mathf.Clamp(screenPos.x, view.xMin + screenEdgeMargin, view.xMax - screenEdgeMargin);
        screenPos.y = Mathf.Clamp(screenPos.y, view.yMin + screenEdgeMargin, view.yMax - screenEdgeMargin);
        Vector3 world = mainCamera.ScreenToWorldPoint(screenPos);
        world.z = 0f;
        return world;
    }

    void Update()
    {
        if (wayPointerTarget == null) return;

        // timerImage.fillAmount = wayPointerTarget.CurTimer / wayPointerTarget.MaxTime;
        thumImage.sprite = wayPointerTarget.GetThum();
        float distance = Vector2.Distance(Vector2.zero, wayPointerTarget.Transform.position);
        distanceText.text = $"{distance:F1}M";

        // float scaleT = Mathf.InverseLerp(minScaleDistance, maxScaleDistance, distance);
        // transform.localScale = Vector3.one * Mathf.Lerp(1f, 0.2f, scaleT);

        Vector3 toPos = wayPointerTarget.Transform.position;
        Vector3 fromPos = mainCamera.transform.position;
        fromPos.z = 0;
        Vector3 dir = (toPos - fromPos).normalized;
        float angle = Util.GetAngleFromVector(dir);
        directionTr.localEulerAngles = new Vector3(0, 0, angle);

        if (isPlayingEffect) return;

        float borderSize = 0; //-150f;
        Vector3 targetPosScreenPoint = mainCamera.WorldToScreenPoint(wayPointerTarget.Transform.position);
        Rect view = mainCamera.pixelRect;
        bool isOffScreen = targetPosScreenPoint.x <= view.xMin + borderSize ||
            targetPosScreenPoint.x >= view.xMax - borderSize ||
            targetPosScreenPoint.y <= view.yMin + borderSize ||
            targetPosScreenPoint.y >= view.yMax - borderSize;

        if (isOffScreen)
        {
            rootTr.SetActive(true);
            transform.position = CalcPointerWorldPos();
        }
        else
        {
            rootTr.SetActive(false);
        }
    }
}
