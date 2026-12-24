using UnityEngine;

public class GameSetting
{
   // public const int MAX_EQUIPT_BULLET_COUNT = 5;
   // public const int MAX_MF_GROUP_POINT = 5; //MemoryFragment
   public static string FIRST_STAGE_KEY = "Normal_0"; // 스테이지 key = "{난이도}_{order}" (StageData.MakeKey, order 0부터)
   public static SlimeName INIT_CHARACTER_NAME = SlimeName.Lucky;
   // (2026-11-20) 초기 지급·레벨 지급 미니언 = Resources/MinionUnlockSetting 에셋에서 설정 (수확·팔랑이는 게임에서 뺌)
   public static string[] INIT_MINION_KEYS => MinionUnlockSetting.InitKeys;
   public static (string key, int lv)[] MINION_LEVEL_UNLOCKS =>
      System.Array.ConvertAll(MinionUnlockSetting.LevelUnlocks, e => (e.key, e.level));
   // (2026-11-19) wave마다 카드 3장 지급 → 드래그로 소환 (MinionOfferSystem). 골드 소환·강화·코인 표시는 숨김. 합성 결과 = 같은 종
   public const bool USE_WAVE_MINION_OFFER = true;
   // (2026-11-19) 카드 소환 비용 = 주사위 코인(Slime.diceCoin). 브레이크타임마다 WAVE_DICE_COIN 지급, 카드 가격 = MinionData.offerDiceCoinPrice(기본값이 OFFER_MINION_DICE_COIN_PRICE)
   public const int WAVE_DICE_COIN = 5;
   public const int OFFER_MINION_DICE_COIN_PRICE = 2;
   // (2026-12-24 사용자) 싱글도 멀티처럼 브레이크타임·Next 버튼 없이 진행 (WaveFlow): 일반 적을 다 잡으면 바로 다음 wave(엘리트는 안 잡아도 됨),
   //   wave 시작마다 슬롯 자동 스핀(다시 뽑기 대신 잠금), 레벨업·룬 창은 게임을 멈춤. false = 예전 브레이크타임 방식
   //   첫 플레이 튜토리얼(FirstPlay) 동안은 예전 방식(브레이크타임·Next), 튜토리얼이 끝나면 이 방식으로 넘어감
   public const bool SINGLE_CONTINUOUS_WAVE = true;
   // 싱글 연속 진행 주사위 코인: 시작 SINGLE_START_DICE_COIN개, 이후 wave가 시작될 때마다 +SINGLE_WAVE_DICE_COIN개 (남은 코인은 쌓임)
   //   (예전 브레이크타임 = wave마다 WAVE_DICE_COIN개로 맞춤, 이월 없음)
   public const int SINGLE_START_DICE_COIN = WAVE_DICE_COIN;
   public const int SINGLE_WAVE_DICE_COIN = WAVE_DICE_COIN;
   // (2026-12-24 사용자) 싱글 연속 진행 wave 시간 제한: wave 시작 후 이 시간(게임 시간, 레벨업·룬 창으로 멈춘 동안은 안 셈) 안에 다 못 잡아도 다음 wave 시작
   //   남은 적은 그대로 다음 wave와 겹침 (겹친 wave까지 일반 적을 다 잡아야 클리어·보상). 마지막 wave(보스)는 제한 없음. 남은 시간 = WaveTimerPanel
   //   (2026-12-24 사용자) 90 → 60초
   public const float SINGLE_WAVE_TIME_LIMIT = 60f;
   // (2026-12-24 사용자) 싱글 주사위 코인 최대 보유 수 (넘치는 코인은 버림), 화면 = "5/10". 멀티는 제한 없음(개수만 표시)
   public const int SINGLE_MAX_DICE_COIN = 10;
   public static int MaxDiceCoin => MultiGame.IsRuleActive ? int.MaxValue : SINGLE_MAX_DICE_COIN;
   // 게임에서 쓰는 미니언 =초기 지급 + 레벨 지급. 뽑기·미니언 관리 화면은 이 목록만
   public static bool IsUsedMinion(string key) =>
      System.Array.IndexOf(INIT_MINION_KEYS, key) >= 0 || System.Array.FindIndex(MINION_LEVEL_UNLOCKS, e => e.key == key) >= 0;
   // 미니언 표시 순서 (등급 없음, 2026-11-20) = 초기 지급 순서 → 레벨 지급 순서. 목록에 없으면 맨 뒤
   public static int GetMinionOrder(string key)
   {
      int idx = System.Array.IndexOf(INIT_MINION_KEYS, key);
      if (idx >= 0)
         return idx;
      idx = System.Array.FindIndex(MINION_LEVEL_UNLOCKS, e => e.key == key);
      return idx >= 0 ? INIT_MINION_KEYS.Length + idx : int.MaxValue;
   }
   public static int MINION_SLOT_COUNT = 5;
   public static int PLAY_COST_ENERGE = 5;
   public static int MULTI_UNLOCK_LEVEL = 3; // (2026-12-11 사용자) 멀티 플레이 = 유저 레벨 3부터 (로비 하단 [멀티 플레이] 잠금 표시)
   public static int MAX_ENERGE = 50; // (2026-12-01) 30 → 50

