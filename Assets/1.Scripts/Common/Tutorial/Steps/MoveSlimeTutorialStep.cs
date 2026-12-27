using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// 슬라임 이동 블록: 플레이어가 슬라임을 드래그해 지정한 칸에 놓으면 다음 단계
// 놓을 때까지 손가락 드래그 연출이 계속 나온다 (DragTutorialStep)
// 안내하는 동안 게임 시간을 startTimeScale에서 slowDuration초(실제 시간)에 걸쳐 0까지 줄인다.
// 드래그·손가락·목표 칸 표시·슬라임 애니메이션은 실제 시간으로 움직여 원래 속도로 보인다. 단계가 끝나면 이전 속도로 복구
public class MoveSlimeTutorialStep : DragTutorialStep
{
    [Header("슬라임을 옮겨야 하는 칸. 전체 6*6 기준 (x: 왼쪽 0 → 오른쪽 5, y: 맨 위 0 → 맨 아래 5)")]
    public Vector2Int targetTileIndex = new Vector2Int(0, 2);

    [Header("안내 중 게임 슬로우: startTimeScale → 0 (slowDuration초, 실제 시간). 브레이크타임(적 없음)이면 끔")]
    public bool slowGame = true;
    public float startTimeScale = 0.3f;
    public float slowDuration = 5f;

    [Header("(2026-12-07) 안내 전에 기다릴 시간 (실제 초, 그동안 화면 블록 풀림). 0 = 바로")]
    public float startDelay;
    [Tooltip("(2026-12-26 사용자) 켜면 기다리는 시간을 게임 시간으로 잼 (배속이면 그만큼 빨리, 멈추면 같이 멈춤)")]
    public bool delayUsesGameSpeed;
    [Tooltip("기다리는 동안 플레이어가 이미 슬라임을 옮겼으면 이 단계를 건너뜀")]
    public bool skipIfMovedDuringDelay;

    bool isSlowing;
    float prevTimeScale;
    readonly List<(Animator animator, AnimatorUpdateMode mode)> unscaledAnimators = new();

    public override void Prepare()
    {
        base.Prepare();
        Tutorial.ReserveTile(targetTileIndex);
    }

    protected override void OnEnter()
    {
        Tile tile = TileManager.Instance.GetTile(targetTileIndex);
        if (tile == null)
        {
            Debug.LogError($"MoveSlimeTutorialStep 없는 칸 {targetTileIndex}");
            Complete();
            return;
        }
        if (tile.tileObject is Slime)
        {
            Complete();
            return;
        }

        if (startDelay > 0f)
            StartCoroutine(CoDelayThenGuide(tile));
        else
            StartGuide(tile);
    }

    void StartGuide(Tile tile)
    {
        BeginGuide(Slime.Instance, tile);
        if (slowGame)
            BeginSlow();
    }

    IEnumerator CoDelayThenGuide(Tile tile)
    {
        SetBlock(false);
        bool hasHint = !string.IsNullOrEmpty(hint) && Canvas != null;
        if (hasHint)
            Canvas.HideHint(); // (2026-12-26 사용자) 문구는 옮길 수 있게 되는 순간 같이 나옴
        Tile startTile = FindSlimeTile();
        for (float t = 0f; t < startDelay; t += delayUsesGameSpeed ? Time.deltaTime : Time.unscaledDeltaTime)
        {
            yield return null;
            if (slowGame && GameManager.Instance != null && GameManager.Instance.isBreakTime)
            {
                // (2026-12-26) wave 중 안내인데 기다리는 동안 wave가 끝남 → 건너뜀
                SetBlock(true);
                Complete();
                yield break;
            }
        }
        Tile nowTile = FindSlimeTile();
        if (tile.tileObject is Slime || (skipIfMovedDuringDelay && nowTile != startTile))
        {
            SetBlock(true);
            Complete();
            yield break;
        }
        if (hasHint)
            Canvas.ShowHint(DialogueTutorialStep.GetText(hint));
        StartGuide(tile);
    }

    static Tile FindSlimeTile()
    {
        if (TileManager.Instance == null)
            return null;
        foreach (Tile t in TileManager.Instance.tiles)
            if (t != null && t.tileObject is Slime)
                return t;
        return null;
    }

    protected override void OnExit()
    {
        base.OnExit(); // StopAllCoroutines 포함 → 슬로우 코루틴도 멈춤
        EndSlow();
    }

    protected override bool IsDropDone() => targetTile.tileObject is Slime;

    void BeginSlow()
    {
        isSlowing = true;
        HitStop.Cancel(); // (2026-12-04) 히트스톱 중 멈춘 배속을 저장하지 않게
        prevTimeScale = Time.timeScale;

        // 슬로우 중에도 원래 속도로 보여야 하는 것: 슬라임(드래그 대상), 목표 칸 표시
        SetUnscaledAnimators(Slime.Instance);
        SetUnscaledAnimators(targetMarker);

        StartCoroutine(CoSlow());
    }

    IEnumerator CoSlow()
    {
        for (float t = 0; t < slowDuration; t += Time.unscaledDeltaTime)
        {
            Time.timeScale = Mathf.Lerp(startTimeScale, 0f, t / slowDuration);
            yield return null;
        }
        Time.timeScale = 0f;
    }

    void EndSlow()
    {
        if (!isSlowing)
            return;
        isSlowing = false;

        Time.timeScale = prevTimeScale;
        foreach (var (animator, mode) in unscaledAnimators)
        {
            if (animator != null)
                animator.updateMode = mode;
        }
        unscaledAnimators.Clear();
    }

    void SetUnscaledAnimators(Component root)
    {
        if (root == null)
            return;

        foreach (Animator animator in root.GetComponentsInChildren<Animator>(true))
        {
            unscaledAnimators.Add((animator, animator.updateMode));
            animator.updateMode = AnimatorUpdateMode.UnscaledTime;
        }
    }
}
