using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

// (2026-12-07) 업적 칸: 타이틀(썸네일 대신 글씨) · 대상 이름 · 설명. 달성 전 = lockedObject(어둡게), 달성 = achievedObject
//   달성했는데 확인 안 함 = 레드닷 → 칸을 누르면 확인(레드닷 끔) + "타이틀 획득!" 토스트
public class AchievementCell : MonoBehaviour, IPointerClickHandler
{
    public TMP_Text titleText;  // 타이틀 (클리어 · 퍼펙트 · 참용사 · 신화 · 진화 · 편애)
    public TMP_Text targetText; // 대상 (스테이지 1 보통 · 기사 · 뭉치 …)
    public TMP_Text descText;   // 조건
    public GameObject lockedObject;
    public GameObject achievedObject;
    public GameObject redDot;

    public AchievementEntry Entry { get; private set; }

    public void Set(AchievementEntry entry)
    {
        Entry = entry;
        UpdateCell();
    }

    public void UpdateCell()
    {
        if (Entry == null)
            return;
        AchievementManager mgr = AchievementManager.Instance;
        bool achieved = Entry.IsAchieved();
        if (titleText != null) titleText.text = Entry.Title;
        if (targetText != null) targetText.text = Entry.TargetName;
        if (descText != null) descText.text = Entry.Desc;
        if (lockedObject != null) lockedObject.SetActive(!achieved);
        if (achievedObject != null) achievedObject.SetActive(achieved);
        if (redDot != null) redDot.SetActive(mgr != null && mgr.IsNew(Entry));
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (Entry == null || AchievementManager.Instance == null)
            return;
        if (AchievementManager.Instance.Check(Entry))
        {
            SoundManager.Play(SFXType.AchievementReward);
            ToastCanvas.Toast(string.Format(TranslateManager.GetText("Achievement_TitleGot"), Entry.Title));
        }
    }
}
