using System.Collections.Generic;
using UnityEngine;

// (2026-12-10 사용자) 드래곤 슬라이어 1단계 "비검" 그림: 용사 위치에서 비검 여러 자루가 나선형으로 돌며 안쪽 → 바깥으로 퍼짐
//   그림 = 자식 swordTemplate (2.Sprites/Hero/Weapon/DragonSlayer_Sword, 칼끝이 오른쪽) → swordCount개 복사, 칼끝이 도는 방향을 봄
//   칼마다 자식 파티클(불꽃 꼬리, 월드 공간) + 시작할 때 가운데 burst 파티클
//   반경 = (2026-12-10 사용자) startRadius에서 초당 spreadSpeed씩 서서히(일정하게) 벌어짐, endRadius(최대)에 닿으면 그 반경으로 계속 돎, 각속도 angularSpeed(도/초), 끝 fadeTime초 동안 흐려짐 → 꼬리 파티클이 사라진 뒤 삭제
// 게임: DragonSlayerHero가 Play(따라갈 대상, 시간, 끝 반경) → 매 프레임 SwordPositions로 맞은 적 판정 (그림 = 판정 자리)
//   (2026-12-17 사용자) 회전이 끝나면 Launch(거리): 칼마다 지금 자리에서 칼날이 바라보는 방향으로 곧게 날아감 (관통)
//     waitLaunch = 켜지면 시간이 다 돼도 스스로 끝내지 않고 Launch/Stop을 기다림 (게임), 꺼지면 예전처럼 시간 끝에 사라짐 (EffectMaker)
// EffectMaker: autoPlay = 켜지면 기본 값으로 바로 돎 (게임 스크립트 없이도 확인)
public class FlyingSwordSpiral : MonoBehaviour
{
    public SpriteRenderer swordTemplate;
    [Tooltip("시작할 때 한 번 터지는 파티클 (가운데)")] public ParticleSystem startBurst;
    public int swordCount = 3;
    public float duration = 3f;
    public float startRadius = 0.25f;
    [Tooltip("최대 반경 (여기 닿으면 더 안 벌어지고 그 반경으로 돎). 게임에서는 공격 범위 × DragonSlayerHero.swordEndRadiusMul로 덮어씀")]
    public float endRadius = 2.4f;
    [Tooltip("도/초 (양수 = 반시계)")] public float angularSpeed = -672f; // (2026-12-10) 2배 빠르게 960 → (2026-12-12 사용자) 70% = 672, 방향 반대(시계) = 음수
    [Tooltip("(2026-12-10 사용자) 확산 속도 = 초당 바깥으로 벌어지는 거리. 한 바퀴당 벌어지는 간격 = spreadSpeed × 360 / angularSpeed")] public float spreadSpeed = 0.6f;
    public float fadeTime = 0.3f;
    [Tooltip("다 돈 뒤 꼬리 파티클이 사라질 때까지 기다렸다 삭제")] public float trailFadeTime = 0.6f;
    [Tooltip("켜지면 기본 값으로 바로 돎 (EffectMaker 확인용, 게임은 Play가 다시 시작)")] public bool autoPlay = true;
    [Header("회전 끝 → 날아가기 (2026-12-14)")]
    [Tooltip("날아가는 속도 (월드 단위/초)")] public float launchSpeed = 16f;
    [Tooltip("켜지면 시간이 다 돼도 끝내지 않고 Launch/Stop을 기다림 (게임에서 DragonSlayerHero가 켬)")] public bool waitLaunch;
    [Tooltip("(2026-12-22 사용자 \"날아가는 비검에 효과가 중요\") 날아갈 때 칼마다 붙는 효과 (칼끝 = +x, 월드 크기). 게임에서는 DragonSlayerFlyingSwordSkill.launchFxPrefab으로 덮어씀")]
    public GameObject launchSwordFx;
    [Tooltip("EffectMaker 확인용: waitLaunch가 꺼져 있어도 회전이 끝나면 이 거리만큼 날아감 (0 = 예전처럼 사라짐)")] public float previewLaunchDistance;