   // 마지막 wave(표시 번호, 2026-11-19 무한 → 80, 2026-11-20 → 60, 2026-11-26 → 50). 이 wave(보스)를 처치하면 게임 클리어
   // (2026-12-23 사용자) 싱글 45 · 멀티 60. 마지막 wave = 보스 (GameManager.GetWaveType)
   public const int SINGLE_LAST_WAVE = 45;
   public const int MULTI_LAST_WAVE = 60;
   public static int LAST_WAVE => MultiGame.IsRuleActive ? MULTI_LAST_WAVE : SINGLE_LAST_WAVE;
   // (2026-12-13 사용자) 열린 스테이지 수: 지금은 스테이지 1(order 0)만. 클리어해도 다음 스테이지로 안 감(StageData 에셋이 더 있어도 무시)
   // 테스트 패널(로비 [스테이지] 탭)은 그 밖의 번호도 스테이지 1 수치 + 그 번호 맵으로 시작 가능
   public const int OPEN_STAGE_COUNT = 1;
   // (2026-11-26) 마지막 보스 wave에는 보스와 함께 일반 적도 이만큼 (FINAL_BOSS_WAVE_SPAWN_INTERVAL 간격, BossWave). 다른 보스 wave는 보스만
   // (2026-11-27) 100 → 50마리, 간격 0.5 → 2초, 보스를 잡으면 남은 소환 취소
   public const int FINAL_BOSS_WAVE_NORMAL_COUNT = 50;
   public const float FINAL_BOSS_WAVE_SPAWN_INTERVAL = 2f;
   // N번째 wave(1부터)가 마지막 wave면 보스, ELITE_WAVE_INTERVAL의 배수면 엘리트 (보스 우선)
   public const int ELITE_WAVE_INTERVAL = 5;
   // (2026-12-23 사용자) 보스 = 마지막 wave만 (GameManager.GetWaveType이 IsLastWave로 판정). 이 값은 로비 보스 표시(LobbyReturnController)용 = 싱글 마지막 wave
   //   (이전 2026-12-05 50: wave 50 보스, 2026-11-26 25, 그 전 20)
   public const int BOSS_WAVE_INTERVAL = SINGLE_LAST_WAVE;
   // 일반 적 처치 코인이 이 wave 수마다 +1 (NormalEnemy.GetKillGold, 2026-11-19 이전 10)
   public const int KILL_GOLD_WAVE_INTERVAL = 20;

   // (2026-11-22) 인게임 슬라임 레벨: 경험치는 주사위 코인으로 구매만 (처치 경험치 없음, SlimeExpBuyPanel)
   // (2026-11-23) 최대 Lv.9, 필요 경험치 = 레벨마다 표 (Lv.0→1 ~ Lv.8→9). 최대 레벨이면 경험치 MAX (더 못 삼)
   // (2026-11-24) 최대 Lv.8 (Lv.8 = 3단계 스킬 "용사가 될거야!"). 표는 Lv.0→1 ~ Lv.7→8
   public const int SLIME_MAX_LEVEL = 12;
   public static readonly int[] SLIME_LEVEL_EXPS = { 2, 2, 3, 3, 4, 4, 5, 5, 6, 6, 7, 7 };
   // (2026-11-26 최신) 용사 스킬 소모 에너지 (모든 용사 공통, index = 스킬 단계): 1단계 1 · 2단계 1 · 3단계(용사가 될거야!) 2
   public static readonly int[] HERO_SKILL_COSTS = { 1, 1, 2 };
   // (2026-11-24) 용사 에너지: wave 중 HERO_ENERGY_CHARGE_TIME초마다 1개 충전
   //   (2026-11-25 삭제: 정예병 칸 미니언 처치로 충전 시간 감소)
   // (2026-11-25) 충전 60 → 30초, 최대 개수 = 슬라임 레벨 기준 (Lv.2 = 2개, Lv.4 = 3, Lv.6 = 4, Lv.8 = 5. 이전: 해방한 스킬 수)
   public const float HERO_ENERGY_CHARGE_TIME = 30f;
   // (2026-11-25) 에너지 최대 = 1단계 스킬 해방 때 2개, 이후 자동 증가 없음 → 용사 강화 카드 "에너지 보유 증가"(+1/Lv, 최대 3)로만 (이전: 슬라임 레벨 기준 2→3→4→5)
   public const int HERO_ENERGY_BASE_MAX = 2;
   public const float HERO_MIN_CHARGE_TIME = 5f; // 충전 가속 카드를 다 골라도 이 아래로는 안 줄어듦 (2026-11-26 15 → 5: ×0.8 5레벨 = 9.8초까지 내려가게)
   // 경험치 구매: 주사위 코인 BUY_EXP_DICE_COIN_PRICE개 → 경험치 BUY_EXP_AMOUNT
   public const int BUY_EXP_DICE_COIN_PRICE = 2;
   // (2026-12-01 삭제) 브레이크타임 룬 강화 버튼 (이전: 주사위 코인 3개로 레벨 +1)

