using System.Collections.Generic;
using UnityEngine;

// (2026-12-20 사용자) 속성 각인 = 한 판에 속성 하나를 여러 번에 걸쳐 키움 (HeroCoreData.csv Slot Element·Branch·Awaken, 기획노트 "속성 각인")
// (2026-12-23 사용자, 테스트 브랜치) 4단계 → 3단계 + 코어 발동 주기
//   1단계 (Lv.4 개방, 3개 중 1) ElementCore = 코어 발동 중(wave 중 CORE_COOLDOWN초 충전 → CORE_ACTIVE초 유지)에만 용사 기본 공격에 속성 효과
//     에너지 바 = 용사 체력바 아래 노란 바 (HeroCoreEnergyBar), 몸 주위 속성 입자 = HeroCoreAura (이 클래스가 2단계 효과까지 모두 처리)
//   2단계 (Lv.11 초월, 그 속성 각성 2개 중 1) Awaken* = 용사가 될거야! 동안 효과 (대상 수 제한 없음, 적을 죽이기보다 화려함 → 피해는 서로 비슷하게)
//   (2026-12-23 사용자) 잠깐 있던 Lv.7 스킬 개화(갈래 = 스킬 적중에 속성 + 갈래) 뺌. 갈래 코드(BranchNow·B())는 갈래 카드가 없어 안 돎
//   (이전 2026-12-20~22: Lv.3·5·8·11 = 개방·연마(갈래, 기본 공격)·개화(Infuse, 스킬에도)·초월, 1단계 효과는 늘 켜짐)
//   대상 수 규칙 (기본 공격): 공격 1번당 최대 2기 (기사·검성·드래곤 슬레이어·네크로맨서 등 범위 공격) · 레인저 = 전부 · 회전(가디언 실드) = 60/공속 초마다 1번
//   값 = CSV Values (V0, V1 …), 설명 = Translate.csv HeroCore_{Key}_Desc
public static class ElementHeroCores
{
    public const string FIRE = "Fire", WIND = "Wind", EARTH = "Earth", ICE = "Ice", LIGHTNING = "Lightning", METAL = "Metal";
    public const string FORM_RANGED = "Ranged", FORM_CLOSE = "Close";
    public const int MAX_TARGETS_PER_ATTACK = 2;
    // (2026-12-23 사용자) 코어 발동 주기: wave 중 COOLDOWN초 충전 → ACTIVE초 발동 (브레이크타임엔 멈춤)
    public const float CORE_COOLDOWN = 12f, CORE_ACTIVE = 7f;
    public static readonly Color ENERGY_COLOR = new Color(1f, 0.85f, 0.2f); // 에너지 바 노란색

    // 지금 장착된 1단계 코어 (없으면 null) → 에너지 바·입자가 읽음
    public static ElementCoreHeroCore Core
    {
        get
        {
            IReadOnlyList<Item> owned = Slime.Instance != null && Slime.Instance.itemSupply != null ? Slime.Instance.itemSupply.Owned : null;
            if (owned == null)
                return null;
            foreach (Item i in owned)
            {
                if (i is ElementCoreHeroCore c)
                    return c;
                if (i is ComboItem combo)
                    foreach (Item part in combo.Parts)
                        if (part is ElementCoreHeroCore pc)
                            return pc;
            }
            return null;
        }
    }
    public const string RANGER_KEY = "Ranger";

    public static readonly Color FIRE_COLOR = new Color(1f, 0.45f, 0.15f);
    public static readonly Color WIND_COLOR = new Color(0.7f, 1f, 0.8f);
    public static readonly Color EARTH_COLOR = new Color(0.78f, 0.55f, 0.3f);
    public const float EARTH_CRACK_RADIUS = 0.55f; // (2026-12-20 사용자) EarthCrack 이펙트 크기 1의 반경
    public static readonly Color ICE_COLOR = new Color(0.6f, 0.9f, 1f);
    public static readonly Color BOLT_COLOR = new Color(0.55f, 0.8f, 1f);
    // (2026-12-22 사용자 "전기선이 너무 그림 같음 → 용사 전기 코어 번개로") 플래시 기본 공격·노바 번개 선도 PlayBolt와 같은 모양:
    //   (용사는 파란 선 BOLT_COLOR, 플래시·노바는 노란 선 그대로) + 흰 심(굵기 × BOLT_CORE_MUL), BOLT_STEP마다 꺾임(폭 BOLT_JITTER), 꺾인 모양은 BOLT_REFRESH초마다 새로 (매 프레임 흔들지 않음)
    public const float BOLT_STEP = 0.25f, BOLT_JITTER = 0.14f, BOLT_CORE_MUL = 0.4f, BOLT_REFRESH = 0.08f;
    public static int BoltSteps(Vector2 a, Vector2 b) => Mathf.Clamp(Mathf.CeilToInt(Vector2.Distance(a, b) / BOLT_STEP), 2, 24);
    public static int BoltTick => Mathf.FloorToInt(Time.time / BOLT_REFRESH);
    // 꺾임 -1~1 (같은 선·같은 점·같은 tick이면 같은 값 → BOLT_REFRESH 동안 모양 유지)
    public static float BoltJitter(int line, int seg, int k, int tick)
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
    // 새로 꺾인 뒤 살짝 흐려짐 (PlayBolt가 사라지는 느낌)
    public static float BoltFlickerAlpha => 1f - 0.35f * Mathf.Repeat(Time.time / BOLT_REFRESH, 1f);
    public static readonly Color BLEED_COLOR = new Color(0.9f, 0.15f, 0.2f, 1f); // (2026-12-20 사용자) 출혈 갈래 이펙트 색

    // (2026-12-20 사용자) 코어 갈래 능력 소리 = 지금까지 쓰던 소리 재사용. 자주 터지는 능력이라 같은 소리는 interval초에 한 번, 볼륨 = Sound Picker 볼륨 × volMul, 높낮이 ±0.08
    static readonly Dictionary<SFXType, float> sfxNext = new Dictionary<SFXType, float>();
    public static void Sfx(SFXType type, float interval = 0.15f, float volMul = 1f)
    {
        if (sfxNext.TryGetValue(type, out float t) && Time.time < t)
            return;
        sfxNext[type] = Time.time + interval;
        float v = SoundManager.GetVolume(type);
        if (v > 0f)
            SoundManager.Play(type, v * volMul, 0.08f);
        else
            SoundManager.Play(type);
    }

    // (2026-12-20 사용자) 용사 번개 소리 = Lightning·Thunder 미니언보다 작게 (Sound Picker 볼륨 × 이 값)
    public const float HERO_BOLT_VOL = 0.55f;

    public static readonly Color BOLT_LINE_COLOR = new Color(0.45f, 0.78f, 1f, 0.9f); // (2026-12-20 사용자) 미니언 번개 선(노랑 1,0.95,0.35,0.9)의 파란색판
    public static readonly Color METAL_COLOR = new Color(1f, 0.85f, 0.35f);
    public static readonly Color BLADE_COLOR = new Color(0.9f, 0.93f, 1f);

    // (2026-12-20 사용자) 화면 표시용 속성 색 (HUD 줄 칸 테두리 등). 속성 각인이 아니면 null
    public static Color? ColorOf(string element) => element switch
    {
        FIRE => FIRE_COLOR,
        WIND => WIND_COLOR,
        EARTH => EARTH_COLOR,
        ICE => ICE_COLOR,
        LIGHTNING => BOLT_COLOR,
        METAL => METAL_COLOR,
        _ => (Color?)null,
    };
    public static Color? ColorOf(ItemData data) => data is HeroCoreCardData c && c.main != null ? ColorOf(c.main.element) : null;

    public struct State
    {
        public HeroCoreData element, branch, infuse, awaken;
        public string Element => element != null ? element.element : "";
        public string Branch => branch != null ? branch.Branch : "";
        // (2026-12-23 사용자) 스킬 연동(갈래·Infuse) 없앰 → 스킬 적중엔 코어 효과 없음 (예전 저장의 갈래 카드가 있어도 무시)
        public bool Infused => false;
        // 다음에 받을 단계 (1 개방 · 2 초월, 다 받았으면 3)
        public int NextStage => element == null ? 1 : awaken == null ? 2 : 3;
    }

    public static State Of(IReadOnlyList<Item> owned)
    {
        var s = new State();
        if (owned == null)
            return s;
        for (int i = 0; i < owned.Count; i++)
        {
            if (!(owned[i]?.Data is HeroCoreCardData c) || c.main == null)
                continue;
            switch (c.main.slot)
            {
                case HeroCoreSlot.Element: s.element ??= c.main; break;
                case HeroCoreSlot.Branch: s.branch ??= c.main; break;
                case HeroCoreSlot.Infuse: s.infuse ??= c.main; break;
                case HeroCoreSlot.Awaken: s.awaken ??= c.main; break;
            }
        }
        return s;
    }

    public static State Current => Of(Slime.Instance != null ? Slime.Instance.itemSupply.Owned : null);

    public static bool FormOk(HeroCoreData d, HeroSlimeAbility hero)
    {
        if (d == null || string.IsNullOrEmpty(d.form))
            return true;
        if (hero == null)
            return false;
        if (d.form == FORM_RANGED)
            return HeroAttackForms.IsRanged(hero.AttackForm);
        if (d.form == FORM_CLOSE)
            return HeroAttackForms.IsClose(hero.AttackForm);
        return true;
    }

    // ---- 경로 도우미
    public static Transform[] RouteOf(Enemy e)
    {
        Transform[] r = e != null ? e.route : null;
        return r ?? (EnemyFieldController.Instance != null ? EnemyFieldController.Instance.MainRoute : null);
    }

    // 출발점부터 지금 위치까지 걸은 거리 (가장 많이 이동한 적 찾기)
    public static float Progress(Enemy e)
    {
        Transform[] r = RouteOf(e);
        if (e == null || r == null || r.Length == 0)
            return 0f;
        int idx = Mathf.Clamp(e.pathIdx, 0, r.Length);
        float d = 0f;
        for (int i = 1; i < idx && i < r.Length; i++)
            if (r[i] != null && r[i - 1] != null)
                d += Vector2.Distance(r[i - 1].position, r[i].position);
        if (idx >= 1 && idx - 1 < r.Length && r[idx - 1] != null)
            d += Vector2.Distance(r[idx - 1].position, e.transform.position);
        return d;
    }

    public static Enemy MostProgressed(List<Enemy> list)
    {
        Enemy best = null;
        float bestP = float.MinValue;
        foreach (Enemy e in list)
        {
            if (e == null || e.CurHp <= 0f || e.IsDying)
                continue;
            float p = Progress(e);
            if (p > bestP)
            {
                bestP = p;
                best = e;
            }
        }
        return best;
    }

