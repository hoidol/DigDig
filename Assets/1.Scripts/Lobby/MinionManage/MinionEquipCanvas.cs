using System;
using UnityEngine;

namespace Lobby
{
    // 장착 창: 고른 미니언(minionPanel)을 장착 슬롯 5칸 중 누른 칸에 장착
    public class MinionEquipCanvas : CanvasUI<MinionEquipCanvas>
    {
        public MinionPanel minionPanel;
        public MinionEquipedSlotPanel[] slotPanels; // 장착 슬롯 순서대로 (비워 두면 하위 MinionEquipedSlotPanel 전부)

        UserMinion userMinion;
        // (2026-12-05) 이번에 열린 창에서 장착했는지 (닫기 콜백에서 정보 창도 닫을지 판단)
        public bool Equipped { get; private set; }

        public void OpenCanvas(UserMinion userMinion, Action closeCallback = null)
        {
            Equipped = false;
            base.OpenCanvas(closeCallback);
            this.userMinion = userMinion;
            if (slotPanels == null || slotPanels.Length == 0)
                slotPanels = GetComponentsInChildren<MinionEquipedSlotPanel>(true);

            UserMinion[] equipped = UserDataManager.Instance.userMinionManager.userMinionData.equiptedMinions;
            for (int i = 0; i < slotPanels.Length; i++)
            {
                slotPanels[i].idx = i;
                bool has = i < equipped.Length && equipped[i] != null;
                slotPanels[i].gameObject.SetActive(has);
                if (has)
                    slotPanels[i].SetData(equipped[i]);
            }
            minionPanel.SetData(userMinion.MinionData);
        }

        public void Selected(int idx)
        {
            UserDataManager.Instance.userMinionManager.EquiptUserMinion(userMinion, idx);
            Equipped = true;
            SoundManager.Play(SFXType.ItemInstall); // (2026-12-06 사용자) 장착 소리
            CloseCanvas();
        }
    }
}
