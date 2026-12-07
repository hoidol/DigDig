using UnityEngine;

// 업적 창 탭 버튼 [스테이지][용사][미니언]. 선택된 탭만 focusObject(Tab_03/Focus) 켬, 그 탭에 새로 달성한 업적이 있으면 레드닷
public class AchievementCategoryTapButton : ButtonUI
{
    public AchievementTab tab;
    [Tooltip("선택된 탭일 때만 켜짐 (Tab_03/Focus)")]
    public GameObject focusObject;
    public GameObject redDot;

    public void UpdateButton(AchievementTab selected)
    {
        if (focusObject != null)
            focusObject.SetActive(selected == tab);
        if (redDot != null)
            redDot.SetActive(AchievementManager.Instance != null && AchievementManager.Instance.GetNewCount(tab) > 0);
    }

    public override void OnClickedBtn()
    {
        SoundManager.Play(SFXType.TabChange);
        GetComponentInParent<AchievementCanvas>(true).SelectTab(tab);
    }
}
