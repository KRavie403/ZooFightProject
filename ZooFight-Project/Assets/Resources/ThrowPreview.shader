// 던질 경로의 띠와, 블록에 가린 바닥의 원 (ThrowPreview). 보이는 표면의 원은 ThrowRange가 그린다
Shader "ZooFight/ThrowPreview"
{
    Properties
    {
        _Disc ("Disc (0: path, 1: disc)", Float) = 0
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("ZTest", Float) = 8
        _Range ("Disc Radius (world)", Float) = 1
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off
        ZWrite Off
        ZTest [_ZTest]
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            float _Disc, _Range;

            v2f vert(appdata v)
            {
                v2f o;
                // 미니맵과 지시자 화면(직교 카메라)에는 그리지 않는다
                o.pos = unity_OrthoParams.w > 0.5 ? float4(0, 0, 0, 0) : UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 col = i.color;
                if (_Disc > 0.5)
                {
                    // 테두리(안쪽으로 부드럽게 번진다), 옅은 안쪽, 가운데 점
                    float d = length(i.uv) * _Range;
                    float aa = max(fwidth(d), 0.001);
                    float inside = 1.0 - smoothstep(_Range - aa, _Range, d);
                    float rim = min(0.06, _Range * 0.2);
                    float edge = 0.8 * smoothstep(_Range - rim - aa, _Range - rim, d);
                    float glow = 0.35 * pow(saturate(d / _Range), 6.0);
                    float spot = 1.0 - smoothstep(0.1, 0.1 + aa, d);
                    col.a *= inside * max(max(edge, spot * 0.85), 0.08 + glow) * 0.5;
                }
                else
                {
                    // 진한 가운데도 함께 벌어지고, 가장자리까지 경계 없이 옅어진다. 손 앞은 서서히 나타난다
                    float fade = 1.0 - smoothstep(0.45, 1.0, abs(i.uv.y));
                    // 꼭대기를 지나 내려가는 쪽은 옅게 해서, 겹쳐 보여도 앞뒤가 구분된다
                    float body = lerp(0.62, 0.36, smoothstep(0.3, 0.55, i.uv.x));
                    // 손에서 착지점으로 3초마다 천천히 흐르는 빛
                    float flow = 1.0 - saturate(abs(frac(i.uv.x * 0.7 - _Time.y / 3.0) - 0.5) / 0.22);
                    flow = flow * flow * (3.0 - 2.0 * flow);
                    col.a *= fade * body * (0.85 + 0.4 * flow) * smoothstep(0.0, 0.08, i.uv.x);
                    // 끝은 잘린 자국 없이 착지 원으로 스며든다
                    col.a *= 1.0 - 0.85 * smoothstep(0.93, 1.0, i.uv.x);
                }
                return col;
            }
            ENDCG
        }
    }
    Fallback Off
}
