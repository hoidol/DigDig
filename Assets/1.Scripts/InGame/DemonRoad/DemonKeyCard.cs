using TMPro;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-28 사용자) 룬 선택 창 맨 오른쪽 [마계로 가는 열쇠(1/2)·(2/2)] 카드 (wave 10·25 룬 보상, DemonRoad.KEY_WAVES)
// - (2026-12-28 사용자) 룬 대신 고르는 카드: 고르면 열쇠만 받고 창이 닫힘(룬 없음), 룬을 고르면 열쇠 없음
//   wave 10에 안 고르면 wave 25에도 안 나옴 (DemonRoad.GetKeyOfferFor)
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
    public GameObject obtainedMark; // (지금은 안 씀, 비워도 됨)
    public RectTransform cardRow;
    public float rowScaleWithKey = 0.8f;
    public Color keyColor = new Color(1f, 0.35f, 0.4f);

    int offeredKey; // 1 또는 2 (0 = 안 보임)

    public bool IsShown => offeredKey > 0;

    // 룬 보상 창이 열릴 때 (SelectRuneCanvas.OpenRuneReward). keyNumber 0 = 숨김
    public void Show(int keyNumber)
    {
        offeredKey = keyNumber;
        bool show = keyNumber > 0;
        gameObject.SetActive(show);
        if (cardRow != null)
            cardRow.localScale = Vector3.one * (show ? rowScaleWithKey : 1f);
        if (!show)
            return;
        if (nameText != null)
            nameText.text = string.Format(TranslateManager.GetText("DemonRoad_KeyName"), keyNumber, DemonRoad.KEY_COUNT);
        if (descText != null)
            descText.text = TranslateManager.GetText(keyNumber >= DemonRoad.KEY_COUNT ? "DemonRoad_KeyDescLast" : "DemonRoad_KeyDesc").Replace("\\n", "\n");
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
    }

    public void OnClickedButton()
    {
        if (!IsShown)
            return;
        SelectRuneCanvas canvas = GetComponentInParent<SelectRuneCanvas>();
        if (canvas != null)
            canvas.SelectDemonKey(this);
    }

    // 고르는 연출이 끝난 순간 (SelectRuneCanvas.SelectDemonKey)
    public void Obtain()
    {
        if (!IsShown)
            return;
        DemonRoad.AddKey();
        SoundManager.Play(SFXType.RewardGet);
        if (Slime.Instance != null)
            EffectManager.PlayPopText(Slime.Instance.transform.position + Vector3.up * 1.4f,
                string.Format(TranslateManager.GetText("DemonRoad_KeyObtained"), DemonRoad.Keys, DemonRoad.KEY_COUNT), keyColor);
    }
}