    readonly List<Transform> swords = new List<Transform>();
    readonly List<SpriteRenderer> swordRenderers = new List<SpriteRenderer>();
    readonly List<Vector2> positions = new List<Vector2>();
    readonly List<Vector2> prevPositions = new List<Vector2>();
    readonly List<Vector2> launchDirs = new List<Vector2>();
    readonly List<float> launchLeft = new List<float>();
    readonly List<GameObject> launchFx = new List<GameObject>();
    const float LAUNCH_FX_FADE = 0.6f; // 칼이 멈춘 뒤 꼬리가 사라질 때까지
    bool launching;
    Transform follow;
    Vector2 center;
    float time, startAngle;
    bool playing, ending;

    public IReadOnlyList<Vector2> SwordPositions => positions;
    // (2026-12-14) 날아가는 중: 칼마다 이번 프레임 이동 전 자리 (빠르게 날아 적을 건너뛰지 않게 선분으로 판정)
    public IReadOnlyList<Vector2> PrevSwordPositions => prevPositions;
    public bool IsLaunching => launching;
    public bool IsPlaying => playing;
    public float Radius => Mathf.Min(startRadius + spreadSpeed * time, Mathf.Max(startRadius, endRadius));

    void OnEnable()
    {
        if (autoPlay && !playing)
            Play(null, duration, endRadius);
    }

    public void Play(Transform follow, float duration, float endRadius)
    {
        this.follow = follow;
        this.duration = Mathf.Max(0.1f, duration);
        this.endRadius = endRadius;
        center = follow != null ? (Vector2)follow.position : (Vector2)transform.position;
        transform.position = center;
        time = 0f;
        startAngle = Random.Range(0f, 360f);
        playing = true;
        ending = false;
        launching = false;
        BuildSwords();
        if (startBurst != null)
            startBurst.Play(true);
        Place(1f);
    }

    void BuildSwords()
    {
        if (swordTemplate == null)
            return;
        swordTemplate.gameObject.SetActive(false);
        while (swords.Count < swordCount)
        {
            SpriteRenderer sr = Instantiate(swordTemplate, transform);
            sr.name = $"Sword{swords.Count}";
            sr.gameObject.SetActive(true);
            swords.Add(sr.transform);
            swordRenderers.Add(sr);
        }
        foreach (Transform t in swords)
            foreach (ParticleSystem ps in t.GetComponentsInChildren<ParticleSystem>())
            {
                ps.Clear(true);
                ps.Play(true);
            }
    }

    void Update()
    {
        if (!playing || (GameManager.Instance != null && !GameManager.Instance.isPlaying))
            return;
        if (launching)
        {
            UpdateLaunch();
            return;
        }
        time += Time.deltaTime;
        center = follow != null ? (Vector2)follow.position : (Vector2)transform.position; // 대상이 없으면 이 오브젝트 위치 (EffectMaker가 옮겨도 따라감)
        float alpha = waitLaunch || fadeTime <= 0f ? 1f : Mathf.Clamp01((duration - time) / fadeTime);
        Place(alpha);
        if (time >= duration && !ending && !waitLaunch)
        {
            if (previewLaunchDistance > 0f)
                Launch(previewLaunchDistance);
            else
                End();
        }
    }

    // (2026-12-17 사용자) 회전 끝 → 칼마다 지금 자리에서 칼날이 바라보는 방향(칼끝 = 오른쪽)으로 곧게 distance만큼 날아감 (관통)
    //   (이전 2026-12-14: 체력이 가장 높은 적 쪽으로 날아가 launchOvershoot만큼 더)
    public void Launch(float distance)
    {
        if (!playing || ending)
            return;
        launching = true;
        launchDirs.Clear();
        launchLeft.Clear();
        launchFx.Clear();
        prevPositions.Clear();
        for (int i = 0; i < swords.Count; i++)
        {
            Vector2 p = i < positions.Count ? positions[i] : (Vector2)swords[i].position;
            Vector2 dir = swords[i].right; // 회전 중 마지막으로 바라보던 방향 그대로
            launchDirs.Add(dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector2.right);
            launchLeft.Add(Mathf.Max(0.1f, distance));
            prevPositions.Add(p);
            Color c = swordRenderers[i].color;
            c.a = 1f;
            swordRenderers[i].color = c;
            launchFx.Add(AttachLaunchFx(swords[i]));
        }
    }

