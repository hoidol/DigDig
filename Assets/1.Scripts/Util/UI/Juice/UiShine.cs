using UnityEngine;
using UnityEngine.UI;

// (2026-12-19) 버튼·카드 위로 빛줄기가 몇 초마다 한 번 쓱 지나감.
// 그림 재질(Material)을 UiShine.mat(셰이더 UI/Juice/Shine)으로 바꾸고, 이 컴포넌트가 그림 안 위치(0~1)를 정점에 넣어 줌.
// 빛 색·폭·간격 = 재질에서(같은 재질 쓰는 것 전부 같이 바뀜), 시점 어긋남 = phase.
// 붙이기 = 메뉴 Tools/UI/Juice/Apply To Open Scene. 빼려면 컴포넌트 삭제 + 그림 Material 비우기.
[DisallowMultipleComponent]
[RequireComponent(typeof(Graphic))]
public class UiShine : BaseMeshEffect
{
    static readonly int TimeId = Shader.PropertyToID("_UiJuiceTime");
    static int lastFrame = -1;

    [Tooltip("빛이 지나가는 시점 어긋남(초). 한 화면의 여러 개가 동시에 번쩍이지 않게")]
    public float phase;

    protected override void OnEnable()
    {
        base.OnEnable();
        Canvas c = graphic != null ? graphic.canvas : null;
        if (c != null)
            c.additionalShaderChannels |= AdditionalCanvasShaderChannels.TexCoord1;
    }

    // 셰이더 시간 = 실제 시간 (일시정지 중에도 반짝임)
    void Update()
    {
        if (lastFrame == Time.frameCount)
            return;
        lastFrame = Time.frameCount;
        Shader.SetGlobalFloat(TimeId, Time.unscaledTime);
    }

    public override void ModifyMesh(VertexHelper vh)
    {
        if (!IsActive())
            return;
        Rect r = graphic.rectTransform.rect;
        float w = Mathf.Max(1f, r.width), h = Mathf.Max(1f, r.height);
        UIVertex v = default;
        for (int i = 0; i < vh.currentVertCount; i++)
        {
            vh.PopulateUIVertex(ref v, i);
            v.uv1 = new Vector4((v.position.x - r.xMin) / w, (v.position.y - r.yMin) / h, phase, 0f);
            vh.SetUIVertex(v, i);
        }
    }
}
