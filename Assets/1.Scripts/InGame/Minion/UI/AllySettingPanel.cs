using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class AllySettingPanel : MonoBehaviour
{
    public GameObject obj;
    public SetFindTargetButton setFindTargetButton;
    public SetBuffRangeButton setBuffRangeButton;                 // 십자 버프 슬라임: 십자 / 대각
    public SetRotationDirectionButton setRotationDirectionButton; // 회전체·경로 순환 슬라임: 시계 / 반시계
    // public TMP_Text nameText;
    // public Image thumImage;
    [UnityEngine.Serialization.FormerlySerializedAs("characterShortcutInfoPanel")] public HeroShortcutInfoPanel heroShortcutInfoPanel; // (2026-12-05) 이전 SlimeShortcutInfoPanel
    public MinionShortcutInfoPanel minionShortcutInfoPanel;
    public AttackTypePanel attackTypePanel;
    // (2026-12-21 사용자) 공격 타입 왼쪽 미니언 주요 특징 칸 (Tools/UI/AllySettingPanel/Add Trait Badge To Open Scene). 슬라임·특징 없음이면 숨김
    public GameObject traitBadge;
    public TMP_Text traitText;
    // (2026-12-29 사용자) 미니언 장비 줄 (Tools/UI/AllySettingPanel/Add Minion Gear Row To Open Scene). 장비가 없거나 슬라임이면 숨김
    public MinionGearInfoPanel gearInfoPanel;
    public SellMinionButton sellMinionButton; // 비우면 하위에서 찾음. 미니언만 판매(슬라임은 숨김)
    public SlimeClassInfoPanel slimeClassInfoPanel; // (2026-11-21) 슬라임 선택 시 종족·직업 칸 + 설명. 비우면 하위에서 찾음

    IAllyUnit targetMinion;
    void Awake()
    {
        if (sellMinionButton == null)
            sellMinionButton = GetComponentInChildren<SellMinionButton>(true);
        if (slimeClassInfoPanel == null)
            slimeClassInfoPanel = GetComponentInChildren<SlimeClassInfoPanel>(true);
    }
    void Start()
    {
      obj.SetActive(false);  
    }
    public void SetMinion(IAllyUnit allyUnit)
    {
        targetMinion = allyUnit;
        if (allyUnit == null)
        {
            obj.SetActive(false);
            return;
        }

        heroShortcutInfoPanel.gameObject.SetActive(false);
        minionShortcutInfoPanel.gameObject.SetActive(false);
        if (allyUnit.AllyType == AllyType.Character)
        {
            SlimeData characterData = SlimeManager.Instance.GetSlimeData(Slime.Instance.slimeName );
            // thumImage.sprite = characterData.thum;
            // nameText.text = characterData.Title;
            
            attackTypePanel.SetAttackType(GetAttackType(Slime.Instance.weapon.attackType, Slime.Instance.shotModifier));
            heroShortcutInfoPanel.SetCharacter(Slime.Instance);
            if (slimeClassInfoPanel != null)
                slimeClassInfoPanel.ShowSlime(Slime.Instance);
            SetTrait(null);
            if (gearInfoPanel != null)
                gearInfoPanel.SetMinion(null);
        }
        else
        {
            Minion minion = allyUnit.Transform.GetComponent<Minion>();
            // thumImage.sprite = minion.minionData.thum;
            // nameText.text = minion.minionData.Title;
            attackTypePanel.SetAttackType(GetAttackType(minion.AttackType, minion.shotModifier)); // (2026-12-29) 속성석 장비로 바뀐 타입 포함
            minionShortcutInfoPanel.SetMinion(minion);
            if (slimeClassInfoPanel != null)
                slimeClassInfoPanel.ShowMinion(minion);
            SetTrait(minion.minionData);
            if (gearInfoPanel != null)
                gearInfoPanel.SetMinion(minion);
        }
        obj.SetActive(true);
        // 유닛이 쓸 수 있는 설정 버튼만 노출 (각 버튼이 IsAvailable로 판단)
        setFindTargetButton.SetMinion(targetMinion);
        if (setBuffRangeButton != null)
            setBuffRangeButton.SetMinion(targetMinion);
        if (setRotationDirectionButton != null)
            setRotationDirectionButton.SetMinion(targetMinion);
        if (sellMinionButton != null)
            sellMinionButton.SetMinion(targetMinion);
    }

    void SetTrait(MinionData data)
    {
        if (traitBadge == null || traitText == null)
            return;
        string trait = data != null ? data.Trait : "";
        traitBadge.SetActive(!string.IsNullOrEmpty(trait));
        traitText.text = trait;
    }

    // 공격 타입 변경 타일 위에 있으면 바뀐 타입을 표시
    AttackType GetAttackType(AttackType baseType, ShotModifier shotModifier)
    {
        return shotModifier.tileRune is AttackTypeTileRune attackTypeTileRune ? attackTypeTileRune.AttackType : baseType;
    }
}
