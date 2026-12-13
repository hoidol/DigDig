using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-12 사용자) 슬롯머신 같은 종 3장(잭팟) 연출
// - 같은 종 3장 → 마지막 칸이 멈추면 세 칸 모두 Lv.2 + 축하 연출 "대박!"(Play) 형태 5가지(style) = 창 Tools/UI/Offer Jackpot Fx Picker에서 보고 고름
// - 그림·글씨는 씬 오브젝트(MinionOfferPanel/JackpotFx, 메뉴 Tools/InGame/Add Offer Jackpot Fx). 색종이·별·빛줄기는 템플릿을 복사해서 씀
public class OfferJackpotFx : MonoBehaviour
{
    [Tooltip("축하 연출 형태 (창 Tools/UI/Offer Jackpot Fx Picker에서 보고 고름)")]
    public OfferJackpotFxStyle style = OfferJackpotFxStyle.Pop;

    [Header("축하 연출")]
    public RectTransform fxRoot;      // 연출 묶음 (CanvasGroup)
    public Image flash;               // 화면 하얀 섬광
    public Image glow;                // 글씨 뒤 둥근 빛 / 충격파
    public RectTransform raysRoot;    // 빛줄기 묶음 (rayTemplate 복사)
    public Image rayTemplate;
    public TMP_Text bigText;          // "대박!" (Lv.3 = "초대박!!")
    public Image confettiTemplate;    // 색종이 조각
    public Image starTemplate;        // 별·금 조각
    [Tooltip("흔들 대상 (비우면 부모)")]
    public RectTransform shakeTarget;

    [Header("수치")]
    public float duration = 1.6f;
    public int rayCount = 12;
    public Color goldColor = new Color(1f, 0.82f, 0.2f, 1f);
    public Color[] confettiColors =
    {
        new Color(1f, 0.35f, 0.4f), new Color(1f, 0.82f, 0.2f), new Color(0.35f, 0.85f, 1f),
        new Color(0.5f, 1f, 0.45f), new Color(0.85f, 0.5f, 1f),
    };

    public const string JACKPOT_KEY = "LevelUp_Jackpot";

    readonly List<Image> confettiPool = new List<Image>();
    readonly List<Image> starPool = new List<Image>();
    readonly List<Image> rays = new List<Image>();
    CanvasGroup group;
    Coroutine playCo;
    Vector2 shakeBase;
    bool shaking;

    public bool IsPlaying => playCo != null;

    void Awake()
    {
        HideAll();
    }

    // 카드를 새로 받을 때·창이 바뀔 때
    public void HideAll()
    {
        StopPlay();
    }

    // 축하 연출. cards = 잭팟 카드 (색종이가 튀어나올 곳)
    public void Play(IList<RectTransform> cards) => Play(style, cards);

    public void Play(OfferJackpotFxStyle s, IList<RectTransform> cards)
    {
        StopPlay();
        if (fxRoot == null || bigText == null)
        {
            Debug.LogWarning("[OfferJackpotFx] fxRoot·bigText 미연결");
            return;
        }
        playCo = StartCoroutine(PlayRoutine(s, cards));
    }

    void StopPlay()
    {
        if (playCo != null)
        {
            StopCoroutine(playCo);
            playCo = null;
        }
        KillAll();
        if (fxRoot != null)
            fxRoot.gameObject.SetActive(false);
    }

    void KillAll()
    {
        if (fxRoot != null)
            fxRoot.DOKill();
        if (group != null)
            group.DOKill();
        if (bigText != null)
        {
            bigText.rectTransform.DOKill();
            bigText.DOKill();
        }
        if (flash != null)
        {
            flash.DOKill();
            flash.gameObject.SetActive(false);
        }
        if (glow != null)
        {
            glow.rectTransform.DOKill();
            glow.DOKill();
            glow.gameObject.SetActive(false);
        }
        if (raysRoot != null)
        {
            raysRoot.DOKill();
            raysRoot.gameObject.SetActive(false);
        }
        foreach (Image img in confettiPool)
            if (img != null) img.gameObject.SetActive(false);
        foreach (Image img in starPool)
            if (img != null) img.gameObject.SetActive(false);
        if (shaking && ShakeTarget != null)
        {
            ShakeTarget.DOKill();
            ShakeTarget.anchoredPosition = shakeBase;
        }
        shaking = false;
    }

    RectTransform ShakeTarget => shakeTarget != null ? shakeTarget : transform.parent as RectTransform;

