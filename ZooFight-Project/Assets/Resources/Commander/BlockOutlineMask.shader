// 블록 지시 아웃라인(BlockOutline)보다 먼저 그려, 블록이 보이는 픽셀을 스텐실에 표시한다 (색은 쓰지 않는다).
// 아웃라인은 표시되지 않은 픽셀에만 그려져 블록 전체의 바깥 윤곽만 남는다.
// 블록 바닥(_BottomY)에서 _Width 높이까지는 표시하지 않아 바닥 띠가 블록 위에 겹쳐 보인다
Shader "ZooFight/BlockOutlineMask"
{
    Properties
    {
        _Width ("Width", Float) = 0.04
        _BottomY ("Block Bottom (World Y)", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+9" }
        Pass
        {
            Name "BlockOutlineMask"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Back
            ZWrite Off
            ZTest LEqual
            // 같은 메시를 한 번 더 그리므로 깊이 오차로 가려지지 않게 카메라 쪽으로 조금 당긴다
            Offset -1, -1
            ColorMask 0
            Stencil
            {
                Ref 64
                WriteMask 64
                Comp Always
                Pass Replace
            }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Width;
                float _BottomY;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                if (input.positionWS.y < _BottomY + _Width)
                {
                    discard;
                }
                return 0;
            }
            ENDHLSL
        }
    }
}
