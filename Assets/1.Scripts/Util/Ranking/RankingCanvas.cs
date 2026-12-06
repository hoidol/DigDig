using System;
using System.Collections.Generic;
using UnityEngine;
using TMPro;
using Cysharp.Threading.Tasks;

// (2026-11-30) 멀티 점수 랭킹 하나 (난이도 구분 없음, 점수 = 우승 × 10 + 클리어 × 1, RankingManager).
// 열 때마다 RankingManager에 요청하지만 목록은 10분 캐시라 실제 다운로드는 그 주기로만 일어난다.
public class RankingCanvas : CanvasUI<RankingCanvas>
{
    public RankingPanel rankingPanelPrefab;
    public Transform rankingPanelParent;
    public RankingPanel myRankingPanel;    // 내 순위 (목록 밖이면 "100+")
    public GameObject loadingObject;        // 불러오는 중 표시 (선택)
    public GameObject emptyObject;          // 랭킹 없음/실패 표시 (선택)
    public TMP_Text refreshTimeText;        // 다음 갱신까지 남은 시간 (선택)

    readonly List<RankingPanel> panels = new List<RankingPanel>();
    int requestId; // 늦게 도착한 이전 요청 결과 무시용

    public override void OpenCanvas(Action closeCallback = null)
    {
        base.OpenCanvas(closeCallback);
        LoadAsync().Forget();
    }

    async UniTaskVoid LoadAsync()
    {
        int id = ++requestId;
        SetActive(loadingObject, true);
        SetActive(emptyObject, false);

        RankingResult result = await RankingManager.GetRankingAsync();
        if (this == null || id != requestId || !gameObject.activeInHierarchy)
            return;

        SetActive(loadingObject, false);
        Render(result);
    }

    void Render(RankingResult result)
    {
        List<RankData> ranks = result?.ranks;
        int count = ranks?.Count ?? 0;

        while (panels.Count < count)
            panels.Add(Instantiate(rankingPanelPrefab, rankingPanelParent));
        for (int i = 0; i < panels.Count; i++)
        {
            bool active = i < count;
            panels[i].gameObject.SetActive(active);
            if (active)
                panels[i].SetRanking(ranks[i], ranks[i] == result.my);
        }

        SetActive(emptyObject, count == 0);
        RenderMyRank(result);
    }

    void RenderMyRank(RankingResult result)
    {
        if (myRankingPanel == null)
            return;

        if (result?.my != null)
        {
            myRankingPanel.SetRanking(result.my, true);
            return;
        }

        // 목록 밖이거나 점수 없음 → 로컬 전적으로 표시
        int myScore = RankingManager.GetMyScore();
        string uid = RankingManager.MyUid;
        myRankingPanel.SetRanking(new RankData
        {
            num = 0,
            uid = uid,
            nickname = RankingManager.GetMyNickname(uid),
            score = myScore,
            champion = UserDataManager.Instance.userData.multiChampion,
            clear = UserDataManager.Instance.userData.multiClear,
        }, true, RankingManager.GetOutOfRankLabel(myScore));
    }

    void Update()
    {
        if (refreshTimeText == null)
            return;
        int sec = Mathf.CeilToInt(RankingManager.GetRemainRefreshSec());
        refreshTimeText.text = sec > 0 ? string.Format(TranslateManager.GetText("Ranking_RefreshIn"), sec / 60, sec % 60) : "";
    }

    static void SetActive(GameObject go, bool active)
    {
        if (go != null && go.activeSelf != active)
            go.SetActive(active);
    }
}