    // 적 위치에서 경로를 거슬러 (출발 쪽으로) length만큼의 점들
    public static List<Vector2> PathBack(Enemy e, float length)
    {
        var pts = new List<Vector2>();
        if (e == null)
            return pts;
        Vector2 cur = e.transform.position;
        pts.Add(cur);
        Transform[] r = RouteOf(e);
        int idx = r != null ? Mathf.Min(e.pathIdx - 1, r.Length - 1) : -1;
        float left = length;
        while (left > 0f && r != null && idx >= 0)
        {
            if (r[idx] == null)
                break;
            Vector2 next = r[idx].position;
            float seg = Vector2.Distance(cur, next);
            if (seg >= left)
            {
                pts.Add(Vector2.MoveTowards(cur, next, left));
                return pts;
            }
            if (seg > 0.001f)
                pts.Add(next);
            left -= seg;
            cur = next;
            idx--;
        }
        return pts;
    }

    public static float DistToPolyline(Vector2 p, List<Vector2> pts)
    {
        if (pts == null || pts.Count == 0)
            return float.MaxValue;
        if (pts.Count == 1)
            return Vector2.Distance(p, pts[0]);
        float best = float.MaxValue;
        for (int i = 0; i < pts.Count - 1; i++)
        {
            Vector2 a = pts[i], ab = pts[i + 1] - a;
            float t = ab.sqrMagnitude > 0.0001f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
            best = Mathf.Min(best, Vector2.Distance(p, a + ab * t));
        }
        return best;
    }

    // 경로 위 점들 중 center에서 radius 안 (step 간격, 경로 순서)
    public static List<(Vector2 pos, Vector2 dir)> RoutePointsInRange(IEnumerable<Transform[]> routes, Vector2 center, float radius, float step, int max)
    {
        var result = new List<(Vector2, Vector2)>();
        float sqr = radius * radius;
        foreach (Transform[] r in routes)
        {
            if (r == null)
                continue;
            for (int i = 0; i < r.Length - 1 && result.Count < max; i++)
            {
                if (r[i] == null || r[i + 1] == null)
                    continue;
                Vector2 a = r[i].position, b = r[i + 1].position;
                float len = Vector2.Distance(a, b);
                if (len < 0.001f)
                    continue;
                Vector2 dir = (b - a) / len;
                for (float d = 0f; d < len && result.Count < max; d += step)
                {
                    Vector2 p = a + dir * d;
                    if ((p - center).sqrMagnitude <= sqr)
                        result.Add((p, dir));
                }
            }
        }
        return result;
    }

    // ---- 연출 도우미 (작은 효과 = 코드, 선 = HeroSkillVisual)
    // (2026-12-20 사용자) 불 폭발 = 대화재 불길과 같은 Flame 이펙트 (크기 1 = 반경 0.5) + 스플래시 터지는 소리 (슬래그 마그마 스플래시, 0.1초에 한 번)
    // (2026-12-20 사용자) 대지 스턴 표시: 머리 위 돌 조각이 빙빙 (스턴 시간 동안 적을 따라다님, 같은 적이면 시간만 다시)
    static readonly Dictionary<Enemy, FxEffect> earthStunFx = new Dictionary<Enemy, FxEffect>();
    public static void PlayEarthStun(Enemy e, float seconds)
    {
        if (e == null || seconds <= 0f || EffectManager.Instance == null)
            return;
        if (!earthStunFx.TryGetValue(e, out FxEffect fx) || fx == null || !fx.isActiveAndEnabled)
        {
            fx = EffectManager.Instance.GetEffect(EffectType.EarthStun) as FxEffect;
            if (fx == null)
                return;
            if (earthStunFx.Count > 64)
                earthStunFx.Clear();
            earthStunFx[e] = fx;
        }
        if (e.IsEliteOrBoss)
            seconds *= 0.5f; // 강적은 스턴 절반 (StunEffect 규칙)
        fx.PlayFollow(e.transform, seconds);
    }

    public static void PlayFireBurst(Vector2 pos, float radius, float volMul = 1f)
    {
        EffectManager.Instance?.Play(EffectType.Flame, pos, Mathf.Max(0.6f, radius * 2f));
        Sfx(SFXType.MagmaSplash, 0.1f, volMul);
    }

    // 지그재그 번개 선
    public static void PlayBolt(Vector2 a, Vector2 b, Color color, float width = 0.07f, float life = 0.14f, float jitter = 0.14f)
    {
        LineRenderer lr = HeroSkillVisual.CreateLine("ElementBolt", color, width);
        int n = Mathf.Clamp(Mathf.CeilToInt(Vector2.Distance(a, b) / 0.25f) + 1, 3, 14);
        lr.positionCount = n;
        Vector2 dir = b - a, perp = new Vector2(-dir.y, dir.x).normalized;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)(n - 1);
            float off = i == 0 || i == n - 1 ? 0f : Random.Range(-jitter, jitter);
            lr.SetPosition(i, a + dir * t + perp * off);
        }
        HeroSkillVisual.Run(lr.gameObject, life, t => HeroSkillVisual.SetAlpha(lr, color, 1f - t));
        LineRenderer core = HeroSkillVisual.CreateLine("ElementBoltCore", Color.white, width * 0.4f);
        core.sortingOrder += 1;
        core.positionCount = n;
        for (int i = 0; i < n; i++)
            core.SetPosition(i, lr.GetPosition(i));
        HeroSkillVisual.Run(core.gameObject, life * 0.8f, t => HeroSkillVisual.SetAlpha(core, Color.white, 1f - t));
    }

    // 굵은 빛줄기: 점들을 따라 앞으로 그려지고(reveal초) 굵기가 줄며 사라짐
    public static void PlayBeam(List<Vector2> pts, Color color, float width, float reveal = 0.12f, float life = 0.4f)
    {
        if (pts == null || pts.Count < 2)
            return;
        var cum = new float[pts.Count];
        for (int i = 1; i < pts.Count; i++)
            cum[i] = cum[i - 1] + Vector2.Distance(pts[i - 1], pts[i]);
        float total = cum[pts.Count - 1];
        BeamLayer(pts, cum, total, new Color(color.r, color.g, color.b, 0.35f), width * 2.2f, reveal, life, 0);
        BeamLayer(pts, cum, total, color, width, reveal, life, 1);
        BeamLayer(pts, cum, total, Color.white, width * 0.35f, reveal, life * 0.85f, 2);
    }

    static void BeamLayer(List<Vector2> pts, float[] cum, float total, Color color, float width, float reveal, float life, int orderAdd)
    {
        LineRenderer lr = HeroSkillVisual.CreateLine("ElementBeam", color, width);
        lr.sortingOrder += orderAdd;
        lr.numCapVertices = 4;
        HeroSkillVisual.Run(lr.gameObject, life, t =>
        {
            float sec = t * life;
            float shown = total * Mathf.Clamp01(sec / Mathf.Max(0.01f, reveal));
            int count = 1;
            lr.positionCount = pts.Count;
            lr.SetPosition(0, pts[0]);
            for (int i = 1; i < pts.Count; i++)
            {
                if (cum[i] <= shown)
                {
                    lr.SetPosition(count++, pts[i]);
                    continue;
                }
                float seg = cum[i] - cum[i - 1];
                float f = seg > 0.0001f ? (shown - cum[i - 1]) / seg : 1f;
                lr.SetPosition(count++, Vector2.Lerp(pts[i - 1], pts[i], Mathf.Clamp01(f)));
                break;
            }
            lr.positionCount = Mathf.Max(2, count);
            if (count < 2)
                lr.SetPosition(1, pts[0]);
            float fade = Mathf.Clamp01((sec - reveal) / Mathf.Max(0.01f, life - reveal));
            lr.widthMultiplier = width * (1f - fade * 0.8f);
            HeroSkillVisual.SetAlpha(lr, color, 1f - fade);
        });
    }

    // 아래에서 솟는 바위 가시
    public static void PlaySpike(Vector2 pos, Color color, float height = 0.6f, float width = 0.2f, float life = 0.35f)
    {
        LineRenderer lr = HeroSkillVisual.CreateLine("ElementSpike", color, width);
        lr.numCapVertices = 0;
        lr.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f));
        lr.positionCount = 2;
        Vector2 bottom = pos + Vector2.down * 0.15f;
        HeroSkillVisual.Run(lr.gameObject, life, t =>
        {
            float up = Mathf.Clamp01(t / 0.25f);
            lr.SetPosition(0, bottom);
            lr.SetPosition(1, bottom + Vector2.up * height * up);
            HeroSkillVisual.SetAlpha(lr, color, t < 0.6f ? 1f : (1f - t) / 0.4f);
        });
    }

    // 퍼져 나가는 원 (from → to 반경)
    public static void PlayWave(Vector2 center, float from, float to, Color color, float width = 0.16f, float life = 0.4f)
    {
        LineRenderer lr = HeroSkillVisual.CreateLine("ElementWave", color, width, true);
        HeroSkillVisual.Run(lr.gameObject, life, t =>
        {
            float e = 1f - (1f - t) * (1f - t);
            HeroSkillVisual.SetCircle(lr, center, Mathf.Lerp(from, to, e));
            lr.widthMultiplier = width * (1f - t * 0.6f);
            HeroSkillVisual.SetAlpha(lr, color, 1f - t * t);
        });
    }
}

// 회오리 모양 (나선 팔 여러 개가 돌아감). 매 프레임 Update(중심, 반경), 끝나면 Destroy
public class ElementSpinVisual
{
    readonly List<LineRenderer> arms = new List<LineRenderer>();
    readonly Color color;
    float angle;
    readonly float spinSpeed;
    const int SEGMENTS = 14;

    public ElementSpinVisual(int armCount, Color color, float width, float spinSpeed)
    {
        this.color = color;
        this.spinSpeed = spinSpeed;
        for (int i = 0; i < armCount; i++)
        {
            LineRenderer lr = HeroSkillVisual.CreateLine("ElementSpin", color, width);
            lr.widthCurve = new AnimationCurve(new Keyframe(0f, 0.2f), new Keyframe(0.6f, 1f), new Keyframe(1f, 0f));
            lr.positionCount = SEGMENTS;
            arms.Add(lr);
        }
    }

