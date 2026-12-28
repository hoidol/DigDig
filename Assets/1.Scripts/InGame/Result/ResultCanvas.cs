using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

public class ResultCanvas : CanvasUI<ResultCanvas>
{
    protected override void PlayOpenSound() { } // 보상 소리(RewardGet)가 따로 남
    public TMP_Text resultTitleText; // 클리어 = "STAGE CLEAR!" / 아니면 "GAME OVER" (비우면 하위 ResultTitleText)
    public TMP_Text curWaveText;     // "WAVE N"
    // public TMP_Text bestWaveText;
    public GameObject newRecordObj;
    // (2026-11-28) 보상 = 경험치만 → 보상 패널 대신 EXP 줄 (씬 Bg 하위 ExpTitleText·ExpValueText·ExpSlider/CurLv·LvUpText, 메뉴 Tools/InGame/Setup Result Exp UI)
    [Header("경험치")]
    public TMP_Text expValueText;   // "+28": 0부터 빠르게 올라감
    public Slider expSlider;        // 받기 전 경험치에서 차오름 (레벨이 오르면 끝까지 → 0부터 다시), 최대 레벨이면 1
    public TMP_Text curLvText;      // ExpSlider/CurLv 하위: 유저 레벨 숫자, 최대 레벨이면 "MAX"
    public GameObject lvUpText;     // 이번 보상으로 레벨이 오르면 켬 ("Level Up!")
    public float expCountDuration = 0.8f;
    public GameObject adDoubleRewardButton; // 광고 보고 EXP 2배 (한 판에 1번)
    // (2026-11-27) 게임 기록: 통계 칸 + 피해 순위 (씬에 만들어 연결: Tools/InGame/Add Result Stats To ResultCanvas)
    public ResultStatsPanel statsPanel;

    // 이번 결과 화면에서 지급한 기본 보상 (2배 = 같은 양을 한 번 더 지급). (2026-11-27) 골드 삭제 → 경험치만
    int rewardExp;
    int startLv, startExp; // 결과 보상을 받기 전 유저 레벨·경험치 (바 연출 시작점)
    float shownGain;       // 지금 화면에 보이는 받은 경험치 (연출 중 값)
    Tween expTween;
    bool isDoubled;
    bool isWatchingAd; // 광고 보는 동안 중복 클릭·홈 이동 방지

    public bool IsDoubled => isDoubled;

    // (2026-11-26) 클리어 팁 입력 (씬에 만들어 연결: Tools/InGame/Add ClearTip Input To ResultCanvas)
    public ClearTipInputPanel clearTipInput;
    public ClearTipInputPanel ClearTipInput => clearTipInput != null ? clearTipInput : (clearTipInput = GetComponent<ClearTipInputPanel>());

    public override void OpenCanvas(Action closeCallback = null)
    {
        // (2026-11-27) 멀티 판: 싱글 결과·보상 대신 멀티 결과 창 (순위·전적, MultiInGameSession)
        if (MultiGame.IsActive && MultiInGameSession.Instance != null)
        {
            MultiInGameSession.Instance.OnLocalGameEnded(GameManager.Instance.isCleared);
            return;
        }

        base.OpenCanvas(closeCallback);

        isDoubled = false;
        isWatchingAd = false;
        UpdateCanvas();
    }

