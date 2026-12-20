using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// (2026-12-16 사용자) HUD 아이템 줄(HeroCoreStatusBar)의 아이템 한 칸 (씬 템플릿에 붙임, 비어 있는 칸은 무시)
//   누르면 아이템 정보 말풍선 (HeroCoreStatusBar.OnSlotClick) — 눌림 판정 = hitArea(Raycast Target 켜진 그림)
//   (2026-12-17 사용자) 마우스를 올려도 말풍선 (내리면 닫힘, 누르면 고정)
public class HeroCoreStatusSlot : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler
{
    public Graphic hitArea;              // 눌림 판정 그림 (Raycast Target 켬, 비우면 칸 안 그림 중 Raycast Target 켜진 것)
    public RectTransform popTarget;      // 커졌다 작아질 부분 (비우면 이 오브젝트)
    public Image frame;                  // 등급 색으로 칠함
    public Image icon;
    public GameObject activeObject;      // 발동 중에만 켜짐 (빛 테두리 등)
    public Image activeFill;             // 발동 남은 비율 (Filled)
    public Image cooldownFill;           // 쿨타임 남은 비율 (Filled, 어두운 덮개)
    public TMP_Text timeText;            // 남은 초 (발동 중 우선, 없으면 쿨타임)
    public TMP_Text countText;           // 남은 횟수·카운터
    public GameObject countObject;       // 숫자 배경 (숫자 없으면 숨김, 비우면 countText만)

    Item item;
    public Item Item => item;
    public HeroCoreStatusBar Owner { get; set; }
    float lastSeenProc = -999f;
    float popStart = -999f;

    public void Bind(Item next)
    {
        if (next == item)
            return;
        item = next;
        popStart = -999f;
        if (popTarget != null)
            popTarget.localScale = Vector3.one;
        if (item == null)
            return;
        lastSeenProc = Owner != null ? Owner.ProcTimeFor(item) : item.LastProcTime; // 새로 붙은 아이템의 지난 발동은 안 튐
        if (icon != null)
        {
            icon.sprite = item.Data.icon;
            icon.enabled = icon.sprite != null;
        }
        if (frame != null) // (2026-12-20 사용자) 속성 각인 = 고른 속성 색 (불·물·금·땅·바람·번개), 그 밖 = 등급 색
            frame.color = ElementHeroCores.ColorOf(item.Data) ?? GradeColor(item.Data.grade);
    }

    public void Refresh(HeroCoreStatusBar bar)
    {
        ItemStatus st = item.GetStatus();

        if (activeObject != null && activeObject.activeSelf != st.IsActive)
            activeObject.SetActive(st.IsActive);
        if (activeFill != null)
        {
            activeFill.enabled = st.IsActive;
            activeFill.fillAmount = st.activeDuration > 0f ? Mathf.Clamp01(st.activeRemain / st.activeDuration) : 1f;
        }
        bool cooling = st.IsCooling && !st.IsActive;
        if (cooldownFill != null)
        {
            cooldownFill.enabled = cooling;
            cooldownFill.fillAmount = st.cooldownDuration > 0f ? Mathf.Clamp01(st.cooldownRemain / st.cooldownDuration) : 0f;
        }
        if (timeText != null)
        {
            float t = st.IsActive ? st.activeRemain : cooling ? st.cooldownRemain : 0f;
            timeText.text = t > 0f ? (t < 10f ? t.ToString("0.0") : Mathf.CeilToInt(t).ToString()) : "";
        }
        bool hasCount = !string.IsNullOrEmpty(st.count);
        if (countText != null)
            countText.text = hasCount ? st.count : "";
        if (countObject != null && countObject.activeSelf != hasCount)
            countObject.SetActive(hasCount);

        // 발동 → 통 튐
        float procTime = bar.ProcTimeFor(item); // (2026-12-20 사용자) 칸 1개면 어느 단계가 발동해도 튐
        if (procTime > lastSeenProc)
        {
            lastSeenProc = procTime;
            if (Time.unscaledTime - popStart >= bar.popMinInterval)
                popStart = Time.unscaledTime;
        }
        RectTransform target = popTarget != null ? popTarget : (RectTransform)transform;
        float p = bar.popDuration > 0f ? (Time.unscaledTime - popStart) / bar.popDuration : 1f;
        if (p < 1f)
        {
            // 빠르게 커졌다(앞 30%) 천천히 돌아옴
            float k = p < 0.3f ? p / 0.3f : 1f - (p - 0.3f) / 0.7f;
            k = Mathf.Sin(k * Mathf.PI * 0.5f);
            target.localScale = Vector3.one * Mathf.Lerp(1f, bar.popScale, k);
        }
        else if (target.localScale != Vector3.one)
            target.localScale = Vector3.one;
    }

    public void OnPointerClick(PointerEventData e)
    {
        if (Owner != null)
            Owner.OnSlotClick(this);
    }

    // 마우스만 (손가락은 누를 때도 Enter가 와서 제외)
    public void OnPointerEnter(PointerEventData e)
    {
        if (e.pointerId < 0 && Owner != null)
            Owner.OnSlotHover(this, true);
    }

    public void OnPointerExit(PointerEventData e)
    {
        if (e.pointerId < 0 && Owner != null)
            Owner.OnSlotHover(this, false);
    }

    public static Color GradeColor(ItemGrade g) => g switch
    {
        ItemGrade.Normal => new Color(0.62f, 0.8f, 0.6f),
        ItemGrade.Rare => new Color(0.35f, 0.62f, 1f),
        ItemGrade.Epic => new Color(0.75f, 0.45f, 1f),
        ItemGrade.Legend => new Color(1f, 0.68f, 0.2f),
        _ => Color.white,
    };
}
