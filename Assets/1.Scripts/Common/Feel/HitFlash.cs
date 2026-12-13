using UnityEngine;

// (2026-12-04) 피격 번쩍임: 맞는 순간 그림이 흰색으로 번쩍였다가 원래 색으로 (모든 적, 호출 = Enemy.TakeDamage 한 곳)
// - 평소엔 원래 머티리얼 그대로, 번쩍이는 동안만 Resources/Feel/HitFlash 셰이더 머티리얼로 바꾸고 끝나면 되돌림 (평소 배칭 그대로)
// - 그림 색(상태이상 색 SpriteForStatusEffect)·알파(Dead 애니메이션)는 그대로 유지 (셰이더가 정점 색·알파를 그대로 씀)
// - 게임 시간 기준 → 히트스톱 중엔 흰 채로 멈춰 있음 (타격감)
// - Shadow·Dead 오브젝트(그림자, 죽음 연출)는 번쩍이지 않음
// - 작은 효과라 Enemy가 Awake에서 붙임 (씬·프리팹 작업 없음)
public class HitFlash : MonoBehaviour
{
    public static bool globalEnabled = true;

    public const float DURATION = 0.1f;           // 번쩍임이 사라지는 시간 (게임 시간)
    // (2026-12-05) 최대 밝기 (셰이더가 그림 색에 더하는 양). 이전엔 완전 흰색으로 덮어 밝은 타일 위에서 적이 투명해 보였음
    public const float MAX_BRIGHTEN = 0.45f;
    public static readonly Color FLASH_COLOR = Color.white;

    static readonly int AMOUNT_ID = Shader.PropertyToID("_FlashAmount");
    static readonly int COLOR_ID = Shader.PropertyToID("_FlashColor");
    static Material flashMaterial;
    static bool materialMissing;

    Transform target;
    SpriteRenderer[] srs;
    Material[] originals;
    Material[] flashMats; // (2026-12-05) 그림마다 자기 번쩍임 머티리얼 (하나를 같이 쓰면 배칭으로 부위들이 같은 그림으로 그려졌음)
    float timer, peak;
    float curBrighten = MAX_BRIGHTEN, curDuration = DURATION; // (2026-12-12) 이번 번쩍임 세기·시간 (Flash 인자, 기본 = 상수)
    bool flashing;

    // 번쩍일 그림 묶음 (적 몸 그림이 바뀔 때마다 Enemy가 다시 지정)
    public void SetTarget(Transform root)
    {
        EndFlash();
        target = root;
        srs = null;
        DestroyMats();
    }

    // amount 0~1 = 처음 번쩍이는 세기 (직접 공격 1, 지속 피해 등은 약하게)
    // (2026-12-12 사용자) brighten·duration = 더 센 번쩍임(제일검 검기 질주 칼에 맞을 때 등), 0 이하 = 기본값
    public void Flash(float amount = 1f, float brighten = -1f, float duration = -1f)
    {
        if (!globalEnabled || amount <= 0f || !isActiveAndEnabled || !EnsureMaterial())
            return;
        if (srs == null)
            Collect();
        if (srs == null || srs.Length == 0)
            return;
        if (!flashing)
        {
            for (int i = 0; i < srs.Length; i++)
            {
                if (srs[i] == null)
                    continue;
                originals[i] = srs[i].sharedMaterial;
                if (flashMats[i] == null)
                    flashMats[i] = new Material(flashMaterial) { name = "HitFlash (runtime)", enableInstancing = false, hideFlags = HideFlags.DontSave };
                srs[i].sharedMaterial = flashMats[i];
            }
            flashing = true;
            peak = amount;
            curBrighten = MAX_BRIGHTEN;
            curDuration = DURATION;
        }
        else
            peak = Mathf.Max(peak * (timer / curDuration), amount); // 지금 남은 세기와 새 세기 중 센 쪽부터 다시
        if (brighten > 0f) curBrighten = Mathf.Max(curBrighten, brighten);
        if (duration > 0f) curDuration = Mathf.Max(curDuration, duration);
        timer = curDuration;
        Apply(peak);
    }

    void Update()
    {
        if (!flashing)
            return;
        timer -= Time.deltaTime;
        if (timer <= 0f)
        {
            EndFlash();
            return;
        }
        float t = timer / curDuration;
        Apply(peak * t * t); // 처음엔 하얗게 유지되다 빠르게 빠짐
    }

    void OnDisable() => EndFlash();

    void OnDestroy()
    {
        EndFlash();
        DestroyMats();
    }

    void DestroyMats()
    {
        if (flashMats == null)
            return;
        foreach (Material m in flashMats)
            if (m != null)
                Destroy(m);
        flashMats = null;
    }

    void Apply(float amount)
    {
        float v = amount * curBrighten;
        for (int i = 0; i < srs.Length; i++)
        {
            Material m = flashMats[i];
            if (srs[i] == null || m == null)
                continue;
            if (srs[i].sprite != null)
                m.mainTexture = srs[i].sprite.texture; // 애니메이션으로 그림이 바뀌어도 그 그림
            m.SetFloat(AMOUNT_ID, v);
            m.SetColor(COLOR_ID, FLASH_COLOR);
        }
    }

    void EndFlash()
    {
        if (!flashing)
            return;
        flashing = false;
        if (srs == null)
            return;
        for (int i = 0; i < srs.Length; i++)
        {
            if (srs[i] == null)
                continue;
            srs[i].sharedMaterial = originals[i];
        }
    }

    void Collect()
    {
        Transform root = target != null ? target : transform;
        SpriteRenderer[] all = root.GetComponentsInChildren<SpriteRenderer>(true);
        int n = 0;
        for (int i = 0; i < all.Length; i++)
            if (!Skip(all[i]))
                all[n++] = all[i];
        srs = new SpriteRenderer[n];
        System.Array.Copy(all, srs, n);
        originals = new Material[n];
        flashMats = new Material[n];
    }

    static bool Skip(SpriteRenderer sr)
    {
        for (Transform t = sr.transform; t != null; t = t.parent)
        {
            string name = t.name;
            if (name == "Shadow" || name == "Dead")
                return true;
            if (t.GetComponent<HitFlash>() != null)
                break;
        }
        return false;
    }

    // (2026-12-08) 게임 시작 때 미리 셰이더·머티리얼 준비 (FeelWarmup)
    public static void Prewarm() => EnsureMaterial();

    // 셰이더 컴파일용: 히트플래시 재질로 보이지 않는(알파 0) 작은 사각형 하나 (FeelWarmup이 2프레임 뒤 삭제)
    public static GameObject CreateWarmupRenderer(Vector2 pos)
    {
        if (!EnsureMaterial())
            return null;
        var go = new GameObject("HitFlashWarmup");
        go.transform.position = pos;
        go.transform.localScale = Vector3.one * 0.01f;
        var sr = go.AddComponent<SpriteRenderer>();
        Texture2D tex = Texture2D.whiteTexture;
        sr.sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), tex.width);
        sr.sharedMaterial = flashMaterial;
        sr.color = new Color(1f, 1f, 1f, 0f);
        return go;
    }

    static bool EnsureMaterial()
    {
        if (flashMaterial != null)
            return true;
        if (materialMissing)
            return false;
        Shader shader = Resources.Load<Shader>("Feel/HitFlash");
        if (shader == null)
        {
            materialMissing = true;
            Debug.LogWarning("[HitFlash] Resources/Feel/HitFlash 셰이더 없음");
            return false;
        }
        flashMaterial = new Material(shader) { name = "HitFlash (runtime)" };
        return true;
    }
}
