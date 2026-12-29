using System.Collections.Generic;
using System.Linq;
using Cysharp.Threading.Tasks;
using UnityEngine;

// (2026-11-27) 멀티 AI 봇 = 플레이 기록 재생 (방장만 움직임, 방장이 바뀌면 새 방장이 같은 기록으로 이어서 — 봇 정보에 기록 칸 aiSlot)
// - 채우기: 빠른 매칭 방이 MultiGame.AI_FILL_WAIT_SEC 안에 안 차면 남은 자리를 봇으로 (기록 목록에서 MultiGame.PickAiRecords, 봇은 Ready)
//   (2026-12-20) 기록 = 서버의 실제 유저 멀티 기록 먼저, 모자라면 앱 내장 AI 플레이어 기록(AiPlayRecordLibrary, 칸 1000~)
// - 진행: (2026-12-13) 방 wave에 맞는 장면(MultiGame.FrameForWave)을 AI_TICK_SEC마다 올림 → 클리어 기록 = 마지막 wave 뒤 도착 / 아니면 기록이 끝난 wave에서 탈락
//   (이전: 판 시작부터 지난 시간에 맞는 장면 FrameAt)
// 화면에선 사람과 똑같이 보임 (닉네임은 랜덤, 기록 주인 정보 없음)
public class MultiAiDirector
{
    readonly Dictionary<int, PlayRecord> cache = new Dictionary<int, PlayRecord>();
    readonly HashSet<int> loading = new HashSet<int>();
    readonly System.Random rng = new System.Random();
    bool filling;
    float tickTimer;
    readonly Dictionary<string, float> lastSkillT = new Dictionary<string, float>(); // 봇마다 마지막으로 올린 재생 시각

    public bool IsFilling => filling;
    const double AI_CHAT_CHANCE = 0.08;

    // max = 이번에 넣을 최대 수 (null = 빈자리 모두, 1 = 방장 [봇 추가])
    public async UniTask FillAsync(IMultiBackend backend, MultiRoomState room, int? max = null)
    {
        if (filling || room == null)
            return;
        int need = MultiGame.AiFillCount(room.players.Count, room.players.Count(p => p != null && p.ai)); // (2026-12-21) 최대 MAX_AI
        if (max.HasValue)
            need = System.Math.Min(need, max.Value);
        if (need <= 0)
            return;
        filling = true;
        try
        {
            List<PlayRecordSummary> index = await PlayRecordStore.Instance.FetchIndexAsync();
            // (2026-12-29) 이미 방에 있는 봇의 기록은 빼고 (1명씩 넣을 때 같은 기록이 겹치지 않게)
            var used = new HashSet<int>(room.players.Where(p => p != null && p.ai).Select(p => p.aiSlot));
            List<PlayRecordSummary> picks = MultiGame.PickAiRecords(index.Where(s => s != null && !used.Contains(s.slot)), need, rng,
                AiPlayRecordLibrary.Summaries().Where(s => s != null && !used.Contains(s.slot))); // (2026-12-20) 실제 멀티 기록 → 앱 내장 AI 기록
            if (picks.Count == 0)
            {
                Debug.LogWarning("[MultiAI] 봇으로 쓸 플레이 기록이 없음");
                return;
            }
            for (int i = 0; i < picks.Count; i++)
            {
                string aiUid = $"{MultiGame.AI_UID_PREFIX}{room.roomId}_{room.players.Count + i}_{rng.Next(100000)}"; // (2026-12-29) 1명씩 넣어도 겹치지 않게
                await backend.AddAiPlayerAsync(room.roomId, aiUid, MultiGame.RandomAiNickname(rng), picks[i].slot);
            }
            Debug.Log($"[MultiAI] {room.roomId}번 방 AI 봇 {picks.Count}명 추가");
        }
        finally
        {
            filling = false;
        }
    }

