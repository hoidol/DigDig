using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

// 로비 랭킹 창 (CLAUDE.md "랭킹", 2026-11-30 멀티 점수 하나): 랭킹 버튼 → 창, 순위 줄 표시, 내 순위(목록 안 / 100+ / 기록 없음), 닫기
// 에디터에는 Firebase가 없어서 서버 대신 가짜 랭킹(RankingManager.FetchForTest)을 넣고 화면만 확인한다
public class RankingPlayTest : InGamePlayTestBase
{
    const string MY_UID = "me00testuid";

    enum Mode { Normal, Many, Empty }
    static Mode mode;

    [TearDown]
    public void ResetTestMode()
    {
        RankingManager.FetchForTest = null;
        RankingManager.UidForTest = null;
    }

    static RankData Data(string uid, string nickname, int score, long updatedAt) => new RankData { uid = uid, nickname = nickname, score = score, updatedAt = updatedAt };

    // Normal: 5명(내가 2위, 같은 점수는 먼저 달성한 사람이 위) / Many: 120명(나는 목록 밖) / Empty: 아무도 없음
    static RankingResult FakeFetch()
    {
        var datas = new List<RankData>();
        if (mode == Mode.Normal)
        {
            datas.Add(Data("u_c", "Charlie", 30, 500));
            datas.Add(Data("u_d", "Delta", 12, 50));
            // (2026-12-29) 목록 안의 내 줄 = 서버 기록(우승·클리어 포함, 2026-12-06~)을 그대로 표시 → 가짜 서버 기록에도 전적을 넣음 (2우승·10클리어 = 30점)
            RankData me = Data(MY_UID, "Me", 30, 100);
            me.champion = 2;
            me.clear = 10;
            datas.Add(me);
            datas.Add(Data("u_a", "Alpha", 77, 900));
            datas.Add(Data("u_e", "Echo", 3, 10));
        }
        else if (mode == Mode.Many)
        {
            for (int i = 0; i < 120; i++)
                datas.Add(Data($"h{i}", $"Many{i}", 500 - i, i));
        }
        return RankingManager.BuildResult(datas, MY_UID, Time.realtimeSinceStartup);
    }

    static void SetMyRecord(int champion, int clear, int games)
    {
        UserData user = UserDataManager.Instance.userData;
        user.multiChampion = champion;
        user.multiClear = clear;
        user.multiGames = games;
    }

    static RankingPanel[] Rows(RankingCanvas canvas)
        => canvas.rankingPanelParent.GetComponentsInChildren<RankingPanel>(true).Where(p => p.gameObject.activeSelf).ToArray();

    [UnityTest]
    public IEnumerator Lobby_RankingCanvas()
    {
        if (!Application.isPlaying) { BeforeEnterPlayMode(LOBBY_SCENE_PATH); yield return new EnterPlayMode(); }
        yield return WaitLobbyStart();
        yield return Body();
    }

    IEnumerator Open(RankingCanvas canvas, RankingButton button)
    {
        if (canvas.gameObject.activeSelf)
        {
            canvas.CloseCanvas();
            yield return WaitFrames(2);
        }
        button.GetComponent<Button>().onClick.Invoke();
        yield return WaitFrames(3);
    }

