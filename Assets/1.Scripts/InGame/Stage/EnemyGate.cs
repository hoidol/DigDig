using UnityEngine;

// (2026-12-13 사용자) 적이 나오는 마계문 (스테이지 맵 Stage{N} 아래, 경로 출발 지점마다 하나)
// - 그림 2.Sprites/Gate.png = 왼쪽을 봄, 피봇 = 그림 아래. 입 안(투명)으로 뒤의 이펙트가 보임
// - 방향: 맵 가운데보다 왼쪽에 있으면 오른쪽을 보게 x를 뒤집음 (새 캐릭터 그림 규칙과 같음: 그림은 왼쪽, 오른쪽은 코드가 뒤집음)
// - mouth = 입 안 가운데 (빨려 들어가는 이펙트를 이 아래에 둠, 이펙트는 Default 0~9 / 문 그림은 Default 10 → 이펙트가 문 뒤)
// - 만들기·배치 = 메뉴 Tools/Stage/Gate/… (EnemyGateBuilder), 이펙트 고르기 = Tools/Effect/Gate/… (EffectMaker 문 모드)
public class EnemyGate : MonoBehaviour
{
    public SpriteRenderer body;
    public Transform mouth;

    // (2026-12-28 사용자) 문은 평소에 안 보임. [마계로 가는 길] 열쇠 2개 = 마계문으로 나타남 (DemonRoadController.ShowGate)
    void Start()
    {
        FaceByStage();
        if (!revealed)
            gameObject.SetActive(false);
    }

    bool revealed;
    public void Reveal(bool show)
    {
        revealed = show;
        gameObject.SetActive(show);
    }

    // 맵(Stage) 가운데 기준 왼쪽이면 오른쪽을 봄 (그림 x 음수), 아니면 왼쪽 (그림 그대로)
    public void FaceByStage()
    {
        Stage stage = GetComponentInParent<Stage>(true);
        if (stage == null)
            return;
        Bounds b = stage.GetWorldBounds();
        if (b.size == Vector3.zero)
            return;
        SetFaceRight(transform.position.x < b.center.x);
    }

    public void SetFaceRight(bool right)
    {
        Vector3 s = transform.localScale;
        s.x = Mathf.Abs(s.x) * (right ? -1f : 1f);
        transform.localScale = s;
    }
}