    public void Update(Vector2 center, float radius, float dt, float alpha = 1f)
    {
        angle += spinSpeed * dt;
        for (int a = 0; a < arms.Count; a++)
        {
            LineRenderer lr = arms[a];
            if (lr == null)
                continue;
            float baseDeg = angle + 360f / arms.Count * a;
            for (int i = 0; i < SEGMENTS; i++)
            {
                float k = i / (float)(SEGMENTS - 1);
                float r = Mathf.Lerp(radius * 0.12f, radius, k);
                float deg = (baseDeg + k * 200f) * Mathf.Deg2Rad;
                lr.SetPosition(i, center + new Vector2(Mathf.Cos(deg), Mathf.Sin(deg) * 0.75f) * r);
            }
            HeroSkillVisual.SetAlpha(lr, color, alpha);
        }
    }

    public void Destroy()
    {
        foreach (LineRenderer lr in arms)
            if (lr != null)
                Object.Destroy(lr.gameObject);
        arms.Clear();
    }
}

// =====================================================================
// 1단계 (+ 2단계 처리): 코어 발동 중 용사 기본 공격 + (2단계) 스킬 1·2 적중에 속성
// =====================================================================
public class ElementCoreHeroCore : HeroCoreItem
{
    // ---- (2026-12-23 사용자) 발동 주기: wave 중 charge가 CORE_COOLDOWN까지 차면 CORE_ACTIVE초 발동
    float charge, activeLeft;
    public bool IsCoreActive => activeLeft > 0f;
    // 에너지 바: 충전 중 = 0 → 1로 참, 발동 중 = 1 → 0으로 줄어듦
    public float EnergyFill => IsCoreActive ? activeLeft / ElementHeroCores.CORE_ACTIVE : charge / ElementHeroCores.CORE_COOLDOWN;
    public string Element => Elem;
    public bool SkillBloomed => St.Infused;

    void StartActive()
    {
        activeLeft = ElementHeroCores.CORE_ACTIVE;
        charge = 0f;
        Proc();
        Vector2 body = slime != null && slime.bodyCenterTr != null ? (Vector2)slime.bodyCenterTr.position : SlimePos;
        Color c = ElementHeroCores.ColorOf(Elem) ?? ElementHeroCores.ENERGY_COLOR;
        ElementHeroCores.PlayWave(body, 0.2f, 1.1f, c, 0.12f, 0.45f);
        EffectManager.PlayPopText(body + Vector2.up * 1.3f, TranslateManager.GetText("Core_ActivePop"), c);
        ElementHeroCores.Sfx(SFXType.MinionSkillBuff, 0.5f, 0.8f);
    }

    void EndActive()
    {
        activeLeft = 0f;
        charge = 0f;
    }
    ElementHeroCores.State st;
    int stFrame = -1;
    ElementHeroCores.State St
    {
        get
        {
            if (stFrame != Time.frameCount)
            {
                st = ElementHeroCores.Current;
                stFrame = Time.frameCount;
            }
            return st;
        }
    }

    string Elem => HeroCore != null ? HeroCore.element : "";
    string BranchName => St.Branch;
    // (2026-12-23 사용자) 지금 맞힌 공격에 걸리는 갈래 = 스킬 적중일 때만 (기본 공격 = 속성 효과만)
    bool curSkillHit;
    string BranchNow => curSkillHit ? St.Branch : "";
    float B(int i, float def) => St.branch != null ? St.branch.GetValue(i, def) : def;
    float ApB(int i, float defPercent) => AttackPower * B(i, defPercent) / 100f;

    // ---- 대상 수 규칙
    int gateAttackId = int.MinValue;
    readonly HashSet<Enemy> gateSet = new HashSet<Enemy>();
    float orbitNext;
    ItemHitContext lastGateHit;
    bool lastGateResult;

    bool Gate(ItemHitContext hit)
    {
        if (hit == null || !hit.bySlime || hit.enemy == null || IsItemDamage(hit.data))
            return false;
        if (hit == lastGateHit)
            return lastGateResult;
        lastGateHit = hit;
        lastGateResult = GateNew(hit);
        return lastGateResult;
    }

    bool GateNew(ItemHitContext hit)
    {
        if (!hit.isBasic)
            return IsSkillHit(hit) && St.Infused; // 2단계 스킬 개화: 스킬 = 발동 주기·대상 수 제한 없음
        if (!IsCoreActive)
            return false; // (2026-12-23 사용자) 기본 공격 = 코어 발동 중에만
        if (IsOrbitHero)
        {
            // 회전(가디언 실드): 60/공속 초마다 한 번
            if (Time.time < orbitNext)
                return false;
            float aspd = slime != null && slime.statMgr != null ? slime.statMgr.AttackSpeed : 50f;
            orbitNext = Time.time + 60f / Mathf.Max(1f, aspd);
            return true;
        }
        if (Hero != null && Hero.HeroDataKey == ElementHeroCores.RANGER_KEY)
            return true;
        int id = hit.data.slimeAttackId;
        if (id != gateAttackId)
        {
            gateAttackId = id;
            gateSet.Clear();
        }
        if (gateSet.Contains(hit.enemy))
            return true;
        if (gateSet.Count >= ElementHeroCores.MAX_TARGETS_PER_ATTACK)
            return false;
        gateSet.Add(hit.enemy);
        return true;
    }

    // ---- 맞기 직전 상태 (냉기·슬로우였는지)
    struct Before { public bool slowed, chilled; }
    readonly Dictionary<ItemHitContext, Before> before = new Dictionary<ItemHitContext, Before>();
    readonly Dictionary<Enemy, int> frostStacks = new Dictionary<Enemy, int>();

    // 질풍 (풍 2단계 Gust): 슬로우 걸린 적을 때리면 공속 +V0% (V1초, 최대 V2중첩)
    ItemBuff gustBuff;
    float gustFxNext;
    readonly Dictionary<Enemy, float> crackFxNext = new Dictionary<Enemy, float>();
    readonly List<float> gustStacks = new List<float>();

    protected override void OnEquipEpic() => gustBuff = NewBuff(StatType.AttackSpeed, true, true, false);

    public override void BeforeHit(ItemHitContext hit)
    {
        if (hit == null || hit.enemy == null)
            return;
        if (hit.bySlime && !IsItemDamage(hit.data))
        {
            if (before.Count > 64)
                before.Clear();
            before[hit] = new Before { slowed = IsSlowed(hit.enemy), chilled = IsChilled(hit.enemy) };
        }
        // 균열 (지 2단계 B): 스턴된 적이 용사·정예에게 받는 피해 +V0%
        if (Elem == ElementHeroCores.EARTH && BranchName == "B" && (hit.bySlime || hit.byElite) && !IsItemDamage(hit.data) && IsStunned(hit.enemy))
        {
            hit.damageMul *= 1f + B(0, 20f) / 100f;
            // (2026-12-20 사용자) 균열: 스턴된 적이 더 아프게 맞을 때 땅 갈라짐 (같은 적 0.5초에 한 번)
            if (!crackFxNext.TryGetValue(hit.enemy, out float t) || Time.time >= t)
            {
                if (crackFxNext.Count > 64)
                    crackFxNext.Clear();
                crackFxNext[hit.enemy] = Time.time + 0.5f;
                Vector2 p = PosOf(hit.enemy);
                EffectManager.Instance?.Play(EffectType.EarthCrack, p, 0.6f); // (2026-12-20 사용자) 땅 갈라짐 (후보 5)
                ElementHeroCores.Sfx(SFXType.ShieldBump, 0.2f, 0.5f);
            }
        }
    }

    // (2026-12-20 사용자) 연타가 아닌 스킬 적중 = 확률 능력(지 스턴·뢰 번개) 100% 발동
    //   연타 = 같은 스킬이 같은 적을 RAPID_WINDOW초 안에 다시 때림 (첫 타는 100%, 이어지는 타는 원래 확률)
    const float RAPID_WINDOW = 0.6f;
    readonly Dictionary<(int, Enemy), float> skillHitTime = new Dictionary<(int, Enemy), float>();
    bool sureProc;

    bool IsRapidSkillHit(ItemHitContext hit)
    {
        var key = (SkillIndexOf(hit.data), hit.enemy);
        bool rapid = skillHitTime.TryGetValue(key, out float last) && Time.time - last < RAPID_WINDOW;
        if (skillHitTime.Count > 256)
            skillHitTime.Clear();
        skillHitTime[key] = Time.time;
        return rapid;
    }

    bool RollOrSure(float percent) => sureProc || Roll(percent);

    public override void AfterHit(ItemHitContext hit)
    {
        Before b = default;
        if (hit != null && before.TryGetValue(hit, out b))
            before.Remove(hit);
        if (!Gate(hit))
            return;
        Enemy e = hit.enemy;
        Vector2 pos = PosOf(e);
        bool alive = e.CurHp > 0f && !e.IsDying;
        curSkillHit = IsSkillHit(hit);
        sureProc = curSkillHit && !IsRapidSkillHit(hit);
        switch (Elem)
        {
            case ElementHeroCores.FIRE: Fire(e, pos, alive); break;
            case ElementHeroCores.WIND: Wind(e, pos, alive, b.slowed); break;
            case ElementHeroCores.EARTH: Earth(e, pos, alive); break;
            case ElementHeroCores.ICE: Ice(e, pos, alive, b.chilled); break;
            case ElementHeroCores.LIGHTNING: Lightning(e, pos); break;
            case ElementHeroCores.METAL: Metal(e, pos); break;
        }
    }

    // 화: 화상 V0초 (초당 공격력 V1%, 최대 3중첩) · A 폭발 = 3중첩 적을 때리면 화상이 꺼지며 반경 B0 폭발 (공격력 B1%)
    void Fire(Enemy e, Vector2 pos, bool alive)
    {
        FlameEffect f = FindEffect<FlameEffect>(e);
        if (BranchNow == "A" && f != null && f.StackCount >= StackDotEffect.MAX_STACK && e.statusEffectHandler != null)
        {
            e.statusEffectHandler.RemoveEffect(f);
            float radius = B(0, 0.5f), dmg = ApB(1, 120f);
            HeroSkillVisual.Delay(0.02f, () =>
            {
                if (slime == null)
                    return;
                List<Enemy> hits = HeroSlimeAbility.EnemiesInRange(pos, radius);
                // (2026-12-20 사용자) 폭발 = 겁화와 같은 불 폭발(FireInferno, 크기 = 반경 × 1.8) + 스플래시 소리
                EffectManager.Instance?.Play(EffectType.FireInferno, pos, Mathf.Max(0.55f, radius * 1.8f));
                ElementHeroCores.Sfx(SFXType.MagmaSplash, 0.1f, 1f);
                foreach (Enemy h in hits)
                    DealItemDamage(h, dmg);
                Proc();
            });
            return;
        }
        if (alive)
            e.ApplyStatusEffect(new FlameEffect(Value(0, 3f), AttackPower * Value(1, 20f) / 100f, slime));
    }

