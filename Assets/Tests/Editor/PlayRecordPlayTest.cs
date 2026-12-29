using System.Collections;
using System.Linq;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

// (2026-11-27) 플레이 기록 (가짜 서버)
// 싱글: (2026-12-20) 기록 안 함 (이전: 브레이크타임마다 장면 → 결과 화면 = 로컬 백업 + 서버)
// 멀티: 빠른 매칭 방이 안 차면 방장(나)이 플레이 기록 재생 AI 봇(최대 MultiGame.MAX_AI명, 2026-12-29 수정: 이전 7명)으로 채움 → 시작 → 봇 wave가 기록대로 오름 · 보기 배치
public class PlayRecordPlayTest : InGamePlayTestBase
{
    static IEnumerator WaitFor(System.Func<bool> cond, string msg, float seconds = 30f)
    {
        double end = EditorApplication.timeSinceStartup + seconds;
        while (!cond())
        {
            Assert.Less(EditorApplication.timeSinceStartup, end, msg);
            if (EditorApplication.isPaused)
                EditorApplication.isPaused = false;
            if (Slime.Instance != null)
                Slime.Instance.AddHp(100000, false);
            yield return null;
        }
    }

    // (2026-12-20 사용자) 싱글 판은 기록 안 함 (멀티와 진행 방식이 달라 AI 봇에 안 씀)
    [UnityTest]
    public IEnumerator Single_NotRecorded()
    {
        if (!Application.isPlaying) { BeforeEnterPlayMode(); yield return new EnterPlayMode(); }
        yield return WaitGameStart();
        yield return SingleBody();
        AssertNoErrors();
    }

    IEnumerator SingleBody()
    {
        PlayRecordStore.ForceFake = true;
        FakePlayRecordStore.Clear();
        PlayRecordBackup.ClearForTest();
        try
        {
            yield return WaitRealtime(1f);
            Assert.IsNull(PlayRecorder.Current, "싱글 판은 기록 안 함");
            yield return SkipWave();
            Assert.IsNull(PlayRecorder.Current);
            ResultCanvas.Instance.OpenCanvas(); // 싱글 판 끝
            yield return WaitRealtime(0.5f);
            Assert.AreEqual(0, FakePlayRecordStore.records.Count, "서버에 안 올림");
            Assert.AreEqual(0, PlayRecordBackup.Load().entries.Count, "로컬 백업도 없음");
        }
        finally
        {
            PlayRecordStore.ForceFake = null;
            PlayRecordBackup.ClearForTest();
        }
    }

    [UnityTest]
    public IEnumerator Multi_FillsWithAiReplay()
    {
        if (!Application.isPlaying) { BeforeEnterPlayMode(); yield return new EnterPlayMode(); }
        yield return WaitGameStart();
        yield return MultiBody();
        AssertNoErrors();
    }

    IEnumerator MultiBody()
    {
        MultiMatchManager.ResetForTest();
        MultiMatchManager.ForceFakeBackend = true;
        PlayRecordStore.ForceFake = true;
        FakePlayRecordStore.Clear();
        for (int i = 0; i < 8; i++)
        {
            FakePlayRecordStore.owner = $"user{i}"; // 유저당 칸 수 제한이 있어 서로 다른 유저로
            PlayRecordStore.Instance.UploadAsync(FakePlayRecordStore.MakeSample(i, 0.5f)); // 0.5초마다 wave +1
        }
        FakePlayRecordStore.owner = "me";
        float prevInterval = FakeMultiBackend.botJoinInterval;
        FakeMultiBackend.botJoinInterval = 600f; // 사람(봇)이 안 들어옴
        MultiMatchManager.AiFillWaitForTest = 0.5f;
        try
        {
            MultiMatchManager mm = MultiMatchManager.Instance;
            mm.Join().Forget();
            // (2026-12-29) 2026-12-21부터 AI 봇은 한 방에 최대 MultiGame.MAX_AI명(5) → 혼자면 봇 5명(6명 판), 채우면 8명이 안 돼도 시작
            int expectedAi = System.Math.Min(MultiGame.ROOM_SIZE - 1, MultiGame.MAX_AI);
            yield return WaitFor(() => mm.Room != null && mm.Room.players.Count(p => p.ai) == expectedAi, $"AI 봇 {expectedAi}명으로 안 채움");
            Assert.IsTrue(mm.IsHost, "방장 = 나 (AI는 방장 X)");
            Assert.IsTrue(mm.Room.players.Where(p => p.ai).All(p => p.ready && p.aiSlot >= 0 && !string.IsNullOrEmpty(p.nickname)), "봇 = Ready + 기록 칸 + 닉네임");
            // (2026-12-29) 판 시작 전에 공용 미니언 교환 단계(MultiMarket.COMMON_SWAP_SEC초)가 생김 → 그만큼 더 기다림
            yield return WaitFor(() => MultiGame.IsActive && GameManager.Instance != null && GameManager.Instance.IsGameStarted, "AI로 채운 방이 시작 안 함", 30f + MultiMarket.COMMON_SWAP_SEC);
            yield return WaitFor(() => MultiGame.Room.players.Any(p => p.ai && p.wave >= 3), "AI 봇이 기록대로 진행 안 함");
            MultiPlayerState bot = MultiGame.Room.players.First(p => p.ai && p.wave >= 3);
            Assert.IsFalse(string.IsNullOrEmpty(bot.board), "봇 판 배치 (보기)");
            Assert.IsFalse(string.IsNullOrEmpty(bot.minions), "봇 미니언");
        }
        finally
        {
            FakeMultiBackend.botJoinInterval = prevInterval;
            MultiMatchManager.AiFillWaitForTest = null;
            MultiMatchManager.ForceFakeBackend = null;
            PlayRecordStore.ForceFake = null;
            MultiMatchManager.ResetForTest();
            PlayRecordBackup.ClearForTest();
        }
    }
}
