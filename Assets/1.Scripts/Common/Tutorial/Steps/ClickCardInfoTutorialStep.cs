using UnityEngine;

// (2026-12-21 사용자) 카드 정보 블록: 하단 카드 줄의 minionKey 카드만 밝게 + 손가락 터치 → 카드를 눌러 미니언 설명(MinionOfferCardInfo)이 뜨면
//   afterShowDelay(실제 초) 동안 카드 + 설명을 밝게 보여 준 뒤 다음 단계 (보통 바로 뒤 = PlaceOfferCardTutorialStep 드래그 안내)
//   이 단계 동안 카드·필드 유닛은 드래그할 수 없음. 설명이 뜬 뒤엔 화면을 막아 다시 눌러 닫히지 않게
public class ClickCardInfoTutorialStep : TutorialStep
{
    [Header("누를 카드 미니언 key")]
    public string minionKey = "Orbit";

    [Header("설명이 뜬 뒤 다음 단계까지 기다리는 시간 (실제 초)")]
    public float afterShowDelay = 1f;

    [Range(0f, 1.4f)] public float focusDim = 1f;

    int handIdx = -1;
    bool isGuiding;
    float shownTime = -1f;

    protected override void OnEnter()
    {
        MinionOfferSystem system = MinionOfferSystem.Instance;
        if (system == null || system.cardInfo == null || MinionManager.Instance.GetMinionData(minionKey) == null)
        {
            Debug.LogError($"ClickCardInfoTutorialStep 카드 시스템·카드 설명 없음 또는 없는 미니언 key {minionKey}");
            Complete();
            return;
        }

        handIdx = system.FindHandIdx(minionKey);
        if (handIdx < 0)
            handIdx = system.ForceCardForTutorial(0, minionKey);
        MinionOfferCard card = system.GetCardObject(handIdx);
        if (card == null)
        {
            Debug.LogError($"ClickCardInfoTutorialStep 카드 오브젝트 없음 ({minionKey})");
            Complete();
            return;
        }

        system.HideCardInfo();
        isGuiding = true;
        shownTime = -1f;
        system.cardDragFilter = _ => false; // 누르기만 (드래그는 다음 단계)
        MinionFieldController.Instance.dragFilter = _ => false;
        SetBlock(false);
        if (Canvas != null)
        {
            Canvas.ShowFocus(card.transform, focusDim);
            Canvas.PlayFingerTap(card.transform);
        }
    }

    void Update()
    {
        if (!IsActive || !isGuiding)
            return;
        MinionOfferSystem system = MinionOfferSystem.Instance;
        if (system == null || system.cardInfo == null)
            return;

        if (shownTime < 0f)
        {
            if (system.cardInfo.ShownHandIdx != handIdx)
                return;
            // 설명이 떴음 → 손가락 숨기고, 카드 + 설명을 밝게, 다시 눌러 닫히지 않게 막음
            shownTime = 0f;
            SetBlock(true);
            if (Canvas != null)
            {
                Canvas.HideFinger();
                MinionOfferCard card = system.GetCardObject(handIdx);
                if (card != null)
                    Canvas.ShowFocus(card.transform, focusDim, system.cardInfo.panel);
            }
            return;
        }

        shownTime += Time.unscaledDeltaTime;
        if (shownTime >= afterShowDelay)
            Complete();
    }

    protected override void OnExit()
    {
        if (!isGuiding)
            return;
        isGuiding = false;

        SetBlock(true);
        if (MinionOfferSystem.Instance != null)
            MinionOfferSystem.Instance.cardDragFilter = null;
        if (MinionFieldController.Instance != null)
            MinionFieldController.Instance.dragFilter = null;
        if (Canvas != null)
        {
            Canvas.HideFinger();
            Canvas.HideFocus();
        }
    }
}
