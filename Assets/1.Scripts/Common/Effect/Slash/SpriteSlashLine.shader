// (2026-12-22 사용자) 드래곤 슬레이어 "붉은 빛(날카로운 칼)": 사각형(Full Rect 스프라이트) 안에 그리는 곧은 칼자국 한 줄
//   UV x 0→1 = 베는 방향 (왼쪽에서 오른쪽으로 그어짐), y 0.5 = 가운데 선. 양끝이 바늘처럼 가늘고 가운데가 두꺼움, 흰 날 + 붉은 빛
//   _Progress 0→1 = 칼끝이 왼쪽 → 오른쪽으로 그어짐, _Fade = 사라짐 (FxSweep 스크립트가 넣음)
//   섞기 = 보통 알파 (붉은색 유지)
Shader "Slime/SpriteSlashLine"
{
    Properties
    {
        _MainTex ("Sprite Texture", 2D) = "white" {}
        _ColorEdge ("Edge (날)", Color) = (1, 0.95, 0.92, 1)
        _ColorBody ("Body (칼빛)", Color) = (0.95, 0.06, 0.1, 1)
        _Progress ("Progress", Range(0,1)) = 1
        _Fade ("Fade", Range(0,1)) = 1
        _Core ("Core Width (0~0.5)", Range(0.005,0.5)) = 0.06
        _Glow ("Glow Width (0~0.5)", Range(0.01,0.5)) = 0.3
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
                half4 _ColorEdge, _ColorBody;
                float _Progress, _Fade;
                half _Core, _Glow, _Intensity;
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

            half4 frag(Varyings input) : SV_Target
            {
                float x = input.uv.x;
                float y = abs(input.uv.y - 0.5) * 2.0;        // 0 가운데 ~ 1 가장자리
                // 그어진 만큼만 (칼끝 = _Progress), 칼끝 근처가 가장 밝고 지나간 자리는 조금 옅게
                float drawn = 1.0 - smoothstep(_Progress - 0.02, _Progress + 0.005, x);
                float nearTip = exp(-max(0.0, _Progress - x) / 0.25);
                // 바늘 모양: 양끝 0, 가운데 1
                float thick = pow(saturate(sin(x * 3.14159)), 0.6);
                float core = 1.0 - smoothstep(_Core * thick * 0.6, _Core * thick, y);
                float glow = exp(-y / max(0.001, _Glow * thick)) * thick;
                half3 col = lerp(_ColorBody.rgb, _ColorEdge.rgb, saturate(core + nearTip * glow * 0.3));
                float a = saturate(core + glow * (0.55 + 0.45 * nearTip)) * drawn * _Intensity * _Fade;
                return half4(col, saturate(a)) * input.color;
            }
            ENDHLSL
        }
    }
}
