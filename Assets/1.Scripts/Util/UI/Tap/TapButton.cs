using UnityEngine;
using UnityEngine.UI;

// (2026-12-05) 탭 버튼 기본 모양 = 자식 Tab_03 (Normal_01 항상 보임 + 선택된 탭만 Focus 켬, ShopCanvas PackageCategoryButton 기준)
//   focusObject가 연결돼 있으면 Focus 켜고 끄기만 하고 버튼 Image는 투명(누르는 판정만), 없으면 예전처럼 버튼 Image 색.
//   연결 = 메뉴 Tools/Lobby/Apply Tab_03 To Tab Buttons
public class TapButton : ButtonUI
{
    public int idx;
    public Image image;
    [Tooltip("선택된 탭일 때만 켜짐 (Tab_03/Focus)")]
    public GameObject focusObject;

    public override void Awake()
    {
        base.Awake();
        image = GetComponent<Image>();
    }

    public virtual void UpdateButton()
    {
        SetSelected(GetComponentInParent<TapContainer>(true).selectedIdx == idx);
    }

    public void SetSelected(bool selected)
    {
        if (image == null)
            image = GetComponent<Image>();
        if (focusObject != null)
        {
            focusObject.SetActive(selected);
            if (image != null)
                image.color = Color.clear;
            return;
        }
        if (image != null)
            image.color = selected ? ColorSetting.activeColor : ColorSetting.inactiveColor;
    }

    public override void OnClickedBtn()
    {
        SoundManager.Play(SFXType.TabChange);
        GetComponentInParent<TapContainer>(true).Switch(idx);
    }
}
