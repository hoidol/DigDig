using UnityEngine;
using UnityEngine.UI;

// (2026-12-13 사용자) 빠른 채팅 메뉴의 버튼 하나 (문구 "P1"~ / 이모티콘 "E1"~, MultiChat). 누르면 보내고 메뉴를 닫음 (MultiPlayersPanel이 연결)
[RequireComponent(typeof(Button))]
public class MultiChatItemButton : MonoBehaviour
{
    public string id;
}
