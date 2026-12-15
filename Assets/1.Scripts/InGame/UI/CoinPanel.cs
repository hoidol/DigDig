using TMPro;
using UnityEngine;

// 골드(Slime.coin, 처치 골드 → 아이템 상점) 표시. (2026-12-15 사용자) 브레이크타임 자원 줄 [다이스 코인][골드][미니언 수]
//   모양 후보 = Tools/UI/UI Picker "브레이크타임 자원 줄" (ResourceBarCandidates)
public class CoinPanel : MonoBehaviour
{
    public TMP_Text coinText;
    void Start()
    {
        GameEventBus.Subscribe<CoinEvent>(OnCoinEvent);
        UpdatePanel();
    }
    void OnDestroy()
    {
        GameEventBus.Unsubscribe<CoinEvent>(OnCoinEvent);
    }
    // 꺼져 있던 동안(wave 중) 바뀐 값도 다시 켜질 때 반영
    void OnEnable()
    {
        if (Slime.Instance != null)
            UpdatePanel();
    }
    void OnCoinEvent(CoinEvent e)
    {
        UpdatePanel();
    }
    public void UpdatePanel()
    {
        if (coinText == null || Slime.Instance == null)
            return;
        coinText.text = Slime.Instance.coin.ToString();
    }
}
