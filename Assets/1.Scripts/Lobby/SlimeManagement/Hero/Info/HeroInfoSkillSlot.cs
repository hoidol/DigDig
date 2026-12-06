using TMPro;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-05) 용사 정보 창 스킬 칸 (모양 = 씬 SkillSlots/SkillSlot_1, 2·3은 복사본)
//   SkillThum = 스킬 그림 · NameText = 스킬 이름 · UnlockLvText = 해방 레벨 "Lv.N" (창의 레벨보다 높을 때만) + 그림 약간 어둡게
//   잠겨 있어도 누르면 스킬 정보 · Highlight = 정보를 보고 있는 칸
public class HeroInfoSkillSlot : MonoBehaviour
{
    public Button button;
    [UnityEngine.Serialization.FormerlySerializedAs("iconImage")]
    public Image thumImage;
    public TMP_Text nameText;
    [UnityEngine.Serialization.FormerlySerializedAs("lockText")]
    public TMP_Text levelText;
    public GameObject selectedObject;

    static readonly Color LOCKED_THUM = new Color(0.55f, 0.55f, 0.6f, 1f);

    HeroInfoCanvas owner;
    int idx;
    bool hooked;

    public void Bind(HeroInfoCanvas owner, int idx)
    {
        this.owner = owner;
        this.idx = idx;
        if (button == null)
            button = GetComponent<Button>();
        if (button != null && !hooked)
        {
            hooked = true;
            button.onClick.AddListener(() => this.owner?.OnClickedSkill(this.idx));
        }
    }

    public void Refresh(HeroSlimeAbility ability, int level)
    {
        int unlockLv = LevelUpChoiceRule.GetSkillUnlockLevel(idx);
        bool locked = level < unlockLv;
        if (thumImage != null)
        {
            thumImage.sprite = ability != null ? ability.GetSkillIcon(idx) : null;
            thumImage.enabled = thumImage.sprite != null;
            thumImage.color = locked ? LOCKED_THUM : Color.white;
        }
        if (nameText != null)
            nameText.text = ability != null ? ability.GetSkillName(idx) : "";
        if (levelText != null)
        {
            levelText.gameObject.SetActive(locked);
            levelText.text = $"Lv.{unlockLv}";
        }
    }

    public void SetSelected(bool on)
    {
        if (selectedObject != null)
            selectedObject.SetActive(on);
    }
}
