// (2026-12-22 사용자) 화염술사 화염 폭발 시전 "불 마법진이 좋은데 너무 그림 같음 → 이펙트처럼": 사각형(Full Rect 스프라이트) 안에 그리는 빛나는 마법진
//   고리 세 겹 + 고리 사이 룬 띠(돌아감) + 겹친 두 삼각형(서로 반대로 돎) + 불꽃처럼 일렁이는 밝기, 더하기 섞기 = 빛
//   _Progress 0→1 = 가운데에서 바깥으로 그려지며 펼쳐짐, _Fade = 사라짐 (FxSweep). 바닥에 깔 때는 세로로 납작하게(배율 y)
// (2026-12-22 사용자) 네크로맨서 저주 "검은 보라 어두운 느낌 + 해골 문양": _Emblem 1 = 가운데 해골(빛나는 눈), 2 = 해골만(고리 없음, 떠오르는 해골용)
//   _DarkAlpha > 0 = 원 안을 _DarkColor로 어둡게 깔고 그 위에 밝은 선 (이때 섞기 = 보통 알파: _DstBlend = OneMinusSrcAlpha)
Shader "Slime/SpriteMagicCircle"
{
    Properties
    {
        _MainTex ("Sprite Texture", 2D) = "white" {}
        _ColorCore ("Core (밝은 선)", Color) = (1, 0.95, 0.6, 1)
        _ColorGlow ("Glow (빛 번짐)", Color) = (1, 0.42, 0.08, 1)
        _Intensity ("Intensity", Range(0,4)) = 1.6
        _Spin ("Spin Speed", Float) = 0.35
        _Runes ("Rune Count", Float) = 28
        _LineWidth ("Line Width", Range(0.002,0.05)) = 0.012
        _Glow ("Glow Width", Range(0.01,0.3)) = 0.07
        _Progress ("Progress", Range(0,1)) = 1
        _Fade ("Fade", Range(0,1)) = 1
        _Emblem ("Emblem (0 삼각형, 1 해골, 2 해골만)", Float) = 0
        _SkullScale ("Skull Scale", Range(0.1,1)) = 0.36
        _ColorEye ("Eye (해골 눈)", Color) = (1, 0.5, 1, 1)
        _DarkColor ("Dark Fill", Color) = (0.08, 0, 0.12, 1)
        _DarkAlpha ("Dark Fill Alpha", Range(0,1)) = 0
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst Blend (One = 빛, OneMinusSrcAlpha = 어둡게)", Float) = 1
        [HideInInspector] _Color ("Tint", Color) = (1,1,1,1)
        [HideInInspector] _RendererColor ("RendererColor", Color) = (1,1,1,1)
    }

    SubShader
    {
        Tags {"Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Blend SrcAlpha [_DstBlend], One One
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"

            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ SKINNED_SPRITE

            struct Attributes
            {
                COMMON_2D_INPUTS
                half4 color : COLOR;
                UNITY_SKINNED_VERTEX_INPUTS
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half4 _ColorCore, _ColorGlow;
                half _Intensity, _LineWidth, _Glow;
                float _Spin, _Runes, _Progress, _Fade;
                float _Emblem, _SkullScale, _DarkAlpha;
                half4 _ColorEye, _DarkColor;
            CBUFFER_END

            Varyings vert(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                UNITY_SKINNED_VERTEX_COMPUTE(input);
                SetUpSpriteInstanceProperties();
                input.positionOS = UnityFlipSprite(input.positionOS, unity_SpriteProps.xy);
                o.positionCS = TransformObjectToHClip(input.positionOS);
                o.uv = input.uv;
                o.color = input.color * _Color * unity_SpriteColor;
                return o;
            }

            float hash11(float p)
            {
                p = frac(p * 0.1031);
                p *= p + 33.33;
                p *= p + p;
                return frac(p);
            }

            float vnoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                float a = hash11(i.x + i.y * 57.0), b = hash11(i.x + 1.0 + i.y * 57.0);
                float c = hash11(i.x + (i.y + 1.0) * 57.0), d = hash11(i.x + 1.0 + (i.y + 1.0) * 57.0);
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            // 선 하나: 밝은 심 + 빛 번짐 (x = 선까지 거리)
            float2 lineGlow(float d)
            {
                return float2(1.0 - smoothstep(_LineWidth * 0.5, _LineWidth, d), exp(-d / _Glow));
            }

            // 정삼각형 테두리까지 거리 (반경 R, 회전 rot)
            float triDist(float r, float a, float R, float rot)
            {
                const float k = 2.0943951; // 120도
                float m = fmod(a + rot + 31.4159265, k) - k * 0.5;
                return abs(r * cos(m) - R * 0.5);
            }

            float sdBox(float2 p, float2 b, float r)
            {
                float2 d = abs(p) - b + r;
                return length(max(d, 0.0)) + min(max(d.x, d.y), 0.0) - r;
            }

            float smin(float a, float b, float k)
            {
                float h = saturate(0.5 + 0.5 * (b - a) / k);
                return lerp(b, a, h) - k * h * (1.0 - h);
            }

            // 해골 (q = 해골 크기 기준 좌표, y 위): x = 테두리 거리(안쪽 음수), y = 눈 구멍 거리
            float2 skull(float2 q)
            {
                float cranium = length(q - float2(0.0, 0.15)) - 0.55;
                float jaw = sdBox(q - float2(0.0, -0.38), float2(0.32, 0.2), 0.08);
                float body = smin(cranium, jaw, 0.12);
                float2 eq = float2(abs(q.x) - 0.22, q.y - 0.06);
                float eye = length(eq * float2(1.0, 1.15)) - 0.15;
                float nose = max(abs(q.x) * 1.4 + (q.y + 0.17) * 0.9, -(q.y + 0.27)) - 0.06; // 뒤집힌 작은 삼각형
                float teethX = abs(frac(q.x / 0.14 + 0.5) - 0.5) * 0.14;
                float teeth = max(teethX - 0.012, abs(q.y + 0.47) - 0.1);
                float holes = min(min(eye, nose), teeth);
                return float2(max(body, -holes), eye);
            }

            half4 frag(Varyings input) : SV_Target
            {
                float t = _Time.y;
                float2 p = (input.uv - 0.5) * 2.0;
                float r = length(p);
                float a = atan2(p.y, p.x);
                if (r > 1.0)
                    return half4(0, 0, 0, 0);

                // 펼쳐짐: 가운데에서 바깥으로 (테두리 쪽은 진행 끝에 그려짐)
                float reveal = smoothstep(_Progress * 1.05, _Progress * 1.05 - 0.08, r);

                float2 acc = 0;
                float ringsOn = _Emblem < 1.5 ? 1.0 : 0.0;
                float trisOn = _Emblem < 0.5 ? 1.0 : 0.0;
                float skullOn = _Emblem > 0.5 ? 1.0 : 0.0;
                float eyeGlow = 0;
                float skullFill = 0;
                if (skullOn > 0.5)
                {
                    float2 sk = skull(p / _SkullScale);
                    float d = sk.x * _SkullScale;
                    acc += lineGlow(abs(d)) * 1.1;
                    skullFill = (1.0 - smoothstep(-0.01, 0.0, d)) * 0.25;
                    eyeGlow = exp(-max(0.0, sk.y) * _SkullScale / 0.04) * (0.7 + 0.3 * sin(t * 6.0));
                }
                float2 ringAcc = 0;
                // 고리 세 겹
                ringAcc += lineGlow(abs(r - 0.96));
                ringAcc += lineGlow(abs(r - 0.8)) * 0.9;
                ringAcc += lineGlow(abs(r - 0.42)) * 0.8 * (1.0 - skullOn); // 해골이면 안쪽 고리 대신 해골
                // 룬 띠 (0.82 ~ 0.94): 짧은 조각들이 돌아감
                float band = step(0.83, r) * step(r, 0.93);
                float ra = (a / 6.2831853 + t * _Spin * 0.25) * _Runes;
                float cell = floor(ra);
                float fr = frac(ra);
                float on = step(0.35, hash11(cell)) * step(0.15, fr) * step(fr, 0.75);
                float tall = lerp(0.84, 0.92, hash11(cell + 7.0));
                ringAcc += float2(band * on * step(r, tall), band * on * 0.35);
                // 겹친 두 삼각형 (서로 반대로 돎)
                acc += lineGlow(triDist(r, a, 0.8, t * _Spin)) * 0.85 * step(r, 0.81) * trisOn;
                acc += lineGlow(triDist(r, a, 0.8, -t * _Spin + 1.0471976)) * 0.85 * step(r, 0.81) * trisOn;
                // 안쪽 작은 고리의 점들 (해골이면 해골 둘레 점 고리)
                float dots = step(0.6, frac((a / 6.2831853 - t * _Spin * 0.5) * 12.0));
                ringAcc += float2(0, exp(-abs(r - (skullOn > 0.5 ? 0.66 : 0.32)) / 0.02) * dots * 0.6);
                acc += ringAcc * ringsOn;

                // 불꽃처럼 일렁이는 밝기 + 바닥에 깔린 옅은 빛
                float flick = 0.75 + 0.5 * vnoise(float2(a * 3.0 + t * 2.0, r * 6.0 - t * 3.0));
                float floorGlow = (1.0 - r) * 0.18 * ringsOn;

                float core = saturate(acc.x);
                float glow = saturate(acc.y * 0.6 + floorGlow + skullFill);
                half3 col = _ColorGlow.rgb * glow + _ColorCore.rgb * core + _ColorEye.rgb * eyeGlow * 1.5;
                float light = saturate(core + glow + eyeGlow) * flick;
                if (_DarkAlpha > 0.001)
                {
                    // 어둡게 깔고 그 위에 빛 (보통 알파 섞기): 안쪽이 진하고 가장자리로 옅게 + 연기처럼 얼룩
                    float smoke = 0.6 + 0.4 * vnoise(float2(a * 2.0 - t * 0.8, r * 4.0 + t * 0.5));
                    float dark = _DarkAlpha * smoke * (1.0 - smoothstep(0.75, 1.0, r)) * ringsOn;
                    float lit = saturate(light * _Intensity);
                    half3 c = lerp(_DarkColor.rgb, saturate(col / max(0.001, light)), lit);
                    float al = saturate(dark + lit) * reveal * _Fade;
                    return half4(c, al) * input.color;
                }
                float alpha = light * reveal * _Intensity * _Fade;
                return half4(col, saturate(alpha)) * input.color;
            }
            ENDHLSL
        }
    }
}