   // (2026-11-29 삭제) 브레이크타임 미니언 이동 = 무료 (MinionFieldController.IsMinionPositionLockedNow). 이전: 주사위 코인 2개
   // public const int MOVE_MINION_DICE_COIN = 2;
   public const int BUY_EXP_AMOUNT = 1;
   // (2026-11-23) 슬라임 레벨업 보상: 레벨이 오를 때마다 주사위 코인 +1 (Slime.AddExp, 레벨업 창 아래에 표시)
   public const int LEVEL_UP_DICE_COIN = 1;
   // 보너스 엘리트: 다음 브레이크타임 주사위 코인 +1 (경험치 없음)
   public const int BONUS_ELITE_NEXT_DICE_COIN = 1;
   // (2026-12-03) 적 체력 구간 배율(StageData.csv CycleHpMuls)이 바뀌는 wave 간격: 5 wave마다 (wave 1~5 = [0], 6~10 = [1] …). 이전: 보스 주기(25)
   public const int HP_CYCLE_WAVE_INTERVAL = 5; // (2026-12-06 사용자) 5 wave마다 CycleHpMuls 다음 칸 (이전 10)
   public const float HERO_SKILL_COOLDOWN = 3f; // (2026-12-06 사용자) 용사 스킬을 쓴 뒤 같은 스킬 다시 쓰기까지 (게임 시간)
   // 구간 체력 배율의 기본값: StageData.csv CycleHpMuls가 비었을 때만 구간마다 곱함 (StageData.GetCycleHpMul)
   public const float HP_MUL_PER_BOSS_CYCLE = 1.1f;

   public const float WAVE_TIME = 90; // (2026-11-24) 카드 소환 모드에선 시간 제한 없음(시간 초과 처리 삭제). 카드 소환 모드가 아닐 때의 wave 시간
   public const int WAVE_ENEMY_COUNT = 35; // (2026-12-24 사용자) 싱글 40 → 35. 한 wave에 소환하는 일반 적 총 수 (ENEMY_SPAWN_INTERVAL 간격, 2026-11-15 시간 기준 → 마리 수 기준)
   public const float ENEMY_SPAWN_INTERVAL = 0.5f;

   public const float ENEMY_HP_INCREASE_INTERVAL = 10f; // 페이즈 시작 후 이 시간(초)마다 체력 증가
   public const float ENEMY_HP_REACH_RATIO = 0.5f; // 웨이브 끝에 (다음 페이즈 체력 - 현재 페이즈 체력)의 10%까지 도달
   // public const int DRAW_ITEM_DICE_COIN_PRICE = 15; // 타일 아이템 뽑기 가격 = 주사위 코인 고정 (뽑을수록 오르지 않음, 2026-11-14)
   // public const int INIT_DRAW_ITEM_CHANCE = 100; // 아이템 뽑기 성공 확률(%). 성공할 때마다 감소
   // public const int DECREASE_DRAW_ITEM_CHANCE = 5;
   // public const int MIN_DRAW_ITEM_CHANCE = 10;
   // public const int SELL_TILE_ITEM_PRICE = 2; // 타일 아이템 판매 시 받는 코인
   // public const int SELL_MINION_BASE_PRICE = 5; // 미니언 판매 가격 = 5 + 5 × mergeLevel (mergeLevel 0부터)
   // public const int SELL_MINION_PRICE_PER_MERGE_LEVEL = 5;
   // public const int INIT_SPAWN_PRICE = 10;
   // public const int INCREASE_SPAWN_PRICE = 1;
   // public const int REINFORCE_PRICE_PER_LEVEL = 50; // 슬라임 종 강화 가격 = 30 × (현재 reinforceLevel + 1) → 30, 60, 90... (최대 레벨 없음)
   public const int BLOCKED_TILE_COUNT = 3; // 게임 시작 시 랜덤으로 막는 타일 수

   public const int LEVEL_TO_GROWUP2 = 2;//0,1,2 되어야됌
   public const int MINION_MIN_EXIST_COUNT = 5; // (2026-12-20 사용자) 슬라임 = 5, 용사(Lv.1)가 되면 +2 = 7 (LevelUpChoiceRule.HERO_MINION_COUNT_ADD). 이전 7 // (2026-12-04) 기본 필드 최대 미니언 수 5 → 용사 Lv.3·5·7·9·11에 +1씩 최대 10 (LevelUpChoiceRule.MINION_COUNT_UP_LEVELS), 이전 10 고정

   public static float ATTACK_SPEED_PER_SECOND = 50f; // AttackSpeed가 이 값이면 초당 1회 공격 (Orbit은 이때 orbitRotationSpeed로 회전)

   // public const int MERGE_REINFORCE_MAX_EXP =3;

   public static float INIT_CRIT_POWER = 1.5f;
}
