// (2026-12-04) 쇼크웨이브 (화면 일그러짐 고리). 용사 센 스킬에만 (ShockWave.cs)
// 2D Renderer의 카메라 정렬 레이어 텍스처(_CameraSortingLayerTexture = OverDefault 레이어까지 그린 화면, Renderer2D 설정)를
// 고리 부분만 바깥쪽으로 밀어서 다시 그림 → 고리 밖은 알파 0 (안 그림)
// 사각형(스프라이트) 하나 = 쇼크웨이브 하나, uv 가운데 = 중심, uv 끝(0.5) = 최대 반경
//   _Radius   = 고리 위치 (0~1, 최대 반경 비율)  _Width = 고리 두께 (0~1)
//   _Strength = 밀어내는 정도 (화면 높이 비율)   _Brightness = 고리를 살짝 밝게
Shader "Slime/ShockWave"
{
    Properties
    {
        _MainTex ("Sprite Texture", 2D) = "white" {}
        _Radius ("Radius", Range(0,1)) = 0.5
        _Width ("Width", Range(0.01,1)) = 0.15
        _Strength ("Strength", Range(0,0.2)) = 0.03
        _Brightness ("Brightness", Range(0,1)) = 0.15
        _TintColor ("Tint", Color) = (1,1,1,1)
    }

    SubShader
    {
        Tags {"Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            #pragma vertex vert
            #pragma fragment frag

            TEXTURE2D(_CameraSortingLayerTexture);
            SAMPLER(sampler_CameraSortingLayerTexture);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half _Radius;
                half _Width;
                half _Strength;
                half _Brightness;
                half4 _TintColor;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float4 screenPos : TEXCOORD1;
                half4 color : COLOR;
            };

            Varyings vert(Attributes input)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS);
                o.uv = input.uv;
                o.screenPos = ComputeScreenPos(o.positionCS);
                o.color = input.color;
                return o;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float2 local = (input.uv - 0.5) * 2.0;        // -1 ~ 1
                float d = length(local);
                float band = 1.0 - saturate(abs(d - _Radius) / max(_Width, 0.001));
                band = band * band * (3.0 - 2.0 * band);      // smoothstep 모양
                band *= step(d, 1.0);
                if (band <= 0.001)
                    return half4(0, 0, 0, 0);

                float2 dir = d > 0.0001 ? local / d : float2(0, 0);
                float2 screenUV = input.screenPos.xy / input.screenPos.w;
                float aspect = _ScreenParams.y / max(_ScreenParams.x, 1.0);
                float2 offset = float2(dir.x * aspect, dir.y) * band * _Strength * input.color.a;
                half4 col = SAMPLE_TEXTURE2D(_CameraSortingLayerTexture, sampler_CameraSortingLayerTexture, screenUV - offset);
                col.rgb += _TintColor.rgb * band * _Brightness * input.color.a;
                col.a = saturate(band * 3.0) * input.color.a;
                return col;
            }
            ENDHLSL
        }
    }
}