    IEnumerator PlayRoutine(OfferJackpotFxStyle s, IList<RectTransform> cards)
    {
        float dur = duration;
        fxRoot.gameObject.SetActive(true);
        if (group == null)
        {
            group = fxRoot.GetComponent<CanvasGroup>();
            if (group == null)
                group = fxRoot.gameObject.AddComponent<CanvasGroup>();
        }
        group.alpha = 1f;
        group.blocksRaycasts = false;
        group.interactable = false;

        RectTransform tr = bigText.rectTransform;
        bigText.text = TranslateManager.GetText(JACKPOT_KEY);
        bigText.color = goldColor;
        bigText.alpha = 1f;
        tr.localRotation = Quaternion.identity;
        tr.localScale = Vector3.zero;
        Vector2 textBase = tr.anchoredPosition;

        SoundManager.Play(SFXType.RewardDouble);

        switch (s)
        {
            case OfferJackpotFxStyle.Pop:
                // 글씨가 탄성 있게 튀어나오며 흔들 + 별이 사방으로
                tr.DOScale(1.3f, 0.22f).SetEase(Ease.OutBack).SetUpdate(true)
                    .OnComplete(() => tr.DOScale(1f, 0.15f).SetUpdate(true));
                tr.DOPunchRotation(new Vector3(0, 0, 12f), 0.6f, 8, 0.5f).SetDelay(0.2f).SetUpdate(true);
                BurstStars(tr.anchoredPosition, 10, 260f, 0.8f);
                break;

            case OfferJackpotFxStyle.Sunburst:
                // 글씨 뒤 금빛 줄기가 돌며 펼쳐짐 + 둥근 빛
                ShowRays(1.1f, 100f, dur);
                ShowGlow(goldColor, 0.9f, 2.4f, dur, false);
                tr.DOScale(1f, 0.3f).SetEase(Ease.OutBack).SetUpdate(true);
                break;

            case OfferJackpotFxStyle.Confetti:
                // 카드에서 색종이 폭발 + 글씨가 위에서 떨어져 통통
                tr.localScale = Vector3.one;
                tr.anchoredPosition = textBase + Vector2.up * 260f;
                tr.DOAnchorPos(textBase, 0.5f).SetEase(Ease.OutBounce).SetUpdate(true);
                StartCoroutine(ConfettiRoutine(cards, 22, dur));
                break;

            case OfferJackpotFxStyle.FlashStamp:
                // 하얀 섬광 + 글씨가 크게 '쾅' 찍힘 + 충격파 + 카드 줄 흔들림
                Flash(0.7f, 0.35f);
                bigText.alpha = 0f;
                tr.localScale = Vector3.one * 3f;
                bigText.DOFade(1f, 0.12f).SetUpdate(true);
                tr.DOScale(1f, 0.16f).SetEase(Ease.InQuad).SetUpdate(true).OnComplete(() =>
                {
                    ShowGlow(Color.white, 0.8f, 4f, 0.45f, true);
                    Shake(18f, 0.4f);
                });
                break;

            case OfferJackpotFxStyle.GoldRain:
                // 위에서 금 조각 비 + 글씨 글자마다 물결·무지개
                tr.DOScale(1f, 0.25f).SetEase(Ease.OutBack).SetUpdate(true);
                StartCoroutine(GoldRainRoutine(30, dur));
                StartCoroutine(WaveTextRoutine(dur));
                break;
        }

        float t = 0f;
        while (t < dur)
        {
            t += Time.unscaledDeltaTime;
            yield return null;
        }
        group.DOFade(0f, 0.3f).SetUpdate(true);
        t = 0f;
        while (t < 0.3f)
        {
            t += Time.unscaledDeltaTime;
            yield return null;
        }
        tr.anchoredPosition = textBase;
        bigText.ForceMeshUpdate();
        playCo = null;
        KillAll();
        fxRoot.gameObject.SetActive(false);
    }

    // ---------- 부품 ----------
    void Flash(float alpha, float time)
    {
        if (flash == null)
            return;
        flash.gameObject.SetActive(true);
        flash.DOKill();
        Color c = flash.color;
        c.a = alpha;
        flash.color = c;
        flash.DOFade(0f, time).SetUpdate(true).OnComplete(() => flash.gameObject.SetActive(false));
    }

    void ShowGlow(Color color, float alpha, float scale, float time, bool fadeOut)
    {
        if (glow == null)
            return;
        RectTransform rt = glow.rectTransform;
        glow.gameObject.SetActive(true);
        rt.DOKill();
        glow.DOKill();
        color.a = alpha;
        glow.color = color;
        rt.localScale = Vector3.zero;
        rt.DOScale(scale, fadeOut ? time : 0.35f).SetEase(Ease.OutCubic).SetUpdate(true);
        if (fadeOut)
            glow.DOFade(0f, time).SetUpdate(true);
        else
            rt.DOScale(scale * 1.08f, 0.5f).SetDelay(0.35f).SetLoops(-1, LoopType.Yoyo).SetUpdate(true);
    }

