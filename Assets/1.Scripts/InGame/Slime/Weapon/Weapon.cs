using System;
using UnityEngine;
using Cysharp.Threading.Tasks;
using System.Collections.Generic;
using Unity.VisualScripting;
using LayerLab.ArtMakerUnity;

public abstract class Weapon : MonoBehaviour, IGun
{
    public const int COMBO_ATTACK_INTERVAL_MS = 100;
    public int initBulletCount;//초기 개수
    public float reloadTime;
    public AttackType attackType;
    // public BulletInventory bulletInventory;
    [SerializeField] public Transform attackPoint;
    // [SerializeField] public Transform dirTr;

    protected Slime player;
    protected SlimeStatManager statMgr;
    // CameraShake cameraShake;
    public Transform AttackPoint => attackPoint;
    public Vector2 AttackDir { get; private set; }

    // public bool IsReloading { get; private set; }
    // public List<string> loadedBullets = new List<string>();
    readonly BulletFiredEvent bulletFiredEvent = new();
    [SerializeField] float attackTimer;
    public LayerMask targetLayerMask;
    public SFXPlayer sfxPlayer;

    // Player 및 의존 컴포넌트 참조 초기화
    public void Init(Slime player)
    {
        this.player = player;
        // bulletInventory = GetComponentInChildren<BulletInventory>();
        statMgr = player.statMgr;
        // cameraShake = player.cameraShake;
        AttackDir = Vector2.zero;
        // dirTr.up = Vector2.right;

        GameEventBus.Subscribe<StartGameEvent>(OnStartGame);
    }

    void OnStartGame(StartGameEvent e)
    {

    }
    // public float attackFindRange = 10;
    // 가장 가까운 적 기준 공격 방향 계산
    public Vector2 GetAttackDirection()
    {
        Transform targetTr = FindTarget();

        if (targetTr == null)
        {
            // Debug.Log("BaseGun GetAttackDirection if (targetTr == null)");
            return Vector2.zero;
        }


        return (targetTr.position - transform.position).normalized;
    }
    public virtual Transform FindTarget()
    {
        return InGameUtil.FindTarget(transform.position, Slime.Instance.statMgr.AttackRange + 0.3f, targetLayerMask, Slime.Instance.EffectiveFindTargetType);
    }



    // 매 프레임 호출: 조준 방향 갱신 + 자동 발사 판정
    public void UpdateWeapon()
    {
        if (!GameManager.Instance.isPlaying) return;
        if (player.IsBeingDragged) return; // 드래그 중엔 공격 멈춤 (타이머도 안 참)
        if (HeroSlimeAbility.IsSlimeAway) return; // (2026-11-28) 용사가 스킬로 경로에 나가 있는 동안 (제일검 검기 질주 등) 칸의 슬라임은 공격 안 함


        // #if UNITY_EDITOR || !UNITY_ANDROID && !UNITY_IOS
        //         if (Input.GetMouseButton(0))
        //             dirTr.up = GetAttackDirection();    
        // #endif

        attackTimer += Time.deltaTime * statMgr.AttackSpeed / GameSetting.ATTACK_SPEED_PER_SECOND;
        if (attackTimer >= 1)
        {
            // 랜덤 타겟 차례면 이번 공격만 타겟 방식을 Random으로
            FindTargetType prevType = player.findTargetType;
            if (player.shotModifier.IsRandomShotTurn)
                player.findTargetType = FindTargetType.Random;

            AttackDir = GetAttackDirection();
            // Debug.Log("BaseGun UpdateWeapon ");
            Attack(AttackDir); // 방향을 한 번만 구함 (Random일 때 두 번 구하면 AttackDir과 달라짐)
            player.findTargetType = prevType;
        }

    }



    // 다음 Attack에서 발사할 멀티샷 수 누적 (아이템/어빌리티에서 호출)
    // public void RequestMulti(int count) => pendingMultiShot += count;
    // 다음 Attack에서 발사할 확산탄 수 누적
    // int pendingSpread;
    // public void RequestSpread(int count) => pendingSpread += count;