    const float SPREAD_FX = 2.25f, SPREAD_FX_SMALL = 1.25f; // (2026-12-20 사용자) 들불 불기둥 크기 (예전 0.9·0.5의 2.5배)

    // 화 B 들불: 화상 걸린 적이 죽으면 반경 B0 안 적에게 화상이 옮겨붙음 (같은 세기, 3초)
    public override void OnEnemyKilled(Enemy enemy, IAllyUnit killer)
    {
        if (Elem != ElementHeroCores.FIRE || BranchName != "B" || enemy == null || !IsBurning(enemy))
            return;
        FlameEffect flame = FindEffect<FlameEffect>(enemy);
        float dps = flame != null ? flame.DamagePerSecond / Mathf.Max(1, flame.StackCount) : AttackPower * Value(1, 20f) / 100f;
        Vector2 pos = PosOf(enemy);
        int n = 0;
        foreach (Enemy o in HeroSlimeAbility.EnemiesInRange(pos, B(0, 1f)))
        {
            if (o == enemy || o.CurHp <= 0f || o.IsDying)
                continue;
            o.ApplyStatusEffect(new FlameEffect(Value(0, 3f), dps, slime));
            PlayLine(pos, o.transform.position, ElementHeroCores.FIRE_COLOR);
            EffectManager.Instance?.Play(EffectType.FireSpread, o.HitPosition, SPREAD_FX_SMALL); // (2026-12-20 사용자) 옮겨붙은 적 = 작은 불기둥, 몸통(HitPoint) 높이
            n++;
        }
        if (n > 0)
        {
            EffectManager.Instance?.Play(EffectType.FireSpread, enemy.HitPosition, SPREAD_FX); // (2026-12-20 사용자) 화염이 옮겨붙을 때 = 후보 2 불기둥, 2.5배, 몸통(HitPoint) 높이
            ElementHeroCores.PlayWave(pos, 0.1f, B(0, 1f), ElementHeroCores.FIRE_COLOR, 0.07f, 0.3f);
            ElementHeroCores.Sfx(SFXType.FlameSkill, 0.25f, 0.8f);
            Proc();
        }
    }

    // 풍: V0초 V1% 슬로우 · Bounce(원거리) = 반경 B0 안 다른 적에게 한 번 더 튐 (공격력 B1%) · Bleed(근거리) = 출혈
    //     Gust(공통) = 슬로우 걸린 적을 때리면 공속 +B0% (B1초, 최대 B2중첩)
    void Wind(Enemy e, Vector2 pos, bool alive, bool wasSlowed)
    {
        if (alive)
            e.ApplyStatusEffect(new FixedSlowEffect(Value(0, 1.5f), 1f - Value(1, 30f) / 100f));
        switch (BranchNow)
        {
            case "Bounce":
                foreach (Enemy n in NearestEnemies(pos, B(0, 2f), e, 1))
                {
                    PlayLine(pos, n.transform.position, ElementHeroCores.WIND_COLOR);
                    EffectManager.Instance?.Play(EffectType.BounceHit, n.transform.position, 0.7f);
                    ElementHeroCores.Sfx(SFXType.OrbitHit, 0.1f, 0.7f); // (2026-12-20 사용자)
                    n.ApplyStatusEffect(new FixedSlowEffect(Value(0, 1.5f), 1f - Value(1, 30f) / 100f));
                    DealItemDamage(n, ApB(1, 60f));
                }
                break;
            case "Bleed":
                if (alive)
                    e.ApplyStatusEffect(BleedEffect.Create(slime));
                // (2026-12-20 사용자) 칼바람: 바람 칼자국 + 붉은 출혈 튐
                HeroSkillVisual.PlaySlashMark(pos, Random.Range(0f, 180f), ElementHeroCores.WIND_COLOR, 0.55f, 0.06f, 0.16f);
                EffectManager.Instance?.Play(EffectType.HitSpark, pos, 0.5f, ElementHeroCores.BLEED_COLOR);
                ElementHeroCores.Sfx(SFXType.SwordSlash, 0.15f, 0.5f);
                break;
            case "Gust":
                if (!wasSlowed)
                    break;
                if (gustStacks.Count >= Mathf.Max(1, Mathf.RoundToInt(B(2, 4f))))
                    gustStacks.RemoveAt(0);
                gustStacks.Add(Time.time + B(1, 3f));
                // (2026-12-20 사용자) 질풍: 용사 주위로 바람이 감김 (중첩이 쌓일수록 크게), 0.4초에 한 번
                if (Time.time >= gustFxNext)
                {
                    gustFxNext = Time.time + 0.4f;
                    float r = 0.5f + 0.12f * gustStacks.Count;
                    ElementHeroCores.PlayWave(SlimePos, r * 0.4f, r, ElementHeroCores.WIND_COLOR, 0.07f, 0.3f);
                    ElementHeroCores.Sfx(SFXType.MinionSkillBuff, 0.4f, 0.6f);
                }
                break;
        }
    }

    // 지: V0% 확률 V1초 스턴 · A 지진 = 스턴이 걸릴 때 반경 B0 충격파 (공격력 B1%) · B 균열 = BeforeHit
    void Earth(Enemy e, Vector2 pos, bool alive)
    {
        if (!alive || !RollOrSure(Value(0, 30f)))
            return;
        Stun(e, Value(1, 0.5f));
        ElementHeroCores.PlayEarthStun(e, Value(1, 0.5f)); // (2026-12-20 사용자) 대지 스턴 = 돌 조각이 빙빙
        EffectManager.Instance?.Play(EffectType.EarthHit, pos); // (2026-12-20 사용자) 돌 튐 (후보 8), 스턴 표시는 원래 것
        if (BranchNow != "A")
            return;
        float radius = B(0, 0.8f), dmg = ApB(1, 50f);
        HeroSkillVisual.Delay(0.03f, () =>
        {
            if (slime == null)
                return;
            List<Enemy> hits = HeroSlimeAbility.EnemiesInRange(pos, radius);
            HeroImpact.Play(HeroImpact.Kind.Bump, pos, radius, ElementHeroCores.EARTH_COLOR, hits);
            // (2026-12-20 사용자) 지진 = 땅 갈라짐(후보 5, 크기 = 반경) + 가운데 돌 튐(후보 8) + 쿵
            EffectManager.Instance?.Play(EffectType.EarthCrack, pos, radius / ElementHeroCores.EARTH_CRACK_RADIUS);
            EffectManager.Instance?.Play(EffectType.EarthHit, pos);
            ElementHeroCores.Sfx(SFXType.GuardianSlam, 0.2f, 0.6f);
            foreach (Enemy h in hits)
                DealItemDamage(h, dmg);
            Proc();
        });
    }

    // 빙: 냉기 V0초 V1% 슬로우 · A 혹한 = 냉기 걸린 적을 때리면 B0% 확률 B1초 빙결 · B 서리 = 냉기 중첩 (최대 B0, 슬로우 최대 B1%)
    void Ice(Enemy e, Vector2 pos, bool alive, bool wasChilled)
    {
        if (!alive)
        {
            frostStacks.Remove(e);
            return;
        }
        float baseSlow = Value(1, 30f);
        float slow = baseSlow;
        if (BranchNow == "B")
        {
            int max = Mathf.Max(1, Mathf.RoundToInt(B(0, 3f)));
            int prev = wasChilled && frostStacks.TryGetValue(e, out int cur) ? cur : 0;
            int s = Mathf.Min(max, prev + 1);
            frostStacks[e] = s;
            // (2026-12-20 사용자) 서리: 쌓일 때마다 서리 고리(중첩만큼 크게), 최대 중첩이 된 순간 눈 터짐
            //   (2026-12-20 사용자) 모양 = 후보 2 서리 김(IceFrost), 최대 중첩이면 크게
            if (s > prev && s > 1)
            {
                EffectManager.Instance?.Play(EffectType.IceFrost, pos, s == max ? 1.3f : 0.9f);
                if (s == max)
                    ElementHeroCores.Sfx(SFXType.OrbitHit, 0.2f, 0.6f);
            }
            slow = max > 1 ? Mathf.Lerp(baseSlow, B(1, 60f), (s - 1) / (float)(max - 1)) : baseSlow;
            if (frostStacks.Count > 128)
                frostStacks.Clear();
        }
        e.ApplyStatusEffect(new ChillEffect(Value(0, 1.5f), 1f - slow / 100f));
        if (BranchNow == "A" && wasChilled && !IsFrozen(e) && Roll(B(0, 30f)))
        {
            e.ApplyStatusEffect(new FreezeEffect(B(1, 1f)));
            EffectManager.Instance?.Play(EffectType.IceFreeze, pos); // (2026-12-20 사용자) 혹한: 얼어붙는 순간 = 후보 3 (눈송이 + 얼음빛 고리)
            ElementHeroCores.Sfx(SFXType.TimeStop, 0.3f, 0.5f);
            Proc();
        }
    }

    // 뢰: V0% 확률 번개가 옆 적에게 V2번 튐 (공격력 V1%, 전기) · A 연쇄 = 튀는 횟수 +B0 · B 낙뢰 = 대신 반경 B0 큰 번개 (공격력 B1%)
    const float CHAIN_WIDTH = 0.08f, CHAIN_REFINED_MUL = 1.6f; // (2026-12-20 사용자) 번개 줄기 굵기 (뇌전 사슬과 같음), 연마부터 ×1.6
    const float FALL_BOLT_MUL = 1.5f;                          // (2026-12-20 사용자) 낙뢰 번개 크기 ×1.5

