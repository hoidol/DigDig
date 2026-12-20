using System.Linq;
using System.Collections.Generic;
using NUnit.Framework;

// (2026-11-27) 플레이 기록 규칙: 서버 100칸 돌려쓰기 · 재생 장면 · AI 봇 기록 고르기 · AI는 방장 X
public class PlayRecordRuleTest
{
    [TestCase(1, 0)]
    [TestCase(100, 99)]
    [TestCase(101, 0)]   // 101번째 판 = 가장 오래된 1번째 자리
    [TestCase(205, 4)]
    public void Slot_RingOf100(long number, int slot) => Assert.AreEqual(slot, PlayRecordStore.SlotOf(number));

    // (2026-12-02) 용사 스킬 사용: 서버 글씨로 바꿨다 되읽기 (위치는 스테이지 맵 원점 기준, 소수 둘째 자리)
    [Test]
    public void SkillUse_FormatParse_RoundTrip()
    {
        var use = new PlayRecord.SkillUse { skill = 1, hasPos = true, x = -2.345f, y = 3.5f, radius = 1.5f };
        string text = MultiGame.FormatSkill(7, use);
        Assert.LessOrEqual(text.Length, 80, "서버 규칙 lastSkill 80자 이하");
        Assert.IsTrue(MultiGame.TryParseSkill(text, out int seq, out PlayRecord.SkillUse back));
        Assert.AreEqual(7, seq);
        Assert.AreEqual(1, back.skill);
        Assert.IsTrue(back.hasPos);
        Assert.AreEqual(-2.35f, back.x, 0.011f);
        Assert.AreEqual(3.5f, back.y, 0.001f);
        Assert.AreEqual(1.5f, back.radius, 0.001f);
        Assert.IsFalse(MultiGame.TryParseSkill("", out _, out _));
        Assert.IsFalse(MultiGame.TryParseSkill("1|2", out _, out _));
    }

    // AI 봇 재생: (지난 틱, 지금] 사이에 쓴 스킬 중 마지막
    [Test]
    public void LastSkillIndexIn_Window()
    {
        var r = new PlayRecord();
        foreach (float t in new[] { 10f, 12f, 12.5f, 30f })
            r.skillUses.Add(new PlayRecord.SkillUse { t = t });
        Assert.AreEqual(-1, MultiGame.LastSkillIndexIn(r, 0f, 9f));
        Assert.AreEqual(0, MultiGame.LastSkillIndexIn(r, 9f, 11f));
        Assert.AreEqual(2, MultiGame.LastSkillIndexIn(r, 10f, 13f), "10초는 이미 보냄 → 12·12.5 중 마지막");
        Assert.AreEqual(-1, MultiGame.LastSkillIndexIn(r, 13f, 29f));
        Assert.AreEqual(3, MultiGame.LastSkillIndexIn(r, 29f, 31f));
        Assert.AreEqual(-1, MultiGame.LastSkillIndexIn(null, 0f, 100f));
    }

    [Test]
    public void FrameAt_LastPassedFrame()
    {
        var r = new PlayRecord();
        r.frames.Add(new PlayRecord.Frame { t = 0, wave = 1 });
        r.frames.Add(new PlayRecord.Frame { t = 10, wave = 2 });
        r.frames.Add(new PlayRecord.Frame { t = 25, wave = 3 });
        Assert.AreEqual(1, MultiGame.FrameAt(r, -5).wave, "시작 전 = 첫 장면");
        Assert.AreEqual(1, MultiGame.FrameAt(r, 9.9f).wave);
        Assert.AreEqual(2, MultiGame.FrameAt(r, 10f).wave);
        Assert.AreEqual(3, MultiGame.FrameAt(r, 100f).wave);
        Assert.IsNull(MultiGame.FrameAt(new PlayRecord(), 3f));
    }

