using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// (2026-12-05) 룬 선택 창에서 카드·버튼이 아닌 곳(어두운 바탕·제목)을 누르고 있으면
//   창을 투명하게 해서 필드를 보여 주고, 지금 설치된 룬 칸의 무늬를 통통 강조 → 떼면 원래대로.
//   의도: 어느 칸에 어떤 룬이 있는지 보고 고르게(같은 룬 칸 = 레벨 +1).
// (2026-12-08) + 타일 영역 포커스(나머지 어둡게)·맨 아래 "타일 확인 중" = RunePeekFocus
// 룬 선택 화면 바탕(selectRuneContainer = 화면 전체 Image)에 붙음. 씬에 없으면 SelectRuneCanvas가 붙임.
[RequireComponent(typeof(CanvasGroup))]
public class RunePeekArea : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
{
    [Tooltip("누르고 있을 때 창 투명도 (0 = 완전히 안 보임)")]
    public float peekAlpha = 0f;
    public float fadeTime = 0.12f;
    [Tooltip("룬 무늬 강조 크기")]
    public float glyphPulseScale = 1.25f;
    [Tooltip("(2026-12-08) 누르고 있는 동안 타일 영역만 밝게 + 맨 아래 \"타일 확인 중\" (씬 SelectRuneCanvas/Panel/RunePeekFocus)")]
    public RunePeekFocus focus;

    CanvasGroup group;
    int pointerId = int.MinValue;
    readonly List<Transform> pulsing = new();

    public bool IsPeeking => pointerId != int.MinValue;

    void Awake()
    {
        group = GetComponent<CanvasGroup>();
    }

    void OnDisable()
    {
        EndPeek(true);
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (IsPeeking || IsOnCardOrButton(eventData.pointerCurrentRaycast.gameObject))
            return;
        pointerId = eventData.pointerId;
        group.DOKill();
        group.DOFade(peekAlpha, fadeTime).SetUpdate(true).SetLink(gameObject);
        PulseRuneGlyphs();
        if (focus != null)
            focus.Show();
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (eventData.pointerId == pointerId)
            EndPeek(false);
    }

    void EndPeek(bool instant)
    {
        pointerId = int.MinValue;
        if (group == null)
            group = GetComponent<CanvasGroup>();
        group.DOKill();
        if (instant)
            group.alpha = 1f;
        else
            group.DOFade(1f, fadeTime).SetUpdate(true).SetLink(gameObject);
        foreach (Transform tr in pulsing)
        {
            if (tr == null)
                continue;
            tr.DOKill();
            tr.localScale = Vector3.one;
        }
        pulsing.Clear();
        if (focus != null)
            focus.Hide(instant);
    }

    // 카드(SelectRunePanel)·버튼 위를 누른 건 피크가 아님 (누른 글씨가 바탕까지 올라온 경우 걸러냄)
    bool IsOnCardOrButton(GameObject hit)
    {
        if (hit == null || hit == gameObject)
            return false;
        return hit.GetComponentInParent<SelectRunePanel>() != null || hit.GetComponentInParent<Selectable>() != null;
    }

    void PulseRuneGlyphs()
    {
        if (TileManager.Instance == null || TileManager.Instance.tiles == null)
            return;
        foreach (Tile tile in TileManager.Instance.tiles)
        {
            if (tile == null || tile.tileRune is not TileRune rune || rune.glyphImage == null)
                continue;
            Transform tr = rune.glyphImage.transform;
            tr.DOKill();
            tr.localScale = Vector3.one;
            tr.DOScale(glyphPulseScale, 0.35f).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo)
                .SetUpdate(true).SetLink(tr.gameObject);
            pulsing.Add(tr);
        }
    }
}
