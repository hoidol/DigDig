using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-28 사용자) 룬 선택 창 맨 오른쪽 [마계로 가는 열쇠(1/2)·(2/2)] 카드 (wave 10·30 룬 보상, DemonRoad.KEY_WAVES)
// - 룬 카드(SelectRunePanel)와 별개: 눌러서 열쇠를 받아도 창은 안 닫힘 → 룬은 따로 골라야 함
// - 안 누르고 룬을 골라도 창이 닫힐 때 열쇠는 받음 (놓치지 않게)
// - 씬 오브젝트 = 메뉴 Tools/DemonRoad/Add Demon Road To InGame Scene (룬 카드 하나를 복사해 만듦), 글씨·그림은 에디터에서 수정
// - 카드가 4장이 되면 카드 줄(cardRow)을 rowScaleWithKey로 줄여 화면에 맞춤 (작은 효과라 코드로)
public class DemonKeyCard : MonoBehaviour
{
    public Button button;
    public TMP_Text nameText;
    public TMP_Text descText;
    public TMP_Text gradeText;
    public Image iconImage;
    public Image gradeImage;
    public GameObject obtainedMark; // 받은 뒤 보이는 표시 (비워도 됨)
    public RectTransform cardRow;
    public float rowScaleWithKey = 0.8f;
    public Color keyColor = new Color(1f, 0.35f, 0.4f);

    int offeredKey; // 1 또는 2 (0 = 안 보임)
    bool obtained;

    public bool IsShown => offeredKey > 0;

    // 룬 보상 창이 열릴 때 (SelectRuneCanvas.OpenRuneReward). keyNumber 0 = 숨김
    public void Show(int keyNumber)
    {
        offeredKey = keyNumber;
        obtained = false;
        bool show = keyNumber > 0;
        gameObject.SetActive(show);
        if (cardRow != null)
            cardRow.localScale = Vector3.one * (show ? rowScaleWithKey : 1f);
        if (!show)
            return;
        if (nameText != null)
            nameText.text = string.Format(TranslateManager.GetText("DemonRoad_KeyName"), keyNumber, DemonRoad.KEY_COUNT);
        if (descText != null)
            descText.text = TranslateManager.GetText(keyNumber >= DemonRoad.KEY_COUNT ? "DemonRoad_KeyDescLast" : "DemonRoad_KeyDesc");
        if (gradeText != null)
        {
            gradeText.text = TranslateManager.GetText("DemonRoad_KeyGrade");
            gradeText.color = keyColor;
        }
        if (gradeImage != null)
            gradeImage.color = keyColor;
        if (button != null)
            button.interactable = true;
        if (obtainedMark != null)
            obtainedMark.SetActive(false);
        SetDim(false);
    }

    public void OnClickedButton()
    {
        if (!IsShown || obtained)
            return;
        Obtain(true);
    }

    // 창이 닫힐 때 (룬을 골라 끝남): 안 눌렀어도 받음
    public void OnRewardClosed()
    {
        if (IsShown && !obtained)
            Obtain(false);
        offeredKey = 0;
        if (cardRow != null)
            cardRow.localScale = Vector3.one;
        gameObject.SetActive(false);
    }

    void Obtain(bool clicked)
    {
        obtained = true;
        DemonRoad.AddKey();
        SoundManager.Play(SFXType.RewardGet);
        if (Slime.Instance != null)
            EffectManager.PlayPopText(Slime.Instance.transform.position + Vector3.up * 1.4f,
                string.Format(TranslateManager.GetText("DemonRoad_KeyObtained"), DemonRoad.Keys, DemonRoad.KEY_COUNT), keyColor);
        if (!clicked)
            return;
        if (button != null)
            button.interactable = false;
        if (obtainedMark != null)
            obtainedMark.SetActive(true);
        if (gradeText != null)
            gradeText.text = TranslateManager.GetText("DemonRoad_KeyObtainedShort");
        transform.DOKill();
        transform.localScale = Vector3.one;
        transform.DOPunchScale(Vector3.one * 0.12f, 0.35f, 8, 0.8f).SetUpdate(true).SetLink(gameObject);
        SetDim(true);
    }

    void SetDim(bool dim)
    {
        if (iconImage != null)
        {
            Color c = iconImage.color;
            c.a = dim ? 0.55f : 1f;
            iconImage.color = c;
        }
    }
}
