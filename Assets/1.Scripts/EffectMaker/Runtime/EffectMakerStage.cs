using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace EffectMaker
{
    // 칸 하나 = 2x2 타일 + 시전자 + 주변을 도는 적 + 카메라(화면 3x3 중 한 칸).
    // 플레이 모드에서 EffectMakerController가 만들고 돌린다.
    public class EffectMakerStage
    {
        public const int CELL_COUNT = 9;
        const float STAGE_SPACING = 60f;
        static readonly Vector3 STAGE_ORIGIN = new Vector3(1000f, 1000f, 0f);
        const float TILE_SIZE = 1f;
        const float CAST_ANIM_TIME = 0.3f;

        // 정렬: 무대는 아주 낮게 → 이펙트가 항상 위에 보이게
        const int TILE_ORDER = -1000;
        const int ENEMY_ORDER = -900;
        const int CASTER_ORDER = -800;

        public const string TILE_SPRITE_PATH = "Assets/2.Sprites/BaseTile0.png";
        public const string ENEMY_SPRITE_PATH = "Assets/2.Sprites/Minion/Base/Old/enemy1.png"; // (2026-12-09) Base에서 Old로 옮겨짐
        public const string MINION_SPRITE_FOLDER = "Assets/2.Sprites/Minion/Thum";
        public const string SLIME_BODY_PATH = "Assets/2.Sprites/Character/Body.png";
        public const string SLIME_EYES_PATH = "Assets/2.Sprites/Character/eyes.png";
        public const string HERO_FALLBACK_PATH = "Assets/2.Sprites/Hero/Knight.png";
        // (2026-12-13 사용자) 마계문: 그림 왼쪽을 봄, 피봇 = 아래. 입 안(투명) 가운데 = 그림 픽셀 (249, 아래에서 224) → 피봇 기준 그림 단위로 계산
        public const string GATE_SPRITE_PATH = "Assets/2.Sprites/Gate.png";
        public static readonly Vector2 GATE_MOUTH_UV = new Vector2(249.2f / 512f, 224f / 512f);
        const float GATE_FIT = 1.8f;      // 문 그림(512px 칸) 크기 → 월드 1.8
        const int GATE_ORDER = 10;        // Default 레이어. 이펙트(Default 0~9)가 문 뒤로 보이게
        Vector3 gateMouthLocal;           // 문(Caster) 기준 입 가운데
        float gateScale = 1f;             // 문 그림 크기 → 이펙트도 같은 배율 (이펙트는 그림 단위 1 = 100px 기준으로 만듦)

        class RunningEffect
        {
            public GameObject go;
            public ParticleSystem[] rootParticles;
            public Transform follow;
            public Vector3 offset;
            public float age;
            public float stopTime;   // 루프 이펙트 방출을 멈출 시각 (없으면 -1)
            public float life;
            public bool stopped;
        }

        public readonly int index;
        public GameObject root;
        public Camera cam;
        public GameObject prefab;

        Vector3 center;
        Transform caster;
        Vector3 casterBaseScale;
        readonly List<Transform> enemies = new List<Transform>();
        readonly List<SpriteRenderer> enemyRenderers = new List<SpriteRenderer>();
        readonly List<float> enemyAngles = new List<float>();
        readonly List<RunningEffect> runnings = new List<RunningEffect>();
        float castAnimTimer;

        static readonly Dictionary<GameObject, (float life, float loopMaxLifetime, bool looping)> lifeCache
            = new Dictionary<GameObject, (float, float, bool)>();

        public EffectMakerStage(int index)
        {
            this.index = index;
        }

        public Rect ViewportRect
        {
            get
            {
                int col = index % 3;
                int row = index / 3;
                return new Rect(col / 3f, (2 - row) / 3f, 1f / 3f, 1f / 3f);
            }
        }

        // ---------------------------------------------------------------- 만들기 / 지우기

        public void Build(Transform parent, EffectMakerSettings s)
        {
            int col = index % 3;
            int row = index / 3;
            center = STAGE_ORIGIN + new Vector3(col * STAGE_SPACING, -row * STAGE_SPACING, 0f);

            root = NewObject($"Stage{index + 1}", parent);
            root.transform.position = center;

            // 카메라 (게임 화면을 3x3으로 나눠 한 칸씩)
            var camGo = NewObject("Camera", root.transform);
            camGo.transform.position = center + new Vector3(0f, 0f, -10f);
            cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 50f;
            cam.depth = 10 + index;
            cam.rect = ViewportRect;

            // 2x2 타일
            var tileSprite = LoadSprite(TILE_SPRITE_PATH);
            for (int i = 0; i < 4; i++)
            {
                var tile = NewSprite($"Tile{i}", root.transform, tileSprite, TILE_SIZE * 0.96f, TILE_ORDER);
                tile.transform.position = GetTilePos(i);
                // (2026-12-09) 게임 맵 타일과 같은 UnderDefault → UnderDefault 이펙트(PowerUp 등)가 타일 밑에 깔리지 않게
                tile.GetComponent<SpriteRenderer>().sortingLayerName = "UnderDefault";
            }

            BuildCaster(s);

            // 적
            var enemySprite = LoadSprite(ENEMY_SPRITE_PATH);
            for (int i = 0; i < s.enemyCount; i++)
            {
                var enemy = NewSprite($"Enemy{i}", root.transform, enemySprite, 0.6f, ENEMY_ORDER);
                enemies.Add(enemy.transform);
                enemyRenderers.Add(enemy.GetComponent<SpriteRenderer>());
                enemyAngles.Add(360f / s.enemyCount * i);
            }

            ApplyView(s);
            UpdateEnemies(0f, s);
        }

        void BuildCaster(EffectMakerSettings s)
        {
            caster = NewObject("Caster", root.transform).transform;
            caster.position = GetTilePos(Mathf.Clamp(s.casterTile, 0, 3));

            if (s.casterType == CasterType.Gate)
            {
                // 문은 칸 가운데 아래쪽에 세움 (피봇 = 그림 아래)
                caster.position = center + new Vector3(0f, -0.9f, 0f);
                var sprite = LoadSprite(GATE_SPRITE_PATH);
                var gate = NewSprite("Gate", caster, sprite, GATE_FIT, GATE_ORDER);
                gate.GetComponent<SpriteRenderer>().sortingLayerName = "Default";
                gateScale = gate.transform.localScale.x;
                gateMouthLocal = Vector3.zero;
                if (sprite != null)
                {
                    Vector2 px = GATE_MOUTH_UV * sprite.rect.size - sprite.pivot;
                    gateMouthLocal = (Vector3)(px / sprite.pixelsPerUnit * gateScale);
                }
            }
            else if (s.casterType == CasterType.Slime)
            {
                var bodySprite = LoadSprite(SLIME_BODY_PATH);
                if (bodySprite == null)
                {
                    // (2026-12-19) 슬라임 몸 그림이 옮겨져 없음 → 용사(기사) 그림으로 대신
                    NewSprite("Hero", caster, LoadSprite(HERO_FALLBACK_PATH), 0.9f, CASTER_ORDER);
                }
                else
                {
                    var body = NewSprite("Body", caster, bodySprite, 0.9f, CASTER_ORDER);
                    var eyes = NewSprite("Eyes", caster, LoadSprite(SLIME_EYES_PATH), 1f, CASTER_ORDER + 1);
                    eyes.transform.localScale = body.transform.localScale; // 몸과 같은 비율
                }
            }
            else
            {
                NewSprite("Body", caster, LoadSprite($"{MINION_SPRITE_FOLDER}/{s.minionKey}.png"), 0.85f, CASTER_ORDER);
            }
            casterBaseScale = caster.localScale;
        }

        public void Destroy()
        {
            ClearEffects();
            if (root != null)
                Object.Destroy(root);
            elites.Clear();
            enemies.Clear();
            enemyRenderers.Clear();
            enemyAngles.Clear();
        }

        public void ClearEffects()
        {
            foreach (var b in bullets)
                if (b.go != null)
                    Object.Destroy(b.go);
            bullets.Clear();
            projectiles.Clear();
            jumps.Clear();
            foreach (var c in chains)
                if (c.lr != null)
                    Object.Destroy(c.lr.gameObject);
            chains.Clear();
            foreach (var r in rodsList)
                if (r.root != null)
                    Object.Destroy(r.root);
            rodsList.Clear();
            foreach (var r in runnings)
                if (r.go != null)
                    Object.Destroy(r.go);
            runnings.Clear();
        }

        // ---------------------------------------------------------------- 매 프레임

        public void ApplyView(EffectMakerSettings s)
        {
            if (cam == null)
                return;
            cam.orthographicSize = s.cameraSize;
            cam.backgroundColor = s.bgColor;
        }

        public void Tick(float dt, EffectMakerSettings s)
        {
            UpdateEnemies(dt, s);
            UpdateCastAnim(dt);
            UpdateBullets(dt);
            UpdateProjectiles(dt);
            UpdateJumps(dt, s);
            UpdateChains(dt);
            UpdateRods(dt);
            UpdateEffects(dt);
        }

        void UpdateEnemies(float dt, EffectMakerSettings s)
        {
            for (int i = 0; i < enemies.Count; i++)
            {
                if (enemies[i] == null)
                    continue;
                enemyAngles[i] = Mathf.Repeat(enemyAngles[i] + s.enemySpeed * dt, 360f);
                float rad = enemyAngles[i] * Mathf.Deg2Rad;
                enemies[i].position = center + new Vector3(Mathf.Cos(rad), Mathf.Sin(rad), 0f) * s.enemyRadius;
                // 진행 방향을 바라보게 (반시계 → 접선 x = -sin)
                enemyRenderers[i].flipX = -Mathf.Sin(rad) * Mathf.Sign(s.enemySpeed) < 0f;
            }
        }

        void UpdateCastAnim(float dt)
        {
            if (caster == null)
                return;
            if (castAnimTimer <= 0f)
            {
                caster.localScale = casterBaseScale;
                return;
            }
            castAnimTimer = Mathf.Max(0f, castAnimTimer - dt);
            float t = 1f - castAnimTimer / CAST_ANIM_TIME;
            float punch = Mathf.Sin(t * Mathf.PI) * 0.2f;
            caster.localScale = new Vector3(casterBaseScale.x * (1f + punch), casterBaseScale.y * (1f - punch * 0.5f), casterBaseScale.z);
        }

        void UpdateEffects(float dt)
        {
            for (int i = runnings.Count - 1; i >= 0; i--)
            {
                var r = runnings[i];
                if (r.go == null)
                {
                    runnings.RemoveAt(i);
                    continue;
                }

                r.age += dt;
                if (r.follow != null)
                    r.go.transform.position = r.follow.position + r.offset;

                if (!r.stopped && r.stopTime >= 0f && r.age >= r.stopTime)
                {
                    r.stopped = true;
                    foreach (var ps in r.rootParticles)
                        if (ps != null)
                            ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                }

                if (r.age >= r.life)
                {
                    Object.Destroy(r.go);
                    runnings.RemoveAt(i);
                }
            }
        }

        // ---------------------------------------------------------------- 스킬 발동

        public void Cast(EffectMakerSettings s)
        {
            castAnimTimer = s.casterType == CasterType.Gate ? 0f : CAST_ANIM_TIME; // 문은 출렁이지 않음
            if (prefab == null || caster == null)
                return;

            var offset = new Vector3(0f, s.offsetY, 0f);
            switch (s.GetTarget(index))
            {
                case SpawnTarget.Caster:
                {
                    var o = s.casterType == CasterType.Gate ? offset + gateMouthLocal : offset;
                    Spawn(s, caster.position + o, 0f, s.followTarget ? caster : null, o);
                    break;
                }
                case SpawnTarget.TileCenter:
                    Spawn(s, center + offset, 0f, null, offset);
                    break;
                case SpawnTarget.NearestEnemy:
                {
                    var enemy = FindNearestEnemy();
                    if (enemy != null)
                        Spawn(s, enemy.position + offset, 0f, s.followTarget ? enemy : null, offset);
                    break;
                }
                case SpawnTarget.AllEnemies:
                    foreach (var enemy in enemies)
                        if (enemy != null)
                            Spawn(s, enemy.position + offset, 0f, s.followTarget ? enemy : null, offset);
                    break;
                case SpawnTarget.ChainBolt:
                    StartChain(s, offset);
                    break;
                case SpawnTarget.RodBolts:
                    StartRods(s, offset);
                    break;
                case SpawnTarget.BulletHit:
                {
                    var enemy = FindNearestEnemy();
                    if (enemy != null)
                        FireBullet(s, enemy, offset);
                    break;
                }
                case SpawnTarget.Projectile:
                {
                    var enemy = FindNearestEnemy();
                    if (enemy != null)
                        FireProjectile(s, enemy, offset);
                    break;
                }
                case SpawnTarget.EliteJump:
                    StartEliteJumps(offset);
                    break;
                case SpawnTarget.CasterToEnemy:
                {
                    var enemy = FindNearestEnemy();
                    float angle = 0f;
                    if (enemy != null)
                    {
                        var dir = enemy.position - caster.position;
                        angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
                    }
                    Spawn(s, caster.position + offset, angle, s.followTarget ? caster : null, offset);
                    break;
                }
            }
        }

        // ---------------------------------------------------------------- 탄 (게임 탄 프리팹의 그림만 복사 → 게임 스크립트는 실행 안 함)

        public const string BULLET_FOLDER = "Assets/AddressableResources/BulletObject/Minion";
        const float BULLET_SPEED = 9f;
        static readonly Dictionary<string, GameObject> bulletCache = new Dictionary<string, GameObject>();

        class FlyingBullet
        {
            public GameObject go;
            public Transform target;
            public Vector3 offset;
        }
        readonly List<FlyingBullet> bullets = new List<FlyingBullet>();

        void FireBullet(EffectMakerSettings s, Transform enemy, Vector3 offset)
        {
            var src = LoadBullet(s.casterType == CasterType.Minion ? s.minionKey : null);
            var go = new GameObject("Bullet");
            go.transform.SetParent(root.transform, false);
            go.transform.position = caster.position;
            if (src != null)
            {
                foreach (var sr in src.GetComponentsInChildren<SpriteRenderer>(true))
                {
                    if (sr.sprite == null || !sr.enabled || !sr.gameObject.activeInHierarchy)
                        continue;
                    var c = new GameObject(sr.name);
                    c.transform.SetParent(go.transform, false);
                    c.transform.localPosition = src.transform.InverseTransformPoint(sr.transform.position);
                    c.transform.localRotation = Quaternion.Inverse(src.transform.rotation) * sr.transform.rotation;
                    c.transform.localScale = sr.transform.lossyScale;
                    var r = c.AddComponent<SpriteRenderer>();
                    r.sprite = sr.sprite;
                    r.color = sr.color;
                    r.flipX = sr.flipX;
                    r.flipY = sr.flipY;
                    r.sortingLayerName = "OverDefault";
                    r.sortingOrder = sr.sortingOrder;
                }
            }
            if (go.transform.childCount == 0) // 탄 그림이 없으면 작은 흰 점
            {
                var dot = NewSprite("Dot", go.transform, LoadSprite(ENEMY_SPRITE_PATH), 0.15f, CASTER_ORDER + 5);
                dot.GetComponent<SpriteRenderer>().sortingLayerName = "OverDefault";
            }
            bullets.Add(new FlyingBullet { go = go, target = enemy, offset = offset });
            pendingSettings = s;
        }

        EffectMakerSettings pendingSettings;

        static GameObject LoadBullet(string key)
        {
            if (string.IsNullOrEmpty(key))
                return null;
            if (bulletCache.TryGetValue(key, out var cached))
                return cached;
            var go = AssetDatabase.LoadAssetAtPath<GameObject>($"{BULLET_FOLDER}/{key}.prefab");
            bulletCache[key] = go;
            return go;
        }

        void UpdateBullets(float dt)
        {
            for (int i = bullets.Count - 1; i >= 0; i--)
            {
                var b = bullets[i];
                if (b.go == null || b.target == null)
                {
                    if (b.go != null)
                        Object.Destroy(b.go);
                    bullets.RemoveAt(i);
                    continue;
                }
                Vector3 to = b.target.position - b.go.transform.position;
                float step = BULLET_SPEED * dt;
                if (to.magnitude <= step + 0.05f)
                {
                    Object.Destroy(b.go);
                    bullets.RemoveAt(i);
                    if (prefab != null && pendingSettings != null)
                        Spawn(pendingSettings, b.target.position + b.offset, 0f, pendingSettings.followTarget ? b.target : null, b.offset);
                    continue;
                }
                b.go.transform.position += to.normalized * step;
                b.go.transform.right = to.normalized; // 탄이 날아가는 쪽을 봄
            }
        }

        // ---------------------------------------------------------------- 탄 자체 (칸 이펙트 프리팹이 날아감, +x = 앞)

        const float PROJECTILE_SPEED = 9f;   // BULLET_SPEED와 같게
        const float PROJECTILE_FADE = 0.6f;  // 닿은 뒤 꼬리(월드 파티클·TrailRenderer)·Impact가 사라질 시간
        const string IMPACT_CHILD = "Impact";

        class FlyingFx
        {
            public RunningEffect run;
            public Transform target;
            public Vector3 offset;
        }
        readonly List<FlyingFx> projectiles = new List<FlyingFx>();

        void FireProjectile(EffectMakerSettings s, Transform enemy, Vector3 offset)
        {
            Vector3 from = caster.position + offset;
            Vector3 dir = enemy.position + offset - from;
            float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
            var r = Spawn(s, from, angle, null, offset);
            r.stopTime = -1f;      // 날아가는 동안은 루프 방출 유지
            r.life = s.maxLife;    // 닿을 때 다시 정함
            var impact = r.go.transform.Find(IMPACT_CHILD);
            if (impact != null)
                impact.gameObject.SetActive(false);
            projectiles.Add(new FlyingFx { run = r, target = enemy, offset = offset });
        }

        void UpdateProjectiles(float dt)
        {
            for (int i = projectiles.Count - 1; i >= 0; i--)
            {
                var p = projectiles[i];
                if (p.run.go == null)
                {
                    projectiles.RemoveAt(i);
                    continue;
                }
                var t = p.run.go.transform;
                if (p.target == null)
                {
                    ArriveProjectile(p.run);
                    projectiles.RemoveAt(i);
                    continue;
                }
                Vector3 to = p.target.position + p.offset - t.position;
                float step = PROJECTILE_SPEED * dt;
                if (to.magnitude <= step + 0.05f)
                {
                    t.position = p.target.position + p.offset;
                    ArriveProjectile(p.run);
                    projectiles.RemoveAt(i);
                    continue;
                }
                t.position += to.normalized * step;
                t.rotation = prefab != null
                    ? prefab.transform.rotation * Quaternion.Euler(0f, 0f, Mathf.Atan2(to.y, to.x) * Mathf.Rad2Deg)
                    : Quaternion.Euler(0f, 0f, Mathf.Atan2(to.y, to.x) * Mathf.Rad2Deg);
            }
        }

        // 닿음: 탄 그림은 끄고 방출을 멈춤(남은 꼬리는 자연히 사라짐), Impact 자식이 있으면 켬
        void ArriveProjectile(RunningEffect r)
        {
            var root = r.go.transform;
            var impact = root.Find(IMPACT_CHILD);
            foreach (var sr in root.GetComponentsInChildren<SpriteRenderer>(true))
                if (impact == null || !sr.transform.IsChildOf(impact))
                    sr.enabled = false;
            foreach (var ps in root.GetComponentsInChildren<ParticleSystem>(true))
                if (impact == null || !ps.transform.IsChildOf(impact))
                    ps.Stop(false, ParticleSystemStopBehavior.StopEmitting);
            foreach (var tr in root.GetComponentsInChildren<TrailRenderer>(true))
                tr.emitting = false;
            if (impact != null)
                impact.gameObject.SetActive(true);
            r.stopped = true;
            r.life = r.age + PROJECTILE_FADE;
        }

        // ---------------------------------------------------------------- 용사 → 정예 점프 (게임 FxJumpEffect와 같은 궤적, 값은 프리팹의 그 컴포넌트 필드를 이름으로 읽음)

        static readonly string[] ELITE_KEYS = { "Flame", "Ice", "Thunder" };
        const float ELITE_FIT = 0.8f;
        readonly List<Transform> elites = new List<Transform>();

        class JumpingFx
        {
            public RunningEffect run;     // null = 아직 출발 전 (delay)
            public Transform target;
            public Vector3 offset, from;
            public float delay, age;
            public int hop;
        }
        readonly List<JumpingFx> jumps = new List<JumpingFx>();

        struct JumpParams
        {
            public float time, height, heightPerDist, bounceMul, stagger, fade;
            public bool align;
            public int bounces;
        }

        // 정예 미니언 = 시전자 칸이 아닌 타일 3개 (처음 쓸 때 만듦)
        void EnsureElites()
        {
            if (elites.Count > 0 || root == null)
                return;
            int k = 0;
            for (int i = 0; i < 4; i++)
            {
                Vector3 pos = GetTilePos(i);
                if (caster != null && (pos - caster.position).sqrMagnitude < 0.01f)
                    continue;
                string key = ELITE_KEYS[k % ELITE_KEYS.Length];
                var e = NewSprite($"Elite{k}_{key}", root.transform, LoadSprite($"{MINION_SPRITE_FOLDER}/{key}.png"), ELITE_FIT, CASTER_ORDER);
                e.transform.position = pos;
                elites.Add(e.transform);
                k++;
            }
        }

        JumpParams ReadJump()
        {
            var p = new JumpParams { time = 0.4f, height = 0.7f, heightPerDist = 0.25f, bounceMul = 0.35f, stagger = 0.07f, fade = 0.6f };
            if (prefab == null)
                return p;
            foreach (var mb in prefab.GetComponents<MonoBehaviour>())
            {
                if (mb == null || mb.GetType().Name != "FxJumpEffect")
                    continue;
                var t = mb.GetType();
                T Get<T>(string f, T def) { var fi = t.GetField(f); return fi != null && fi.GetValue(mb) is T v ? v : def; }
                p.time = Get("jumpTime", p.time);
                p.height = Get("jumpHeight", p.height);
                p.heightPerDist = Get("heightPerDistance", p.heightPerDist);
                p.align = Get("alignToVelocity", false);
                p.bounces = Get("bounceCount", 0);
                p.bounceMul = Get("bounceHeightMul", p.bounceMul);
                p.stagger = Get("stagger", p.stagger);
                p.fade = Get("fadeTime", p.fade);
                break;
            }
            return p;
        }

        void StartEliteJumps(Vector3 offset)
        {
            EnsureElites();
            var p = ReadJump();
            Vector3 from = caster.position + offset;
            for (int i = 0; i < elites.Count; i++)
                jumps.Add(new JumpingFx { target = elites[i], offset = offset, from = from, delay = i * p.stagger });
        }

        static Vector3 Arc(Vector3 a, Vector3 b, float h, float t) => Vector3.Lerp(a, b, t) + Vector3.up * (h * 4f * t * (1f - t));

        void UpdateJumps(float dt, EffectMakerSettings s)
        {
            if (jumps.Count == 0)
                return;
            var p = ReadJump();
            for (int i = jumps.Count - 1; i >= 0; i--)
            {
                var j = jumps[i];
                if (j.run == null)
                {
                    j.delay -= dt;
                    if (j.delay > 0f)
                        continue;
                    j.run = Spawn(s, j.from, 0f, null, j.offset);
                    j.run.stopTime = -1f;
                    j.run.life = s.maxLife;
                    var impact = j.run.go.transform.Find(IMPACT_CHILD);
                    if (impact != null)
                        impact.gameObject.SetActive(false);
                }
                if (j.run.go == null)
                {
                    jumps.RemoveAt(i);
                    continue;
                }
                var tr = j.run.go.transform;
                Vector3 to = (j.target != null ? j.target.position : j.from) + j.offset;
                Vector3 start = j.hop == 0 ? j.from : to;
                float h = j.hop == 0 ? p.height + p.heightPerDist * Vector2.Distance(start, to) : p.height * Mathf.Pow(p.bounceMul, j.hop);
                float time = j.hop == 0 ? p.time : p.time * 0.5f;
                j.age += dt;
                float t = Mathf.Clamp01(j.age / Mathf.Max(0.01f, time));
                Vector3 prev = tr.position;
                tr.position = Arc(start, to, h, t);
                if (p.align)
                {
                    Vector3 v = tr.position - prev;
                    if (v.sqrMagnitude > 0.000001f)
                        tr.rotation = prefab.transform.rotation * Quaternion.Euler(0f, 0f, Mathf.Atan2(v.y, v.x) * Mathf.Rad2Deg);
                }
                if (t < 1f)
                    continue;
                if (j.hop < p.bounces)
                {
                    j.hop++;
                    j.age = 0f;
                    continue;
                }
                ArriveProjectile(j.run);
                j.run.life = j.run.age + p.fade;
                jumps.RemoveAt(i);
            }
        }

        // ---------------------------------------------------------------- 번개 선 (게임 LightningBulletObject·LightningEvolution 값을 복사해 같은 모양으로 그림)

        // (2026-12-22 사용자) 게임 번개 선 = 용사 전기 코어 번개 모양 (ElementHeroCores.BOLT_*): 노란 선 + 흰 심, 0.08초마다 새로 꺾임
        const float BOLT_WIDTH = 0.09f;          // LightningBulletObject.boltWidth
        static readonly Color BOLT_COLOR = new Color(1f, 0.95f, 0.35f, 1f); // (2026-12-22 사용자) 모양만 용사 코어, 색은 노랑 (LightningBulletObject.boltColor)
        const float BOLT_SEGMENT = 0.25f;        // BOLT_STEP
        const float BOLT_JITTER = 0.14f;
        const float BOLT_CORE_MUL = 0.4f;
        const float BOLT_REFRESH = 0.08f;
        const float BOLT_SPEED = 40f;            // LASER_SPEED
        const float BOLT_HOLD = 0.15f;           // LIGHTNING_LINE_DURATION
        const int CHAIN_COUNT = 3;
        const float ROD_LINE_WIDTH = 0.1f;       // LightningEvolution.BOLT_WIDTH
        const float ROD_HIT_HALF = 0.35f * 0.5f + 0.3f; // 선 판정 폭/2 + 적 반폭
        const float ROD_TICK = 0.5f;             // tickInterval
        const float ROD_DIST = 2f;
        static Material lineMat;

        class Chain
        {
            public LineRenderer lr, core;
            public List<Vector3> targets = new List<Vector3>();
            public List<Transform> enemies = new List<Transform>();
            public List<Vector3> points = new List<Vector3>();
            public int seg;
            public float t, hold;
            public Vector3 offset;
        }
        readonly List<Chain> chains = new List<Chain>();

        class Rods
        {
            public GameObject root;
            public LineRenderer[] lines, cores;
            public Transform[] rods;
            public float age, tick;
            public Vector3 offset;
        }
        readonly List<Rods> rodsList = new List<Rods>();

        LineRenderer NewLine(string name, float width)
        {
            if (lineMat == null)
                lineMat = new Material(Shader.Find("Sprites/Default"));
            var go = NewObject(name, root.transform);
            var lr = go.AddComponent<LineRenderer>();
            lr.sharedMaterial = lineMat;
            lr.useWorldSpace = true;
            lr.startWidth = lr.endWidth = width;
            lr.startColor = lr.endColor = BOLT_COLOR;
            lr.numCapVertices = 2;
            lr.sortingLayerName = "OverDefault";
            lr.sortingOrder = 5;
            return lr;
        }

        void StartChain(EffectMakerSettings s, Vector3 offset)
        {
            var c = new Chain { offset = offset };
            var used = new HashSet<Transform>();
            Vector3 from = caster.position;
            for (int i = 0; i < CHAIN_COUNT; i++)
            {
                Transform best = null;
                float bd = float.MaxValue;
                foreach (var e in enemies)
                {
                    if (e == null || used.Contains(e)) continue;
                    float d = (e.position - from).sqrMagnitude;
                    if (d < bd) { bd = d; best = e; }
                }
                if (best == null) break;
                used.Add(best);
                c.enemies.Add(best);
                from = best.position;
            }
            if (c.enemies.Count == 0) return;
            c.lr = NewLine("ChainBolt", BOLT_WIDTH);
            c.core = NewCore(c.lr, BOLT_WIDTH);
            c.points.Add(caster.position);
            c.points.Add(caster.position);
            chains.Add(c);
            pendingSettings = s;
        }

        void UpdateChains(float dt)
        {
            for (int i = chains.Count - 1; i >= 0; i--)
            {
                var c = chains[i];
                if (c.seg < c.enemies.Count)
                {
                    var e = c.enemies[c.seg];
                    Vector3 from = c.points[c.points.Count - 2];
                    Vector3 to = e != null ? e.position : c.points[c.points.Count - 1];
                    float dur = Mathf.Max(Vector3.Distance(from, to) / BOLT_SPEED, 0.01f);
                    c.t += dt;
                    c.points[c.points.Count - 1] = Vector3.Lerp(from, to, Mathf.Clamp01(c.t / dur));
                    if (c.t >= dur)
                    {
                        c.points[c.points.Count - 1] = to;
                        if (prefab != null && pendingSettings != null && e != null)
                            Spawn(pendingSettings, to + c.offset, 0f, pendingSettings.followTarget ? e : null, c.offset);
                        c.seg++;
                        c.t = 0f;
                        if (c.seg < c.enemies.Count)
                            c.points.Add(to);
                    }
                }
                else
                {
                    c.hold += dt;
                    if (c.hold >= BOLT_HOLD)
                    {
                        Object.Destroy(c.lr.gameObject);
                        Object.Destroy(c.core.gameObject);
                        chains.RemoveAt(i);
                        continue;
                    }
                }
                DrawBolt(c.lr, c.core, c.GetHashCode(), c.points);
            }
        }

        LineRenderer NewCore(LineRenderer outer, float width)
        {
            var core = NewLine(outer.name + "Core", width * BOLT_CORE_MUL);
            core.transform.SetParent(outer.transform.parent, true);
            core.sortingOrder = outer.sortingOrder + 1;
            return core;
        }

        static float Jitter(int line, int seg, int k, int tick)
        {
            unchecked
            {
                uint h = (uint)(line * 73856093) ^ (uint)(seg * 19349663) ^ (uint)(k * 83492791) ^ (uint)(tick * 2654435761u);
                h ^= h >> 13;
                h *= 0x5bd1e995;
                h ^= h >> 15;
                return (h & 0xFFFF) / 65535f * 2f - 1f;
            }
        }

        static readonly List<Vector3> tmp = new List<Vector3>();
        static void DrawBolt(LineRenderer lr, LineRenderer core, int id, List<Vector3> pts)
        {
            int tick = Mathf.FloorToInt(Time.time / BOLT_REFRESH);
            tmp.Clear();
            tmp.Add(pts[0]);
            for (int i = 1; i < pts.Count; i++)
            {
                Vector2 from = pts[i - 1], to = pts[i];
                Vector2 d = to - from;
                Vector2 side = d.sqrMagnitude > 0.0001f ? new Vector2(-d.y, d.x).normalized : Vector2.zero;
                int steps = Mathf.Clamp(Mathf.CeilToInt(d.magnitude / BOLT_SEGMENT), 2, 24);
                for (int k = 1; k <= steps; k++)
                {
                    float j = k == steps ? 0f : Jitter(id, i, k, tick) * BOLT_JITTER;
                    tmp.Add((Vector3)(Vector2.Lerp(from, to, k / (float)steps) + side * j) + Vector3.forward * pts[0].z);
                }
            }
            var arr = tmp.ToArray();
            lr.positionCount = core.positionCount = arr.Length;
            lr.SetPositions(arr);
            core.SetPositions(arr);
            float a = 1f - 0.35f * Mathf.Repeat(Time.time / BOLT_REFRESH, 1f);
            lr.startColor = lr.endColor = new Color(BOLT_COLOR.r, BOLT_COLOR.g, BOLT_COLOR.b, a);
            core.startColor = core.endColor = new Color(1f, 1f, 1f, a);
        }

        void StartRods(EffectMakerSettings s, Vector3 offset)
        {
            foreach (var old in rodsList)
                if (old.root != null) Object.Destroy(old.root);
            rodsList.Clear();
            var r = new Rods { offset = offset, root = NewObject("RodBolts", root.transform) };
            r.rods = new Transform[2];
            r.lines = new LineRenderer[3]; // 전디→피뢰침 2개 + 피뢰침끼리 (게임과 같음)
            r.cores = new LineRenderer[3];
            var rodSprite = LoadSprite("Assets/2.Sprites/Minion/Weapon/Flag.png");
            var rodFx = Resources.Load<GameObject>("Effect/NovaRodEffect"); // (2026-12-22) 고른 피뢰침 꼭대기 이펙트
            for (int i = 0; i < 2; i++)
            {
                float a = (i == 0 ? 35f : 215f) * Mathf.Deg2Rad;
                var rod = NewSprite("Rod" + i, r.root.transform, rodSprite, 0.5f, CASTER_ORDER + 2);
                rod.transform.position = caster.position + new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * ROD_DIST;
                r.rods[i] = rod.transform;
                if (rodFx != null)
                {
                    var fx = Object.Instantiate(rodFx, rod.transform.position, Quaternion.identity, r.root.transform);
                    TryPlayGameEffect(fx);
                }
            }
            for (int i = 0; i < 3; i++)
            {
                var lr = NewLine("RodLine" + i, ROD_LINE_WIDTH);
                lr.transform.SetParent(r.root.transform, true);
                r.lines[i] = lr;
                r.cores[i] = NewCore(lr, ROD_LINE_WIDTH);
            }
            rodsList.Add(r);
            pendingSettings = s;
        }

        static readonly List<Vector3> two = new List<Vector3> { Vector3.zero, Vector3.zero };
        void UpdateRods(float dt)
        {
            for (int i = rodsList.Count - 1; i >= 0; i--)
            {
                var r = rodsList[i];
                if (r.root == null) { rodsList.RemoveAt(i); continue; }
                r.age += dt;
                float life = pendingSettings != null ? Mathf.Max(pendingSettings.loopTime, pendingSettings.interval) : 2f;
                if (r.age >= life)
                {
                    Object.Destroy(r.root);
                    rodsList.RemoveAt(i);
                    continue;
                }
                for (int k = 0; k < 3; k++)
                {
                    two[0] = k < 2 ? caster.position : r.rods[0].position;
                    two[1] = k < 2 ? r.rods[k].position : r.rods[1].position;
                    DrawBolt(r.lines[k], r.cores[k], k + 1, two);
                }
                r.tick -= dt;
                if (r.tick > 0f) continue;
                r.tick = ROD_TICK;
                foreach (var e in enemies)
                {
                    if (e == null) continue;
                    for (int k = 0; k < 3; k++)
                    {
                        Vector2 a0 = k < 2 ? (Vector2)caster.position : (Vector2)r.rods[0].position;
                        Vector2 b0 = k < 2 ? (Vector2)r.rods[k].position : (Vector2)r.rods[1].position;
                        if (DistToSeg(e.position, a0, b0) > ROD_HIT_HALF) continue;
                        if (prefab != null && pendingSettings != null)
                            Spawn(pendingSettings, e.position + r.offset, 0f, pendingSettings.followTarget ? e : null, r.offset);
                        break;
                    }
                }
            }
        }

        static float DistToSeg(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float t = ab.sqrMagnitude > 0f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
            return Vector2.Distance(p, a + ab * t);
        }

        Transform FindNearestEnemy()
        {
            Transform best = null;
            float bestDist = float.MaxValue;
            foreach (var enemy in enemies)
            {
                if (enemy == null)
                    continue;
                float d = (enemy.position - caster.position).sqrMagnitude;
                if (d < bestDist)
                {
                    bestDist = d;
                    best = enemy;
                }
            }
            return best;
        }

        RunningEffect Spawn(EffectMakerSettings s, Vector3 pos, float angleZ, Transform follow, Vector3 offset)
        {
            var go = Object.Instantiate(prefab, pos, prefab.transform.rotation * Quaternion.Euler(0f, 0f, angleZ), root.transform);
            go.name = prefab.name;
            // (2026-12-13) 문 모드: 이펙트는 문 그림 단위로 만듦 → 문 크기 배율을 곱함
            float scale = s.effectScale * (s.casterType == CasterType.Gate ? gateScale : 1f);
            go.transform.localScale = prefab.transform.localScale * scale;

            var roots = new List<ParticleSystem>();
            foreach (var ps in go.GetComponentsInChildren<ParticleSystem>(true))
            {
                // 크기 조절이 파티클에도 먹도록
                if (!Mathf.Approximately(scale, 1f))
                {
                    var main = ps.main;
                    main.scalingMode = ParticleSystemScalingMode.Hierarchy;
                }
                if (IsRootParticle(ps, go.transform))
                    roots.Add(ps);
            }

            // 게임 이펙트(Effect 상속: ParticleEffect 등)는 Play()를 불러야 타이머가 돌고 바로 꺼지지 않음.
            // 게임 코드를 참조하지 않으려고 이름으로 찾아 호출
            bool startedByEffect = TryPlayGameEffect(go);
            if (!startedByEffect)
                foreach (var ps in roots)
                    ps.Play(true);

            var info = GetLifeInfo(prefab);
            var r = new RunningEffect
            {
                go = go,
                rootParticles = roots.ToArray(),
                follow = follow,
                offset = offset,
                stopTime = -1f,
            };
            if (info.looping)
            {
                r.stopTime = s.loopTime;
                r.life = s.loopTime + info.loopMaxLifetime;
            }
            else
            {
                r.life = info.life;
            }
            r.life = Mathf.Min(r.life, s.maxLife);
            runnings.Add(r);
            return r;
        }

        static bool IsRootParticle(ParticleSystem ps, Transform effectRoot)
        {
            var parent = ps.transform == effectRoot ? null : ps.transform.parent;
            while (parent != null)
            {
                if (parent.GetComponent<ParticleSystem>() != null)
                    return false;
                if (parent == effectRoot)
                    break;
                parent = parent.parent;
            }
            return true;
        }

        const string GAME_EFFECT_BASE_TYPE = "Effect";
        static readonly Dictionary<Type, MethodInfo> playMethodCache = new Dictionary<Type, MethodInfo>();

        static bool TryPlayGameEffect(GameObject go)
        {
            bool played = false;
            foreach (var mb in go.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (mb == null)
                    continue;
                var method = GetGameEffectPlay(mb.GetType());
                if (method == null)
                    continue;
                try
                {
                    method.Invoke(mb, null);
                    played = true;
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"[EffectMaker] {go.name} Play() 실패: {e.InnerException?.Message ?? e.Message}");
                }
            }
            return played;
        }

        static MethodInfo GetGameEffectPlay(Type type)
        {
            if (playMethodCache.TryGetValue(type, out var cached))
                return cached;
            MethodInfo method = null;
            for (var t = type; t != null && t != typeof(MonoBehaviour); t = t.BaseType)
            {
                if (t.Name == GAME_EFFECT_BASE_TYPE)
                {
                    method = type.GetMethod("Play", BindingFlags.Public | BindingFlags.Instance, null, Type.EmptyTypes, null);
                    break;
                }
            }
            playMethodCache[type] = method;
            return method;
        }

        // 이펙트 유지 시간 = 파티클 duration + 지연 + 수명 중 최댓값
        static (float life, float loopMaxLifetime, bool looping) GetLifeInfo(GameObject prefab)
        {
            if (lifeCache.TryGetValue(prefab, out var cached))
                return cached;

            float life = 0f;
            float loopMaxLifetime = 0f;
            bool looping = false;
            foreach (var ps in prefab.GetComponentsInChildren<ParticleSystem>(true))
            {
                var main = ps.main;
                float lifetime = main.startLifetime.constantMax;
                if (main.loop)
                {
                    looping = true;
                    loopMaxLifetime = Mathf.Max(loopMaxLifetime, lifetime);
                }
                life = Mathf.Max(life, main.startDelay.constantMax + main.duration + lifetime);
            }
            if (life <= 0f)
                life = 2f; // 파티클이 없는 이펙트(글씨 등)
            var result = (life, loopMaxLifetime, looping);
            lifeCache[prefab] = result;
            return result;
        }

        public static void ClearLifeCache() => lifeCache.Clear();

        // ---------------------------------------------------------------- 도우미

        Vector3 GetTilePos(int tileIdx)
        {
            int x = tileIdx % 2;
            int y = tileIdx / 2;
            return center + new Vector3((x - 0.5f) * TILE_SIZE, (0.5f - y) * TILE_SIZE, 0f);
        }

        static GameObject NewObject(string name, Transform parent)
        {
            var go = new GameObject(name);
            if (parent != null)
                go.transform.SetParent(parent, false);
            return go;
        }

        static GameObject NewSprite(string name, Transform parent, Sprite sprite, float fitSize, int order)
        {
            var go = NewObject(name, parent);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = order;
            if (sprite != null)
            {
                var size = sprite.bounds.size;
                float max = Mathf.Max(size.x, size.y);
                if (max > 0f)
                    go.transform.localScale = Vector3.one * (fitSize / max);
            }
            return go;
        }

        // 스프라이트 모드가 Multiple이어도 첫 스프라이트를 가져옴
        public static Sprite LoadSprite(string path)
        {
            foreach (var obj in AssetDatabase.LoadAllAssetsAtPath(path))
                if (obj is Sprite sprite)
                    return sprite;
            return null;
        }

        public static GameObject LoadPrefab(string path)
        {
            return string.IsNullOrEmpty(path) ? null : AssetDatabase.LoadAssetAtPath<GameObject>(path);
        }
    }
}