    void Lightning(Enemy e, Vector2 pos)
    {
        if (!RollOrSure(Value(0, 25f)))
            return;
        if (BranchNow == "B")
        {
            float radius = B(0, 1.2f), dmg = ApB(1, 100f);
            HeroSkillVisual.Delay(0.05f, () =>
            {
                if (slime == null)
                    return;
                ThunderBulletObject.PlayStrikeFx(pos, radius, FALL_BOLT_MUL); // (2026-12-20 사용자) 낙뢰 = 크랙(Thunder) 미니언 번개와 같은 모양
                ElementHeroCores.Sfx(SFXType.Thunder, 0.1f, ElementHeroCores.HERO_BOLT_VOL);
                foreach (Enemy h in HeroSlimeAbility.EnemiesInRange(pos, radius))
                    DealElectricDamage(h, dmg);
                Proc();
            });
            return;
        }
        int jumps = Mathf.Max(1, Mathf.RoundToInt(Value(2, 1f)) + (BranchNow == "A" ? Mathf.RoundToInt(B(0, 2f)) : 0));
        float chainDmg = AttackPower * Value(1, 40f) / 100f;
        var visited = new HashSet<Enemy> { e };
        Vector2 from = pos;
        int hop = 0;
        // (2026-12-20 사용자) 용사 몸 → 맞은 적 → 옆 적… 줄기 (옆 적이 없어도 용사 → 맞은 적 줄기는 보임)
        Vector2 body = slime != null && slime.bodyCenterTr != null ? (Vector2)slime.bodyCenterTr.position : SlimePos;
        var points = new List<Vector2> { body, Enemy.GetHitPosition(e) };
        var targets = new List<Enemy>();
        for (int i = 0; i < jumps; i++)
        {
            Enemy next = null;
            float best = float.MaxValue;
            foreach (Enemy o in HeroSlimeAbility.EnemiesInRange(from, 1.8f))
            {
                if (o == null || visited.Contains(o) || o.CurHp <= 0f || o.IsDying)
                    continue;
                float d = ((Vector2)o.transform.position - from).sqrMagnitude;
                if (d < best)
                {
                    best = d;
                    next = o;
                }
            }
            if (next == null)
                break;
            visited.Add(next);
            Vector2 to = next.transform.position;
            points.Add(Enemy.GetHitPosition(next));
            targets.Add(next);
            from = to;
            hop++;
        }
        // (2026-12-20 사용자) 모양 = 용사가 될거야! 뇌전 사슬과 같은 번개 줄기(PlayBolt), 용사 몸 → 맞은 적 → 옆 적… 한 번에. 연마(2단계)부터 굵게
        float width = string.IsNullOrEmpty(BranchNow) ? CHAIN_WIDTH : CHAIN_WIDTH * CHAIN_REFINED_MUL;
        for (int i = 1; i < points.Count; i++)
            ElementHeroCores.PlayBolt(points[i - 1], points[i], ElementHeroCores.BOLT_COLOR, width, 0.16f);
        if (e != null)
            EnemyHitFx.PlayBlueHit(e.transform.position, EnemyHitFx.INDIRECT_SCALE); // 맞은 적 (피해는 기본 공격이 줌)
        foreach (Enemy target in targets)
        {
            if (target == null || target.CurHp <= 0f || target.IsDying)
                continue;
            EnemyHitFx.PlayBlueHit(target.transform.position, EnemyHitFx.INDIRECT_SCALE);
            DealElectricDamage(target, chainDmg);
        }
        ElementHeroCores.Sfx(SFXType.LightningChain, 0.08f, ElementHeroCores.HERO_BOLT_VOL);
        if (hop > 0)
            Proc();
    }

    // 금 (원거리·즉시 명중 용사만): 맞은 적 뒤로 V0기 관통 (용사→적 방향, 길이 METAL_PIERCE_LENGTH, 공격력 V1%) · A 꿰뚫기 = 관통 +B0 · B 출혈 = 관통당한 적 출혈
    //   (2026-12-21 사용자) 시트 Values에서 길이 뺌 (1/3/35 → 1/35) → 길이는 코드 고정값
    const float METAL_PIERCE_LENGTH = 3f;
    void Metal(Enemy e, Vector2 pos)
    {
        int pierce = Mathf.Max(1, Mathf.RoundToInt(Value(0, 1f)) + (BranchNow == "A" ? Mathf.RoundToInt(B(0, 2f)) : 0));
        Vector2 dir = pos - SlimePos;
        if (dir.sqrMagnitude < 0.0001f)
            dir = Vector2.up;
        dir.Normalize();
        float length = METAL_PIERCE_LENGTH;
        var cands = new List<(Enemy e, float along)>();
        foreach (Enemy o in HeroSlimeAbility.AliveEnemies())
        {
            if (o == null || o == e || o.CurHp <= 0f || o.IsDying)
                continue;
            Vector2 rel = (Vector2)o.transform.position - pos;
            float along = Vector2.Dot(rel, dir);
            if (along <= 0.05f || along > length)
                continue;
            if (Mathf.Abs(rel.x * dir.y - rel.y * dir.x) > 0.4f)
                continue;
            cands.Add((o, along));
        }
        cands.Sort((a, b) => a.along.CompareTo(b.along));
        float dmg = AttackPower * Value(1, 35f) / 100f; // (2026-12-20 사용자) 관통 피해 70% → 35% (적이 경로에 줄 서면 2단계부터 너무 셌음)
        bool bleed = BranchNow == "B";
        Vector2 end = pos + dir * Mathf.Min(length, 1.2f);
        int n = 0;
        foreach (var (o, along) in cands)
        {
            if (n >= pierce)
                break;
            DealItemDamage(o, dmg);
            if (bleed && o.CurHp > 0f)
                o.ApplyStatusEffect(BleedEffect.Create(slime));
            // (2026-12-20 사용자) 관통 = 후보 1 금빛 별 · A 파괴 = 후보 3 큰 반짝 · B 핏빛 = 후보 4 핏방울
            if (BranchNow == "A")
                EffectManager.Instance?.Play(EffectType.MetalDestroy, o.transform.position, 0.6f);
            else if (bleed)
                EffectManager.Instance?.Play(EffectType.MetalBleed, o.transform.position, 0.8f);
            else
                EffectManager.Instance?.Play(EffectType.MetalPierce, o.transform.position, 0.7f);
            end = pos + dir * along;
            n++;
        }
        ElementHeroCores.PlayBeam(new List<Vector2> { pos, end + dir * 0.3f }, ElementHeroCores.METAL_COLOR, 0.07f, 0.05f, 0.18f);
        if (n > 0)
        {
            if (BranchNow == "A")
                ElementHeroCores.Sfx(SFXType.RayBigHit, 0.2f, 0.5f);
            else if (bleed)
                ElementHeroCores.Sfx(SFXType.BerserkerHit, 0.2f, 0.5f);
            Proc();
        }
    }

    public override void Tick(float dt)
    {
        base.Tick(dt);
        if (IsWave && slime != null)
        {
            if (IsCoreActive)
            {
                activeLeft -= dt;
                if (activeLeft <= 0f)
                    EndActive();
            }
            else
            {
                charge += dt;
                if (charge >= ElementHeroCores.CORE_COOLDOWN)
                    StartActive();
            }
        }
        if (gustStacks.Count > 0)
            gustStacks.RemoveAll(t => Time.time >= t);
        gustBuff?.Set(gustStacks.Count * B(0, 5f));
    }

    public override void OnWaveEnd(int waveIdx)
    {
        frostStacks.Clear();
        gustStacks.Clear();
        before.Clear();
        crackFxNext.Clear();
        if (IsCoreActive)
            EndActive(); // 발동 중이던 건 끝, 충전은 처음부터 (충전 중이던 건 다음 wave에 이어짐)
    }

    // HUD 코어 칸: 발동 중 = 남은 시간, 충전 중 = 쿨타임
    public override ItemStatus GetStatus() => new ItemStatus
    {
        count = gustStacks.Count > 0 ? gustStacks.Count.ToString() : null,
        activeRemain = activeLeft,
        activeDuration = ElementHeroCores.CORE_ACTIVE,
        cooldownRemain = IsCoreActive || !IsWave ? 0f : ElementHeroCores.CORE_COOLDOWN - charge,
        cooldownDuration = ElementHeroCores.CORE_COOLDOWN,
    };
}

// 2·3단계: 값만 (ElementCore가 읽음)
public class ElementMarkHeroCore : HeroCoreItem { }

// =====================================================================
// 4단계: 용사가 될거야! 동안 (BeHeroActive). 대상 수 제한 없음
// =====================================================================
public abstract class ElementAwakenHeroCore : HeroCoreItem
{
    protected override bool ProcOnBeHero => true;
    float nextPulse;
    bool running;

    protected virtual float Interval => 0.5f;
    protected virtual void OnAwakenStart() { }
    protected virtual void Pulse() { }
    protected virtual void ActiveTick(float dt) { }
    protected virtual void OnAwakenEnd() { }

    protected override void OnBeHero()
    {
        nextPulse = Time.time;
        if (!running)
        {
            running = true;
            OnAwakenStart();
        }
    }

    public override void Tick(float dt)
    {
        base.Tick(dt);
        if (!running)
            return;
        if (!BeHeroActive || !IsWave || slime == null)
        {
            running = false;
            OnAwakenEnd();
            return;
        }
        if (Time.time >= nextPulse)
        {
            nextPulse = Time.time + Mathf.Max(0.05f, Interval);
            Pulse();
        }
        ActiveTick(dt);
    }

    public override void OnWaveEnd(int waveIdx)
    {
        if (running)
        {
            running = false;
            OnAwakenEnd();
        }
    }

    public override void OnUnequip()
    {
        base.OnUnequip();
        if (running)
        {
            running = false;
            OnAwakenEnd();
        }
    }

    protected List<Enemy> InRange(float mul = 1f) => HeroSlimeAbility.EnemiesInRange(SlimePos, HeroRange * mul);
    protected static bool Alive(Enemy e) => e != null && e.CurHp > 0f && !e.IsDying;
}

// 화 A 겁화: 공격마다 공격 범위 안 화상 걸린 적 전부 폭발 (반경 V0, 공격력 V1%)
public class AwakenInfernoHeroCore : ElementAwakenHeroCore
{
    const float FX_MIN = 0.55f, FX_MUL = 1.8f;                       // 폭발 이펙트 크기 = 폭발 반경 × 1.8 (최소 0.55)
    const int SHAKE_COUNT = 3;
    const float SHAKE = 0.08f, SHAKE_TIME = 0.15f;
    public override void OnSlimeAttack(Weapon weapon)
    {
        if (!BeHeroActive || slime == null)
            return;
        float radius = Value(0, 0.3f), dmg = Ap(1, 10f);
        int i = 0;
        foreach (Enemy e in InRange())
        {
            if (!Alive(e) || !IsBurning(e))
                continue;
            Vector2 pos = PosOf(e);
            HeroSkillVisual.Delay(0.03f * i++, () =>
            {
                if (slime == null)
                    return;
                // (2026-12-20 사용자) 더 화려하게: 만화풍 불 폭발(번쩍·불꽃 별·충격 고리·불길 혀·불기둥·불똥·연기) + 스플래시 소리
                EffectManager.Instance?.Play(EffectType.FireInferno, pos, Mathf.Max(FX_MIN, radius * FX_MUL));
                ElementHeroCores.Sfx(SFXType.MagmaSplash, 0.1f, 0.8f);
                foreach (Enemy h in HeroSlimeAbility.EnemiesInRange(pos, radius))
                    DealItemDamage(h, dmg);
            });
        }
        if (i >= SHAKE_COUNT && CameraManager.Instance != null)
            CameraManager.Instance.Shake(SHAKE, SHAKE_TIME, 8f); // 한 번에 여럿 터지면 화면이 살짝 흔들림
    }
}

