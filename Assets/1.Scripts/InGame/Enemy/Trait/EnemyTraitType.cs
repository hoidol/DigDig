using UnityEngine;

// (2026-12-28 사용자) 적 특성: 방어 타입과 별개인 두 번째 축. 특성마다 답이 되는 미니언이 다르게 (난이도 = 체력만이 아니라 적 구성)
// 프리팹·에셋·저장값에 번호로 남을 수 있음 → 새 특성은 맨 뒤에만 추가
public enum EnemyTraitType
{
    None,
    Rush,    // 질주: 빠르고 체력 낮음 → 제어(예티·플릭·스냅·트립)
    Swarm,   // 떼거리: 마리 수 많고 체력 낮음 → 범위·연쇄·관통
    Giant,   // 거대: 마리 수 적고 체력 높음·느림 → 단일 강공·화상
    Regen,   // 재생: 체력 회복, 화상·출혈 중엔 멈춤 → 신더·피어·테어
    Shield,  // 보호막: 피격 N번 무효 → 자주 때리는 미니언
    Stealth, // 은신: 주기적으로 투명(겨냥 불가), 바닥·회전체 공격엔 맞고 맞으면 잠깐 드러남
    FrostResist, // 냉기 저항: 냉기 슬로우 세기·빙결 시간 절반
    TwinElite,   // 쌍둥이 엘리트: 엘리트 wave마다 엘리트 EliteCount(2)마리, 체력 × EliteHpMul(0.7). 1마리 = wave 시작, 나머지 = 일반 적 마지막 소환 때
    FireWeak,    // 화염 약점: WeakMinions(화염 미니언) 피해 × WeakMul(1.5). 냉기 저항과 짝 (강점 + 약점)
}

// EnemyTraitData.csv 한 행 (수치는 임시, 사용자가 CSV에서 수정)
[System.Serializable]
public class EnemyTraitData
{
    public EnemyTraitType type;
    public float speedMul = 1f;     // 이동 속도 배율
    public float hpMul = 1f;        // 체력 배율
    public float countMul = 1f;     // wave 일반 적 마리 수 배율 (소환 간격은 반대로 줄어 wave 길이는 같음)
    public float scale = 1f;        // 몸 크기 배율
    public float regenPerSec;       // 초당 최대 체력의 % 회복 (재생)
    public float regenPauseTime = 2f; // 맞은 뒤 이 시간(초) 동안 회복 멈춤 (재생)
    public int shieldHits;          // 막는 피격 횟수 (보호막)
    public float hideTime;          // 투명 유지 시간 (은신)
    public float showTime;          // 보이는 시간 (은신)
    public float revealTime;        // 맞으면 드러나는 시간 (은신)
    public float frostMul = 1f;     // 냉기 슬로우 세기·빙결 시간 배율 (냉기 저항 0.5)
    public bool strongEnemy;        // 엘리트·보스에게도 붙을 수 있음 (마리 수·크기 특성은 false)
    public bool eliteWave;          // 엘리트 wave 전용 특성 (쌍둥이 엘리트): 그 판 모든 엘리트 wave에 적용
    public int eliteCount = 1;      // 엘리트 wave 엘리트 마리 수
    public float eliteHpMul = 1f;   // 그 엘리트 체력 배율
    public string[] weakMinions = new string[0]; // 약점: 이 미니언들(key)에게 받는 피해 × weakMul (1보다 작으면 내성)
    public float weakMul = 1f;

    public static string[] ParseKeys(string text)
    {
        var list = new System.Collections.Generic.List<string>();
        if (!string.IsNullOrWhiteSpace(text))
            foreach (string part in text.Split('/'))
                if (!string.IsNullOrWhiteSpace(part)) list.Add(part.Trim());
        return list.ToArray();
    }

    public string Name => TranslateManager.GetTextOr($"EnemyTrait_{type}", type.ToString());
    public string Desc => TranslateManager.GetTextOr($"EnemyTrait_{type}_Desc", "");
    public Sprite Icon => Resources.Load<Sprite>($"Icons/EnemyTrait/{type}"); // 그림이 없으면 null (아이콘 칸 숨김)
}
