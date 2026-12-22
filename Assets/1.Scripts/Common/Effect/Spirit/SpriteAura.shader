// (2026-12-22 사용자) 검성의 자세 "망령처럼 오로라가 올라오는 느낌 (푸른빛)": 사각형(Full Rect 스프라이트) 안에 그리는 오로라 불꽃
//   아래(발밑)에서 위로 세로 결의 빛 커튼이 일렁이며 피어오르고, 위·양옆으로 갈수록 사라짐 (더하기 섞기 = 빛)
//   UV: x 0~1 가로, y 0 = 아래(발밑), 1 = 위
Shader "Slime/SpriteAura"
{
    Properties
    {
        _MainTex ("Sprite Texture", 2D) = "white" {}
        _ColorLow ("Color Low (아래)", Color) = (0.15, 0.45, 1, 1)
        _ColorHigh ("Color High (불꽃 끝)", Color) = (0.7, 0.95, 1, 1)
        _Intensity ("Intensity", Range(0,3)) = 1.3
        _Speed ("Rise Speed", Float) = 1.4
        _NoiseScale ("Noise Scale", Float) = 4
        _Columns ("Curtain Columns", Float) = 6
        _Width ("Width (0~1)", Range(0.1,1)) = 0.8
        _Height ("Height (0~1)", Range(0.1,1)) = 1
        _Cut ("Cut (끊김)", Range(0,1)) = 0.35
        [HideInInspector] _Color ("Tint", Color) = (1,1,1,1)
        [HideInInspector] _RendererColor ("RendererColor", Color) = (1,1,1,1)
    }

    SubShader
    {
        Tags {"Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Blend SrcAlpha One, One One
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
                half4 _ColorLow, _ColorHigh;
                half _Intensity;
                float _Speed, _NoiseScale, _Columns;
                half _Width, _Height, _Cut;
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
                return lerp(lerp(hash21(i), hash21(i + float2(1, 0)), u.x),
                            lerp(hash21(i + float2(0, 1)), hash21(i + float2(1, 1)), u.x), u.y);
            }

            float fbm(float2 p)
            {
                float v = 0.5 * vnoise(p);
                v += 0.25 * vnoise(p * 2.03 + 17.1);
                v += 0.125 * vnoise(p * 4.01 + 31.7);
                return v / 0.875;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float t = _Time.y;
                float2 uv = input.uv;
                float x = (uv.x - 0.5) * 2.0;      // -1 ~ 1
                float y = uv.y;                    // 0 아래 ~ 1 위

                // 모양: 가운데가 높고 양옆은 낮은 불꽃 덩어리 (발밑에서 시작)
                float side = abs(x) / _Width;
                float shapeTop = _Height * (1.0 - side * side * 0.7);
                float mask = saturate(1.0 - side) * smoothstep(0.0, 0.08, y);

                // 세로 결 커튼 (오로라): 가로로 촘촘한 노이즈가 위로 흐르며 일렁임
                float sway = sin(y * 5.0 + t * 1.7) * 0.12 + sin(y * 9.0 - t * 2.3) * 0.05;
                float curtain = fbm(float2((x + sway) * _Columns, y * 1.2 - t * _Speed * 0.6));
                // 위로 올라가는 불꽃 혀
                float tongue = fbm(float2(x * _NoiseScale, y * _NoiseScale * 0.7 - t * _Speed));
                float rise = (curtain * 0.6 + tongue * 0.6) - (y / max(shapeTop, 0.05)) * 0.55;
                float a = smoothstep(_Cut - 0.1, _Cut + 0.25, rise) * mask;

                // 위로 갈수록 밝은 끝 색, 결 안쪽은 진하게
                half3 col = lerp(_ColorLow.rgb, _ColorHigh.rgb, saturate(y * 1.3 + curtain * 0.4 - 0.2));
                col += _ColorHigh.rgb * pow(saturate(curtain * 1.4 - 0.5), 3.0) * 0.8; // 결 하이라이트

                return half4(col, saturate(a * _Intensity)) * input.color;
            }
            ENDHLSL
        }
    }
}