// 화 B 대화재: 용사가 될거야! 동안 용사 공격 범위 안 경로 전체에 불길이 깔려 있음 (V0초마다 다시 깔아 유지, 불길 V1초, 초당 공격력 V2% 화상)
//   (2026-12-20 사용자) 이전: 적이 있는 자리에만 → 공격 범위 안 경로에 불길이 깔려 있게 (경로 = 맵의 모든 경로)
public class AwakenWildfireHeroCore : ElementAwakenHeroCore
{
    const float PATCH_RADIUS = 0.5f, PATCH_GAP = 0.45f, TICK = 0.5f, FX_REPEAT = 0.9f;
    const int MAX_PATCHES = 40;
    class Patch { public Vector2 pos; public float until, nextTick, nextFx; }
    readonly List<Patch> patches = new List<Patch>();

    protected override float Interval => Value(0, 0.4f);

    protected override void Pulse()
    {
        var routes = new List<Transform[]>();
        if (EnemyFieldController.Instance != null)
            foreach (Transform[] r in EnemyFieldController.Instance.Routes) // 모든 경로 (갈래 포함)
                if (r != null && !routes.Contains(r))
                    routes.Add(r);
        foreach (Enemy e in InRange())
        {
            Transform[] r = ElementHeroCores.RouteOf(e);
            if (r != null && !routes.Contains(r))
                routes.Add(r);
        }
        float until = Time.time + Mathf.Max(Value(1, 2f), Interval + 0.2f);
        bool added = false;
        foreach (var (p, _) in ElementHeroCores.RoutePointsInRange(routes, SlimePos, HeroRange, PATCH_GAP, MAX_PATCHES))
        {
            Patch near = null;
            foreach (Patch q in patches)
                if ((q.pos - p).sqrMagnitude < PATCH_GAP * PATCH_GAP * 0.5f)
                {
                    near = q;
                    break;
                }
            if (near != null)
            {
                near.until = Mathf.Max(near.until, until); // 이미 깔린 불길은 유지
                continue;
            }
            if (patches.Count >= MAX_PATCHES)
                patches.RemoveAt(0);
            patches.Add(new Patch { pos = p, until = until, nextTick = Time.time, nextFx = Time.time + Random.Range(0f, 0.3f) });
            added = true;
        }
        if (added)
            ElementHeroCores.Sfx(SFXType.FlameSkill, 0.5f, 0.6f); // (2026-12-20 사용자) 불길이 새로 깔릴 때
    }

    public override void Tick(float dt)
    {
        base.Tick(dt);
        float dps = Ap(2, 15f);
        for (int i = patches.Count - 1; i >= 0; i--)
        {
            Patch p = patches[i];
            if (Time.time >= p.until)
            {
                patches.RemoveAt(i);
                continue;
            }
            if (Time.time >= p.nextFx)
            {
                p.nextFx = Time.time + FX_REPEAT;
                ElementHeroCores.PlayFireBurst(p.pos, PATCH_RADIUS, 0.6f); // (2026-12-20 사용자) 불길이 터질 때 스플래시 소리 (0.1초에 한 번)
            }
            if (Time.time < p.nextTick)
                continue;
            p.nextTick = Time.time + TICK;
            // (2026-12-20 사용자) 화상은 코어가 이미 3중첩이라 효과가 없어서 → 불길이 직접 피해 (초당 V2%) + 화상 유지
            foreach (Enemy e in HeroSlimeAbility.EnemiesInRange(p.pos, PATCH_RADIUS))
            {
                DealItemDamage(e, dps * TICK);
                e.ApplyStatusEffect(new FlameEffect(1.5f, dps, slime));
            }
        }
    }

    public override void OnWaveEnd(int waveIdx)
    {
        base.OnWaveEnd(waveIdx);
        patches.Clear();
    }
}

// 풍 폭풍 (바운드·출혈): 공격 범위 안 적 V0% 슬로우 + 출혈, V2초마다 공격력 V1% (용사 주변 회오리)
//   (2026-12-20 사용자) 공격 범위 안 적 80% 슬로우, 0.5초마다 공격력 10% (출혈 없앰) · 이펙트 = EffectMaker로 고른 WindStorm (용사를 따라다님, 크기 = 공격 범위)
public class AwakenStormHeroCore : ElementAwakenHeroCore
{
    ElementSpinVisual spin;
    FxEffect fx;
    protected override float Interval => Value(2, 0.5f);

    protected override void OnAwakenStart()
    {
        spin?.Destroy();
        spin = null;
        fx?.Stop();
        fx = EffectManager.Instance != null ? EffectManager.Instance.GetEffect(EffectType.WindStorm) as FxEffect : null;
        if (fx != null && slime != null)
        {
            fx.transform.localScale = Vector3.one * HeroRange;
            fx.PlayFollow(slime.transform, 0f);
        }
        else
            spin = new ElementSpinVisual(4, ElementHeroCores.WIND_COLOR, 0.12f, 420f); // 이펙트 프리팹이 없으면 예전 코드 회오리
        SoundManager.Play(SFXType.SwordSlash);
    }

    protected override void Pulse()
    {
        float dmg = Ap(1, 10f), rate = 1f - Value(0, 80f) / 100f;
        foreach (Enemy e in InRange())
        {
            if (!Alive(e))
                continue;
            e.ApplyStatusEffect(new FixedSlowEffect(Interval + 0.15f, rate));
            DealItemDamage(e, dmg);
            HeroSkillVisual.PlaySlashMark(PosOf(e), Random.Range(0f, 180f), ElementHeroCores.WIND_COLOR, 0.6f, 0.08f, 0.18f);
        }
    }

    protected override void ActiveTick(float dt)
    {
        spin?.Update(SlimePos, HeroRange, dt, 0.8f);
        if (fx != null && fx.isActiveAndEnabled)
            fx.transform.localScale = Vector3.one * HeroRange; // 공격 범위가 바뀌면 따라감
    }

    protected override void OnAwakenEnd()
    {
        spin?.Destroy();
        spin = null;
        fx?.Stop();
        fx = null;
    }
}

// 풍 태풍 (질풍): 공격 범위 안 가장 많이 이동한 적 자리에 태풍 → 일반 적을 끌고 경로를 거슬러 올라감 (가디언 실드처럼)
//   (2026-12-20 사용자) 속도 V0 × (1 - V1%)^끌린 적 수 (부딪힐 때마다 10%씩 느려짐) · 최대 V5기(9)까지 끌고 감 · 반경 V2 · V3초(0.5)마다 공격력 V4%(10) (엘리트·보스 = 끌지 않고 피해만)
//   이펙트 = EffectMaker로 고른 WindTyphoon (크기 = 반경)
public class AwakenTyphoonHeroCore : ElementAwakenHeroCore
{
    readonly List<(Enemy e, int id, Vector2 off)> pinned = new List<(Enemy, int, Vector2)>();
    ElementSpinVisual spin;
    FxEffect fx;
    int MaxPinned => Mathf.Max(0, Mathf.RoundToInt(Value(5, 9f)));
    bool active;
    Vector2 pos;
    Transform[] route;
    int idx;

    float Radius => Value(2, 0.8f);
    const float FX_MUL = 1.12f; // 이펙트 크기 = 반경 × 1.12 (2026-12-20 사용자: 1.6의 70%)
    protected override float Interval => Value(3, 0.5f);

    protected override void OnAwakenStart()
    {
        Enemy lead = ElementHeroCores.MostProgressed(InRange(1.2f)) ?? (NearestToSlime(1).Count > 0 ? NearestToSlime(1)[0] : null);
        if (lead == null)
            return;
        active = true;
        pos = lead.transform.position;
        route = ElementHeroCores.RouteOf(lead);
        idx = route != null ? Mathf.Clamp(lead.pathIdx - 1, -1, route.Length - 1) : -1;
        spin?.Destroy();
        spin = null;
        fx?.Stop();
        fx = EffectManager.Instance != null ? EffectManager.Instance.GetEffect(EffectType.WindTyphoon) as FxEffect : null;
        if (fx != null)
        {
            fx.transform.localScale = Vector3.one * Radius * FX_MUL; // (2026-12-20 사용자) 너무 작음 → 키움 → 그 70%
            fx.Play(pos);
        }
        else
            spin = new ElementSpinVisual(3, ElementHeroCores.WIND_COLOR, 0.16f, 720f); // 이펙트 프리팹이 없으면 예전 코드 회오리
        EffectManager.Instance?.Play(EffectType.CommonWave, pos, Radius * FX_MUL);
        SoundManager.Play(SFXType.SwordSlash);
    }

    protected override void ActiveTick(float dt)
    {
        if (!active)
            return;
        // 붙잡기: 반경 안 일반 적
        foreach (Enemy e in HeroSlimeAbility.EnemiesInRange(pos, Radius))
        {
            if (pinned.Count >= MaxPinned)
                break;
            if (!Alive(e) || e.IsEliteOrBoss || e.IsPinned || IsTracked(e))
                continue;
            e.AddPin();
            pinned.Add((e, e.SpawnId, Random.insideUnitCircle * 0.25f));
        }
        // 이동: 경로를 거슬러 (끌린 적이 많을수록 느림)
        float speed = Value(0, 2.2f) * Mathf.Pow(Mathf.Clamp01(1f - Value(1, 10f) / 100f), pinned.Count);
        float step = speed * dt;
        while (step > 0f && route != null && idx >= 0 && route[idx] != null)
        {
            Vector2 target = route[idx].position;
            float d = Vector2.Distance(pos, target);
            if (d > step)
            {
                pos = Vector2.MoveTowards(pos, target, step);
                break;
            }
            pos = target;
            step -= d;
            idx--;
        }
        for (int i = pinned.Count - 1; i >= 0; i--)
        {
            var (e, id, off) = pinned[i];
            if (e == null || e.SpawnId != id || e.CurHp <= 0f || e.IsDying)
            {
                if (e != null && e.SpawnId == id)
                    e.RemovePin();
                pinned.RemoveAt(i);
                continue;
            }
            float spinDeg = Time.time * 300f + i * 47f;
            Vector2 swirl = new Vector2(Mathf.Cos(spinDeg * Mathf.Deg2Rad), Mathf.Sin(spinDeg * Mathf.Deg2Rad)) * 0.18f;
            e.transform.position = pos + off + swirl;
        }
        spin?.Update(pos, Radius * (1f + 0.06f * Mathf.Sin(Time.time * 12f)), dt, 0.9f);
        if (fx != null && fx.isActiveAndEnabled)
            fx.transform.position = pos;
    }