    IEnumerator Body()
    {
        UserData user = UserDataManager.Instance.userData;
        int prevChampion = user.multiChampion, prevClear = user.multiClear, prevGames = user.multiGames;

        RankingManager.UidForTest = MY_UID;
        RankingManager.FetchForTest = FakeFetch;

        RankingCanvas canvas = RankingCanvas.Instance;
        Assert.IsNotNull(canvas, "로비에 RankingCanvas 없음");
        if (canvas.gameObject.activeSelf) // 씬에서 켜 둔 채 작업 중일 수 있음 → 닫고 시작
        {
            Debug.LogWarning("[RankingPlayTest] Lobby 씬에 RankingCanvas가 켜진 채 저장돼 있음");
            canvas.CloseCanvas();
            yield return WaitFrames(2);
        }
        Assert.IsNotNull(canvas.rankingPanelPrefab, "rankingPanelPrefab 연결 안 됨");
        Assert.IsNotNull(canvas.rankingPanelParent, "rankingPanelParent 연결 안 됨");
        Assert.IsNotNull(canvas.myRankingPanel, "myRankingPanel 연결 안 됨");
        Assert.IsNull(canvas.GetComponentInChildren<TMPro.TMP_Dropdown>(true), "난이도 드롭다운이 남아 있음 (메뉴 Tools/Lobby/Setup Ranking For Multi Score)");
        foreach (RankingPanel p in new[] { canvas.rankingPanelPrefab, canvas.myRankingPanel })
        {
            Assert.IsNotNull(p.recordText, $"{p.name}: recordText(RankingNumText) 연결 안 됨");
            Assert.IsNotNull(p.nicknameText, $"{p.name}: nicknameText 연결 안 됨");
            Assert.IsNotNull(p.scoreText, $"{p.name}: scoreText 연결 안 됨");
            Assert.AreEqual(3, new[] { p.recordText, p.nicknameText, p.scoreText }.Distinct().Count(), $"{p.name}: 전적·닉네임·승점가 같은 글씨에 연결됨");
        }

        RankingButton openButton = Object.FindFirstObjectByType<RankingButton>(FindObjectsInactive.Include);
        Assert.IsNotNull(openButton, "로비에 RankingButton 없음");
        Assert.IsTrue(openButton.gameObject.activeInHierarchy, "RankingButton이 꺼져 있음");

        // 1) 5명, 점수 내림차순(같으면 먼저 달성), 내 줄만 강조, 아래 내 순위 = 2위
        mode = Mode.Normal;
        SetMyRecord(2, 10, 15); // 30점
        yield return Open(canvas, openButton);
        Assert.IsTrue(canvas.gameObject.activeInHierarchy, "랭킹 버튼을 눌러도 창이 안 열림");
        RankingPanel[] rows = Rows(canvas);
        Assert.AreEqual(new[] { "Alpha", "Me", "Charlie", "Delta", "Echo" }, rows.Select(r => r.nicknameText.text).ToArray(), "순위 줄 순서");
        Assert.AreEqual(new[] { "77", "30", "30", "12", "3" }, rows.Select(r => r.scoreText.text).ToArray(), "점수 글씨 (숫자만)");
        Assert.AreEqual(new[] { false, true, false, false, false }, rows.Select(r => r.myHighlight.activeSelf).ToArray(), "내 줄만 강조");
        Assert.AreEqual(RankingPanel.GetRecordText(2, 10), canvas.myRankingPanel.recordText.text, "내 전적 글씨");
        Assert.AreEqual("30", canvas.myRankingPanel.scoreText.text);
        Assert.IsFalse(canvas.emptyObject.activeSelf, "랭킹이 있는데 '랭킹 없음' 표시");
        Assert.IsFalse(canvas.loadingObject.activeSelf, "불러온 뒤에도 로딩 표시");

        // 2) 120명: 상위 100줄만, 나는 목록 밖 → "100+" + 내 로컬 점수
        mode = Mode.Many;
        SetMyRecord(0, 4, 9); // 4점
        yield return Open(canvas, openButton);
        rows = Rows(canvas);
        Assert.AreEqual(RankingManager.TOP_COUNT, rows.Length, "상위 100명만");
        Assert.AreEqual("500", rows[0].scoreText.text);
        Assert.IsTrue(rows.All(r => !r.myHighlight.activeSelf), "내가 목록에 없는데 강조된 줄이 있음");
        Assert.AreEqual(RankingPanel.GetRecordText(0, 4), canvas.myRankingPanel.recordText.text, "목록 밖이면 내 로컬 전적");
        Assert.AreEqual("4", canvas.myRankingPanel.scoreText.text, "목록 밖이면 내 로컬 점수");

        // 3) 아무도 없음 + 내 점수 없음 → '랭킹 없음', 내 순위 "-"
        mode = Mode.Empty;
        SetMyRecord(0, 0, 0);
        yield return Open(canvas, openButton);
        Assert.AreEqual(0, Rows(canvas).Length, "빈 랭킹인데 이전 줄이 남음");
        Assert.IsTrue(canvas.emptyObject.activeSelf, "'랭킹 없음' 표시가 안 보임");
        Assert.AreEqual(RankingPanel.GetRecordText(0, 0), canvas.myRankingPanel.recordText.text, "기록 없음 전적");
        Assert.AreEqual("-", canvas.myRankingPanel.scoreText.text, "기록 없음 점수");

        // 4) 닫기 버튼 → 닫힘, 줄 재사용
        Assert.AreEqual(RankingManager.TOP_COUNT, canvas.rankingPanelParent.GetComponentsInChildren<RankingPanel>(true).Length, "줄을 재사용하지 않고 계속 복사함");
        Button close = canvas.GetComponentsInChildren<Button>(true).FirstOrDefault(b => b.name.Contains("Close"));
        Assert.IsNotNull(close, "랭킹 창에 닫기 버튼 없음");
        close.onClick.Invoke();
        yield return WaitFrames(2);
        Assert.IsFalse(canvas.gameObject.activeInHierarchy, "닫기 버튼을 눌러도 안 닫힘");

        SetMyRecord(prevChampion, prevClear, prevGames);
        AssertNoErrors();
    }
}
