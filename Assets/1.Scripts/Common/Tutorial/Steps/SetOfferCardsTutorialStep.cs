using System.Collections.Generic;
using UnityEngine;

// 브레이크타임 카드 지정 블록 (2026-11-30): 하단 카드 줄(MinionOfferSystem)의 카드를 지정한 종(머지 0)으로 바꾸고 바로 다음 단계
// 브레이크타임이 시작된 뒤(StartWave / WaitBreakTime 블록 뒤)에 둘 것. 장착 여부와 무관
public class SetOfferCardsTutorialStep : TutorialStep
{
    [Header("카드 줄에 나올 미니언 key (왼쪽부터)")]
    public List<string> minionKeys = new List<string> { "Orbit", "Flame", "Lightning" };

    protected override void OnEnter()
    {
        MinionOfferSystem system = MinionOfferSystem.Instance;
        if (system == null)
        {
            Debug.LogError("SetOfferCardsTutorialStep MinionOfferSystem 없음");
            Complete();
            return;
        }

        List<string> keys = new List<string>();
        foreach (string key in minionKeys)
        {
            if (MinionManager.Instance.GetMinionData(key) != null)
                keys.Add(key);
            else
                Debug.LogError($"SetOfferCardsTutorialStep 없는 미니언 key {key}");
        }
        system.SetHandForTutorial(keys);
        Complete();
    }
}