    bool IsTracked(Enemy e)
    {
        foreach (var p in pinned)
            if (p.e == e && p.id == e.SpawnId)
                return true;
        return false;
    }

    protected override void Pulse()
    {
        if (!active)
            return;
        float dmg = Ap(4, 10f);
        foreach (Enemy e in HeroSlimeAbility.EnemiesInRange(pos, Radius))
        {
            DealItemDamage(e, dmg);
            EffectManager.Instance?.Play(EffectType.Hit, PosOf(e));
        }
    }

    protected override void OnAwakenEnd()
    {
        foreach (var (e, id, _) in pinned)
            if (e != null && e.SpawnId == id)
            {
                e.RemovePin();
                e.ResetPathToNearest();
            }
        pinned.Clear();
        spin?.Destroy();
        spin = null;
        fx?.Stop();
        fx = null;
        active = false;
    }
}

// 지 A 지각 붕괴: V0초마다 공격 범위 안 경로를 따라 균열이 차례로 갈라짐 (닿은 적 공격력 V1%, V2초 스턴)
public class AwakenQuakeHeroCore : ElementAwakenHeroCore
{
    const float STEP = 0.4f, HIT_RADIUS = 0.45f;
    const float SHAKE = 0.22f, SHAKE_TIME = 0.4f; // 카메라 흔들림 세기·시간
    const float CRACK_FX = 1.4f, HIT_FX = 1.4f, DUST_FX = 1.3f; // (2026-12-20 사용자) 이펙트 크기 (예전 0.8·0.9)
    const int MAX_POINTS = 28;
    protected override float Interval => Value(0, 1.2f);

    protected override void Pulse()
    {
        var routes = new List<Transform[]>();
        foreach (Enemy e in InRange())
        {
            Transform[] r = ElementHeroCores.RouteOf(e);
            if (r != null && !routes.Contains(r))
                routes.Add(r);
        }
        if (routes.Count == 0 && EnemyFieldController.Instance != null)
            routes.Add(EnemyFieldController.Instance.MainRoute);
        List<(Vector2 pos, Vector2 dir)> pts = ElementHeroCores.RoutePointsInRange(routes, SlimePos, HeroRange, STEP, MAX_POINTS);
        if (pts.Count == 0)
            return;
        var hitOnce = new HashSet<Enemy>();
        float dmg = Ap(1, 40f), stun = Value(2, 0.4f);
        HeroImpact.Play(HeroImpact.Kind.SoftSlam, SlimePos, HeroRange, ElementHeroCores.EARTH_COLOR, null);
        if (CameraManager.Instance != null)
            CameraManager.Instance.Shake(SHAKE, SHAKE_TIME, 6f); // (2026-12-20 사용자) 지각 붕괴 = 카메라 흔들림
        SoundManager.Play(SFXType.GuardianSlam);
        for (int i = 0; i < pts.Count; i++)
        {
            var (p, _) = pts[i];
            int k = i;
            HeroSkillVisual.Delay(0.035f * i, () =>
            {
                if (slime == null)
                    return;
                // (2026-12-20 사용자) 경로를 따라 땅 갈라짐(후보 5) + 두 칸마다 돌 튐(후보 8) + 흙먼지 · 너무 작아서 크게
                EffectManager.Instance?.Play(EffectType.EarthCrack, p, CRACK_FX);
                if (k % 2 == 0)
                {
                    EffectManager.Instance?.Play(EffectType.EarthHit, p, HIT_FX);
                    EffectManager.Instance?.Play(EffectType.EarthDust, p, DUST_FX);
                }
                foreach (Enemy e in HeroSlimeAbility.EnemiesInRange(p, HIT_RADIUS))
                {
                    if (!hitOnce.Add(e))
                        continue;
                    DealItemDamage(e, dmg);
                    Stun(e, stun);
                    ElementHeroCores.PlayEarthStun(e, stun); // (2026-12-20 사용자) 대지 스턴 = 돌 조각이 빙빙
                }
            });
        }
    }
}

// 지 B 대지의 가시: V0초마다 공격 범위 안 적 발밑에 바위 가시 (V1초 스턴, 공격력 V2%) + 지속 동안 스턴된 적이 받는 피해 +V3%
public class AwakenSpikesHeroCore : ElementAwakenHeroCore
{
    protected override float Interval => Value(0, 1f);

    protected override void Pulse()
    {
        float dmg = Ap(2, 30f), stun = Value(1, 0.4f);
        int i = 0;
        foreach (Enemy e in InRange())
        {
            if (!Alive(e))
                continue;
            Enemy t = e;
            HeroSkillVisual.Delay(0.025f * i++, () =>
            {
                if (slime == null || !Alive(t))
                    return;
                Vector2 p = PosOf(t);
                EffectManager.Instance?.Play(EffectType.EarthSpike, p, 2.5f); // (2026-12-20 사용자) 작은 가시가 촘촘하게 빠르게 찌름 · 너무 작아 2.5배
                Stun(t, stun);
                ElementHeroCores.PlayEarthStun(t, stun); // (2026-12-20 사용자) 대지 스턴 = 돌 조각이 빙빙
                DealItemDamage(t, dmg);
            });
        }
        if (i > 0)
            SoundManager.Play(SFXType.GuardianSlam);
    }

    public override void BeforeHit(ItemHitContext hit)
    {
        if (!BeHeroActive || hit == null || hit.enemy == null || !(hit.bySlime || hit.byElite) || IsItemDamage(hit.data) || !IsStunned(hit.enemy))
            return;
        hit.damageMul *= 1f + Value(3, 30f) / 100f;
    }
}

// 빙 A 절대영도 파동: V0초마다 용사 공격 범위 안 적 빙결 (V1초 · 강적 절반, 공격력 V2%)
//   (2026-12-20 사용자) 퍼져 나가는 파동 대신 용사가 될거야! 발동부터 끝까지 용사 둘레에 냉기장이 계속 깔려 있음 (IceZeroField, 크기 = 공격 범위)
public class AwakenFrostWaveHeroCore : ElementAwakenHeroCore
{
    FxEffect fx;
    protected override float Interval => Value(0, 1.5f);

    protected override void OnAwakenStart()
    {
        fx?.Stop();
        fx = EffectManager.Instance != null ? EffectManager.Instance.GetEffect(EffectType.IceZeroField) as FxEffect : null;
        if (fx != null && slime != null)
        {
            fx.transform.localScale = Vector3.one * HeroRange;
            fx.PlayFollow(slime.transform, 0f);
        }
        ElementHeroCores.Sfx(SFXType.TimeStop, 0.3f, 0.6f); // 깔릴 때 한 번
    }

    protected override void Pulse()
    {
        float t = Value(1, 1f), dmg = Ap(2, 40f);
        foreach (Enemy e in InRange())
        {
            if (!Alive(e))
                continue;
            e.ApplyStatusEffect(new FreezeEffect(IsStrong(e) ? t * 0.5f : t));
            EffectManager.Instance?.Play(EffectType.IceFreeze, PosOf(e), 0.8f); // 얼어붙음 = 혹한과 같은 모양
            DealItemDamage(e, dmg);
        }
    }

    protected override void ActiveTick(float dt)
    {
        if (fx != null && fx.isActiveAndEnabled)
            fx.transform.localScale = Vector3.one * HeroRange; // 공격 범위가 바뀌면 따라감
    }

    protected override void OnAwakenEnd()
    {
        fx?.Stop();
        fx = null;
    }
}

// 빙 B 고드름 비: V0초마다 범위 안 적 3기(냉기 걸린 적 우선) 머리 위로 고드름이 동시에 (반경 0.45, 공격력 V1%, 냉기 V2% 슬로우)
//   (2026-12-20 사용자) 한 번에 1개(0.25초) → 3개씩 동시에(0.5초), 이펙트 2배
public class AwakenIcicleHeroCore : ElementAwakenHeroCore
{
    const float RADIUS = 0.45f, FX = 2f;
    const int COUNT = 3;
    protected override float Interval => Value(0, 0.5f);

    protected override void Pulse()
    {
        List<Enemy> list = InRange();
        list.RemoveAll(e => !Alive(e));
        if (list.Count == 0)
            return;
        float dmg = Ap(1, 25f), rate = 1f - Value(2, 60f) / 100f;
        var used = new List<Enemy>();
        for (int n = 0; n < COUNT; n++)
        {
            List<Enemy> left = list.FindAll(e => !used.Contains(e));
            if (left.Count == 0)
                left = list; // 적이 3기보다 적으면 같은 적에게 또
            List<Enemy> chilled = left.FindAll(e => IsChilled(e));
            List<Enemy> pool = chilled.Count > 0 && Random.value < 0.7f ? chilled : left;
            Enemy t = pool[Random.Range(0, pool.Count)];
            used.Add(t);
            Vector2 pos = PosOf(t) + Random.insideUnitCircle * 0.15f;
            EffectManager.Instance?.Play(EffectType.IceIcicle, pos, FX); // 후보 4: 얼음 결정이 위에서 떨어져 꽂힘 (첫 결정 0.12초에 닿음)
            HeroSkillVisual.Delay(0.12f, () =>
            {
                if (slime == null)
                    return;
                foreach (Enemy e in HeroSlimeAbility.EnemiesInRange(pos, RADIUS))
                {
                    e.ApplyStatusEffect(new ChillEffect(1.5f, rate));
                    DealItemDamage(e, dmg);
                }
            });
        }
        HeroSkillVisual.Delay(0.12f, () => ElementHeroCores.Sfx(SFXType.OrbitHit, 0.12f, 0.6f)); // 3개가 한 번에 꽂히는 소리
    }
}

// 뢰 A 뇌전 사슬: V0초마다 용사에서 범위 안 적 전부에게 번개 줄기가 이어짐 (가까운 순서로 사슬, 각 공격력 V1%, 전기)
public class AwakenChainStormHeroCore : ElementAwakenHeroCore
{
    const int MAX_LINKS = 14;
    protected override float Interval => Value(0, 0.3f);

    protected override void Pulse()
    {
        Vector2 c = slime != null && slime.bodyCenterTr != null ? (Vector2)slime.bodyCenterTr.position : SlimePos;
        List<Enemy> list = InRange();
        list.RemoveAll(e => !Alive(e));
        if (list.Count == 0)
            return;
        list.Sort((a, b) => (PosOf(a) - c).sqrMagnitude.CompareTo((PosOf(b) - c).sqrMagnitude));
        float dmg = Ap(1, 12f);
        Vector2 from = c;
        for (int i = 0; i < list.Count && i < MAX_LINKS; i++)
        {
            Vector2 to = list[i].HitPosition; // (2026-12-20 사용자) 적 몸통(HitPoint)으로
            ElementHeroCores.PlayBolt(from, to, ElementHeroCores.BOLT_COLOR, 0.12f, 0.16f); // (2026-12-20 사용자) 두께 1.5배 (0.08 → 0.12)
            if (i % 3 == 0)
                ElementHeroCores.PlayBolt(c, to, ElementHeroCores.BOLT_COLOR, 0.06f, 0.12f, 0.2f);
            DealElectricDamage(list[i], dmg);
            from = to;
        }
        ElementHeroCores.Sfx(SFXType.LightningChain, 0.1f, ElementHeroCores.HERO_BOLT_VOL); // (2026-12-20 사용자) 매번 소리 (이전: 3번에 1번), 미니언보다 작게
    }
}

