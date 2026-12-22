// (2026-12-22 사용자) 망령을 "혼·불이 흩날리는 영혼"처럼 보이게 하는 스프라이트 셰이더 (네크로멘서 망령 소환)
//   - 몸이 위아래로 물결치듯 일렁임 (_Wobble)
//   - 몸 윤곽 위쪽으로 불꽃 혀가 피어오르며 흩날림 (_FlameHeight·_FlameSpeed, 노이즈로 끊김)
//   - 아래쪽(꼬리)은 노이즈로 부서지며 흩어짐 (_Erode)
//   - 윤곽 안쪽 빛 테두리 + 깜빡임 (_RimWidth·_GlowColor)
// 그림 = 스프라이트 Mesh Type Full Rect (불꽃이 윤곽 밖에 그려지려면), 한 장짜리 텍스처(아틀라스 X) 기준
// HitFlash.shader와 같은 URP 2D Unlit 구조 (LightMode 태그 없음)
Shader "Slime/SpriteSpirit"
{
    Properties
    {
        _MainTex ("Sprite Texture", 2D) = "white" {}
        [Header(Body)]
        _BodyTint ("Body Tint", Color) = (1, 0.95, 1, 1)
        _BodyAlpha ("Body Alpha", Range(0,1)) = 0.85
        _Wobble ("Wobble (UV)", Range(0,0.05)) = 0.012
        _WobbleSpeed ("Wobble Speed", Float) = 4
        _WobbleFreq ("Wobble Freq", Float) = 10
        [Header(Rim)]
        _GlowColor ("Glow Color", Color) = (0.75, 0.45, 1, 1)
        _RimWidth ("Rim Width (UV)", Range(0,0.03)) = 0.012
        _RimPower ("Rim Power", Range(0,3)) = 1.2
        _Flicker ("Flicker", Range(0,1)) = 0.25
        [Header(Flame)]
        _FlameColor ("Flame Color", Color) = (0.55, 0.2, 1, 1)
        _FlameTipColor ("Flame Tip Color", Color) = (1, 0.85, 1, 1)
        _FlameGlow ("Flame Brightness", Range(1,3)) = 1.8
        _FlameHeight ("Flame Height (UV)", Range(0,0.4)) = 0.14
        _FlameSpeed ("Flame Speed", Float) = 1.6
        _FlameAlpha ("Flame Alpha", Range(0,1)) = 0.85
        _NoiseScale ("Noise Scale", Float) = 7
        _FlameCut ("Flame Cut (끊김)", Range(0,1)) = 0.42
        [Header(Tail)]
        _Erode ("Tail Erode", Range(0,1)) = 0.6
        _ErodeHeight ("Tail Height (UV)", Range(0,1)) = 0.4
        [HideInInspector] _Color ("Tint", Color) = (1,1,1,1)
        [HideInInspector] _RendererColor ("RendererColor", Color) = (1,1,1,1)
    }

    SubShader
    {
        Tags {"Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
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
                half4 _BodyTint;
                half _BodyAlpha;
                float _Wobble, _WobbleSpeed, _WobbleFreq;
                half4 _GlowColor;
                float _RimWidth;
                half _RimPower, _Flicker;
                half4 _FlameColor, _FlameTipColor;
                float _FlameHeight, _FlameSpeed;
                half _FlameAlpha, _FlameGlow;
                float _NoiseScale;
                half _FlameCut, _Erode;
                float _ErodeHeight;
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

            float hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float vnoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                float a = hash21(i);
                float b = hash21(i + float2(1, 0));
                float c = hash21(i + float2(0, 1));
                float d = hash21(i + float2(1, 1));
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            float fbm(float2 p)
            {
                float v = 0.5 * vnoise(p);
                v += 0.25 * vnoise(p * 2.03 + 17.1);
                v += 0.125 * vnoise(p * 4.01 + 31.7);
                return v / 0.875;
            }

            half SampleA(float2 uv)
            {
                // 텍스처 밖(Clamp 가장자리)은 투명으로
                float2 inside = step(0.0, uv) * step(uv, 1.0);
                return SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv).a * inside.x * inside.y;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float t = _Time.y;
                float2 uv = input.uv;

                // 몸 일렁임 (위로 갈수록 덜)
                float wob = sin(uv.y * _WobbleFreq + t * _WobbleSpeed) * _Wobble;
                float2 buv = uv + float2(wob, 0);
                half4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, buv);
                tex.a *= step(0.0, buv.x) * step(buv.x, 1.0);

                // 노이즈 (위로 흐름)
                float n = fbm(uv * _NoiseScale + float2(0, -t * _FlameSpeed));
                float n2 = fbm(uv * _NoiseScale * 1.7 + float2(t * 0.3, -t * _FlameSpeed * 1.4) + 9.3);

                // 꼬리(아래쪽) 부서짐
                float tail = saturate((_ErodeHeight - uv.y) / max(_ErodeHeight, 0.001)); // 0 = 위, 1 = 맨 아래
                float erodeMask = lerp(1.0, smoothstep(0.4, 0.62, n2 + (1.0 - tail) * 0.3), saturate(tail * _Erode * 1.4));
                half bodyA = tex.a * erodeMask;

                // 윤곽 빛 (주변 4방향 알파가 비면 테두리)
                half aL = SampleA(buv + float2(-_RimWidth, 0));
                half aR = SampleA(buv + float2(_RimWidth, 0));
                half aU = SampleA(buv + float2(0, _RimWidth));
                half aD = SampleA(buv + float2(0, -_RimWidth));
                half rim = saturate(tex.a - min(min(aL, aR), min(aU, aD))) * _RimPower;
                half flick = 1.0 + (vnoise(float2(t * 6.0, 3.1)) - 0.5) * 2.0 * _Flicker;

                // 불꽃: 몸 윤곽을 아래로 끌어 내린 자리(= 몸 위쪽)에서 피어오름, 노이즈로 혀 모양
                half flame = 0;
                [unroll] for (int i = 1; i <= 6; i++)
                {
                    float k = i / 6.0;
                    float sway = (vnoise(float2(uv.y * 6.0 - t * 2.0, k * 4.0)) - 0.5) * _FlameHeight * 0.6 * k;
                    flame += SampleA(buv - float2(sway, k * _FlameHeight)) * (1.0 - k * 0.8);
                }
                flame = saturate(flame / 2.0);
                flame *= smoothstep(_FlameCut, _FlameCut + 0.22, n);
                flame *= (1.0 - tex.a * 0.9); // 몸 밖(위)만
                half3 flameCol = lerp(_FlameColor.rgb, _FlameTipColor.rgb, saturate(n2 * 1.4 - 0.3)) * _FlameGlow;

                // 합치기: 몸(빛 테두리 포함) 위에 불꽃
                half3 bodyCol = tex.rgb * _BodyTint.rgb;
                bodyCol = lerp(bodyCol, _GlowColor.rgb * 1.3, saturate(rim) * 0.8) * flick;
                half bA = bodyA * _BodyAlpha;
                half fA = flame * _FlameAlpha * flick;
                half outA = bA + fA * (1.0 - bA);
                half3 outRGB = (bodyCol * bA + flameCol * fA * (1.0 - bA)) / max(outA, 0.001);

                half4 c = half4(outRGB, outA) * input.color;
                return c;
            }
            ENDHLSL
        }
    }
}
