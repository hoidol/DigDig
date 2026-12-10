using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lobby
{
    public class MinionInfoCanvas : CanvasUI<MinionInfoCanvas>
    {
        public MinionPanel minionPanel;
        // (2026-12-05 사용자) [사용하기] 버튼 (씬 Buttons/UseButton, 이전 EquiptButton): 보유 + 미사용일 때만 → 누르면 장착 창
        [UnityEngine.Serialization.FormerlySerializedAs("equiptButton")]
        public GameObject useButton;
        // (2026-11-28) [사용중] 표시 (씬 Bg/Buttons/Using, 버튼 아님): 보유 + 장착 중일 때만. 강화 버튼(levelUpButton)은 씬에서 삭제됨
        //   연결 = 메뉴 Tools/Lobby/Connect Minion Info Using
        public GameObject usingObject;
        public MinionMergeInfoPanel minionMergeInfoPanel;

        // (2026-12-10 사용자) 설명과 [사용하기] 사이 진화 형태 칸 (씬 Bg/EvolutionSlot, 용사 정보 창 SkillSlot_1 복사본)
        //   진화시킨 적 있음(UserMinion.evolveCount > 0) = 진화 그림·이름, 누르면 말풍선(진화 이름·설명), 다시 누르면 닫힘
        //   한 번도 진화 안 함 = 검은 그림 + "???", 눌러도 말풍선 안 열림 / 진화가 없는 종 = 칸 숨김
        //   연결 = 메뉴 Tools/Lobby/Add Minion Info Evolution Slot
        [Header("진화 형태")]
        public GameObject evolutionSlot;
        public Image evolutionThumImage;
        public TMP_Text evolutionNameText;
        public GameObject evolutionSelected;
        public GameObject evolutionTooltip;
        public TMP_Text evolutionTooltipTitle;
        public TMP_Text evolutionTooltipDesc;

        MinionData minionData;
        UserMinion userMinion;
        MinionEvolutionData evolution;
        bool evolutionSeen;

        public void OpenCanvas(MinionData minionData, Action closeCallback = null)
        {
            this.minionData = minionData;
            this.userMinion = UserDataManager.Instance.userMinionManager.GetUserMinion(minionData.key);
            minionMergeInfoPanel.SetMinionData(userMinion, minionData);
            base.OpenCanvas(closeCallback);
            minionPanel.SetData(minionData);
            HideEvolutionTooltip();
            SetEvolution();
            OpenCanvas();
        }

        void SetEvolution()
        {
            var evolutions = minionData.GetEvolutions();
            evolution = evolutions != null && evolutions.Count > 0 ? evolutions[0] : null;
            evolutionSeen = evolution != null && userMinion.evolveCount > 0;
            if (evolutionSlot == null)
            {
                Debug.LogWarning("[MinionInfoCanvas] evolutionSlot 연결 안 됨 (메뉴 Tools/Lobby/Add Minion Info Evolution Slot)");
                return;
            }
            evolutionSlot.SetActive(evolution != null);
            if (evolution == null)
                return;
            if (evolutionThumImage != null)
            {
                evolutionThumImage.SetThum(minionData.GetEvolvedSprite(evolution.key) ?? minionData.thum);
                evolutionThumImage.enabled = evolutionThumImage.sprite != null;
                evolutionThumImage.color = evolutionSeen ? Color.white : Color.black;
            }
            if (evolutionNameText != null)
                evolutionNameText.text = evolutionSeen ? evolution.Title : "???";
        }

        public void OnClickedEvolution()
        {
            if (evolution == null || !evolutionSeen)
                return;
            if (evolutionTooltip != null && evolutionTooltip.activeSelf)
            {
                HideEvolutionTooltip();
                return;
            }
            SoundManager.Play(SFXType.TabChange);
            if (evolutionSelected != null)
                evolutionSelected.SetActive(true);
            if (evolutionTooltip == null)
                return;
            evolutionTooltip.SetActive(true);
            if (evolutionTooltipTitle != null)
                evolutionTooltipTitle.text = $"<b>{evolution.Title}</b>";
            if (evolutionTooltipDesc != null)
                evolutionTooltipDesc.text = evolution.Desc;
        }

        public void HideEvolutionTooltip()
        {
            if (evolutionTooltip != null)
                evolutionTooltip.SetActive(false);
            if (evolutionSelected != null)
                evolutionSelected.SetActive(false);
        }

        public override void CloseCanvas()
        {
            HideEvolutionTooltip();
            base.CloseCanvas();
        }

        public void OpenCanvas()
        {
            UpdateCanvas();
        }

        public void UpdateCanvas()
        {
            // 보유 + 미사용 = [사용하기] / 보유 + 사용 중 = [사용중] / 미보유 = 둘 다 숨김
            if (useButton != null)
                useButton.SetActive(userMinion.own && !userMinion.Equiping);
            if (usingObject != null)
                usingObject.SetActive(userMinion.own && userMinion.Equiping);

            minionMergeInfoPanel.UpdatePanel();
        }

        public void OnClickedLeft()
        {

        }

        public void OnClickedRight()
        {

        }

        public void OnClickedEquipt()
        {
            MinionEquipCanvas.Instance.OpenCanvas(userMinion, () =>
            {
                LobbyManager.Instance.GetLobbyCanvas(LobbyState.Minion).UpdateCanvas();
                if (!gameObject.activeSelf)
                    return;
                if (MinionEquipCanvas.Instance.Equipped)
                    CloseCanvas(); // (2026-12-05 사용자) 장착했으면 정보 창도 같이 닫음 (X로 닫으면 정보 창 유지)
                else
                    UpdateCanvas();
            });
        }
    }
}
