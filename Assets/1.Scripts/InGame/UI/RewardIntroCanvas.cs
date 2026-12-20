using System;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-20 사용자) wave가 끝나자마자 룬·코어 선택 창이 "갑자기" 뜨던 것 → 짧은 연출 뒤 자동으로 열림 (실제 시간, 약 1.5초)
//   룬 = 화면 위에서 보상 상자가 떨어짐 → 덜컹덜컹 → 열리며 터짐(RewardChestOpen) → 룬 선택 창 (상자를 열어 룬을 고르는 느낌)
//   코어 = 슬라임 자리에서 빛나는 코어가 떠올라 가운데로 → 마법진(RewardCoreAwaken)·두근두근 → 터짐 → 코어 선택 창 (슬라임 안에서 깨어나는 느낌)
//   연출 동안 화면 전체를 막음 (Start·카드 X). 씬 오브젝트 = 메뉴 Tools/InGame/Add Reward Intro To Scene (없으면 연출 없이 바로 창)
//   부르는 곳 = RuneRewardSystem.TryOpen · ItemSupplySystem.OpenWithIntro (2026-12-20 사용자: 코어 창이 열릴 때마다, 다시 열기 버튼 포함)
//   (2026-12-20 사용자) Core 그림 = 지금 용사 그림 (용사가 없으면 슬라임 그림) = 슬라임 몸 SpriteRenderer 그림
public class RewardIntroCanvas : MonoSingleton<RewardIntroCanvas>
{
    public enum Kind { Rune, Core }

    [Tooltip("wave가 끝나고 연출이 시작되기까지 쉼 (초). 멀티는 0")]
    public float preDelay = 0.5f;
    public Image dim;              // 화면 전체 (레이캐스트로 막음)
    [Range(0f, 1f)] public float dimAlpha = 0.75f;
    public RectTransform fxAnchor; // 가운데 이펙트 자리
    public Image rays;             // 뒤에서 도는 빛줄기 (비워도 됨)
    public Image chestImage;       // 룬 보상 상자
    public Image coreImage;        // 코어 자리 = 지금 용사(없으면 슬라임) 그림 (useHeroImage)
    [Tooltip("(2026-12-20 사용자) 켜면 Core 그림을 지금 용사 그림으로 (용사가 없으면 슬라임). 끄면 씬에 넣은 그림 그대로")]
    public bool useHeroImage = true;
    public Image coreGlow;         // 코어 뒤 빛 (비워도 됨)
    public TMP_Text labelText;     // "룬 보상!" / "코어 개방 Wave 10"
    [Tooltip("창이 열린 뒤 이펙트가 끝날 때까지 이 창을 (투명하게) 남겨 두는 시간")]
    public float lingerAfterReveal = 1.1f;
    [Tooltip("(2026-12-20 사용자) 룬 상자가 열릴 때 이펙트 크기 (룬 창이 너무 화려해서 작게)")]
    public float chestFxScale = 0.6f;

    public static bool SkipForTest; // 플레이 테스트 = 연출 없이 바로 창

    Kind kind;
    bool playing;
    Sequence seq;

    // 매 프레임 불려도 씬을 찾지 않게 static으로 (Play·Reveal·OnDisable에서 바꿈)
    static bool anyPlaying;
    static Kind playingKind;
    public static bool IsPlaying => anyPlaying;
    public static bool IsPlayingKind(Kind k) => anyPlaying && playingKind == k;

    void Awake()
    {
        if (!playing)
            gameObject.SetActive(false);
    }

    // 연출 시작. 씬에 없거나 테스트면 false → 부른 쪽이 바로 창을 엶
    public static bool TryPlay(Kind kind, string label, Action onReveal)
    {
        RewardIntroCanvas c = Instance;
        if (c == null || SkipForTest || c.playing)
            return false;
        c.Play(kind, label, onReveal);
        return true;
    }

    void Play(Kind k, string label, Action onReveal)
    {
        kind = k;
        playing = true;
        anyPlaying = true;
        playingKind = k;
        gameObject.SetActive(true);
        seq?.Kill();
        ResetVisuals();
        if (labelText != null)
            labelText.text = label;

        float wait = MultiGame.IsRuleActive ? 0f : preDelay;
        seq = DOTween.Sequence().SetUpdate(true).SetLink(gameObject);
        seq.AppendInterval(wait);
        if (dim != null)
            seq.Append(dim.DOFade(dimAlpha, 0.25f));
        if (rays != null)
        {
            seq.Join(rays.DOFade(0.55f, 0.3f));
            seq.Join(rays.rectTransform.DOScale(1f, 0.4f).SetEase(Ease.OutBack));
        }
        if (k == Kind.Rune)
            AppendRune(seq);
        else
            AppendCore(seq);
        seq.AppendCallback(() => Reveal(onReveal));
    }

