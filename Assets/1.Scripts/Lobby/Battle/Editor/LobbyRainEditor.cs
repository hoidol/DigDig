using UnityEditor;
using UnityEditor.IMGUI.Controls;
using UnityEngine;

// (2026-12-10 사용자) Rain(LobbyRain)을 고르면 씬 뷰에 비 범위를 그림 → 끌어서 조절
//   파란 사각형 = 비가 내리는 범위(모서리·변 점을 끌기), 초록 띠 = 땅 띠(튀김·물결, 위쪽 초록 점을 위아래로)
[CustomEditor(typeof(LobbyRain))]
public class LobbyRainEditor : Editor
{
    static readonly Color AREA = new Color(0.45f, 0.75f, 1f, 1f);
    static readonly Color BAND = new Color(0.45f, 1f, 0.55f, 1f);

    readonly BoxBoundsHandle box = new BoxBoundsHandle();

    public override void OnInspectorGUI()
    {
        EditorGUILayout.HelpBox("씬 뷰에서 파란 사각형 = 비 범위(점을 끌어 크기·위치), 초록 띠 = 땅 띠(위쪽 초록 점). 방출 수는 너비에 비례.", MessageType.Info);
        base.OnInspectorGUI();
    }

    void OnSceneGUI()
    {
        var rain = (LobbyRain)target;
        var t = rain.transform;

        using (new Handles.DrawingScope(Matrix4x4.TRS(t.position, t.rotation, t.lossyScale)))
        {
            // 범위 사각형
            box.axes = PrimitiveBoundsHandle.Axes.X | PrimitiveBoundsHandle.Axes.Y;
            box.center = rain.areaCenter;
            box.size = new Vector3(rain.areaSize.x, rain.areaSize.y, 0f);
            box.SetColor(AREA);
            EditorGUI.BeginChangeCheck();
            box.DrawHandle();
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(rain, "Rain 범위");
                float oldBottom = rain.AreaBottom;
                rain.areaCenter = box.center;
                rain.areaSize = box.size;
                if (rain.AreaBottom != oldBottom)
                    rain.groundBand = Mathf.Clamp(rain.groundBand, 0f, rain.areaSize.y);
                Changed(rain);
            }

            // 땅 띠
            float left = rain.areaCenter.x - rain.areaSize.x * 0.5f;
            float right = rain.areaCenter.x + rain.areaSize.x * 0.5f;
            float bottom = rain.AreaBottom;
            float top = rain.GroundTop;
            var verts = new Vector3[] { new Vector3(left, bottom), new Vector3(left, top), new Vector3(right, top), new Vector3(right, bottom) };
            Handles.DrawSolidRectangleWithOutline(verts, new Color(BAND.r, BAND.g, BAND.b, 0.08f), BAND);

            Handles.color = BAND;
            var handlePos = new Vector3(rain.areaCenter.x, top, 0f);
            float size = HandleUtility.GetHandleSize(handlePos) * 0.06f;
            EditorGUI.BeginChangeCheck();
            var moved = Handles.Slider(handlePos, Vector3.up, size, Handles.DotHandleCap, 0f);
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(rain, "Rain 땅 띠");
                rain.groundBand = Mathf.Clamp(moved.y - bottom, 0f, rain.areaSize.y);
                Changed(rain);
            }

            Handles.Label(new Vector3(left, rain.AreaTop, 0f), " 비 범위");
            Handles.Label(new Vector3(left, top, 0f), " 땅 띠");
        }
    }

    static void Changed(LobbyRain rain)
    {
        rain.areaSet = true;
        rain.Apply();
        EditorUtility.SetDirty(rain);
        foreach (var ps in rain.GetComponentsInChildren<ParticleSystem>(true))
            EditorUtility.SetDirty(ps.transform);
    }
}
