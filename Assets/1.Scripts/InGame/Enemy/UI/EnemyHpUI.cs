using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 적 머리 위 체력바 하나. EnemyWorldCanvas 하위에 템플릿으로 하나 두면 적마다 복사해서 씀 (풀링)
// thumImage = 체력 비율만큼 채우는 바 이미지 (씬: HpBarBg > HpBar). Image Type이 Filled가 아니면 가로 Filled로 바꿔서 씀
public class EnemyHpUI : MonoBehaviour
{
    public Image thumImage;
    public TMP_Text hpText; // 선택. 있으면 현재 체력 숫자
    public Vector3 offset;  // 적 hpPoint 기준 추가 위치 (월드 단위)
    [Tooltip("(2026-12-07) 강적 면역 쉴드 중 머리 위 \"마법 면역\" (큰 체력바 Resources/UI/BigEnemyHpUI의 ImmuneText, 메뉴 Tools/Enemy/Create Immune Shield Effect가 만듦). 비우면 표시 안 함")]
    public TMP_Text immuneText;
    [Tooltip("(2026-12-07) 강적 면역 쉴드 쿨타임 바 (체력바 바로 아래 얇게, Filled 가로). 큰 체력바 BigEnemyHpUI의 GuardCooltime/Fill, 메뉴 Tools/Enemy/Add Guard Cooltime Bar To BigEnemyHpUI. 비우면 표시 안 함")]
    public Image guardCooltimeImage;
    [Tooltip("쿨타임 바 전체(바탕 포함). 강적이 아니면 숨김")]
    public GameObject guardCooltimeObject;
    StrongEnemyGuard.GuardType shownGuard = (StrongEnemyGuard.GuardType)(-1);

    public Enemy Target { get; private set; }
    RectTransform rect;
    Canvas canvas;

    void Awake()
    {
        rect = transform as RectTransform;
        canvas = GetComponentInParent<Canvas>();
        if (thumImage != null && thumImage.type != Image.Type.Filled)
        {
            thumImage.type = Image.Type.Filled;
            thumImage.fillMethod = Image.FillMethod.Horizontal;
            thumImage.fillOrigin = (int)Image.OriginHorizontal.Left;
        }
    }

    public void Bind(Enemy enemy)
    {
        Target = enemy;
        shownGuard = (StrongEnemyGuard.GuardType)(-1);
        gameObject.SetActive(true);
        Refresh();
        FollowTarget();
    }

    public void Unbind()
    {
        Target = null;
        gameObject.SetActive(false);
    }

    public void Refresh()
    {
        if (Target == null)
            return;
        float ratio = Target.MaxHp > 0 ? Mathf.Clamp01(Target.CurHp / Target.MaxHp) : 0f;
        if (thumImage != null)
            thumImage.fillAmount = ratio;
        if (hpText != null)
            hpText.text = Target.CurHp > 0 && Target.CurHp < 1 ? "1" : ((int)Target.CurHp).ToString();
    }

    // 적이 움직인 뒤 따라가도록 LateUpdate
    void LateUpdate()
    {
        if (Target == null) // Unbind 없이 적이 파괴됨 (Unity null)
        {
            if (!ReferenceEquals(Target, null))
                EnemyWorldCanvas.Instance.Release(Target);
            return;
        }
        if (!Target.gameObject.activeInHierarchy) // Deactivate를 거치지 않고 꺼짐
        {
            EnemyWorldCanvas.Instance.Release(Target);
            return;
        }
        FollowTarget();
        RefreshImmuneText();
        RefreshGuardCooltime();
    }

    // 쿨타임 바: 쉴드 중엔 가득, 아니면 다음 발동까지 차오름
    void RefreshGuardCooltime()
    {
        if (guardCooltimeImage == null)
            return;
        StrongEnemyGuard guard = Target != null ? StrongEnemyGuard.Get(Target) : null;
        bool show = guard != null && !StrongEnemyGuard.disabledForTest;
        GameObject obj = guardCooltimeObject != null ? guardCooltimeObject : guardCooltimeImage.gameObject;
        if (obj.activeSelf != show)
            obj.SetActive(show);
        if (!show)
            return;
        if (guardCooltimeImage.type != Image.Type.Filled)
        {
            guardCooltimeImage.type = Image.Type.Filled;
            guardCooltimeImage.fillMethod = Image.FillMethod.Horizontal;
            guardCooltimeImage.fillOrigin = (int)Image.OriginHorizontal.Left;
        }
        // (2026-12-08 사용자) 색은 항상 #7941F8 (쉴드 중엔 가득)
        guardCooltimeImage.fillAmount = guard.IsActive ? 1f : guard.ChargeProgress;
        guardCooltimeImage.color = GUARD_COOLTIME_COLOR;
    }
    static readonly Color GUARD_COOLTIME_COLOR = new Color32(0x79, 0x41, 0xF8, 0xFF);

    Vector3 immuneTextBaseScale;

    void RefreshImmuneText()
    {
        if (immuneText == null)
            return;
        if (immuneTextBaseScale == Vector3.zero) // (2026-12-08) 프리팹에서 정한 크기를 기준으로 (예전엔 1로 고정해 프리팹 Scale이 무시됐음)
            immuneTextBaseScale = immuneText.transform.localScale;
        StrongEnemyGuard guard = Target != null ? StrongEnemyGuard.Get(Target) : null;
        StrongEnemyGuard.GuardType type = guard != null ? guard.Active : StrongEnemyGuard.GuardType.None;
        if (type != shownGuard)
        {
            shownGuard = type;
            bool on = type != StrongEnemyGuard.GuardType.None;
            immuneText.gameObject.SetActive(on);
            if (on)
            {
                immuneText.text = StrongEnemyGuard.GetLabel(type);
                immuneText.color = Color.Lerp(StrongEnemyGuard.GetColor(type), Color.white, 0.25f);
                immuneText.transform.localScale = immuneTextBaseScale * 1.4f;
            }
        }
        if (immuneText.gameObject.activeSelf) // 켜질 때 튀어나왔다 돌아옴
            immuneText.transform.localScale = Vector3.MoveTowards(immuneText.transform.localScale, immuneTextBaseScale, Time.deltaTime * 3f * immuneTextBaseScale.x);
    }

    void FollowTarget()
    {
        Vector3 worldPos = Target.HpPoint.position + offset;
        if (canvas == null || canvas.renderMode == RenderMode.WorldSpace)
        {
            transform.position = worldPos;
            return;
        }
        // Screen Space 캔버스면 화면 좌표로 변환
        Camera cam = Camera.main;
        if (cam == null)
            return;
        Vector2 screen = cam.WorldToScreenPoint(worldPos);
        RectTransform parent = rect.parent as RectTransform;
        Camera uiCam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        if (parent != null && RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, screen, uiCam, out Vector2 local))
            rect.anchoredPosition = local;
    }
}