    void ResetVisuals()
    {
        if (dim != null)
            dim.color = new Color(0f, 0f, 0f, 0f);
        if (rays != null)
        {
            rays.color = new Color(rays.color.r, rays.color.g, rays.color.b, 0f);
            rays.rectTransform.localScale = Vector3.one * 0.3f;
            rays.rectTransform.localRotation = Quaternion.identity;
            rays.rectTransform.DOKill();
            rays.rectTransform.DOLocalRotate(new Vector3(0, 0, -360f), 6f, RotateMode.FastBeyond360)
                .SetLoops(-1).SetEase(Ease.Linear).SetUpdate(true).SetLink(rays.gameObject);
        }
        if (labelText != null)
        {
            labelText.alpha = 0f;
            labelText.rectTransform.localScale = Vector3.one * 0.6f;
        }
        SetShown(chestImage, kind == Kind.Rune);
        SetShown(coreImage, kind == Kind.Core);
        SetShown(coreGlow, kind == Kind.Core);
    }

    static void SetShown(Graphic g, bool on)
    {
        if (g == null)
            return;
        g.gameObject.SetActive(on);
        g.rectTransform.DOKill();
        g.rectTransform.localRotation = Quaternion.identity;
        g.rectTransform.localScale = Vector3.one;
        Color c = g.color;
        c.a = 1f;
        g.color = c;
    }

    // 상자: 위에서 떨어져 쿵(찌그러짐) → 덜컹 ×2 → 크게 부풀며 열림
    void AppendRune(Sequence s)
    {
        if (chestImage == null)
            return;
        RectTransform rt = chestImage.rectTransform;
        Vector2 home = Vector2.zero;
        rt.anchoredPosition = home + new Vector2(0f, 1100f);
        s.Append(rt.DOAnchorPos(home, 0.42f).SetEase(Ease.InQuad));
        s.Append(rt.DOScale(new Vector3(1.25f, 0.75f, 1f), 0.07f));
        s.Append(rt.DOScale(Vector3.one, 0.2f).SetEase(Ease.OutBack));
        AppendLabelIn(s);
        for (int i = 0; i < 2; i++)
        {
            s.Append(rt.DOPunchRotation(new Vector3(0, 0, 14f), 0.28f, 10, 0.5f));
            s.Join(rt.DOPunchScale(Vector3.one * 0.08f, 0.28f, 6, 0.5f));
            s.AppendInterval(0.06f);
        }
        s.AppendCallback(() =>
        {
            SoundManager.Play(SFXType.ChestOpen);
            UIEffectSystem.Play(UIEffectType.RewardChestOpen, fxAnchor != null ? fxAnchor : rt, Vector2.zero, chestFxScale);
        });
        s.Append(rt.DOScale(1.35f, 0.16f).SetEase(Ease.OutQuad));
        s.Join(chestImage.DOFade(0f, 0.16f));
    }