    void ShowRays(float scale, float degPerSec, float time)
    {
        if (raysRoot == null || rayTemplate == null)
            return;
        rayTemplate.gameObject.SetActive(false);
        while (rays.Count < rayCount)
        {
            Image r = Instantiate(rayTemplate, raysRoot);
            r.name = $"Ray_{rays.Count}";
            rays.Add(r);
        }
        for (int i = 0; i < rays.Count; i++)
        {
            bool on = i < rayCount;
            rays[i].gameObject.SetActive(on);
            if (!on)
                continue;
            rays[i].rectTransform.localRotation = Quaternion.Euler(0, 0, 360f / rayCount * i);
            Color c = i % 2 == 0 ? goldColor : Color.white;
            c.a = 0.55f;
            rays[i].color = c;
        }
        raysRoot.gameObject.SetActive(true);
        raysRoot.DOKill();
        raysRoot.localScale = Vector3.zero;
        raysRoot.localRotation = Quaternion.identity;
        raysRoot.DOScale(scale, 0.35f).SetEase(Ease.OutBack).SetUpdate(true);
        raysRoot.DOLocalRotate(new Vector3(0, 0, -degPerSec * (time + 0.3f)), time + 0.3f, RotateMode.FastBeyond360)
            .SetEase(Ease.Linear).SetUpdate(true);
    }

    void Shake(float strength, float time)
    {
        RectTransform target = ShakeTarget;
        if (target == null)
            return;
        if (!shaking)
            shakeBase = target.anchoredPosition;
        shaking = true;
        target.DOKill();
        target.anchoredPosition = shakeBase;
        target.DOShakeAnchorPos(time, strength, 30, 90, false, true).SetUpdate(true)
            .OnComplete(() => { target.anchoredPosition = shakeBase; shaking = false; });
    }

    Image Take(List<Image> pool, Image template)
    {
        if (template == null)
            return null;
        template.gameObject.SetActive(false);
        foreach (Image img in pool)
            if (img != null && !img.gameObject.activeSelf)
                return img;
        Image n = Instantiate(template, template.transform.parent);
        n.name = template.name.Replace("_Template", "") + "_" + pool.Count;
        pool.Add(n);
        return n;
    }

    void BurstStars(Vector2 center, int count, float radius, float time)
    {
        for (int i = 0; i < count; i++)
        {
            Image st = Take(starPool, starTemplate);
            if (st == null)
                return;
            RectTransform rt = st.rectTransform;
            st.gameObject.SetActive(true);
            st.DOKill();
            rt.DOKill();
            st.color = i % 3 == 0 ? Color.white : goldColor;
            rt.anchoredPosition = center;
            rt.localScale = Vector3.one * Random.Range(0.5f, 1f);
            rt.localRotation = Quaternion.Euler(0, 0, Random.Range(0f, 360f));
            float ang = (360f / count * i + Random.Range(-10f, 10f)) * Mathf.Deg2Rad;
            Vector2 to = center + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * radius * Random.Range(0.7f, 1.2f);
            rt.DOAnchorPos(to, time).SetEase(Ease.OutCubic).SetUpdate(true);
            rt.DOLocalRotate(new Vector3(0, 0, 360f), time, RotateMode.LocalAxisAdd).SetUpdate(true);
            st.DOFade(0f, time * 0.5f).SetDelay(time * 0.5f).SetUpdate(true);
        }
    }

    Vector2 ToLocal(RectTransform card)
    {
        RectTransform parent = confettiTemplate != null ? (RectTransform)confettiTemplate.transform.parent : fxRoot;
        Vector3 local = parent.InverseTransformPoint(card.position);
        return local;
    }

    class Piece
    {
        public RectTransform rt;
        public Image img;
        public Vector2 vel;
        public float spin;
    }