    void UpdateCanvas()
    {
        string stageKey = GameManager.Instance.stageData.key;
        if (!MultiGame.IsActive)
        {
            PlayRecorder.Finish(GameManager.Instance.isCleared); // (2026-11-27) 플레이 기록: 로컬 백업 → 서버
            RetryEnergyBuff.RecordResult(GameManager.Instance.isCleared); // (2026-11-30) 실패면 다음 판 시작에 광고 버프 팝업
        }
        // 한 판 = 결과 화면까지 (부활해도 같은 판)
        UserDataManager.Instance.userStageManager.TryStage(stageKey);
        GameEventBus.Publish(new TryStageEvent(stageKey));

        UserStage userStage = UserDataManager.Instance.userStageManager.GetUserStage(stageKey);
        // (2026-11-24) 제목: 스테이지 클리어(마지막 wave 보스 처치) = STAGE CLEAR!, 아니면 GAME OVER
        if (resultTitleText == null)
            resultTitleText = FindChildText("ResultTitleText");
        if (resultTitleText != null)
            resultTitleText.text = GameManager.Instance.isCleared ? "STAGE CLEAR!" : "GAME OVER";
        // wave 표시 UI가 씬에 없어도 보상은 지급되도록 (없으면 표시만 생략)
        if (curWaveText != null)
            curWaveText.text = $"WAVE {GameManager.Instance.waveIdx + 1}";
        // if (bestWaveText != null)
        //     bestWaveText.text = (Mathf.Max(userStage.maxWave, GameManager.Instance.waveIdx) + 1).ToString();
        if (newRecordObj != null)
            newRecordObj.SetActive(GameManager.Instance.waveIdx > userStage.maxWave);


        // 넘긴 wave 수 = waveIdx (진행 중이던 wave는 제외). 클리어면 마지막 wave까지 모두 넘김
        bool isCleared = GameManager.Instance.isCleared;
        int passedWaveCount = isCleared ? GameManager.Instance.waveIdx + 1 : GameManager.Instance.waveIdx;
        if (isCleared)
        {
            // (2026-12-07) 업적: 슬라임이 피해를 하나도 안 받았으면 퍼펙트, 용사로 변신하지 않았으면 신화(슬라임 클리어)
            bool perfect = GameResultStats.SlimeDamageTaken <= 0;
            // (2026-12-28 사용자) 싱글 첫 클리어 → 로비로 돌아가면 다음 난이도 안내 창
            if (!MultiGame.IsActive && !userStage.isClear)
                Lobby.LobbyManager.FirstClearedStageKey = stageKey;
            UserDataManager.Instance.userStageManager.ClearStage(stageKey, perfect);
            if (Slime.Instance != null && Slime.Instance.abilityInventory?.Get<HeroSlimeAbility>() == null)
                UserDataManager.Instance.userHeroManager.AddSlimeClear();
        }
        // (2026-11-26) 클리어면 "클리어 팁 남기기" 입력칸 (로비 전투 화면 하단 띠지에 흐름)
        ClearTipInputPanel tipPanel = ClearTipInput;
        if (tipPanel != null)
        {
            if (isCleared && ClearTipManager.CanWrite(stageKey))
                tipPanel.Show(stageKey);
            else
                tipPanel.Hide();
        }

        // 게임 기록 (통계 칸 + 피해 순위)
        if (statsPanel != null)
            statsPanel.Show();
        else
            Debug.LogWarning("[ResultCanvas] statsPanel 없음 — 메뉴 Tools/InGame/Add Result Stats To ResultCanvas");

        //최대 깊이에 따라서 보상 받게 하자
        // float distance = Vector2.Distance(Character.Instance.transform.position,Vector2.zero); 
        // distanceText.text = distance.ToString();            

        // 최대 레벨이면 경험치 보상 없음 (0으로 유지)
        var myInfo = UserDataManager.Instance.userMyInfoManager;
        startLv = myInfo.userMyInfoData.lv;
        startExp = myInfo.userMyInfoData.exp;
        // (2026-12-01) 웨이브 1당 경험치 1 → (2026-12-17) UserExpConfig.ExpPerWave (서버 게임 수치)
        rewardExp = UserMyInfoManager.GetGainExp(myInfo.userMyInfoData.lv, UserExpConfig.GetWaveRewardExp(passedWaveCount));
        myInfo.AddExp(rewardExp);
        UserMyInfoManager.unshownGainExp += rewardExp; // 로비에서 바가 차오르는 연출

        ShowExp(0f, rewardExp);
        SoundManager.Play(isCleared ? SFXType.GameClear : SFXType.RewardGet); // (2026-12-04) 클리어면 클리어 팡파레

        UserDataManager.Instance.userStageManager.EndStage(GameManager.Instance.stageData.key, GameManager.Instance.waveIdx); // 저장값 = waveIdx (클리어면 59 = 표시 60)
    }

