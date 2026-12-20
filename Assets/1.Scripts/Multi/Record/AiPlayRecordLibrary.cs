using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// (2026-12-20 사용자) 앱에 넣은 AI 플레이어 기록 (멀티 규칙으로 AI가 실제로 플레이한 판, Resources/AiPlayRecords/*.json)
// - 만들기 = Tools/make-ai-records.sh (테스트 복사본에서 MultiAiRecordRun → 이 폴더로 복사). 밸런스가 바뀌면 다시 만들어 빌드에 넣음
// - AI 봇 고르기(MultiGame.PickAiRecords): 실제 유저 멀티 기록(서버) 먼저 → 모자라면 이 기록 → 그래도 모자라면 다른 기록
// - 봇 정보의 기록 칸(aiSlot) = SLOT_BASE + 순번 (서버 칸 0~99와 겹치지 않음, firebase/multi.rules.json이 1000~1999 허용)
//   방장이 바뀌어도 새 방장 기기의 같은 순번 기록 재생. 앱 버전이 달라 개수가 다르면 순번을 개수로 나눈 나머지 (봇이 멈추지 않게)
public static class AiPlayRecordLibrary
{
    public const string RESOURCES_DIR = "AiPlayRecords";
    public const int SLOT_BASE = 1000;
    public const int SLOT_MAX = 1999; // 서버 규칙 aiSlot 상한

    static List<PlayRecord> records;

    public static IReadOnlyList<PlayRecord> All
    {
        get
        {
            Load();
            return records;
        }
    }

    public static bool IsLibrarySlot(int slot) => slot >= SLOT_BASE && slot <= SLOT_MAX;

    static void Load()
    {
        if (records != null)
            return;
        records = new List<PlayRecord>();
        foreach (TextAsset asset in Resources.LoadAll<TextAsset>(RESOURCES_DIR).OrderBy(a => a.name, System.StringComparer.Ordinal))
        {
            PlayRecord r = null;
            try { r = JsonUtility.FromJson<PlayRecord>(asset.text); }
            catch (System.Exception e) { Debug.LogWarning($"[AiPlayRecord] 읽기 실패 {asset.name} : {e.Message}"); }
            if (r != null && r.frames != null && r.frames.Count >= PlayRecordStore.MIN_FRAMES)
                records.Add(r);
            if (records.Count > SLOT_MAX - SLOT_BASE)
                break;
        }
    }

    // 봇 고르기용 요약 (slot = SLOT_BASE + 순번)
    public static List<PlayRecordSummary> Summaries()
    {
        Load();
        var list = new List<PlayRecordSummary>();
        for (int i = 0; i < records.Count; i++)
            list.Add(PlayRecordStore.Summarize(records[i], SLOT_BASE + i));
        return list;
    }

    public static PlayRecord Get(int slot)
    {
        Load();
        if (!IsLibrarySlot(slot) || records.Count == 0)
            return null;
        return records[(slot - SLOT_BASE) % records.Count];
    }

    // 테스트: 다시 읽기
    public static void ReloadForTest() => records = null;
}
