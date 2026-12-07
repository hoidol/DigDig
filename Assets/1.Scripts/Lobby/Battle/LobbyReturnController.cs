using TMPro;
using UnityEngine;

// 로비 전투 화면의 보스 자리 표시 (2026-11-20)
// 씬 구성: BossMover(bossMoverTr) 하위에 Boss · NextBoss · BossTr · NextBossTr · WaveText · NextWaveText. 슬라임은 따로.
// 평소 화면 = 지금 잡아야 할 보스만 (NextBoss 숨김). 마지막 보스까지 다 잡았으면 최종 보스(wave 50)
// (2026-12-07 사용자) 보스를 처음 처치하고 돌아왔을 때의 보스 처치 연출(박치기 → 다음 보스)은 삭제
//   → 로비는 슬라임이 모닥불 옆에서 쉬는 모습(LobbyCampfire)
public class LobbyReturnController : MonoSingleton<LobbyReturnController>
{
    [Header("자리 (고정)")]
    public Transform bossTr;       // 보스 자리 (BossMover 하위)
    public Transform nextBossTr;   // 다음 보스 자리 (BossMover 하위, 비우면 NextBoss 처음 자리)
    public Transform bossMoverTr;  // 보스 쪽 전체를 움직이는 부모 (비우면 bossTr의 부모)
    [Header("보이는 것")]
    public LobbyBoss boss;      // 평소 = 지금 잡을 보스, 연출 = 처치한 보스(날아감)
    public LobbyBoss nextBoss;  // 다음 보스 (보스 처치 연출용이었음, 지금은 항상 숨김)
    public Transform slime;        // 모닥불 빌더가 위치 기준으로만 씀. (2026-12-07) 슬라임 자리는 코드가 고정하지 않음 → 씬에서 직접
    public TMP_Text curWaveText;   // Boss의 wave ("Wave 20"). BossMover 하위라 BossMover와 같이 움직임 (보스가 날아가도 그 자리)
    public TMP_Text nextWaveText;  // NextBoss의 wave ("Wave 40"). 최종 보스를 잡는 연출이면 NextBoss 없이 "Clear" 글씨만. 평소엔 숨김


    // 보스 그림. index = 보스 순번 - 1 (0 = wave 20, 1 = wave 40 …). 모자라면 마지막 그림, 비어 있으면 LobbyBoss 그림 그대로
    public Sprite[] bossSprites;


    // ---------- 규칙 (static, 테스트용) ----------

    // 처치한 보스 수. waveIdx = 저장값 maxWave(= 마지막으로 진행한 waveIdx). 보스 wave를 깨면 다음 waveIdx로 넘어가므로 waveIdx / 20
    public static int GetDefeatedBossCount(int waveIdx, bool isCleared)
    {
        if (isCleared)
            return GameSetting.LAST_WAVE / GameSetting.BOSS_WAVE_INTERVAL;
        return Mathf.Max(0, waveIdx) / GameSetting.BOSS_WAVE_INTERVAL;
    }

    // 다음에 잡을 보스 wave(표시 번호). 마지막 보스까지 잡았으면 0
    public static int GetNextBossWave(int defeatedBossCount)
    {
        int wave = (defeatedBossCount + 1) * GameSetting.BOSS_WAVE_INTERVAL;
        return wave <= GameSetting.LAST_WAVE ? wave : 0;
    }

    // 처음 처치한 보스가 있으면 그 wave(표시 번호), 없으면 0
    public static int GetNewlyDefeatedBossWave(int prevDefeatedBossCount, int waveIdx, bool isCleared)
    {
        int count = GetDefeatedBossCount(waveIdx, isCleared);
        return count > prevDefeatedBossCount ? count * GameSetting.BOSS_WAVE_INTERVAL : 0;
    }


    // ---------- 평소 화면 ----------

    bool homeSaved;
    Vector3 moverHome;
    Vector3 bossHomeLocal, nextBossHomeLocal, bossHomeScale, nextBossHomeScale;
    Quaternion bossHomeRot, nextBossHomeRot;

