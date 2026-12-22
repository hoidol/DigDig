// (2026-12-22 사용자) 가디언 쉴드 방벽: 사각형(Full Rect 스프라이트) 안에 그리는 육각 무늬 보호막
//   원(반경 1 = 사각형 가장자리) 안쪽은 옅고 가장자리(테두리)가 밝음, 육각 무늬가 천천히 맥박치고 아래 → 위로 빛 띠가 훑고 지나감
//   _Arc < 180이면 +x 쪽 부채꼴만 (방패 돌진 앞 막), _Progress·_Fade = FxSweep으로 한 번 튀는 효과(막힘 파문)에도 씀 (_Progress = 크기 0 → 1)
//   섞기 = 보통 알파 (풀밭 위에서도 황금색 유지)
Shader "Slime/SpriteBarrier"
{
    Properties
    {
        _MainTex ("Sprite Texture", 2D) = "white" {}
        _ColorRim ("Rim (테두리)", Color) = (1, 0.93, 0.6, 1)
        _ColorFill ("Fill (안쪽)", Color) = (1, 0.7, 0.2, 1)
        _ColorHex ("Hex (무늬)", Color) = (1, 0.85, 0.4, 1)
        _Fill ("Fill Alpha", Range(0,1)) = 0.12
        _RimWidth ("Rim Width", Range(0.01,0.6)) = 0.16
        _HexScale ("Hex Scale", Float) = 7
        _HexLine ("Hex Line", Range(0.01,0.3)) = 0.08
        _HexAlpha ("Hex Alpha", Range(0,1)) = 0.45
        _ScanSpeed ("Scan Speed", Float) = 0.7
        _Arc ("Arc (반각, 도)", Range(5,180)) = 180
        _Progress ("Progress (크기)", Range(0,1)) = 1
        _Fade ("Fade", Range(0,1)) = 1
        _Intensity ("Intensity", Range(0,3)) = 1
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
                half4 _ColorRim, _ColorFill, _ColorHex;
                half _Fill, _RimWidth, _HexLine, _HexAlpha, _Intensity;
                float _HexScale, _ScanSpeed, _Arc, _Progress, _Fade;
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

            // 육각 격자: x = 칸 가장자리까지 거리(0 = 선 위), yz = 칸 번호
            float3 hexGrid(float2 p)
            {
                const float2 s = float2(1.0, 1.7320508);
                float4 c = floor(float4(p, p - float2(0.5, 1.0)) / s.xyxy) + 0.5;
                float4 h = float4(p - c.xy * s, p - (c.zw + 0.5) * s);
                float4 hc = dot(h.xy, h.xy) < dot(h.zw, h.zw) ? float4(h.xy, c.xy) : float4(h.zw, c.zw + 0.5);
                float2 a = abs(hc.xy);
                float edge = 0.5 - max(dot(a, s * 0.5), a.x);
                return float3(edge, hc.zw);
            }

            half4 frag(Varyings input) : SV_Target
            {
                float t = _Time.y;
                float2 p = (input.uv - 0.5) * 2.0;
                float size = max(0.001, _Progress);
                float2 q = p / size;
                float r = length(q);
                if (r > 1.0)
                    return half4(0, 0, 0, 0);

                // 부채꼴 (+x 중심, 반각 _Arc), 가장자리 부드럽게
                float ang = degrees(abs(atan2(q.y, q.x)));
                float arcMask = 1.0 - smoothstep(_Arc - 15.0, _Arc, ang);
                if (_Arc >= 179.0)
                    arcMask = 1.0;

                // 테두리: 바깥으로 갈수록 밝게 (구 느낌)
                float rim = smoothstep(1.0 - _RimWidth, 1.0, r) * (1.0 - smoothstep(0.97, 1.0, r) * 0.6);
                float edgeAA = 1.0 - smoothstep(0.985, 1.0, r);

                // 육각 무늬 (구 표면처럼 가장자리로 갈수록 촘촘해 보이게 살짝 휨)
                float2 hp = q * (1.0 + r * r * 0.35) * _HexScale;
                float3 hx = hexGrid(hp);
                float line_ = 1.0 - smoothstep(0.0, _HexLine, hx.x);
                float cellRand = hash21(hx.yz);
                float pulse = 0.5 + 0.5 * sin(t * 2.5 + cellRand * 6.2831);
                float cellGlow = pow(pulse, 6.0) * 0.35; // 가끔 칸 하나가 빛남

                // 아래 → 위로 훑는 빛 띠
                float scanY = frac(t * _ScanSpeed) * 2.6 - 1.3;
                float scan = exp(-abs(q.y - scanY) * 7.0);

                float hexA = (line_ * (0.35 + 0.65 * r) + cellGlow * (1.0 - line_)) * _HexAlpha * (0.6 + scan * 0.8);
                float a = (_Fill + rim * 0.9 + hexA + scan * 0.12) * edgeAA * arcMask;

                half3 col = _ColorFill.rgb;
                col = lerp(col, _ColorHex.rgb, saturate(hexA * 2.0));
                col = lerp(col, _ColorRim.rgb, saturate(rim + scan * 0.5));

                return half4(col, saturate(a * _Intensity * _Fade)) * input.color;
            }
            ENDHLSL
        }
    }
}
