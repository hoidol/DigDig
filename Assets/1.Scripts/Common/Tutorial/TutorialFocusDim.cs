using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

// 튜토리얼 포커스의 어두운 화면 (반전 마스크). 부모 = 구멍(Image + Mask, showMaskGraphic 꺼짐)
// Mask는 구멍 모양을 스텐실에 쓰고 자식에게 "스텐실 Equal(구멍 안만 그림)" 머티리얼을 준다
// → 이 이미지는 비교를 NotEqual로 바꾼 머티리얼을 써서 구멍 밖에만 그려진다 (구멍 모양 = 구멍 Image의 스프라이트 알파)
// 터치는 막지 않는다 (Raycast Target 끔). 터치 막기 = TutorialFocusBlocker
public class TutorialFocusDim : Image
{
    Material cutoutMaterial;
    Material cutoutSource;

    // (2026-12-06) 두 번째 구멍 (이 이미지 로컬 좌표). 있으면 그 사각형을 뺀 4조각으로 그림 → 첫 구멍(스텐실)과 함께 두 곳이 밝게
    bool hasExtraHole;
    Rect extraHole;

    public void SetExtraHole(Rect? hole)
    {
        bool has = hole.HasValue;
        if (!has && !hasExtraHole)
            return;
        hasExtraHole = has;
        if (has)
            extraHole = hole.Value;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        if (!hasExtraHole)
        {
            base.OnPopulateMesh(vh);
            return;
        }
        vh.Clear();
        Rect r = GetPixelAdjustedRect();
        Rect h = Rect.MinMaxRect(
            Mathf.Clamp(extraHole.xMin, r.xMin, r.xMax), Mathf.Clamp(extraHole.yMin, r.yMin, r.yMax),
            Mathf.Clamp(extraHole.xMax, r.xMin, r.xMax), Mathf.Clamp(extraHole.yMax, r.yMin, r.yMax));
        AddQuad(vh, r.xMin, h.yMax, r.xMax, r.yMax); // 위
        AddQuad(vh, r.xMin, r.yMin, r.xMax, h.yMin); // 아래
        AddQuad(vh, r.xMin, h.yMin, h.xMin, h.yMax); // 왼쪽
        AddQuad(vh, h.xMax, h.yMin, r.xMax, h.yMax); // 오른쪽
    }

    void AddQuad(VertexHelper vh, float x0, float y0, float x1, float y1)
    {
        if (x1 <= x0 || y1 <= y0)
            return;
        int i = vh.currentVertCount;
        Color32 c = color;
        vh.AddVert(new Vector3(x0, y0), c, Vector2.zero);
        vh.AddVert(new Vector3(x0, y1), c, Vector2.zero);
        vh.AddVert(new Vector3(x1, y1), c, Vector2.zero);
        vh.AddVert(new Vector3(x1, y0), c, Vector2.zero);
        vh.AddTriangle(i, i + 1, i + 2);
        vh.AddTriangle(i + 2, i + 3, i);
    }

    public override Material materialForRendering
    {
        get
        {
            Material source = base.materialForRendering; // Mask가 바꾼 머티리얼 (StencilMaterial 캐시라 같은 객체가 반복해서 옴)
            if (source != cutoutSource || cutoutMaterial == null)
            {
                DestroyCutout();
                cutoutSource = source;
                cutoutMaterial = new Material(source) { name = source.name + " (TutorialCutout)", hideFlags = HideFlags.HideAndDontSave };
                cutoutMaterial.SetInt("_StencilComp", (int)CompareFunction.NotEqual);
            }
            return cutoutMaterial;
        }
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();
        DestroyCutout();
    }

    void DestroyCutout()
    {
        if (cutoutMaterial == null)
            return;
        if (Application.isPlaying)
            Destroy(cutoutMaterial);
        else
            DestroyImmediate(cutoutMaterial);
        cutoutMaterial = null;
    }
}
