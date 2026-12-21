// 수행자에게 보이는 블록 지시 아웃라인 (Commander.BuildPerformerMarker).
// 블록 메시를 한 번 더 그리되, 정점을 메시 중심에서 바깥쪽으로 월드 축마다 _Width만큼 밀어 키운 메시의 앞면을 그린다.
// 블록이 보이는 픽셀은 BlockOutlineMask가 먼저 스텐실에 표시하므로, 블록 윤곽 바로 바깥에만 남아
// 블록 모양(둥근 모서리 포함)에 틈 없이 붙고, 리본 같은 부속 메시가 있어도 블록 전체의 바깥 윤곽만 그려진다.
// 블록은 0°/90°로만 배치되므로 월드 축 기준으로 밀어도 면마다 두께가 같다.
// 바닥 쪽 테두리는 바닥에 묻히므로, 마스크가 블록 바닥에서 _Width 높이까지는 표시하지 않아 그 띠가 블록 위에 겹쳐 보인다
Shader "ZooFight/BlockOutline"
{
    Properties
    {
        _Color ("Color", Color) = (0.25, 0.92, 0.9, 1)
        _Width ("Width", Float) = 0.04
        _CenterOS ("Center (Object Space)", Vector) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+10" }
        Pass
        {
            Name "BlockOutline"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Back
            ZWrite On
            ZTest LEqual
            Stencil
            {
                Ref 64
                ReadMask 64
                Comp NotEqual
            }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Width;
                float4 _CenterOS;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 centerWS = TransformObjectToWorld(_CenterOS.xyz);
                positionWS += sign(positionWS - centerWS) * _Width;
                output.positionCS = TransformWorldToHClip(positionWS);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                return _Color;
            }
            ENDHLSL
        }
    }
}
