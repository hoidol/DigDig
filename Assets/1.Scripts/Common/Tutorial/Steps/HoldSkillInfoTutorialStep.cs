using UnityEngine;

// (2026-12-11 사용자) 스킬 튜토리얼 블록: 스킬 버튼 줄만 밝게 + 손가락 → 스킬을 꾹 눌러 정보창(HeroSkillHud 말풍선)이 뜨면 다음 단계
//   이 단계 동안 스킬 버튼을 짧게 눌러도 스킬은 안 나감 (HeroSkillHud.blockSkillUse)
public class HoldSkillInfoTutorialStep : TutorialStep
{
    [Header("밝게 보여 줄 씬 오브젝트 (스킬 버튼 줄)")]
    public string targetName = "HeroSkillHud/SkillRow";
    [Header("손가락으로 가리킬 스킬 칸 (비우면 손가락 없음)")]
    public string fingerTargetName = "HeroSkillHud/SkillRow/Skill0";
    [Range(0f, 1f)] public float dimMul = 1f;

    protected override void OnEnter()
    {
        GameObject target = TutorialSceneFinder.Find(targetName);
        if (target == null || Canvas == null)
        {
            Debug.LogError($"HoldSkillInfoTutorialStep 대상 없음 ({targetName})");
            Complete();
            return;
        }
        SetBlock(false); // 포커스가 대상 밖 터치를 막음
        Canvas.ShowFocus(target.transform, dimMul);
        GameObject finger = string.IsNullOrEmpty(fingerTargetName) ? null : TutorialSceneFinder.Find(fingerTargetName);
        if (finger != null)
            Canvas.PlayFingerHold(finger.transform);
        HeroSkillHud.blockSkillUse = true;
        HeroSkillHud.onTooltipPinned += OnPinned;
    }

    void OnPinned(int idx) => Complete();

    protected override void OnExit()
    {
        HeroSkillHud.onTooltipPinned -= OnPinned;
        HeroSkillHud.blockSkillUse = false;
        SetBlock(true);
        if (Canvas != null)
        {
            Canvas.HideFinger();
            Canvas.HideFocus();
        }
    }

    void OnDestroy()
    {
        HeroSkillHud.onTooltipPinned -= OnPinned;
        if (IsActive)
            HeroSkillHud.blockSkillUse = false;
    }
}
