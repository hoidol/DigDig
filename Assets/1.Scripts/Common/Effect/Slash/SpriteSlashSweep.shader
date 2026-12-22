// (2026-12-22 사용자) 드래곤 슬레이어 "불느낌보다 붉은 빛(날카로운 칼)": 사각형(Full Rect 스프라이트) 안에 그리는 원형 칼빛 한 바퀴
//   가운데 = 사각형 가운데, 반경 1 = 사각형 가장자리. _Progress 0→1 동안 칼끝(흰 날)이 _Sweep 바퀴만큼 돌고, 지나간 자리에 붉은 칼빛이 남아 사라짐
//   _Progress·_Fade = FxSweep 스크립트가 시간에 따라 넣음 (MaterialPropertyBlock)
//   섞기 = 보통 알파 (더하기면 풀밭 위에서 노랗게 바뀜 → 붉은색 유지)
Shader "Slime/SpriteSlashSweep"
{
    Properties
    {
        _MainTex ("Sprite Texture", 2D) = "white" {}
        _ColorEdge ("Edge (날)", Color) = (1, 0.95, 0.92, 1)
        _ColorBody ("Body (칼빛)", Color) = (0.95, 0.06, 0.1, 1)
        _ColorDeep ("Deep (끝·안쪽)", Color) = (0.4, 0, 0.04, 1)
        _Progress ("Progress", Range(0,1.5)) = 1
        _Fade ("Fade", Range(0,1)) = 1
        _Sweep ("Sweep (바퀴)", Float) = 1
        _StartAngle ("Start Angle (도)", Float) = 0
        _Clockwise ("Clockwise", Float) = 1
        _Radius ("Band Outer (0~1)", Range(0.1,1)) = 0.95
        _Width ("Band Width (0~1)", Range(0.02,1)) = 0.35
        _Trail ("Trail (바퀴)", Range(0.02,2)) = 0.6
        _Streaks ("Streaks (결 수)", Float) = 70
        _Intensity ("Intensity", Range(0,3)) = 1.2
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
                half4 _ColorEdge, _ColorBody, _ColorDeep;
                float _Progress, _Fade, _Sweep, _StartAngle, _Clockwise;
                half _Radius, _Width, _Trail, _Streaks, _Intensity;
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

            // 각도 방향으로 촘촘한 결 (칼빛이 쓸고 간 자국)
            float streak(float a, float r)
            {
                float x = a * _Streaks;
                float i = floor(x);
                float f = frac(x);
                float h = hash11(i + floor(r * 7.0) * 13.1);
                float h2 = hash11(i + 1.0 + floor(r * 7.0) * 13.1);
                return lerp(h, h2, f * f * (3.0 - 2.0 * f));
            }

            half4 frag(Varyings input) : SV_Target
            {
                float2 p = (input.uv - 0.5) * 2.0;
                float r = length(p);
                // 0~1 바퀴 (시작 각에서 돌아가는 방향으로)
                float ang = atan2(p.y, p.x) / 6.2831853 - _StartAngle / 360.0;
                ang = _Clockwise > 0.5 ? -ang : ang;
                ang = frac(ang);

                float head = _Progress * _Sweep;              // 칼끝이 지나온 바퀴 수
                // 이 픽셀을 칼끝이 지나간 지 몇 바퀴 전인지 (여러 바퀴면 가장 최근)
                float behind = head - ang;
                if (behind < 0.0)
                    return half4(0, 0, 0, 0);
                if (behind >= 1.0 && _Sweep >= 0.999) // 한 바퀴를 넘어 계속 돌면 이음매 없이 이어서 (가장 최근에 지나간 기준)
                    behind = frac(behind);
                if (ang > _Sweep) // 한 바퀴보다 짧게 도는 칼빛은 그 밖을 안 그림

                    return half4(0, 0, 0, 0);

                float tail = saturate(1.0 - behind / _Trail);   // 1 = 칼끝, 0 = 꼬리 끝
                float tail2 = tail * tail;

                // 초승달 띠: 바깥 가장자리는 날카롭고 안쪽으로 부드럽게, 칼끝 쪽이 두꺼움
                float w = _Width * (0.25 + 0.75 * tail);
                float outer = _Radius;
                float inner = outer - w;
                float edgeOut = 1.0 - smoothstep(outer - 0.012, outer + 0.004, r);
                float edgeIn = smoothstep(inner, inner + w * 0.85, r);
                float band = edgeOut * edgeIn;

                // 바깥 날 (흰 선) + 칼끝 번쩍
                float blade = exp(-abs(r - (outer - 0.012)) / 0.012) * edgeOut;
                float tip = exp(-behind / 0.03);

                float s = streak(ang, r);
                float body = band * tail * (0.55 + 0.45 * s);

                half3 col = lerp(_ColorDeep.rgb, _ColorBody.rgb, saturate(tail * 1.4 + (r - inner) / max(w, 0.01) * 0.4));
                col = lerp(col, _ColorEdge.rgb, saturate(blade * tail2 * 1.5 + tip * band * 0.8)); // 흰 날은 칼끝 쪽만 (꼬리는 붉게 사라짐)

                float a = saturate(body * 1.8 + blade * tail2 * 1.6 + tip * band) * _Intensity * _Fade;
                return half4(col, saturate(a)) * input.color;
            }
            ENDHLSL
        }
    }
}
