using System;
using UnityEngine;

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