    // 추가 발사 요청 누적 후 순차 처리 시작 (중복 실행 방지) - 뒤따라 발사함
    // public void QueueExtraShot(int count = 1)
    // {
    //     extraShotCount += count;
    //     if (!processingExtraShots)
    //         ProcessExtraShots().Forget();
    // }

    // (2026-12-14) 상점 아이템 추가 공격: delay초 뒤 기본 공격 한 번 더 (추가 공격은 다시 아이템 판정 안 함, 공격 타이머는 그대로)
    bool extraAttacking;
    bool extraQueued;
    public void QueueExtraAttack(float delay)
    {
        if (extraAttacking || extraQueued)
            return;
        ExtraAttackAsync(delay).Forget();
    }

    async UniTaskVoid ExtraAttackAsync(float delay)
    {
        extraQueued = true;
        try
        {
            await UniTask.Delay(TimeSpan.FromSeconds(delay), cancellationToken: this.GetCancellationTokenOnDestroy());
        }
        catch (OperationCanceledException) { return; }
        finally { extraQueued = false; }
        if (GameManager.Instance == null || !GameManager.Instance.isPlaying || player.IsBeingDragged || HeroSlimeAbility.IsSlimeAway)
            return;
        Vector2 dir = GetAttackDirection();
        if (dir == Vector2.zero)
            return;
        float timer = attackTimer;
        extraAttacking = true;
        try { Attack(dir); }
        finally
        {
            extraAttacking = false;
            attackTimer = timer;
        }
    }

    // (2026-12-18 사용자) 추가 공격 여러 번 (interval초 간격, 이중 연격 에픽 광란 = 공격이 3번). 추가 공격은 다시 아이템 판정 안 함
    public void QueueExtraAttacks(int count, float interval)
    {
        if (count <= 0 || extraAttacking)
            return;
        ExtraAttacksAsync(count, interval).Forget();
    }

    async UniTaskVoid ExtraAttacksAsync(int count, float interval)
    {
        for (int i = 0; i < count; i++)
        {
            try
            {
                await UniTask.Delay(TimeSpan.FromSeconds(interval), cancellationToken: this.GetCancellationTokenOnDestroy());
            }
            catch (OperationCanceledException) { return; }
            if (GameManager.Instance == null || !GameManager.Instance.isPlaying || player.IsBeingDragged || HeroSlimeAbility.IsSlimeAway)
                return;
            Vector2 dir = GetAttackDirection();
            if (dir == Vector2.zero || extraAttacking)
                return;
            float timer = attackTimer;
            extraAttacking = true;
            try { Attack(dir); }
            finally
            {
                extraAttacking = false;
                attackTimer = timer;
            }
        }
    }

    // (2026-12-17) 기본 공격 번호: 공격(추가 공격 제외) 1번 = 1 증가. 공격 처리 중에만 CurrentAttackId = 그 번호 (그 밖 = 0)
    //   이 순간 만든 피해·탄에 AllyUnitDamageData.slimeAttackId로 붙음 → 한 공격이 여러 적을 맞혀도 1회 (일곱 번째 일격)
    //   무기 공격이 실제 공격이 아닌 용사(가디언 = 회전 방패가 때림)는 HeroSlimeAbility.CountsWeaponAttack = false → 대신 NextAttackId()로 직접 셈
    public int AttackSeq { get; private set; }
    public int CurrentAttackId { get; private set; }
    public int NextAttackId() => ++AttackSeq;

    // 실제 발사 처리: preAttack 콜백 → 멀티/확산 Shoot → postAttack 콜백 → 장전 판정
    public void Attack(Vector2 dir) //Player한테서만 불려야함
    {
        if (dir == Vector2.zero)
            return;
        HeroSlimeAbility countHero = player.abilityInventory?.Get<HeroSlimeAbility>();
        if (extraAttacking || (countHero != null && !countHero.CountsWeaponAttack))
        {
            AttackInner(dir);
            return;
        }
        AttackSeq++;
        CurrentAttackId = AttackSeq;
        try { AttackInner(dir); }
        finally { CurrentAttackId = 0; }
    }

