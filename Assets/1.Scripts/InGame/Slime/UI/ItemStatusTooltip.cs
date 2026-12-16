using TMPro;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-16 사용자) 아이템 줄(ItemStatusBar) 칸을 누르면 뜨는 아이템 정보 말풍선 (wave·브레이크타임 공용, 게임은 안 멈춤)
//   씬 = BottomGameCanvas/Panel/ItemInfoTooltip (메뉴 Tools/Hero/Add Item Info Tooltip To Scene, 모양은 씬에서 직접 수정)
//   - 누른 칸 위에 뜸 (followSlot, 화면 가로 밖으로 안 나가게), 같은 칸을 다시 누르거나 다른 곳을 누르면 닫힘
//   - 칸의 아이템이 바뀌거나(버림·합성) 줄이 꺼지면(wave ↔ 브레이크) 닫힘
public class ItemStatusTooltip : MonoBehaviour
{
    public Image gradeImage;      // 등급 색 (테두리·띠, 비워도 됨)
    public Image icon;
    public TMP_Text nameText;
    public TMP_Text gradeText;    // 비워도 됨
    public TMP_Text descText;

    [Tooltip("켜면 누른 칸 위로 옮김(gap). 끄면 씬에서 놓은 위치 그대로")]
    public bool followSlot = true;
    public float gap = 14f;

    ItemStatusSlot owner;
    Item shown;
    int openFrame;

    public bool IsOpenFor(ItemStatusSlot slot) => gameObject.activeSelf && owner == slot;

    public void Toggle(ItemStatusSlot slot)
    {
        if (IsOpenFor(slot))
        {
            Close();
            return;
        }
        Open(slot);
    }

    public void Open(ItemStatusSlot slot)
    {
        Item item = slot != null ? slot.Item : null;
        if (item == null || item.Data == null)
            return;
        owner = slot;
        shown = item;
        openFrame = Time.frameCount;
        ItemData d = item.Data;
        if (icon != null)
        {
            icon.sprite = d.icon;
            icon.enabled = d.icon != null;
        }
        Color gc = ItemManager.GetGradeColor(d.grade);
        if (gradeImage != null)
            gradeImage.color = gc;
        if (gradeText != null)
        {
            gradeText.text = ItemManager.GetGradeName(d.grade);
            gradeText.color = gc;
        }
        if (nameText != null)
            nameText.text = d.Name;
        if (descText != null)
            descText.text = d.Description;

        gameObject.SetActive(true);
        transform.SetAsLastSibling();
        var rt = (RectTransform)transform;
        LayoutRebuilder.ForceRebuildLayoutImmediate(rt);
        if (followSlot)
            Place(rt, (RectTransform)slot.transform);
    }

    public void Close()
    {
        owner = null;
        shown = null;
        if (gameObject.activeSelf)
            gameObject.SetActive(false);
    }

    void Update()
    {
        if (owner == null || !owner.isActiveAndEnabled || owner.Item != shown)
        {
            Close();
            return;
        }
        // 다른 곳을 누르면 닫힘 (누른 칸 위는 칸의 클릭이 닫음 = 토글)
        if (Time.frameCount != openFrame && Input.GetMouseButtonDown(0)
            && !RectTransformUtility.RectangleContainsScreenPoint((RectTransform)owner.transform, Input.mousePosition, EventCamera()))
            Close();
    }

    Camera EventCamera()
    {
        Canvas c = GetComponentInParent<Canvas>();
        return c != null && c.renderMode != RenderMode.ScreenSpaceOverlay ? c.worldCamera : null;
    }

    // 누른 칸 위 가운데 (아래 가운데 기준), 부모 가로 범위 밖으로 안 나가게
    void Place(RectTransform rt, RectTransform slotRt)
    {
        var parent = rt.parent as RectTransform;
        if (parent == null)
            return;
        var corners = new Vector3[4];
        slotRt.GetWorldCorners(corners); // 1 왼위, 2 오른위
        Vector2 local = parent.InverseTransformPoint((corners[1] + corners[2]) * 0.5f);
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0f);
        Rect pr = parent.rect;
        float half = rt.rect.width * 0.5f;
        float x = Mathf.Clamp(local.x, pr.xMin + half + 8f, pr.xMax - half - 8f);
        rt.anchoredPosition = new Vector2(x - pr.center.x, local.y - pr.center.y + gap);
    }
}
