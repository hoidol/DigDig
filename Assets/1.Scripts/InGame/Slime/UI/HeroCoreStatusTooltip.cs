using TMPro;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-16 사용자) 아이템 줄(HeroCoreStatusBar) 칸을 누르면 뜨는 아이템 정보 말풍선 (wave·브레이크타임 공용, 게임은 안 멈춤)
//   씬 = BottomGameCanvas/Panel/ItemInfoTooltip (메뉴 Tools/Hero/Add Item Info Tooltip To Scene, 모양은 씬에서 직접 수정)
//   - 누른 칸 위에 뜸 (followSlot, 화면 가로 밖으로 안 나가게), 같은 칸을 다시 누르거나 다른 곳을 누르면 닫힘
//   - (2026-12-17 사용자) 마우스를 올리면 잠깐 보임(내리면 닫힘), 누르면 고정(다시 누르거나 다른 곳 = 닫힘)
//   - 칸의 아이템이 바뀌거나(버림·합성) 줄이 꺼지면(wave ↔ 브레이크) 닫힘
public class HeroCoreStatusTooltip : MonoBehaviour
{
    public Image gradeImage;      // 등급 색 (테두리·띠, 비워도 됨)
    public Image icon;
    public TMP_Text nameText;
    public TMP_Text gradeText;    // 비워도 됨
    public TMP_Text descText;

    [Tooltip("켜면 누른 칸 위로 옮김(gap). 끄면 씬에서 놓은 위치 그대로")]
    public bool followSlot = true;
    public float gap = 14f;
    [Tooltip("(2026-12-20 사용자) 화면 가로 끝과 띄우는 여백 (왼쪽 칸에서 열어도 끝에 붙지 않게)")]
    public float edgeMargin = 32f;

    HeroCoreStatusSlot owner;
    Item shown;
    int openFrame;
    bool pinned; // 눌러서 연 것 (마우스가 나가도 유지)

    public bool IsOpenFor(HeroCoreStatusSlot slot) => gameObject.activeSelf && owner == slot;

    // 누름: 고정돼 열려 있으면 닫고, 아니면(마우스로 잠깐 열린 것 포함) 고정해서 엶
    public void Toggle(HeroCoreStatusSlot slot)
    {
        if (IsOpenFor(slot) && pinned)
        {
            Close();
            return;
        }
        if (IsOpenFor(slot))
        {
            pinned = true;
            return;
        }
        Open(slot, true);
    }

    // 마우스 올림: 다른 칸이 고정돼 있으면 그대로 둠
    public void Hover(HeroCoreStatusSlot slot)
    {
        if (pinned && gameObject.activeSelf)
            return;
        Open(slot, false);
    }

    public void Unhover(HeroCoreStatusSlot slot)
    {
        if (!pinned && IsOpenFor(slot))
            Close();
    }

    public void Open(HeroCoreStatusSlot slot, bool pin = true)
    {
        Item item = slot != null ? slot.Item : null;
        if (item == null || item.Data == null)
            return;
        pinned = pin;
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
            gradeText.text = HeroCoreManager.GradeLabel(d);
            gradeText.color = gc;
        }
        if (nameText != null)
            nameText.text = d.Name;
        if (descText != null)
            descText.text = d.Description;
        // (2026-12-20 사용자) 칸 1개(슬라임 코어)면 연 단계를 순서대로: 단계 이름 · 이름 + 설명
        HeroCoreStatusBar bar = slot.Owner;
        if (bar != null && bar.singleSlot && bar.Shop != null && bar.Shop.OwnedCount > 0)
        {
            ItemSupply shop = bar.Shop;
            Item first = shop.GetOwnedItem(0);
            if (nameText != null && first != null && first.Data != null)
                nameText.text = first.Data.Name; // 제목 = 처음 연 코어(속성)
            if (descText != null)
            {
                var sb = new System.Text.StringBuilder();
                for (int i = 0; i < shop.OwnedCount; i++)
                {
                    ItemData sd = shop.GetOwnedItem(i)?.Data;
                    if (sd == null)
                        continue;
                    if (sb.Length > 0)
                        sb.Append("\n\n");
                    string label = StageLabel(sd, i);
                    string hex = ColorUtility.ToHtmlStringRGB(ElementHeroCores.ColorOf(sd) ?? ItemManager.GetGradeColor(sd.grade));
                    sb.Append($"<color=#{hex}><b>{label}</b></color>  <b>{sd.Name}</b>\n{sd.Description}");
                }
                descText.text = sb.ToString();
            }
        }

        gameObject.SetActive(true);
        transform.SetAsLastSibling();
        var rt = (RectTransform)transform;
        LayoutRebuilder.ForceRebuildLayoutImmediate(rt);
        if (followSlot)
            Place(rt, (RectTransform)slot.transform);
    }

    // 속성 코어 단계 = 개방·연마·개화·초월 (슬롯 Element·Branch·Infuse·Awaken), 그 밖 = 보유 순서 단계 → 없으면 등급 이름
    static string StageLabel(ItemData d, int index)
    {
        if (d is HeroCoreCardData c && HeroCoreManager.StageOf(c.wave) > 0)
            return HeroCoreManager.StageName(c.wave); // 받은 wave 기준 단계
        HeroCoreData e = d as HeroCoreData ?? (d as HeroCoreCardData)?.main;
        int stage = e != null && e.IsElementStage ? (int)e.slot - (int)HeroCoreSlot.Element + 1 : index + 1;
        return stage >= 1 && stage <= 4 ? TranslateManager.GetText($"Core_Stage{stage}") : HeroCoreManager.GradeLabel(d);
    }

    public void Close()
    {
        pinned = false;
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
        float x = Mathf.Clamp(local.x, pr.xMin + half + edgeMargin, pr.xMax - half - edgeMargin);
        rt.anchoredPosition = new Vector2(x - pr.center.x, local.y - pr.center.y + gap);
    }
}
