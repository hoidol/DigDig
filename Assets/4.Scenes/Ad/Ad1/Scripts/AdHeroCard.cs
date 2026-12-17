// (2026-12-17) 광고 전용: 씬에 붙는 스크립트는 Editor 폴더에 둘 수 없어서(Unity가 막음) 파일 전체를 UNITY_EDITOR로 감쌈 → 빌드(플레이어)에는 코드가 없음
#if UNITY_EDITOR
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// (2026-12-17 사용자) 광고 녹화용 용사 카드 (용사 그림·이름·공격 형태만). 누르면 AdHeroSelectPanel에 알림
//   실제 게임 HeroSelectCard는 레벨업 창(LevelUpCanvas)을 닫는 흐름이라 광고 씬에선 따로 씀. 광고 전용 = UNITY_EDITOR
public class AdHeroCard : MonoBehaviour, IPointerClickHandler
{
    public Image thumImage;
    public TMP_Text nameText;
    public TMP_Text descText;      // 비워도 됨 (공격 형태 "물리 · 근거리 범위 공격")
    public Image borderImage;      // 비워도 됨 (용사 색)
    public GameObject selectedMark; // 비워도 됨 (고르면 켜짐)

    public AbilityData Data { get; private set; }
    public System.Action<AdHeroCard> onClicked;

    public RectTransform Rect => (RectTransform)transform;

    public void Set(AbilityData data)
    {
        Data = data;
        HeroSlimeAbility hero = data != null ? data.prefab as HeroSlimeAbility : null;
        if (thumImage != null)
        {
            thumImage.sprite = data != null ? data.thum : null;
            thumImage.enabled = thumImage.sprite != null;
            thumImage.preserveAspect = true;
        }
        if (nameText != null)
            nameText.text = data != null ? data.title : "";
        if (descText != null)
            descText.text = hero != null ? hero.GetAttackFormLine() : "";
        if (borderImage != null && hero != null)
        {
            Color c = hero.tileColor;
            c.a = 1f;
            borderImage.color = c;
        }
        if (selectedMark != null)
            selectedMark.SetActive(false);
    }

    public void PlayAppear(int order)
    {
        RectTransform rt = Rect;
        rt.DOKill();
        rt.localScale = Vector3.zero;
        rt.DOScale(1.08f, 0.2f + order * 0.12f).SetUpdate(true).OnComplete(() => rt.DOScale(1f, 0.2f).SetUpdate(true));
    }

    public void PlaySelected()
    {
        if (selectedMark != null)
            selectedMark.SetActive(true);
        RectTransform rt = Rect;
        rt.DOKill();
        rt.localScale = Vector3.one;
        rt.DOPunchScale(Vector3.one * 0.15f, 0.35f, 6).SetUpdate(true);
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.dragging || transform.localScale.x < 0.5f)
            return;
        onClicked?.Invoke(this);
    }
}
#endif
