using UnityEngine;
using UnityEngine.UI;

// (2026-12-28 사용자) 인게임 오른쪽 위 햄버거 버튼: 누르면 메뉴 버튼(피해 집계·미션)이 보이고, 다시 누르면 숨김
//   숨길 때 열려 있던 창(피해 집계 창 등, closeOnHide)도 함께 닫음. 게임 속도는 건드리지 않음
//   씬 구성 = 메뉴 Tools/InGame/Add Hud Menu (Hamburger) To InGame Scene (HudMenuBuilder)
public class HudMenuButton : MonoBehaviour
{
    public GameObject[] items;        // 접었다 펴는 버튼들 (DamageMeterSystemButton, MissionButton)
    public GameObject[] closeOnHide;  // 메뉴를 접을 때 같이 닫을 창 (DamageMeterSystemContainer)
    public Image icon;                // 비우면 아이콘 안 바꿈
    public Sprite openSprite;         // 접혀 있을 때 (햄버거)
    public Sprite closeSprite;        // 펼쳐져 있을 때 (비우면 openSprite 그대로)
    public bool startOpen;

    public bool IsOpen { get; private set; }

    void Awake()
    {
        GetComponent<Button>().onClick.AddListener(Toggle);
        SetOpen(startOpen);
    }

    public void Toggle() => SetOpen(!IsOpen);

    public void SetOpen(bool open)
    {
        IsOpen = open;
        if (items != null)
            foreach (GameObject item in items)
                if (item != null)
                    item.SetActive(open);
        if (!open && closeOnHide != null)
            foreach (GameObject go in closeOnHide)
                if (go != null)
                    go.SetActive(false);
        if (icon != null)
        {
            Sprite s = open && closeSprite != null ? closeSprite : openSprite;
            if (s != null)
                icon.sprite = s;
        }
    }
}
