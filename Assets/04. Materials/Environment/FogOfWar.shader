// 전장의 안개. 화면을 덮고, 깊이로 찾은 위치가 못 본 곳이면 가리고 본 곳이면 어둡게 한다. 하늘은 그대로 둔다.
// 안개 그림(_FogTex)과 맵의 영역(_FogArea)은 FogView가 정한다.
Shader "TowerDefense/FogOfWar"
{
    Properties
    {
        _ExploredColor ("본 곳 (알파가 어둡기)", Color) = (0.015, 0.025, 0.045, 0.62)
        _UnseenColor ("못 본 곳", Color) = (0.012, 0.018, 0.032, 1)
    }

    SubShader
    {
        // 반투명한 표시보다 먼저 그려, 그 표시는 어두워지지 않게 한다
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-400" "IgnoreProjector" = "True" }

        Pass
        {
            Name "FogOfWar"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE2D(_FogTex);
            SAMPLER(sampler_FogTex);
            // xy: 맵의 (0,0) 모서리, zw: 맵 크기의 역수
            float4 _FogArea;

            CBUFFER_START(UnityPerMaterial)
                half4 _ExploredColor;
                half4 _UnseenColor;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                // 꼭짓점이 곧 화면 좌표다
                output.positionCS = float4(input.positionOS.xy, 0.5, 1.0);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.positionCS.xy / _ScaledScreenParams.xy;
                float depth = SampleSceneDepth(uv);
            #if UNITY_REVERSED_Z
                if (depth <= 0.000001) discard;
            #else
                if (depth >= 0.999999) discard;
                depth = lerp(UNITY_NEAR_CLIP_VALUE, 1.0, depth);
            #endif
                float3 world = ComputeWorldSpacePosition(uv, depth, UNITY_MATRIX_I_VP);

                float2 area = (world.xz - _FogArea.xy) * _FogArea.zw;
                float darkness = 1.0;
                if (all(area >= 0.0) && all(area <= 1.0))
                {
                    darkness = SAMPLE_TEXTURE2D_LOD(_FogTex, sampler_FogTex, area, 0).r;
                }

                // 0은 보이는 곳, 0.5는 본 곳, 1은 못 본 곳
                half4 explored = half4(_ExploredColor.rgb, _ExploredColor.a * saturate(darkness * 2.0));
                return lerp(explored, _UnseenColor, saturate(darkness * 2.0 - 1.0));
            }
            ENDHLSL
        }
    }
}
