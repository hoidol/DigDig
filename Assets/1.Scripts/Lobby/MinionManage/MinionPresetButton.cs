using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lobby
{
    /// <summary>
    /// 슬라임 조합 프리셋 버튼. 누르면 그 프리셋 조합으로 장착(불러오기).
    /// 선택된 프리셋은 장착이 바뀔 때마다 자동 저장된다(UserMinionManager.EquiptUserMinion).
    /// MinionManageCanvas 하위에 두면 자동으로 잡힌다. presetIdx = 0~ (0 = 1번, 기본).
    /// (2026-11-28) 선택 표시 = 번호 글씨 색(선택 = 주황 selectedTextColor, 나머지 = normalTextColor). 씬 PresetButtons 사용자 UI
    ///   연결·presetIdx(형제 순서) = 메뉴 Tools/Lobby/Connect Minion Preset Buttons
    /// </summary>
    public class MinionPresetButton : ButtonUI
    {
        public int presetIdx;
        public Image bgImage;           // (이전 방식) 연결돼 있으면 배경 색도 바꿈
        public Text numberText;         // (이전 방식)
        public TMP_Text numberTmp;      // 번호 글씨 "1"
        public Color selectedTextColor = new Color(1f, 0.782f, 0.259f, 1f);
        public Color normalTextColor = Color.white;

        public void UpdateButton()
        {
            bool selected = UserDataManager.Instance.userMinionManager.SelectedPresetIdx == presetIdx;
            if (numberText != null)
                numberText.text = (presetIdx + 1).ToString();
            if (numberTmp != null)
            {
                numberTmp.text = (presetIdx + 1).ToString();
                numberTmp.color = selected ? selectedTextColor : normalTextColor;
            }
            if (bgImage != null)
                bgImage.color = selected ? ColorSetting.activeColor : Color.gray;
        }

        public override void OnClickedBtn()
        {
            UserDataManager.Instance.userMinionManager.LoadPreset(presetIdx);
            LobbyManager.Instance.GetLobbyCanvas(LobbyState.Minion).UpdateCanvas();
        }
    }
}
