using TMPro;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-18 사용자) 멀티 하단 [보급품] 버튼: 보급품 창을 닫았는데 고를 보급품이 남았으면 보임 → 누르면 창 다시 열기
//   보임 = 고를 보급이 있음 + 보급품 창이 닫힘 + 떨어진 상자가 없음(상자가 열면서 창을 띄움) + 지금 쓸 수 있음(멀티 = 게임 중)
//   숨김은 CanvasGroup으로 (오브젝트를 끄면 Update가 멈춰서 다시 못 켬)
//   씬에 만들기 = 메뉴 Tools/InGame/Add Supply Reopen Button To MultiGameUI (RerollButton 모양 복사, BreaktimePanel 안 오른쪽 위)
[RequireComponent(typeof(CanvasGroup))]
public class CoreReopenButton : MonoBehaviour
{
    public Button button;
    public TMP_Text countText; // 남은 보급 수 (비워도 됨)

    CanvasGroup group;
    bool shown = true;
    int shownCount = -1;

    void Awake()
    {
        group = GetComponent<CanvasGroup>();
        if (button != null)
            button.onClick.AddListener(OnClick);
        else
            Debug.LogWarning("[CoreReopenButton] button 연결 없음");
        SetShown(false);
    }

    void Update()
    {
        ItemSupply shop = Slime.Instance != null ? Slime.Instance.itemSupply : null;
        bool show = shop != null && shop.HasSupply
            && (CoreCanvas.Instance == null || !CoreCanvas.Instance.gameObject.activeSelf)
            && ItemSupplySystem.CanUseNow;
        SetShown(show);
        if (show && countText != null && shownCount != shop.PendingSupply)
        {
            shownCount = shop.PendingSupply;
            countText.text = shownCount.ToString();
        }
    }

    void SetShown(bool show)
    {
        if (shown == show || group == null)
            return;
        shown = show;
        group.alpha = show ? 1f : 0f;
        group.interactable = show;
        group.blocksRaycasts = show;
    }

    void OnClick()
    {
        if (CoreCanvas.Instance == null)
        {
            Debug.LogWarning("[CoreReopenButton] 씬에 CoreCanvas 없음");
            return;
        }
        SoundManager.Play(SFXType.Click);
        ItemSupplySystem.OpenWithIntro(); // (2026-12-20 사용자) 열 때마다 코어 연출
    }
}