    Transform Mover => bossMoverTr != null ? bossMoverTr : (bossTr != null ? bossTr.parent : null);

    // 처음 자리·크기 기억
    void SaveHome()
    {
        if (homeSaved)
            return;
        homeSaved = true;
        if (Mover != null) moverHome = Mover.localPosition;
        if (boss != null) { bossHomeLocal = boss.transform.localPosition; bossHomeRot = boss.transform.localRotation; bossHomeScale = boss.transform.localScale; }
        if (nextBoss != null) { nextBossHomeLocal = nextBoss.transform.localPosition; nextBossHomeRot = nextBoss.transform.localRotation; nextBossHomeScale = nextBoss.transform.localScale; }
    }

    void Awake()
    {
        SaveHome();
    }

    // 선택한 스테이지 기록 기준으로 지금 잡을 보스만 보임 (BattleCanvas가 열릴 때·스테이지를 바꿀 때 호출)
    public void ShowStage(UserStage userStage)
    {
        if (userStage == null)
            return;
        int nextWave = GetNextBossWave(GetDefeatedBossCount(userStage.maxWave, userStage.isClear));
        ApplyLayout(nextWave);
    }

    // 평소 화면에 보이는 보스 wave: 다음에 잡을 보스, 다 잡았으면 최종 보스
    public static int GetDisplayBossWave(int nextBossWave) => nextBossWave > 0 ? nextBossWave : GameSetting.LAST_WAVE;

    // 평소 화면: BossMover·보스 원위치 (슬라임은 안 건드림), Boss = 지금 잡을 보스(다 잡았으면 최종 보스), NextBoss 숨김
    void ApplyLayout(int nextBossWave)
    {
        SaveHome();
        int bossWave = GetDisplayBossWave(nextBossWave);
        if (Mover != null)
            Mover.localPosition = moverHome;
        if (boss != null)
        {
            boss.transform.localPosition = bossTr != null && bossTr.parent == boss.transform.parent ? bossTr.localPosition : bossHomeLocal;
            boss.transform.localRotation = bossHomeRot;
            boss.transform.localScale = bossHomeScale;
            boss.Show(GetBossSprite(bossWave));
            boss.SetSpriteVisible(true);
        }
        if (curWaveText != null)
        {
            curWaveText.gameObject.SetActive(true);
            curWaveText.text = GetWaveLabel(bossWave);
        }
        if (nextWaveText != null)
            nextWaveText.gameObject.SetActive(false);
        if (nextBoss != null)
        {
            ResetNextBoss();
            nextBoss.Hide();
        }
    }

    void ResetNextBoss()
    {
        nextBoss.transform.localPosition = nextBossTr != null && nextBossTr.parent == nextBoss.transform.parent ? nextBossTr.localPosition : nextBossHomeLocal;
        nextBoss.transform.localRotation = nextBossHomeRot;
        nextBoss.transform.localScale = nextBossHomeScale;
    }

    // ---------- wave 글씨 ----------

    public const string CLEAR_TEXT = "Clear";

    public static string GetWaveLabel(int wave) => $"Wave {wave}";

    // NextBoss 글씨: 처치한 보스 다음 보스 "Wave 40", 최종 보스였으면 "Clear", 0이면 null
    public static string GetNextWaveLabel(int bossWave)
    {
        if (bossWave <= 0)
            return null;
        int next = bossWave + GameSetting.BOSS_WAVE_INTERVAL;
        return next <= GameSetting.LAST_WAVE ? GetWaveLabel(next) : CLEAR_TEXT;
    }

    Sprite GetBossSprite(int bossWave)
    {
        if (bossSprites == null || bossSprites.Length == 0)
            return null;
        int idx = Mathf.Clamp(bossWave / GameSetting.BOSS_WAVE_INTERVAL - 1, 0, bossSprites.Length - 1);
        return bossSprites[idx];
    }
}