    TMP_Text FindChildText(string name)
    {
        foreach (var t in GetComponentsInChildren<TMP_Text>(true))
            if (t.name == name)
                return t;
        return null;
    }

    #region 경험치 표시
    // (2026-11-28) from → to 받은 경험치로 숫자가 빠르게 올라가고 바가 차오름 (실제 시간, 창이 열린 뒤 시작)
    void ShowExp(float from, float to)
    {
        if (expValueText == null || expSlider == null || curLvText == null)
            Debug.LogWarning("[ResultCanvas] EXP 줄 연결 없음 — 메뉴 Tools/InGame/Setup Result Exp UI");
        if (lvUpText != null)
            lvUpText.SetActive(false);
        expTween?.Kill();
        SetExpDisplay(from);
        if (to > from)
            expTween = DOTween.To(() => shownGain, SetExpDisplay, to, expCountDuration)
                .SetEase(Ease.OutCubic).SetUpdate(true).SetLink(gameObject);
        else
            SetExpDisplay(to);

        // 받을 경험치가 없거나(최대 레벨) 이미 2배를 받았으면 버튼 숨김
        if (adDoubleRewardButton != null)
            adDoubleRewardButton.SetActive(!isDoubled && rewardExp > 0);
    }

    void SetExpDisplay(float gain)
    {
        shownGain = gain;
        var (lv, exp) = UserMyInfoManager.AdvanceExp(startLv, startExp, gain);
        bool max = UserMyInfoManager.IsMaxLevel(lv);
        if (expValueText != null)
            expValueText.text = $"+{Mathf.RoundToInt(gain)}";
        if (expSlider != null)
            expSlider.value = max ? 1f : exp / UserMyInfoManager.CalcMaxExp(lv);
        if (curLvText != null)
            curLvText.text = max ? "MAX" : lv.ToString();
        if (lvUpText != null && lv > startLv && !lvUpText.activeSelf)
        {
            lvUpText.SetActive(true);
            Transform t = lvUpText.transform;
            t.DOKill();
            t.localScale = Vector3.one * 0.5f;
            t.DOScale(1f, 0.3f).SetEase(Ease.OutBack).SetUpdate(true).SetLink(lvUpText);
        }
    }

    public float ShownGainExp => shownGain; // 테스트
    #endregion

    // 광고 보고 EXP 2배. 광고 성공 시에만
    public void OnClickedDoubleReward()
    {
        if (isDoubled || isWatchingAd)
            return;
        if (rewardExp <= 0)
            return;

        isWatchingAd = true;
        AdManager.Show("result_double_reward", AdType.RA, async (success) =>
        {
            await UniTask.SwitchToMainThread(); // 광고 SDK 콜백은 메인 스레드가 아닐 수 있음
            isWatchingAd = false;
            if (success)
                GiveDoubleReward();
        });
    }

    // 기본 보상과 같은 양을 한 번 더 지급 → 합계 2배
    void GiveDoubleReward()
    {
        if (isDoubled)
            return;
        isDoubled = true;

        if (rewardExp > 0)
        {
            UserDataManager.Instance.userMyInfoManager.AddExp(rewardExp);
            UserMyInfoManager.unshownGainExp += rewardExp;
        }
        ShowExp(shownGain, rewardExp * 2); // 지금 보이는 값에서 2배까지 이어서 올라감
        SoundManager.Play(SFXType.RewardDouble);
    }

    public void OnClickedHome()
    {
        if (isWatchingAd || ForcedAdSystem.IsShowing)
            return;
        // (2026-12-18) 강제 광고 (접속 2일차부터, 구매자 제외) → 로비
        ForcedAdSystem.ShowOnResultToLobby(GoLobby);
    }

    void GoLobby()
    {
        CloseCanvas();
        if (MultiGame.IsActive && MultiMatchManager.Exists) // (2026-11-27) 멀티 판을 나감 (멀티 상태 정리 + 로비, 싱글 저장본은 로비 [이어하기])
        {
            MultiMatchManager.Instance.ExitMultiGame();
            return;
        }
        FadeCanvs.Instance.FadeOutIn(null, () => { SceneManager.LoadScene("Lobby"); });
    }
}