    IEnumerator ConfettiRoutine(IList<RectTransform> cards, int perCard, float time)
    {
        var pieces = new List<Piece>();
        var origins = new List<Vector2>();
        if (cards != null)
            foreach (RectTransform c in cards)
                if (c != null)
                    origins.Add(ToLocal(c));
        if (origins.Count == 0)
            origins.Add(Vector2.zero);
        foreach (Vector2 o in origins)
            for (int i = 0; i < perCard; i++)
            {
                Image img = Take(confettiPool, confettiTemplate);
                if (img == null)
                    yield break;
                img.gameObject.SetActive(true);
                img.DOKill();
                img.color = confettiColors.Length > 0 ? confettiColors[Random.Range(0, confettiColors.Length)] : goldColor;
                RectTransform rt = img.rectTransform;
                rt.anchoredPosition = o;
                rt.localScale = new Vector3(Random.Range(0.6f, 1.1f), Random.Range(0.4f, 1f), 1f);
                rt.localRotation = Quaternion.Euler(0, 0, Random.Range(0f, 360f));
                float ang = Random.Range(55f, 125f) * Mathf.Deg2Rad;
                pieces.Add(new Piece
                {
                    rt = rt,
                    img = img,
                    vel = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * Random.Range(700f, 1300f),
                    spin = Random.Range(-720f, 720f),
                });
            }
        float t = 0f;
        const float GRAVITY = 1800f;
        while (t < time)
        {
            float dt = Time.unscaledDeltaTime;
            t += dt;
            foreach (Piece p in pieces)
            {
                p.vel.y -= GRAVITY * dt;
                p.vel.x *= 1f - 1.5f * dt;
                p.rt.anchoredPosition += p.vel * dt;
                p.rt.localRotation = Quaternion.Euler(0, 0, p.rt.localEulerAngles.z + p.spin * dt);
                Vector3 sc = p.rt.localScale; // 팔랑팔랑 (세로로 뒤집히는 느낌)
                sc.y = Mathf.Abs(Mathf.Sin((t + p.spin) * 8f)) * 0.9f + 0.1f;
                p.rt.localScale = sc;
            }
            yield return null;
        }
    }

    IEnumerator GoldRainRoutine(int count, float time)
    {
        RectTransform area = fxRoot;
        float w = Mathf.Max(600f, area.rect.width);
        float top = Mathf.Max(300f, area.rect.height * 0.5f) + 100f;
        var pieces = new List<Piece>();
        float spawnEnd = time * 0.6f;
        int spawned = 0;
        float t = 0f;
        while (t < time)
        {
            float dt = Time.unscaledDeltaTime;
            t += dt;
            int want = Mathf.Min(count, Mathf.CeilToInt(count * Mathf.Clamp01(t / spawnEnd)));
            while (spawned < want)
            {
                Image img = Take(starPool, starTemplate);
                if (img == null)
                    break;
                spawned++;
                img.gameObject.SetActive(true);
                img.DOKill();
                img.color = Random.value < 0.25f ? Color.white : goldColor;
                RectTransform rt = img.rectTransform;
                rt.anchoredPosition = new Vector2(Random.Range(-w * 0.5f, w * 0.5f), top);
                rt.localScale = Vector3.one * Random.Range(0.4f, 0.9f);
                pieces.Add(new Piece { rt = rt, img = img, vel = new Vector2(Random.Range(-60f, 60f), -Random.Range(600f, 1000f)), spin = Random.Range(-360f, 360f) });
            }
            foreach (Piece p in pieces)
            {
                p.rt.anchoredPosition += p.vel * dt;
                p.rt.localRotation = Quaternion.Euler(0, 0, p.rt.localEulerAngles.z + p.spin * dt);
            }
            yield return null;
        }
    }

    // 글자마다 위아래 물결 + 무지개색
    IEnumerator WaveTextRoutine(float time)
    {
        float t = 0f;
        while (t < time && bigText != null)
        {
            t += Time.unscaledDeltaTime;
            bigText.ForceMeshUpdate();
            TMP_TextInfo info = bigText.textInfo;
            for (int i = 0; i < info.characterCount; i++)
            {
                TMP_CharacterInfo ch = info.characterInfo[i];
                if (!ch.isVisible)
                    continue;
                int mi = ch.materialReferenceIndex, vi = ch.vertexIndex;
                Vector3[] v = info.meshInfo[mi].vertices;
                Color32[] col = info.meshInfo[mi].colors32;
                Vector3 off = Vector3.up * Mathf.Sin(t * 10f + i * 0.7f) * 18f;
                Color c = Color.HSVToRGB(Mathf.Repeat(t * 0.8f + i * 0.12f, 1f), 0.55f, 1f);
                for (int k = 0; k < 4; k++)
                {
                    v[vi + k] += off;
                    col[vi + k] = c;
                }
            }
            for (int m = 0; m < info.meshInfo.Length; m++)
            {
                info.meshInfo[m].mesh.vertices = info.meshInfo[m].vertices;
                info.meshInfo[m].mesh.colors32 = info.meshInfo[m].colors32;
                bigText.UpdateGeometry(info.meshInfo[m].mesh, m);
            }
            yield return null;
        }
    }
}

// 프리팹·씬에 번호로 저장 → 맨 뒤에만 추가
public enum OfferJackpotFxStyle
{
    Pop,        // 1. 글씨 팝 + 별 터짐
    Sunburst,   // 2. 회전하는 금빛 줄기 + 둥근 빛
    Confetti,   // 3. 카드에서 색종이 폭발 + 글씨 낙하
    FlashStamp, // 4. 섬광 + 글씨 쾅 + 충격파 + 흔들림
    GoldRain,   // 5. 금 조각 비 + 무지개 물결 글씨
}