// 뢰 B 뇌신: V0초마다 범위 안 적 하나에게 큰 낙뢰 (반경 1, 공격력 V1%, 전기) + 맞은 자리 V3초 전기 장판 (0.5초마다 공격력 V2%)
public class AwakenThunderGodHeroCore : ElementAwakenHeroCore
{
    const float RADIUS = 1f, FIELD_RADIUS = 0.8f, FIELD_TICK = 0.5f, BOLT_MUL = 2.6f;
    const int MAX_FIELDS = 8, STRIKES = 2;
    const float STRIKE_GAP = 0.2f; // (2026-12-20 사용자) 두 낙뢰 사이 간격 (예전 0.06 = 거의 동시)
    class Field { public Vector2 pos; public float until, nextTick; }
    readonly List<Field> fields = new List<Field>();
    protected override float Interval => Value(0, 0.53f); // (2026-12-20 사용자) 0.4 → 0.53초 (너무 셌음)

    protected override void Pulse()
    {
        List<Enemy> list = InRange();
        list.RemoveAll(e => !Alive(e));
        if (list.Count == 0)
            return;
        // (2026-12-20 사용자) 0.4초마다 2개씩 (서로 다른 적, 1기뿐이면 같은 적), 번개 크기 ×2 → ×2.6 (1.3배)
        int first = Random.Range(0, list.Count);
        for (int n = 0; n < STRIKES; n++)
            Strike(PosOf(list[(first + n) % list.Count]), n * STRIKE_GAP);
        ElementHeroCores.Sfx(SFXType.Thunder, 0.1f, ElementHeroCores.HERO_BOLT_VOL);
    }

    void Strike(Vector2 pos, float delay)
    {
        float dmg = Ap(1, 45f);
        // 모양 = 코어 낙뢰(= 크랙 미니언 번개)와 같음, 소리 = 같은 Thunder를 미니언보다 작게
        HeroSkillVisual.Delay(delay, () =>
        {
            if (slime != null)
                ThunderBulletObject.PlayStrikeFx(pos, RADIUS, BOLT_MUL);
        });
        HeroSkillVisual.Delay(delay + 0.08f, () =>
        {
            if (slime == null)
                return;
            List<Enemy> hits = HeroSlimeAbility.EnemiesInRange(pos, RADIUS);
            foreach (Enemy e in hits)
                DealElectricDamage(e, dmg);
            if (fields.Count >= MAX_FIELDS)
                fields.RemoveAt(0);
            fields.Add(new Field { pos = pos, until = Time.time + Value(3, 1.5f), nextTick = Time.time + FIELD_TICK });
        });
    }

    public override void Tick(float dt)
    {
        base.Tick(dt);
        float dmg = Ap(2, 10f);
        for (int i = fields.Count - 1; i >= 0; i--)
        {
            Field f = fields[i];
            if (Time.time >= f.until)
            {
                fields.RemoveAt(i);
                continue;
            }
            if (Time.time < f.nextTick)
                continue;
            f.nextTick = Time.time + FIELD_TICK;
            HeroSkillVisual.PlayRing(f.pos, FIELD_RADIUS, ElementHeroCores.BOLT_COLOR, 0.3f);
            for (int k = 0; k < 2; k++)
            {
                Vector2 a = f.pos + Random.insideUnitCircle * FIELD_RADIUS, b = f.pos + Random.insideUnitCircle * FIELD_RADIUS;
                ElementHeroCores.PlayBolt(a, b, ElementHeroCores.BOLT_COLOR, 0.04f, 0.12f, 0.1f);
            }
            foreach (Enemy e in HeroSlimeAbility.EnemiesInRange(f.pos, FIELD_RADIUS))
                DealElectricDamage(e, dmg);
        }
    }

    public override void OnWaveEnd(int waveIdx)
    {
        base.OnWaveEnd(waveIdx);
        fields.Clear();
    }
}

// 금 A 천검: 공격마다 (V2초에 한 번) 굵은 금빛이 타겟 적에서부터 적 경로를 타고 거슬러 올라감 (길이 V0, 닿은 적 공격력 V1%)
public class AwakenHeavenBladeHeroCore : ElementAwakenHeroCore
{
    // (2026-12-20 사용자) 파티클 칼날(MetalHeavenSword)이 용사 → 대상으로 날아간 뒤 대상의 경로를 거슬러 올라가며 금빛 X자 베기, 칼이 지나간 자리의 적이 피해
    const float HIT_WIDTH = 0.45f;
    const float FLY_TIME = 0.14f, BACK_SPEED = 9f, CROSS_GAP = 0.55f, SWORD_SCALE = 0.9f, CROSS_SCALE = 0.8f;
    float next;

    public override void OnSlimeAttack(Weapon weapon)
    {
        if (!BeHeroActive || slime == null || Time.time < next)
            return;
        next = Time.time + Value(2, 0.2f);
        Enemy target = ElementHeroCores.MostProgressed(InRange());
        if (target == null)
            return;
        List<Vector2> pts = ElementHeroCores.PathBack(target, Value(0, 3.5f));
        if (pts.Count < 2)
            pts.Add(pts[0] + Vector2.up * 0.5f);
        ElementHeroCores.Sfx(SFXType.RayBigHit, 0.2f, 0.6f); // (2026-12-20 사용자)
        Fly(SlimePos, pts, Ap(1, 50f));
    }

    void Fly(Vector2 from, List<Vector2> pts, float dmg)
    {
        float backLen = 0f;
        for (int i = 1; i < pts.Count; i++)
            backLen += Vector2.Distance(pts[i - 1], pts[i]);
        float total = FLY_TIME + backLen / BACK_SPEED;
        var fx = EffectManager.Instance != null ? EffectManager.Instance.GetEffect(EffectType.MetalHeavenSword) as FxEffect : null;
        if (fx != null)
        {
            fx.transform.localScale = Vector3.one * SWORD_SCALE;
            fx.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(pts[0].y - from.y, pts[0].x - from.x) * Mathf.Rad2Deg);
            fx.Play(from);
            foreach (var ps in fx.GetComponentsInChildren<ParticleSystem>())
                ps.Clear(); // 풀에서 꺼낼 때 지난번 꼬리가 남지 않게
        }
        var hit = new HashSet<Enemy>();
        float nextCross = 0f;
        HeroSkillVisual.Run(new GameObject("HeavenBlade"), total, t =>
        {
            float time = t * total;
            Vector2 p, dir;
            if (time < FLY_TIME)
            {
                p = Vector2.Lerp(from, pts[0], time / FLY_TIME);
                dir = pts[0] - from;
            }
            else
            {
                float d = (time - FLY_TIME) * BACK_SPEED;
                (p, dir) = PointAlong(pts, d);
                while (nextCross <= d && nextCross <= backLen)
                {
                    var (cp, _) = PointAlong(pts, nextCross);
                    EffectManager.Instance?.Play(EffectType.MetalCross, cp, CROSS_SCALE);
                    nextCross += CROSS_GAP;
                }
                if (slime != null)
                    foreach (Enemy e in HeroSlimeAbility.EnemiesInRange(p, HIT_WIDTH))
                        if (Alive(e) && hit.Add(e))
                            DealItemDamage(e, dmg);
            }
            if (fx != null)
            {
                fx.transform.position = p;
                if (dir.sqrMagnitude > 0.0001f)
                    fx.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
                if (t >= 1f)
                {
                    fx.transform.rotation = Quaternion.identity;
                    fx.EndEffect(); // (2026-12-20 사용자) 끝에 멈춰 있지 않고 바로 사라짐
                }
            }
        });
    }

    // 꺾인 선 위 d만큼 간 자리 + 그 구간 방향
    static (Vector2, Vector2) PointAlong(List<Vector2> pts, float d)
    {
        for (int i = 1; i < pts.Count; i++)
        {
            Vector2 a = pts[i - 1], b = pts[i];
            float seg = Vector2.Distance(a, b);
            if (d <= seg || i == pts.Count - 1)
                return (seg > 0.0001f ? Vector2.MoveTowards(a, b, Mathf.Min(d, seg)) : b, b - a);
            d -= seg;
        }
        return (pts[pts.Count - 1], Vector2.right);
    }
}

// 금 B 칼날 폭풍: 공격 범위 안에 칼날이 휘몰아침 (V0초마다 공격력 V1% + 출혈, V2% 슬로우)
public class AwakenBladeStormHeroCore : ElementAwakenHeroCore
{
    // (2026-12-20 사용자) 날카로운 초승달 칼날이 용사 둘레를 돎 (MetalBladeStorm, 용사를 따라다님, 크기 = 공격 범위)
    FxEffect fx;
    protected override float Interval => Value(0, 0.5f);

    protected override void OnAwakenStart()
    {
        fx?.Stop();
        fx = EffectManager.Instance != null ? EffectManager.Instance.GetEffect(EffectType.MetalBladeStorm) as FxEffect : null;
        if (fx != null && slime != null)
        {
            fx.transform.localScale = Vector3.one * HeroRange;
            fx.PlayFollow(slime.transform, 0f);
        }
    }

    protected override void Pulse()
    {
        float dmg = Ap(1, 20f), rate = 1f - Value(2, 70f) / 100f;
        foreach (Enemy e in InRange())
        {
            if (!Alive(e))
                continue;
            e.ApplyStatusEffect(new FixedSlowEffect(Interval + 0.15f, rate));
            e.ApplyStatusEffect(BleedEffect.Create(slime));
            DealItemDamage(e, dmg);
        }
        ElementHeroCores.Sfx(SFXType.SwordSlash, 0.25f, 0.4f); // (2026-12-20 사용자) 칼날이 휘몰아치는 소리
    }

    protected override void ActiveTick(float dt)
    {
        if (fx != null && fx.isActiveAndEnabled)
            fx.transform.localScale = Vector3.one * HeroRange; // 공격 범위가 바뀌면 따라감
    }

    protected override void OnAwakenEnd()
    {
        fx?.Stop();
        fx = null;
    }
}
