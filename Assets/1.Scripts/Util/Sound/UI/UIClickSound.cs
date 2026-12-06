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
        if (ShouldPlay(es, upPos))
            SoundManager.Play(SFXType.Click);
    }

    bool ShouldPlay(EventSystem es, Vector2 pos)
    {
        results.Clear();
        es.RaycastAll(new PointerEventData(es) { position = pos }, results);
        if (results.Count == 0)
            return false;
        // 맨 위에 맞은 오브젝트에서 클릭을 받는 것 = 그 부모 중 첫 Button (Unity 클릭 규칙과 같음)
        Button button = results[0].gameObject.GetComponentInParent<Button>();
        if (button == null || !button.IsInteractable() || !button.isActiveAndEnabled)
            return false;
        if (button.GetComponent<TapButton>() != null || button.GetComponent<SoundButton>() != null
            || button.GetComponentInParent<YesOrNoCanvas>() != null)
            return false;
        return true;
    }
}
