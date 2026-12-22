using TMPro;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-19 사용자) "내 각인"(HeroCoreSlotsPanel) 한 칸 = 한 wave의 각인: wave · 등급 · 아이콘 · 이름 · 설명
//   등급 = 받은 wave (10 일반 · 20 희귀 · 30 영웅 · 40 전설, HeroCoreManager.GradeOf) → 안 받은 칸도 그 등급 색으로 테두리
//   filledObj = 받았을 때만 켬 · emptyObj = 안 받았을 때만 켬 (emptyText "wave {0}에 획득") · currentObj = 지금 고르는 칸
public class HeroCoreSlotView : MonoBehaviour
{
    public TMP_Text waveText;   // "wave 10" (HeroCore_SlotWave)
    public Image gradeImage;    // 등급 색 (테두리·띠, 비워도 됨)
    public TMP_Text gradeText;  // 비워도 됨
    public Image icon;          // 비워도 됨
    public TMP_Text nameText;
    public TMP_Text descText;
    public GameObject filledObj; // 비워도 됨
    public GameObject emptyObj;  // 비워도 됨
    public TMP_Text emptyText;   // 비워도 됨
    public GameObject currentObj; // 비워도 됨
    public Button button;         // (2026-12-19 사용자) 누르면 상세 정보 (받은 칸만, 비워도 됨)

    public ItemData Data { get; private set; }

    public void Set(int wave, ItemData data, bool current)
    {
        ItemGrade grade = data != null ? data.grade : HeroCoreManager.GradeOf(wave);
        Color gc = ItemManager.GetGradeColor(grade);
        bool has = data != null;
        Data = data;
        if (button != null)
            button.interactable = has;
        if (waveText != null)
            waveText.text = string.Format(TranslateManager.GetText("HeroCore_SlotWave"), ItemManager.CoreLevelOf(wave)); // (2026-12-22 사용자) 받는 레벨 "Lv.5"
        if (gradeImage != null)
            gradeImage.color = new Color(gc.r, gc.g, gc.b, has ? 1f : 0.35f);
        if (gradeText != null)
        {
            gradeText.text = HeroCoreManager.StageOf(wave) > 0 ? HeroCoreManager.StageName(wave) : ItemManager.GetGradeName(grade); // (2026-12-20 사용자) 단계 이름
            gradeText.color = gc;
        }
        Toggle(filledObj, has);
        Toggle(emptyObj, !has);
        Toggle(currentObj, current && !has);
        if (emptyText != null)
            emptyText.text = string.Format(TranslateManager.GetText(current ? "HeroCore_SlotPicking" : "HeroCore_SlotEmpty"), ItemManager.CoreLevelOf(wave), HeroCoreManager.StageName(wave)); // "Lv.5에 연마"
        if (icon != null)
        {
            icon.sprite = has ? data.icon : null;
            icon.enabled = has && data.icon != null;
        }
        if (nameText != null)
            nameText.text = has ? data.Name : "";
        if (descText != null)
            descText.text = has ? data.Description : "";
    }

    static void Toggle(GameObject go, bool on)
    {
        if (go != null && go.activeSelf != on)
            go.SetActive(on);
    }
}
