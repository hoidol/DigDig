using UnityEngine;

// (2026-12-09 사용자) 공용 이펙트(스플래시·스턴·스파크) 색 입히기: 그림·파티클은 흰색으로 만들고 이 색을 곱함
// → 같은 이펙트를 미니언마다 색만 바꿔 씀 (크기는 EffectManager.Play(type, pos, scale) 또는 transform 크기)
// lightParts = 가운데 빛처럼 흰빛을 남길 부품 (색을 lightAmount만큼만 입힘)
public class FxTint : MonoBehaviour
{
    public Color color = Color.white;
    public Transform[] lightParts;
    [Range(0f, 1f)] public float lightAmount = 0.35f;

    SpriteRenderer[] srs;
    Color[] srBase;
    float[] srAmount;
    ParticleSystem[] pss;
    ParticleSystem.MinMaxGradient[] psBase;
    float[] psAmount;

    void Awake() => Cache();

    void OnEnable() => Apply();

    public void SetColor(Color c)
    {
        color = c;
        Apply();
    }

    void Cache()
    {
        if (srs != null)
            return;
        srs = GetComponentsInChildren<SpriteRenderer>(true);
        srBase = new Color[srs.Length];
        srAmount = new float[srs.Length];
        for (int i = 0; i < srs.Length; i++)
        {
            srBase[i] = srs[i].color;
            srAmount[i] = IsLight(srs[i].transform) ? lightAmount : 1f;
        }
        pss = GetComponentsInChildren<ParticleSystem>(true);
        psBase = new ParticleSystem.MinMaxGradient[pss.Length];
        psAmount = new float[pss.Length];
        for (int i = 0; i < pss.Length; i++)
        {
            psBase[i] = pss[i].main.startColor;
            psAmount[i] = IsLight(pss[i].transform) ? lightAmount : 1f;
        }
    }

    bool IsLight(Transform t)
    {
        if (lightParts == null)
            return false;
        foreach (var p in lightParts)
            if (p != null && (t == p || t.IsChildOf(p)))
                return true;
        return false;
    }

    void Apply()
    {
        Cache();
        for (int i = 0; i < srs.Length; i++)
        {
            if (srs[i] == null)
                continue;
            Color tint = Color.Lerp(Color.white, color, srAmount[i]);
            Color b = srBase[i];
            float a = srs[i].color.a; // 투명도는 FxPart·FxOrbit가 움직이므로 그대로
            srs[i].color = new Color(b.r * tint.r, b.g * tint.g, b.b * tint.b, a);
        }
        for (int i = 0; i < pss.Length; i++)
        {
            if (pss[i] == null)
                continue;
            Color tint = Color.Lerp(Color.white, color, psAmount[i]);
            tint.a = color.a;
            var main = pss[i].main;
            main.startColor = Multiply(psBase[i], tint);
        }
    }

    // 시작 색 종류(단색·두 색·그라데이션)를 그대로 두고 곱함 (게임 파티클 이펙트를 복사해 써도 깨지지 않게)
    static ParticleSystem.MinMaxGradient Multiply(ParticleSystem.MinMaxGradient g, Color t)
    {
        switch (g.mode)
        {
            case ParticleSystemGradientMode.TwoColors:
                return new ParticleSystem.MinMaxGradient(g.colorMin * t, g.colorMax * t);
            case ParticleSystemGradientMode.Gradient:
            case ParticleSystemGradientMode.RandomColor:
                var r = new ParticleSystem.MinMaxGradient(Mul(g.gradient, t)) { mode = g.mode };
                return r;
            case ParticleSystemGradientMode.TwoGradients:
                return new ParticleSystem.MinMaxGradient(Mul(g.gradientMin, t), Mul(g.gradientMax, t));
            default:
                return new ParticleSystem.MinMaxGradient(g.color * t);
        }
    }

    static Gradient Mul(Gradient g, Color t)
    {
        if (g == null)
            return null;
        var keys = g.colorKeys;
        for (int i = 0; i < keys.Length; i++)
            keys[i].color = keys[i].color * new Color(t.r, t.g, t.b, 1f);
        var alphas = g.alphaKeys;
        for (int i = 0; i < alphas.Length; i++)
            alphas[i].alpha *= t.a;
        var n = new Gradient { mode = g.mode };
        n.SetKeys(keys, alphas);
        return n;
    }
}