    // 칼 자식으로 붙임 (칼과 같이 돌고 움직임), 크기 = 월드 단위 (칼 배율 상쇄)
    GameObject AttachLaunchFx(Transform sword)
    {
        if (launchSwordFx == null)
            return null;
        GameObject fx = Instantiate(launchSwordFx, sword);
        fx.transform.localPosition = Vector3.zero;
        fx.transform.localRotation = Quaternion.identity;
        Vector3 s = sword.lossyScale;
        fx.transform.localScale = new Vector3(1f / Mathf.Max(0.001f, Mathf.Abs(s.x)), 1f / Mathf.Max(0.001f, Mathf.Abs(s.y)), 1f);
        return fx;
    }

    // 칼이 멈춤 → 효과를 떼어 내고 새 꼬리만 멈춤 (남은 꼬리·알갱이는 자연스럽게 사라짐)
    void ReleaseLaunchFx(int i)
    {
        if (i >= launchFx.Count || launchFx[i] == null)
            return;
        GameObject fx = launchFx[i];
        launchFx[i] = null;
        fx.transform.SetParent(null, true);
        foreach (ParticleSystem ps in fx.GetComponentsInChildren<ParticleSystem>())
            ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        foreach (TrailRenderer tr in fx.GetComponentsInChildren<TrailRenderer>())
            tr.emitting = false;
        foreach (SpriteRenderer sr in fx.GetComponentsInChildren<SpriteRenderer>())
            sr.enabled = false;
        Destroy(fx, LAUNCH_FX_FADE);
    }

    void UpdateLaunch()
    {
        float step = launchSpeed * Time.deltaTime;
        bool any = false;
        for (int i = 0; i < swords.Count; i++)
        {
            prevPositions[i] = positions[i];
            if (launchLeft[i] <= 0f)
                continue; // 다 날아간 칼은 제자리 (선분 길이 0)
            float d = Mathf.Min(step, launchLeft[i]);
            launchLeft[i] -= d;
            positions[i] += launchDirs[i] * d;
            swords[i].position = positions[i];
            if (launchLeft[i] > 0f)
                any = true;
            else
            {
                swordRenderers[i].enabled = false;
                ReleaseLaunchFx(i);
            }
        }
        if (!any && !ending)
            End();
    }

    void Place(float alpha)
    {
        positions.Clear();
        if (follow != null)
            transform.position = center;
        float r = Radius;
        float baseAngle = startAngle + angularSpeed * time;
        for (int i = 0; i < swords.Count; i++)
        {
            float a = (baseAngle + 360f * i / Mathf.Max(1, swords.Count)) * Mathf.Deg2Rad;
            Vector2 dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            Vector2 p = center + dir * r;
            swords[i].position = p;
            // 칼끝 = 도는 방향 (반시계면 +90°) + 바깥으로 살짝 기울임 (퍼지는 느낌)
            float facing = a * Mathf.Rad2Deg + (angularSpeed >= 0f ? 90f : -90f) + (angularSpeed >= 0f ? -15f : 15f);
            swords[i].rotation = Quaternion.Euler(0f, 0f, facing);
            Color c = swordRenderers[i].color;
            c.a = alpha;
            swordRenderers[i].color = c;
            positions.Add(p);
        }
    }

    void End()
    {
        ending = true;
        playing = false;
        launching = false;
        positions.Clear();
        prevPositions.Clear();
        foreach (SpriteRenderer sr in swordRenderers)
            sr.enabled = false;
        for (int i = 0; i < launchFx.Count; i++)
            ReleaseLaunchFx(i);
        launchFx.Clear();
        foreach (ParticleSystem ps in GetComponentsInChildren<ParticleSystem>())
            ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        Destroy(gameObject, trailFadeTime);
    }

    // 게임에서 스킬이 끊길 때 (브레이크타임·용사 해제)
    public void Stop()
    {
        if (!ending)
            End();
    }
}