    // 코어: 슬라임 자리에서 작게 떠올라 가운데로 → 마법진 + 두근두근 → 터짐
    void AppendCore(Sequence s)
    {
        if (coreImage == null)
            return;
        if (useHeroImage)
        {
            if (defaultCoreSprite == null)
                defaultCoreSprite = coreImage.sprite;
            Sprite body = CurrentBodySprite();
            coreImage.sprite = body != null ? body : defaultCoreSprite;
            coreImage.preserveAspect = true;
        }
        RectTransform rt = coreImage.rectTransform;
        Vector2 from = SlimeLocalPos(rt.parent as RectTransform);
        rt.anchoredPosition = from;
        rt.localScale = Vector3.one * 0.25f;
        RectTransform glow = coreGlow != null ? coreGlow.rectTransform : null;
        if (glow != null)
        {
            glow.anchoredPosition = from;
            glow.localScale = Vector3.one * 0.25f;
            coreGlow.color = new Color(coreGlow.color.r, coreGlow.color.g, coreGlow.color.b, 0.8f);
        }
        s.AppendCallback(() => SoundManager.Play(SFXType.SlimeUpgrade));
        s.Append(rt.DOAnchorPos(Vector2.zero, 0.55f).SetEase(Ease.OutCubic));
        s.Join(rt.DOScale(1f, 0.55f).SetEase(Ease.OutBack));
        if (glow != null)
        {
            s.Join(glow.DOAnchorPos(Vector2.zero, 0.55f).SetEase(Ease.OutCubic));
            s.Join(glow.DOScale(1f, 0.55f).SetEase(Ease.OutBack));
        }
        s.AppendCallback(() => UIEffectSystem.Play(UIEffectType.RewardCoreAwaken, fxAnchor != null ? fxAnchor : rt));
        AppendLabelIn(s);
        for (int i = 0; i < 2; i++)
        {
            s.Append(rt.DOScale(1.15f, 0.12f).SetEase(Ease.OutQuad));
            if (glow != null)
                s.Join(glow.DOScale(1.35f, 0.12f).SetEase(Ease.OutQuad));
            s.Append(rt.DOScale(1f, 0.18f).SetEase(Ease.InQuad));
            if (glow != null)
                s.Join(glow.DOScale(1f, 0.18f).SetEase(Ease.InQuad));
        }
        s.AppendCallback(() => SoundManager.Play(SFXType.Evolve));
        s.Append(rt.DOScale(1.6f, 0.16f).SetEase(Ease.OutQuad));
        s.Join(coreImage.DOFade(0f, 0.16f));
        if (glow != null)
        {
            s.Join(glow.DOScale(2.4f, 0.2f).SetEase(Ease.OutQuad));
            s.Join(coreGlow.DOFade(0f, 0.2f));
        }
    }

    Sprite defaultCoreSprite;

    // 지금 슬라임 몸 그림 = 용사를 골랐으면 용사 그림(HeroSlimeAbility가 몸 그림을 바꿈), 아니면 슬라임 그림
    static Sprite CurrentBodySprite()
    {
        Slime slime = Slime.Instance;
        if (slime == null)
            return null;
        Transform root = slime.bodyRootTr != null ? slime.bodyRootTr : slime.transform;
        foreach (SpriteRenderer r in root.GetComponentsInChildren<SpriteRenderer>(true))
            if (r.sprite != null)
                return r.sprite;
        return null;
    }

    void AppendLabelIn(Sequence s)
    {
        if (labelText == null)
            return;
        s.Join(labelText.DOFade(1f, 0.2f));
        s.Join(labelText.rectTransform.DOScale(1f, 0.3f).SetEase(Ease.OutBack));
    }

    // 슬라임 화면 위치 → 이 캔버스 안 위치 (Overlay)
    static Vector2 SlimeLocalPos(RectTransform parent)
    {
        Camera cam = Camera.main;
        if (parent == null || cam == null || Slime.Instance == null)
            return new Vector2(0f, -500f);
        Vector2 screen = RectTransformUtility.WorldToScreenPoint(cam, Slime.Instance.transform.position);
        return RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, screen, null, out Vector2 local) ? local : new Vector2(0f, -500f);
    }

    // 창을 열고, 연출은 0.2초 동안 걷힘 (창 카드가 터진 자리에서 나오는 것처럼)
    void Reveal(Action onReveal)
    {
        playing = false;
        anyPlaying = false;
        try
        {
            onReveal?.Invoke();
        }
        catch (Exception e)
        {
            Debug.LogException(e);
        }
        Sequence fade = DOTween.Sequence().SetUpdate(true).SetLink(gameObject);
        if (dim != null)
        {
            dim.raycastTarget = false;
            fade.Join(dim.DOFade(0f, 0.2f));
        }
        if (rays != null)
            fade.Join(rays.DOFade(0f, 0.2f));
        if (labelText != null)
            fade.Join(labelText.DOFade(0f, 0.15f));
        fade.AppendInterval(lingerAfterReveal); // 터지는 이펙트가 끝날 때까지 (투명·안 막음, 창 카드 위에 그려짐)
        fade.OnComplete(() =>
        {
            if (playing)
                return; // 그 사이 다음 연출이 시작됨
            if (dim != null)
                dim.raycastTarget = true;
            gameObject.SetActive(false);
        });
        seq = fade;
    }

    void OnDisable()
    {
        // 씬 전환 등으로 연출 중에 꺼지면 막힌 상태로 남지 않게
        playing = false;
        anyPlaying = false;
        if (dim != null)
            dim.raycastTarget = true;
    }
}