    // 방장이 매 프레임 부름 (AI_TICK_SEC마다 실제로 올림)
    public void Tick(IMultiBackend backend, MultiRoomState room, float deltaTime)
    {
        tickTimer += deltaTime;
        if (tickTimer < MultiGame.AI_TICK_SEC || room == null || room.fullAtMs <= 0)
            return;
        tickTimer = 0f;
        float elapsed = (backend.ServerNowMs - room.StartAtMs) / 1000f;
        if (elapsed < 0f)
            return;
        // (2026-12-13 사용자) 봇 = 방 wave를 따라감 (멀티 진행 방식: 8명이 같은 wave, 봇은 wave를 먼저 정리하지 않음)
        //   장면 = 방 wave 이하 마지막 장면(MultiGame.FrameForWave) · 클리어 못 한 기록은 마지막 장면 wave를 넘으면 탈락
        //   · 클리어한 기록은 마지막 wave가 시작되고 봇마다 정해진 시간(AiReachDelaySec) 뒤 도착. 용사 스킬은 기록 시간대로 재생(보기용)
        int roomWave = room.waveIdx + 1;
        foreach (MultiPlayerState bot in room.players.Where(p => p.ai && !p.ended))
        {
            PlayRecord record = Get(bot.aiSlot);
            if (record == null)
                continue;
            if (MultiGame.IsAiOut(record, roomWave))
            {
                if (bot.hp != 0)
                    backend.UpdateHpAsync(room.roomId, 0, bot.uid).Forget(); // (2026-12-17) 탈락 = 체력 0
                backend.ReportEndAsync(room.roomId, bot.uid).Forget();
                continue;
            }
            if (MultiGame.IsFullClear(record) && GameManager.IsLastWave(room.waveIdx)
                && (backend.ServerNowMs - room.CurrentWaveAtMs) / 1000f >= MultiGame.AiReachDelaySec(bot.uid))
            {
                if (!bot.HasReached)
                    backend.ReportReachAsync(room.roomId, bot.uid).Forget();
                backend.ReportEndAsync(room.roomId, bot.uid).Forget();
                continue;
            }
            // (2026-12-02) 지난 틱 이후 기록에서 쓴 용사 스킬 (여럿이면 마지막) → lastSkill (보기 화면이 그 자리에 연출)
            float fromT = lastSkillT.TryGetValue(bot.uid, out float ft) ? ft : elapsed - MultiGame.AI_TICK_SEC;
            lastSkillT[bot.uid] = elapsed;
            int skillIdx = MultiGame.LastSkillIndexIn(record, fromT, elapsed);
            if (skillIdx >= 0)
                backend.UpdateSkillAsync(room.roomId, MultiGame.FormatSkill(skillIdx + 1, record.skillUses[skillIdx]), bot.uid).Forget();
            PlayRecord.Frame frame = MultiGame.FrameForWave(record, roomWave);
            if (frame == null)
                continue;
            // (2026-12-17 사용자) 기록 장면의 슬라임 체력 → 참가자 목록 체력 막대
            int hp = MultiGame.ToHpPercent(frame.hp);
            if (hp != bot.hp)
                backend.UpdateHpAsync(room.roomId, hp, bot.uid).Forget();
            if (roomWave == bot.wave && frame.slimeLv == bot.slimeLv && frame.minions == bot.minions && !bot.breakTime)
                continue;
            // (2026-12-13) 기록 재생 봇도 wave가 바뀔 때 가끔 빠른 채팅
            if (roomWave != bot.wave && rng.NextDouble() < AI_CHAT_CHANCE)
                backend.UpdateChatAsync(room.roomId, $"{backend.ServerNowMs}|{MultiChat.RandomId(rng)}", bot.uid).Forget();
            backend.UpdateStatusAsync(room.roomId, new MultiStatus
            {
                wave = roomWave, slimeLv = frame.slimeLv, heroKey = frame.heroKey, minions = frame.minions, board = frame.board, breakTime = false,
            }, bot.uid, MultiStatus.From(bot)).Forget(); // (2026-12-20) 서버에 있는 봇 값과 다른 칸만
        }
    }

    PlayRecord Get(int slot)
    {
        if (slot < 0)
            return null;
        if (AiPlayRecordLibrary.IsLibrarySlot(slot))
            return AiPlayRecordLibrary.Get(slot); // (2026-12-20) 앱 내장 AI 기록 (서버에서 안 받음)
        if (cache.TryGetValue(slot, out PlayRecord r))
            return r;
        if (loading.Add(slot))
            Load(slot).Forget();
        return null;
    }

    async UniTaskVoid Load(int slot)
    {
        PlayRecord r = await PlayRecordStore.Instance.FetchRecordAsync(slot);
        loading.Remove(slot);
        if (r != null)
            cache[slot] = r;
    }
}