    [Test]
    public void PickAiRecords_FiltersAndPrefersSameStage()
    {
        var all = new List<PlayRecordSummary>
        {
            new PlayRecordSummary { slot = 0, stageOrder = 2, difficulty = DifficultyType.Normal, frameCount = 10 },
            new PlayRecordSummary { slot = 1, stageOrder = MultiGame.MULTI_STAGE_ORDER, difficulty = MultiGame.MULTI_DIFFICULTY, frameCount = 10 },
            new PlayRecordSummary { slot = 3, stageOrder = MultiGame.MULTI_STAGE_ORDER, difficulty = MultiGame.MULTI_DIFFICULTY, frameCount = 2 },  // 너무 짧음 X
        };
        var picks = MultiGame.PickAiRecords(all, 5, new System.Random(1));
        CollectionAssert.AreEqual(new[] { 1, 0 }, picks.ConvertAll(p => p.slot), "같은 맵 먼저, 짧은 판 제외");
        Assert.AreEqual(1, MultiGame.PickAiRecords(all, 1, new System.Random(1)).Count);
    }

    // 100칸이 다 찬 뒤부터 유저당 최대 5칸: 다 차면 그 유저의 가장 오래된 칸을 덮어씀 · uid는 해시로만
    [Test]
    public void OwnSlot_CapPerUser()
    {
        var index = new List<PlayRecordSummary>();
        for (int i = 0; i < 10; i++)
            index.Add(new PlayRecordSummary { slot = 60 + i, owner = "a", uploadedAt = i });
        Assert.AreEqual(-1, PlayRecordStore.PickOwnSlot(index, "a"), "100칸이 다 차기 전엔 제한 없음 (10칸이어도 새 칸)");
        index.Clear();
        for (int i = 0; i < PlayRecordStore.MAX_RECORDS - PlayRecordStore.MAX_PER_USER; i++)
            index.Add(new PlayRecordSummary { slot = 100 + i, owner = "x" + i, uploadedAt = 1000 + i }); // 다른 유저로 채움
        for (int i = 0; i < PlayRecordStore.MAX_PER_USER - 1; i++)
            index.Add(new PlayRecordSummary { slot = 10 + i, owner = "a", uploadedAt = 100 + i });
        index.Add(new PlayRecordSummary { slot = 50, owner = "b", uploadedAt = 1 });
        Assert.AreEqual(-1, PlayRecordStore.PickOwnSlot(index, "a"), "100칸 다 찼어도 4칸이면 새 칸");
        index.Add(new PlayRecordSummary { slot = 20, owner = "a", uploadedAt = 50 });
        Assert.AreEqual(20, PlayRecordStore.PickOwnSlot(index, "a"), "5칸이면 그 유저의 가장 오래된 칸");
        Assert.AreEqual(-1, PlayRecordStore.PickOwnSlot(index, "b"));
        string h = PlayRecordStore.OwnerHash("uid-123");
        Assert.AreEqual(16, h.Length);
        Assert.AreNotEqual("uid-123", h);
        Assert.AreEqual(h, PlayRecordStore.OwnerHash("uid-123"), "같은 uid = 같은 해시");
    }

    [Test]
    public void FakeStore_PerUserCap_AndShortSkip()
    {
        FakePlayRecordStore.Clear();
        FakePlayRecordStore.owner = "spam";
        var store = new FakePlayRecordStore();
        for (int i = 0; i < PlayRecordStore.MAX_RECORDS + 20; i++)
            store.UploadAsync(FakePlayRecordStore.MakeSample(i % 4));
        Assert.AreEqual(PlayRecordStore.MAX_RECORDS, FakePlayRecordStore.index.Count, "100칸 다 차기 전엔 한 유저도 계속 새 칸 → 100칸");
        FakePlayRecordStore.owner = "other";
        for (int i = 0; i < 8; i++)
            store.UploadAsync(FakePlayRecordStore.MakeSample(i % 4));
        Assert.AreEqual(PlayRecordStore.MAX_PER_USER, FakePlayRecordStore.index.Values.Count(v => v.owner == "other"), "다 찬 뒤엔 한 유저 5칸까지");
        var shortRecord = new PlayRecord();
        shortRecord.frames.Add(new PlayRecord.Frame());
        FakePlayRecordStore.owner = "other";
        store.UploadAsync(shortRecord);
        Assert.AreEqual(PlayRecordStore.MAX_PER_USER, FakePlayRecordStore.index.Values.Count(v => v.owner == "other"), "장면 3장 미만은 안 올림");
        FakePlayRecordStore.Clear();
        FakePlayRecordStore.owner = "me";
    }

