using System;
using UnityEngine;

namespace Lobby
{
    public class MinionInfoCanvas : CanvasUI<MinionInfoCanvas>
    {
        public MinionPanel minionPanel;
        public GameObject equiptButton;  // [장착하기] 보유 + 미장착일 때만
        // (2026-11-28) [사용중] 표시 (씬 Bg/Buttons/Using, 버튼 아님): 보유 + 장착 중일 때만. 강화 버튼(levelUpButton)은 씬에서 삭제됨
        //   연결 = 메뉴 Tools/Lobby/Connect Minion Info Using
        public GameObject usingObject;
        public MinionMergeInfoPanel minionMergeInfoPanel;

        MinionData minionData;
        UserMinion userMinion;
        public void OpenCanvas(MinionData minionData, Action closeCallback = null)
        {
            this.minionData = minionData;
            this.userMinion = UserDataManager.Instance.userMinionManager.GetUserMinion(minionData.key);
            minionMergeInfoPanel.SetMinionData(userMinion, minionData);
            base.OpenCanvas(closeCallback);
            minionPanel.SetData(minionData);
            OpenCanvas();
        }

        public void OpenCanvas()
        {
            UpdateCanvas();
        }

        public void UpdateCanvas()
        {
            // 보유 + 미장착 = [장착하기] / 보유 + 장착 중 = [사용중] / 미보유 = 둘 다 숨김
            if (equiptButton != null)
                equiptButton.SetActive(userMinion.own && !userMinion.Equiping);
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
                if (gameObject.activeSelf)
                    UpdateCanvas(); // 장착했으면 [장착하기] → [사용중]
            });
        }
    }
}
