using UnityEngine;

// 로비 업적 버튼. 달성했는데 아직 확인 안 한 업적이 있으면 레드닷
public class AchievementButton : ButtonUI
{
    public GameObject redDot;

    void OnEnable()
    {
        GameEventBus.Subscribe<UpdateAchievementEvent>(OnUpdateAchievement);
        UpdateButton();
    }

    void OnDisable()
    {
        GameEventBus.Unsubscribe<UpdateAchievementEvent>(OnUpdateAchievement);
    }

    void OnUpdateAchievement(UpdateAchievementEvent e) => UpdateButton();

    public void UpdateButton()
    {
        if (redDot == null)
            return;
        AchievementManager mgr = AchievementManager.Instance;
        redDot.SetActive(mgr != null && mgr.GetNewCount() > 0);
    }

    public override void OnClickedBtn()
    {
        if (AchievementCanvas.Instance == null)
        {
            Debug.LogWarning("[AchievementButton] AchievementCanvas가 씬에 없음 — 메뉴 Tools/Lobby/Add AchievementCanvas To Lobby Scene");
            return;
        }
        AchievementCanvas.Instance.OpenCanvas(UpdateButton);
    }
}
