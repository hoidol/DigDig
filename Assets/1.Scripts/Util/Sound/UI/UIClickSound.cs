using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// (2026-12-06 사용자) 로비 버튼 공용 클릭 소리. 버튼마다 붙이지 않고, 눌렀다 뗀 자리(끌지 않음)의 누를 수 있는 Button이면 Click.
// 자기 소리가 있는 버튼(탭 버튼·SoundButton·YesOrNo 창)은 건너뜀. 로비에서 LobbyManager가 붙임 → 실행 중 복사한 칸 버튼도 자동.
public class UIClickSound : MonoBehaviour
{
    Vector2 downPos;
    bool down;
    Button downButton; // (2026-12-13) 누를 때 맞은 버튼 — 클릭 처리 중 꺼지는 버튼(머지 레벨 ▲ 마지막 등)도 소리 나게
    readonly List<RaycastResult> results = new List<RaycastResult>();

    public static void Ensure(GameObject host)
    {
        if (host != null && host.GetComponent<UIClickSound>() == null)
            host.AddComponent<UIClickSound>();
    }

    void Update()
    {
        if (Input.GetMouseButtonDown(0))
        {
            down = true;
            downPos = Input.mousePosition;
            downButton = EventSystem.current != null ? FindPlayable(EventSystem.current, downPos) : null;
        }
        if (!down || !Input.GetMouseButtonUp(0))
            return;
        down = false;
        EventSystem es = EventSystem.current;
        if (es == null)
            return;
        Vector2 upPos = Input.mousePosition;
        if ((upPos - downPos).sqrMagnitude > es.pixelDragThreshold * es.pixelDragThreshold * 4f)
            return; // 스크롤·드래그
        Button pressed = downButton;
        downButton = null;
        if (pressed == null)
            return;
        // 뗀 자리도 같은 버튼이면 클릭. 클릭 처리에서 버튼이 꺼졌으면(이번 프레임 클릭으로 꺼짐) 그래도 클릭으로 봄
        if (!pressed.isActiveAndEnabled || FindPlayable(es, upPos) == pressed)
            SoundManager.Play(SFXType.Click);
    }

    Button FindPlayable(EventSystem es, Vector2 pos)
    {
        results.Clear();
        es.RaycastAll(new PointerEventData(es) { position = pos }, results);
        if (results.Count == 0)
            return null;
        // 맨 위에 맞은 오브젝트에서 클릭을 받는 것 = 그 부모 중 첫 Button (Unity 클릭 규칙과 같음)
        Button button = results[0].gameObject.GetComponentInParent<Button>();
        if (button == null || !button.IsInteractable() || !button.isActiveAndEnabled)
            return null;
        if (button.GetComponent<TapButton>() != null || button.GetComponent<SoundButton>() != null
            || button.GetComponentInParent<YesOrNoCanvas>() != null)
            return null;
        return button;
    }
}
