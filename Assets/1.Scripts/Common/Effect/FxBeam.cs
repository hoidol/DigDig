using UnityEngine;

// (2026-12-22 사용자) 총잡이 스킬 레이 이펙트 프리팹 부품: 원점(총구) → +x로 length만큼 뻗는 빛줄기
//   lines = 로컬 좌표 LineRenderer (0,0) → (length,0), life초 동안 가늘어지며 사라짐
//   endPoint = 맞은 자리 (x = length로 옮김, 아래 이펙트가 거기서 터짐)
//   tracer = 총구 → 끝까지 tracerTime초 동안 날아가는 탄 (끝에 닿으면 꺼짐)
//   alongBeam = 빛줄기를 따라 흩어지는 알갱이 (Box 모양, 길이에 맞춤)
// 게임 = GunslingerHero가 만들고 SetLength(거리). EffectMaker에선 기본 length(적까지 거리 근처)로 보임
public class FxBeam : MonoBehaviour
{
    public float length = 2.2f;
    public float life = 0.18f;
    [Tooltip("가늘어지는 정도 (클수록 빨리 가늘어짐)")] public float thinPower = 1.5f;
    public LineRenderer[] lines;
    public Transform endPoint;
    public Transform tracer;
    public float tracerTime = 0.05f;
    public ParticleSystem alongBeam;

    float[] baseWidth;
    float age;

    void Awake()
    {
        if (lines == null)
            lines = new LineRenderer[0];
        baseWidth = new float[lines.Length];
        for (int i = 0; i < lines.Length; i++)
            baseWidth[i] = lines[i] != null ? lines[i].widthMultiplier : 0f;
        SetLength(length);
    }

    void OnEnable() => age = 0f;

    public void SetLength(float l)
    {
        length = Mathf.Max(0.01f, l);
        if (lines != null)
            foreach (LineRenderer lr in lines)
            {
                if (lr == null)
                    continue;
                lr.useWorldSpace = false;
                lr.positionCount = 2;
                lr.SetPosition(0, Vector3.zero);
                lr.SetPosition(1, new Vector3(length, 0f, 0f));
            }
        if (endPoint != null)
            endPoint.localPosition = new Vector3(length, 0f, 0f);
        if (alongBeam != null)
        {
            var shape = alongBeam.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(length, 0.05f, 0.01f);
            shape.position = new Vector3(length * 0.5f, 0f, 0f);
        }
    }

    void Update()
    {
        age += Time.deltaTime;
        float t = Mathf.Clamp01(age / Mathf.Max(0.01f, life));
        float k = Mathf.Pow(1f - t, thinPower);
        for (int i = 0; i < lines.Length; i++)
            if (lines[i] != null)
            {
                lines[i].widthMultiplier = baseWidth[i] * k;
                lines[i].enabled = k > 0.001f;
            }
        if (tracer != null)
        {
            float m = Mathf.Clamp01(age / Mathf.Max(0.01f, tracerTime));
            tracer.localPosition = new Vector3(length * m, 0f, 0f);
            if (m >= 1f && tracer.gameObject.activeSelf)
                tracer.gameObject.SetActive(false);
        }
    }
}
