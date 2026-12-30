// 캐릭터 몸에 묻은 먹물(CharacterInk)을 그린다. 얼룩이 아닌 곳은 버려 원래 재질이 보인다.
// 얼룩은 중심에서 축 방향으로 벌어진 원뿔이 표면과 만나는 자리이고, 테두리를 둥글게 울퉁불퉁하게 하고 아래로 조금 흘러내리게 한다
Shader "ZooFight/InkStain"
{
    Properties
    {
        _Color ("Color", Color) = (0.20, 0.12, 0.34, 1)
        _ShadeColor ("Shade Color", Color) = (0.125, 0.075, 0.225, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+5" }
        Pass
        {
            Name "InkStain"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite Off
            ZTest LEqual
            // 같은 메시를 한 번 더 그리므로 카메라 쪽으로 조금 당긴다
            Offset -1, -1

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            #define MAX_INK 56

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half4 _ShadeColor;
                float4 _InkCenter[MAX_INK];     // xyz 중심, w 닿는 거리
                float4 _InkAxis[MAX_INK];       // xyz 방향, w 크기(라디안)
                float4 _InkDown[MAX_INK];       // xyz 아래쪽, w 모양을 다르게 하는 값
                int _InkCount;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float inside = -1.0;
                half tone = 1.0;
                for (int i = 0; i < _InkCount; i++)
                {
                    float3 offset = input.positionWS - _InkCenter[i].xyz;
                    float dist = length(offset);
                    if (dist > _InkCenter[i].w || _InkAxis[i].w <= 0.0) continue;

                    float3 axis = _InkAxis[i].xyz;
                    float3 dir = offset / max(dist, 0.0001);
                    float angle = acos(clamp(dot(dir, axis), -1.0, 1.0));
                    // 테두리가 가장 멀리 나가는 곳보다 밖이면 볼 필요가 없다
                    if (angle > _InkAxis[i].w * 2.4) continue;
                    float3 around = normalize(dir - axis * dot(dir, axis) + 0.00001);
                    float3 down = normalize(_InkDown[i].xyz - axis * dot(_InkDown[i].xyz, axis) + 0.00001);
                    float turn = atan2(dot(cross(axis, down), around), dot(down, around));
                    float seed = _InkDown[i].w;
                    float edge = 1.0 + 0.14 * sin(turn * 2.0 + seed * 1.7) + 0.13 * sin(turn * 4.0 + seed) + 0.12 * sin(turn * 7.0 + seed * 2.3);
                    edge += 0.6 * pow(saturate(cos(turn)), 14.0) + 0.35 * pow(saturate(cos(turn - 0.75)), 24.0);
                    float depth = _InkAxis[i].w * edge - angle;
                    if (depth <= 0.0) continue;
                    // 얼룩마다 농도를 세 단계로 다르게 한다. 겹치면 작은 얼룩(뒤 순서)이 위에 보인다
                    inside = depth;
                    tone = 0.55 + 0.55 * floor(frac(seed * 7.31) * 3.0);
                }
                clip(inside);

                Light light = GetMainLight();
                half lit = step(0.0, dot(normalize(input.normalWS), light.direction));
                return half4(lerp(_ShadeColor.rgb, _Color.rgb, lit) * tone, 1.0);
            }
            ENDHLSL
        }
    }
}
