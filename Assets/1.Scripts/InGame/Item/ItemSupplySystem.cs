using UnityEngine;

// (2026-12-16 사용자) 아이템 보급: 재화를 다이스 코인 하나로 모으고, 아이템은 보급 적 처치로만 얻음
//   - 보급 wave = wave 3·6·9… (ItemManager.SUPPLY_WAVE_INTERVAL, 싱글만). 엘리트는 시작 때 바로, 보급 적 1기는 일반 적 다음 맨 마지막 (BattleWave.SpawnLoop)
//   - 보급 적 = EnemyType.Supply: 방어 타입별 프리팹·데이터(EnemyData.csv Supply 행 = 체력 배율·이동 속도), 그림은 하나(Resources/Enemy/Supply/SupplyBody)
//     + 큰 체력바 + 머리 위 상자(Resources/Item/SupplyMark, 비우면 표시 없음). 만들기 = 메뉴 Tools/InGame/Create Supply Enemy
//   - 처치 → 보급 +1 (처치 자리 "보급 획득!") → wave가 끝나 브레이크가 시작되면 보급 창(ItemShopCanvas) 자동으로 열림
//     경로 끝까지 가면 보급 없음 ("보급 놓침")
//   - 창이 열리는 순서: 룬 보상 → 보급 (레벨업 창이 열려 있으면 닫힐 때까지 기다림, 각 창이 닫힐 때 TryOpen)
public static class ItemSupplySystem
{
    public const string MARK_PREFAB_PATH = "Item/SupplyMark";
    static readonly Color POP_COLOR = new Color(1f, 0.82f, 0.3f);

    public static bool IsActive => !MultiGame.IsRuleActive && Slime.Instance != null && Slime.Instance.itemShop != null;

    // waveIdx = 0부터 (wave 3 = 2)
    public static bool IsSupplyWave(int waveIdx) =>
        IsActive && (waveIdx + 1) % ItemManager.SUPPLY_WAVE_INTERVAL == 0 && !GameManager.IsLastWave(waveIdx);

    // 보급 적 1기 (프리팹 3.Prefabs/Stage/0/Enemy/SupplyEnemy/{방어 타입}SupplyEnemy, BattleWave.SpawnLoop 마지막)
    public static void SpawnCarrier(int waveIdx, DefenceType waveDefenceType)
    {
        Enemy enemy = BattleWave.SpawnEnemy(EnemyType.Supply, waveIdx, waveDefenceType);
        if (enemy == null)
            return;
        EffectManager.PlayPopText(enemy.HpPoint.position, TranslateManager.GetText("PopText_SupplyAppear"), POP_COLOR);
    }

    // Enemy.Destroy에서 (보급 적만)
    public static void OnCarrierRemoved(Enemy enemy, bool killed)
    {
        if (enemy == null)
            return;
        if (!killed)
        {
            EffectManager.PlayPopText(enemy.transform.position, TranslateManager.GetText("PopText_SupplyMissed"), new Color(1f, 0.45f, 0.4f));
            return;
        }
        Slime.Instance?.itemShop?.AddSupply();
        SoundManager.Play(SFXType.DiceCoinGet);
        EffectManager.PlayPopText(enemy.transform.position, TranslateManager.GetText("PopText_SupplyGet"), POP_COLOR);
    }

    // 브레이크타임 + 고를 보급이 있음 + 다른 창(룬 보상·레벨업)이 없을 때 보급 창 열기
    public static void TryOpen()
    {
        ItemShop shop = Slime.Instance != null ? Slime.Instance.itemShop : null;
        ItemShopCanvas canvas = ItemShopCanvas.Instance;
        if (shop == null || !shop.HasSupply || canvas == null || canvas.gameObject.activeSelf)
            return;
        if (GameManager.Instance == null || !GameManager.Instance.isBreakTime)
            return;
        if (RuneRewardSystem.IsOpen || InGame.LevelUpCanvas.IsBusy)
            return; // 그 창이 닫힐 때 다시 시도
        if (Slime.Instance.pendingRuneRewards > 0)
            return; // 아직 열리지 않은 룬 보상이 먼저 (레벨업은 버튼으로 여는 창이라 기다리지 않음)
        canvas.OpenCanvas();
    }
}
