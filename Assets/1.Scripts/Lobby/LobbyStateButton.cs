using DG.Tweening;
using UnityEngine;
using Lobby;
using UnityEngine.UI;

// 로비 하단 탭 버튼 (상점·미니언·배틀·용사)
// (2026-12-24 사용자: 로비 UI 개편) 선택 표시를 씬에서 정함 — useStyle 끔(기본) = 예전처럼 bgImage 색만(activeColor / 회색)
//   useStyle 켬: bgImage 색 = selectedColor/normalColor, selectedObjects 켬·normalObjects 끔(글씨·빛·밑줄 등),
//   textTints·iconTints = 선택/아닐 때 글씨·아이콘 색, icon = 선택이면 iconSelectedScale배 + iconSelectedLift만큼 위로,
//   layoutElement = 선택 탭 flexibleWidth(넓어짐). 후보 = Tools/UI/UI Picker "로비 공통 틀" (LobbyFrameCandidates)
public class LobbyStateButton : ButtonUI
{
    public LobbyState state;
    public Image bgImage;

    [Header("선택 표시 (켜면 아래 값 사용)")]
    public bool useStyle;
    public Color selectedColor = Color.white;
    public Color normalColor = Color.gray;
    public GameObject[] selectedObjects;
    public GameObject[] normalObjects;
    public Graphic[] textTints;
    public Color selectedTextColor = Color.white;
    public Color normalTextColor = Color.white;
    public Graphic[] iconTints;
    public Color selectedIconColor = Color.white;
    public Color normalIconColor = Color.white;
    public RectTransform icon;
    public float iconSelectedScale = 1f;
    public float iconSelectedLift;
    public LayoutElement layoutElement;
    public float selectedFlexibleWidth = 1f;
    public float animTime = 0.15f;

    Vector2 iconBasePos;
    bool iconBaseSet;
    bool? shownSelected;

    public override void Awake()
    {
        base.Awake();
        if (icon != null)
        {
            iconBasePos = icon.anchoredPosition;
            iconBaseSet = true;
        }
    }

    public virtual void UpdateButton()
    {
        bool selected = LobbyManager.Instance.lobbyState == state;
        if (!useStyle)
        {
            bgImage.color = selected ? ColorSetting.activeColor : Color.gray;
            return;
        }
        bool animate = shownSelected.HasValue && shownSelected.Value != selected && isActiveAndEnabled;
        shownSelected = selected;
        if (bgImage != null)
            bgImage.color = selected ? selectedColor : normalColor;
        if (selectedObjects != null)
            foreach (GameObject go in selectedObjects)
                if (go != null)
                    go.SetActive(selected);
        if (normalObjects != null)
            foreach (GameObject go in normalObjects)
                if (go != null)
                    go.SetActive(!selected);
        Tint(textTints, selected ? selectedTextColor : normalTextColor);
        Tint(iconTints, selected ? selectedIconColor : normalIconColor);
        float t = animate ? animTime : 0f;
        if (icon != null)
        {
            if (!iconBaseSet)
            {
                iconBasePos = icon.anchoredPosition;
                iconBaseSet = true;
            }
            icon.DOKill();
            Vector2 pos = iconBasePos + new Vector2(0, selected ? iconSelectedLift : 0);
            float scale = selected ? iconSelectedScale : 1f;
            if (t > 0)
            {
                icon.DOAnchorPos(pos, t).SetEase(Ease.OutBack).SetUpdate(true).SetLink(gameObject);
                icon.DOScale(scale, t).SetEase(Ease.OutBack).SetUpdate(true).SetLink(gameObject);
            }
            else
            {
                icon.anchoredPosition = pos;
                icon.localScale = Vector3.one * scale;
            }
        }
        if (layoutElement != null)
        {
            float w = selected ? selectedFlexibleWidth : 1f;
            DOTween.Kill(layoutElement);
            if (t > 0)
                DOTween.To(() => layoutElement.flexibleWidth, v => layoutElement.flexibleWidth = v, w, t)
                    .SetEase(Ease.OutCubic).SetUpdate(true).SetTarget(layoutElement).SetLink(gameObject);
            else
                layoutElement.flexibleWidth = w;
        }
    }

    static void Tint(Graphic[] graphics, Color color)
    {
        if (graphics == null)
            return;
        foreach (Graphic g in graphics)
            if (g != null)
                g.color = color;
    }

    public override void OnClickedBtn()
    {
        LobbyManager.Instance.OpenCanvas(state);
    }
}
