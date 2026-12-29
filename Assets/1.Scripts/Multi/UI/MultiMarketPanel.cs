using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;

// (2026-12-29 사용자) 공용 시장 창 (MultiMarketController가 열고 닫음, 화면 전체를 막음 = 게임 정지 중)
//   위 = 제목·상태 글씨(누구 차례·남은 초) · 가운데 = 물건 카드(가져간 사람 표시) · 아래 = 차례 목록(체력 낮은 순)
//   씬 오브젝트 = 메뉴 Tools/Multi/Add Market UI (MultiGameUI 씬). 모양은 에디터에서 수정
public class MultiMarketPanel : MonoBehaviour
{
    public GameObject root;             // 창 전체 (비우면 이 오브젝트)
    public TMP_Text titleText;          // "공용 시장 · WAVE 15"
    public TMP_Text statusText;         // "내 차례! 골라 주세요" / "○○ 고르는 중" / "시장 준비 중…"
    public TMP_Text countdownText;      // 이번 차례 남은 초
    public MultiMarketCard cardTemplate; // 꺼 둔 템플릿 1개 → 물건 수만큼 복사
    public Transform cardContainer;
    public MultiMarketRow rowTemplate;  // 꺼 둔 템플릿 1개 → 인원수만큼 복사
    public Transform rowContainer;
    [Header("그림 (미니언·룬·장비는 데이터 그림)")]
    public Sprite coinSprite;
    public Sprite healSprite;
    public Sprite unblockSprite;
    public Color myTurnColor = new Color(1f, 0.85f, 0.3f);
    public Color otherTurnColor = Color.white;

    readonly List<MultiMarketCard> cards = new List<MultiMarketCard>();
    readonly List<MultiMarketRow> rows = new List<MultiMarketRow>();
    int wave;

    GameObject Root => root != null ? root : gameObject;

    public void Open(int marketWave)
    {
        wave = marketWave;
        gameObject.SetActive(true);
        Root.SetActive(true);
        if (titleText != null)
            titleText.text = string.Format(TranslateManager.GetText("Market_Title"), wave);
        foreach (MultiMarketCard c in cards)
            c.gameObject.SetActive(false);
        foreach (MultiMarketRow r in rows)
            r.gameObject.SetActive(false);
        ShowPreparing();
    }

    public void Close() => Root.SetActive(false);

    public void ShowPreparing()
    {
        if (statusText != null)
        {
            statusText.text = TranslateManager.GetText("Market_Preparing");
            statusText.color = otherTurnColor;
        }
        if (countdownText != null)
            countdownText.text = "";
    }

    public void Show(MultiMarketState m, MultiRoomState room, string me, int turn, long turnStart, long now)
    {
        if (m == null)
            return;
        string Nick(string uid) => room?.Get(uid) != null ? MultiGame.DisplayName(room.Get(uid)) : "?";

        // 상태 글씨
        bool myTurn = m.CanPick(me);
        if (statusText != null)
        {
            if (turn < 0)
                statusText.text = TranslateManager.GetText("Market_Done");
            else if (myTurn)
                statusText.text = TranslateManager.GetText("Market_MyTurn");
            else
            {
                var waiting = m.Members(turn).Where(u => !m.HasPicked(u)).Select(Nick).ToList();
                statusText.text = string.Format(TranslateManager.GetText("Market_OtherTurn"), string.Join(", ", waiting));
            }
            statusText.color = myTurn ? myTurnColor : otherTurnColor;
        }
        if (countdownText != null)
            countdownText.text = turn < 0 ? "" : Mathf.CeilToInt(Mathf.Max(0f, (turnStart + MultiMarket.TURN_MS - now) / 1000f)).ToString();

        // 카드
        if (cardTemplate != null)
        {
            cardTemplate.gameObject.SetActive(false);
            Transform parent = cardContainer != null ? cardContainer : cardTemplate.transform.parent;
            while (cards.Count < m.items.Count)
            {
                MultiMarketCard c = Instantiate(cardTemplate, parent);
                c.Bind(cards.Count);
                cards.Add(c);
            }
            for (int i = 0; i < cards.Count; i++)
            {
                bool active = i < m.items.Count;
                cards[i].gameObject.SetActive(active);
                if (!active)
                    continue;
                string taker = m.picks.TryGetValue(i, out var pk) ? pk.uid : null;
                cards[i].Set(m.items[i], this, taker != null ? Nick(taker) : null, taker != null && taker == me, myTurn && taker == null);
            }
        }
        else
            Debug.LogWarning("[MultiMarketPanel] cardTemplate 없음 — 메뉴 Tools/Multi/Add Market UI");

        // 차례 목록 (차례 순)
        if (rowTemplate != null)
        {
            rowTemplate.gameObject.SetActive(false);
            Transform parent = rowContainer != null ? rowContainer : rowTemplate.transform.parent;
            var ordered = m.order.OrderBy(kv => kv.Value).ThenBy(kv => kv.Key, System.StringComparer.Ordinal).ToList();
            while (rows.Count < ordered.Count)
                rows.Add(Instantiate(rowTemplate, parent));
            for (int i = 0; i < rows.Count; i++)
            {
                bool active = i < ordered.Count;
                rows[i].gameObject.SetActive(active);
                if (!active)
                    continue;
                string uid = ordered[i].Key;
                int pickIdx = m.PickOf(uid);
                MarketItem picked = pickIdx >= 0 && pickIdx < m.items.Count ? m.items[pickIdx] : null;
                rows[i].Set(ordered[i].Value + 1, Nick(uid), uid == me, ordered[i].Value == turn, picked, picked != null ? MultiMarketRewards.Icon(picked, this) : null);
            }
        }
    }
}
