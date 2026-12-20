using UnityEngine;

// (2026-12-14 사용자) 브레이크타임 하단(SingleGameUI BottomGameCanvas/Panel/BreaktimePanel)의 상점 버튼 → 상점 창 열기
//   씬에 만들기 = Tools/InGame/Add Item Shop Button To SingleGameUI (버튼 onClick → Open 연결)
public class CoreOpenButton : MonoBehaviour
{
    public void Open()
    {
        if (CoreCanvas.Instance == null)
        {
            Debug.LogWarning("[ItemSupply] 씬에 CoreCanvas 없음 → Tools/UI/UI Picker \"인게임 상점\"에서 후보를 골라 [씬에 적용]");
            return;
        }
        SoundManager.Play(SFXType.Click);
        ItemSupplySystem.OpenWithIntro(); // (2026-12-20 사용자) 열 때마다 코어 연출
    }
}