    // 남기는 판 = 멀티 판(스테이지 1 보통)만 (2026-12-20 싱글은 안 남김)
    [Test]
    public void Record_OnlyMultiStage1Normal()
    {
        Assert.IsTrue(PlayRecorder.ShouldRecord(StageData.FIRST_STAGE_ORDER, DifficultyType.Normal, true));
        Assert.IsFalse(PlayRecorder.ShouldRecord(StageData.FIRST_STAGE_ORDER, DifficultyType.Normal, false), "싱글은 안 남김");
        Assert.IsFalse(PlayRecorder.ShouldRecord(StageData.FIRST_STAGE_ORDER, DifficultyType.Hard, true));
        Assert.IsFalse(PlayRecorder.ShouldRecord(StageData.FIRST_STAGE_ORDER + 1, DifficultyType.Normal, true));
    }

    // (2026-12-20) 봇 기록 순서 = 실제 멀티 기록 → 앱 내장 AI 기록 → 나머지(싱글 등)
    [Test]
    public void PickAiRecords_RealMultiThenLibraryThenRest()
    {
        int stage = MultiGame.MULTI_STAGE_ORDER;
        var diff = MultiGame.MULTI_DIFFICULTY;
        var all = new List<PlayRecordSummary>
        {
            new PlayRecordSummary { slot = 0, mode = PlayRecord.MODE_SINGLE, stageOrder = stage, difficulty = diff, frameCount = 10 },
            new PlayRecordSummary { slot = 1, mode = PlayRecord.MODE_MULTI, stageOrder = stage, difficulty = diff, frameCount = 10 },
            new PlayRecordSummary { slot = 2, mode = PlayRecord.MODE_MULTI, stageOrder = stage, difficulty = diff, frameCount = 2 }, // 짧음 X
        };
        var library = new List<PlayRecordSummary>
        {
            new PlayRecordSummary { slot = AiPlayRecordLibrary.SLOT_BASE, mode = PlayRecord.MODE_MULTI, stageOrder = stage, difficulty = diff, frameCount = 10 },
        };
        var picks = MultiGame.PickAiRecords(all, 5, new System.Random(1), library);
        CollectionAssert.AreEqual(new[] { 1, AiPlayRecordLibrary.SLOT_BASE, 0 }, picks.ConvertAll(p => p.slot));
        CollectionAssert.AreEqual(new[] { 1, AiPlayRecordLibrary.SLOT_BASE }, MultiGame.PickAiRecords(all, 2, new System.Random(1), library).ConvertAll(p => p.slot));
        Assert.IsTrue(AiPlayRecordLibrary.IsLibrarySlot(AiPlayRecordLibrary.SLOT_BASE));
        Assert.IsFalse(AiPlayRecordLibrary.IsLibrarySlot(PlayRecordStore.MAX_RECORDS - 1), "서버 칸과 안 겹침");
    }

    [Test]
    public void Host_NeverAi()
    {
        var players = new List<MultiPlayerState>
        {
            new MultiPlayerState { uid = "ai_1", joinedAt = 1, ai = true },
            new MultiPlayerState { uid = "me", joinedAt = 5 },
        };
        Assert.AreEqual("me", MultiGame.PickHost(players), "AI 봇은 방장이 안 됨");
    }
}