    void AttackInner(Vector2 dir)
    {
        // if (IsReloading)
        //     return;

        // pendingMultiShot = 1;
        // pendingSpread = 0;
        // var (bullet, shotOrder) = SpendBullet();

        BulletSpec bullet = new SlimeBulletSpec();
        Slime.Instance.SetFacing(AttackDir.x >= 0);

        // (2026-11-25) 용사가 기본 공격을 직접 처리 (기사 = 근거리 휘두르기, 네크로멘서 = 원거리 슬래쉬) → 탄 없음
        HeroSlimeAbility hero = player.abilityInventory?.Get<HeroSlimeAbility>();
        if (hero != null && hero.TryAttack(dir))
        {
            player.shotModifier.CountAttack();
            player.abilityInventory?.OnSlimeAttack();
            attackTimer = 0f;
            if (sfxPlayer != null && hero.PlaysWeaponSound)
                sfxPlayer.Play();
            if (!extraAttacking)
                player.itemSupply.OnSlimeAttack(this); // (2026-12-14) 상점 아이템 (두번 베기·연속 샷 등)
            return;
        }
        // foreach (var e in player.itemInventory.preFires)
        //     e.OnPreFire(ref bullet, dir);

        // var bulletObject = bullet.GetBulletObject();

        Shoot(bullet, dir); // 메인 탄
        // Character.Instance.AddHp(-bullet.bulletData.consumeHp);

        // 다중 타겟: 추가 탄은 서로 다른 타겟을 노림 (fireds 콜백은 메인 탄에만)
        int count = 1 + player.shotModifier.RollBonusShootCount();
        if (count > 1)
        {
            List<Transform> targets = InGameUtil.FindTargets(transform.position, Slime.Instance.statMgr.AttackRange + 0.3f, targetLayerMask, Slime.Instance.EffectiveFindTargetType, count);
            // 추가 타겟이 없으면 추가 탄은 쏘지 않음 (같은 적을 다시 노리지 않음)
            for (int i = 1; i < Mathf.Min(count, targets.Count); i++)
            {
                Transform target = targets[i];
                Vector2 d = ((Vector2)(target.position - transform.position)).normalized;
                Shoot(bullet, d);
            }
        }
        player.shotModifier.CountAttack();
        Slime.Instance.abilityInventory?.OnSlimeAttack(); // 슬라임 성장 능력: 공격 횟수 (패시브 일제 사격·대지의 망치 등)
        if (!extraAttacking)
            player.itemSupply.OnSlimeAttack(this); // (2026-12-14) 상점 아이템 (두번 베기·연속 샷 등)


        // foreach (var e in player.itemInventory.fireds)
        //     e.OnFired(ref bullet, ref bulletObject, dir);
        // RunComboAttacks(dir).Forget();

        attackTimer = 0f;


        bulletFiredEvent.bullet = bullet;
        bulletFiredEvent.dir = dir;

        // BulletInventoryUI.Instance.FiredBullet(bullet.key, shotOrder);
        GameEventBus.Publish(bulletFiredEvent);
    }

    // 총알 인스턴스 생성 후 아이템/어빌리티 효과 적용하여 발사
    public SlimeBulletObject Shoot(BulletSpec bullet, Vector2 dir)
    {
        if (dir == Vector2.zero)
            dir = GetAttackDirection();

        if (bullet == null)
        {
            bullet = new SlimeBulletSpec();
        }

        SlimeBulletObject bulletObject = bullet.Instantiate(Slime.Instance) as SlimeBulletObject; // 총알 초기화됨
        bulletObject.transform.position = attackPoint.position;

        bulletObject.Shoot(dir, Slime.Instance.statMgr.AttackPower);
        TileRune tileRune = Slime.Instance.shotModifier.tileRune;
        if (tileRune != null)
            tileRune.OnFired(bulletObject);
        Slime.Instance.abilityInventory?.OnSlimeFired(bulletObject); // 슬라임 성장 능력 (연속탄·바운드 등)
        Slime.Instance.itemSupply.OnBulletFired(bulletObject); // (2026-12-14) 상점 아이템 (관통 화살촉)
        sfxPlayer.Play();
        return bulletObject;
    }





}
