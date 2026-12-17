// (2026-12-17) 광고 전용: 씬에 붙는 스크립트는 Editor 폴더에 둘 수 없어서(Unity가 막음) 파일 전체를 UNITY_EDITOR로 감쌈 → 빌드(플레이어)에는 코드가 없음
#if UNITY_EDITOR
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-17 사용자) 광고 녹화용 새 스킬 화면: 스킬 아이콘·단계·이름·설명 + [확인] → onConfirmed
//   광고 전용 = UNITY_EDITOR. 씬: Ad1 AdCanvas/SkillPanel
public class AdSkillPanel : MonoBehaviour
{
    public RectTransform window;   // 튀어나올 창 (비우면 자기 자신)
    public Image iconImage;
    public TMP_Text stageText;     // "2단계 스킬" (비워도 됨)
    public TMP_Text nameText;
    public TMP_Text descText;      // 비워도 됨
    public Button confirmButton;
    public RectTransform iconGlow; // 비워도 됨 (빙글빙글 도는 빛)

    System.Action onConfirmed;

    public RectTransform ConfirmRect => confirmButton != null ? (RectTransform)confirmButton.transform : null;

    void Awake()
    {
        if (onConfirmed == null)
            gameObject.SetActive(false);
        if (confirmButton != null)
            confirmButton.onClick.AddListener(Confirm);
    }

    public void Open(HeroSlimeAbility hero, int skillIdx, System.Action confirmed)
    {
        onConfirmed = confirmed;
        gameObject.SetActive(true);
        if (iconImage != null)
        {
            iconImage.sprite = hero.GetSkillIcon(skillIdx);
            iconImage.enabled = iconImage.sprite != null;
            iconImage.preserveAspect = true;
        }
        if (stageText != null)
            stageText.text = HeroSlimeAbility.GetSkillStageName(skillIdx);
        if (nameText != null)
            nameText.text = hero.GetSkillName(skillIdx);
        if (descText != null)
            descText.text = hero.GetSkillDesc(skillIdx);
        RectTransform w = window != null ? window : (RectTransform)transform;
        w.DOKill();
        w.localScale = Vector3.one * 0.7f;
        w.DOScale(1f, 0.3f).SetEase(Ease.OutBack).SetUpdate(true);
        if (iconImage != null)
        {
            RectTransform ic = iconImage.rectTransform;
            ic.DOKill();
            ic.localScale = Vector3.zero;
            ic.DOScale(1f, 0.4f).SetDelay(0.15f).SetEase(Ease.OutBack).SetUpdate(true);
        }
        if (iconGlow != null)
        {
            iconGlow.DOKill();
            iconGlow.localRotation = Quaternion.identity;
            iconGlow.DORotate(new Vector3(0, 0, -360f), 4f, RotateMode.FastBeyond360).SetEase(Ease.Linear).SetLoops(-1).SetUpdate(true);
        }
        SoundManager.Play(SFXType.RewardGet);
    }

    public void Confirm()
    {
        if (onConfirmed == null)
            return;
        System.Action cb = onConfirmed;
        onConfirmed = null;
        SoundManager.Play(SFXType.Click);
        if (iconGlow != null)
            iconGlow.DOKill();
        gameObject.SetActive(false);
        cb.Invoke();
    }
}
#endif
