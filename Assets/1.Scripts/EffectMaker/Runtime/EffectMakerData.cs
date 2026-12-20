using System;
using UnityEditor;
using UnityEngine;

namespace EffectMaker
{
    // 이펙트를 누가 쓰는지
    public enum CasterType
    {
        Minion,
        Slime,
        Gate,   // (2026-12-13 사용자) 적이 나오는 마계문(2.Sprites/Gate.png). 시전자 위치 이펙트 = 입 안 가운데, 문 크기에 맞춰 문 뒤에 그려짐
    }

    // 이펙트가 생기는 자리
    public enum SpawnTarget
    {
        Caster,         // 시전자(미니언/슬라임) 위치
        NearestEnemy,   // 시전자와 가장 가까운 적
        AllEnemies,     // 적 전부
        TileCenter,     // 2x2 타일 가운데
        CasterToEnemy,  // 시전자 위치에서 가장 가까운 적 쪽으로 회전
        ChainBolt,      // (2026-12-09) 전디 기본 공격처럼 시전자 → 가까운 적 3기로 노란 번개 선이 뻗고 닿을 때마다 그 적에게 이펙트 (선 = 게임 값 복사)
        RodBolts,       // (2026-12-09) 전도니처럼 피뢰침 2개와 시전자를 잇는 번개 선을 켜 두고, 선에 닿은 적에게 0.5초마다 이펙트
        BulletHit,      // (2026-12-09) 시전자가 미니언 탄(AddressableResources/BulletObject/Minion/{key} 그림)을 가장 가까운 적에게 쏘고, 닿으면 그 자리에 이펙트 = 적중 이펙트 확인용
        Projectile,     // (2026-12-11) 칸 이펙트 자체가 탄: 시전자에서 가장 가까운 적으로 날아감(+x = 앞), 닿으면 방출을 멈추고(꼬리는 사라지게) 꺼진 자식 "Impact"가 있으면 켬
        EliteJump,      // (2026-12-19 사용자) 칸 이펙트가 시전자(용사)에서 정예 미니언 3기(다른 타일)로 점프하듯 포물선으로 날아감, 닿으면 Projectile처럼 "Impact" 켬
                        //   궤적 값 = 프리팹 FxJumpEffect 필드(jumpTime·jumpHeight·heightPerDistance·alignToVelocity·bounceCount·bounceHeightMul·stagger·fadeTime)
    }

    // 설정 (EditorPrefs에 JSON으로 저장). 이 어셈블리는 UNITY_EDITOR에서만 컴파일됨
    [Serializable]
    public class EffectMakerSettings
    {
        const string PREFS_KEY = "EffectMaker_Settings";

        // 환경
        public CasterType casterType = CasterType.Minion;
        public string minionKey = "Flame";
        public int casterTile = 2;              // 2x2 칸 index (0 왼위, 1 오른위, 2 왼아래, 3 오른아래)
        public int enemyCount = 6;
        public float enemyRadius = 2.2f;
        public float enemySpeed = 40f;          // 도/초
        public float cameraSize = 3.2f;
        public Color bgColor = new Color(0.16f, 0.18f, 0.22f, 1f);

        // 이펙트
        public float interval = 2.5f;           // 스킬 발동 간격(초)
        public float effectScale = 1f;
        public SpawnTarget spawnTarget = SpawnTarget.Caster;
        public bool followTarget = true;        // 대상(시전자/적)을 따라다님
        public float offsetY = 0f;
        public float loopTime = 1.5f;           // 루프 이펙트를 켜 둘 시간
        public float maxLife = 6f;              // 이펙트 최대 유지 시간
        public float timeScale = 1f;
        public bool paused;

        // 후보 목록
        public string folders = "Assets/CartoonVFX9X;Assets/Hovl Studio;Assets/Resources/Effect;Assets/3.Prefabs/Effect;Assets/3.ParticleEffect";
        public string nameFilter = "";
        public bool onlyParticle = true;
        public int page;

        // 즐겨찾기 용도 (예: "지뢰 진화 B - 굴러가는 폭탄")
        public string usage = "";

        // 칸별 프리팹 경로 9개
        public string[] cellPaths = new string[EffectMakerStage.CELL_COUNT];

        // (2026-12-08) 칸별 이펙트 자리 (-1 = 위 spawnTarget 공통). 예: 1~4 시전자, 5~8 적
        public int[] cellTargets = NewCellTargets();

        public static int[] NewCellTargets()
        {
            var a = new int[EffectMakerStage.CELL_COUNT];
            for (int i = 0; i < a.Length; i++)
                a[i] = -1;
            return a;
        }

        public SpawnTarget GetTarget(int cell) =>
            cellTargets != null && cell >= 0 && cell < cellTargets.Length && cellTargets[cell] >= 0 ? (SpawnTarget)cellTargets[cell] : spawnTarget;

        public static EffectMakerSettings Load()
        {
            var settings = new EffectMakerSettings();
            string json = EditorPrefs.GetString(PREFS_KEY, "");
            if (!string.IsNullOrEmpty(json))
            {
                try { JsonUtility.FromJsonOverwrite(json, settings); }
                catch (Exception e) { Debug.LogWarning($"[EffectMaker] 설정을 읽지 못해 기본값 사용: {e.Message}"); }
            }
            if (settings.cellPaths == null || settings.cellPaths.Length != EffectMakerStage.CELL_COUNT)
                Array.Resize(ref settings.cellPaths, EffectMakerStage.CELL_COUNT);
            if (settings.cellTargets == null || settings.cellTargets.Length != EffectMakerStage.CELL_COUNT)
                settings.cellTargets = NewCellTargets();
            return settings;
        }

        public void Save()
        {
            EditorPrefs.SetString(PREFS_KEY, JsonUtility.ToJson(this));
        }
    }
}
