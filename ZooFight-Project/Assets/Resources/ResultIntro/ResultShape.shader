// 결과 연출(ResultEffects)의 파티클 도형을 텍스처 없이 그리는 셰이더.
// _Shape: 0 원, 1 고리, 2 별, 3 색종이(사각형), 4 부챗살 빛, 5 가운데가 밝은 빛, 6 커지는 빛 물결, 7 빛 알갱이, 8 십자 반짝임, 9 빗줄기, 10 얇은 물결
Shader "ZooFight/ResultShape"
{
    Properties
    {
        _Shape ("Shape", Float) = 0
        _Floor ("Floor Height", Float) = -1000
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("ZTest", Float) = 4
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off
        Lighting Off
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
                float height : TEXCOORD1;
            };

            float _Shape, _Floor;

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv * 2.0 - 1.0;
                o.color = v.color;
                // 바닥(_Floor)에 가까우면 흐려져 바닥과 만나는 선이 보이지 않게 한다
                o.height = mul(unity_ObjectToWorld, v.vertex).y - _Floor;
                return o;
            }

            // 거리 값이 0보다 크면 안쪽. 경계는 한 픽셀 폭으로 부드럽게 한다
            float Inside(float d)
            {
                return saturate(d / max(fwidth(d), 0.0001) + 0.5);
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float r = length(i.uv);
                float angle = atan2(i.uv.x, i.uv.y);
                float alpha;
                float white = 0.0;

                if (_Shape < 0.5)
                {
                    alpha = Inside(0.95 - r);
                }
                else if (_Shape < 1.5)
                {
                    // 바깥쪽이 진하고 안쪽으로 흐려지는 고리
                    alpha = Inside(0.97 - r) * smoothstep(0.62, 0.95, r);
                }
                else if (_Shape < 2.5)
                {
                    // 꼭짓점이 둥근 다섯 갈래 별
                    float wave = cos(angle * 5.0) * 0.5 + 0.5;
                    alpha = Inside(lerp(0.45, 0.95, wave * wave * 0.6 + wave * 0.4) - r);
                }
                else if (_Shape < 3.5)
                {
                    alpha = Inside(min(0.9 - abs(i.uv.x), 0.55 - abs(i.uv.y)));
                }
                else if (_Shape > 9.5)
                {
                    // 양쪽으로 풀리는 가는 물결
                    alpha = smoothstep(0.66, 0.86, r) * smoothstep(1.0, 0.86, r);
                }
                else if (_Shape > 8.5)
                {
                    // 양끝과 옆이 흐려지는 빗줄기. 늘인 파티클은 u가 길이 방향이다
                    float side = 1.0 - i.uv.y * i.uv.y;
                    alpha = side * smoothstep(1.0, 0.55, i.uv.x) * smoothstep(-1.0, -0.75, i.uv.x);
                }
                else if (_Shape > 7.5)
                {
                    // 가로세로로 가늘게 뻗는 반짝임
                    float2 p = abs(i.uv);
                    float cross = exp(-p.x * 22.0) * exp(-p.y * 3.0) + exp(-p.y * 22.0) * exp(-p.x * 3.0);
                    alpha = saturate(cross + 0.5 * exp(-r * r * 30.0)) * smoothstep(1.0, 0.5, r);
                    white = 0.7 * alpha;
                }
                else if (_Shape > 6.5)
                {
                    // 가운데만 밝고 둘레는 넓게 번져 경계가 보이지 않는 빛 알갱이
                    float core = exp(-r * r * 26.0);
                    alpha = saturate(0.85 * core + 0.4 * exp(-r * r * 5.0)) * smoothstep(1.0, 0.6, r);
                    white = 0.8 * core;
                }
                else if (_Shape > 5.5)
                {
                    // 안쪽은 옅은 막, 테두리는 양쪽으로 풀리는 얇은 띠
                    float rim = smoothstep(0.74, 0.9, r) * smoothstep(1.0, 0.9, r);
                    alpha = saturate(rim + 0.14 * smoothstep(0.3, 0.8, r) * smoothstep(1.0, 0.9, r));
                    white = 0.6 * smoothstep(0.88, 1.0, r);
                }
                else if (_Shape > 4.5)
                {
                    alpha = smoothstep(1.0, 0.0, r);
                }
                else
                {
                    float ray = smoothstep(-0.15, 0.15, sin(angle * 9.0));
                    // 가운데는 비워 그 자리에 있는 것이 보이게 한다
                    alpha = ray * smoothstep(1.0, 0.25, r) * smoothstep(0.04, 0.16, r);
                }
                return fixed4(lerp(i.color.rgb, 1.0, white), i.color.a * alpha * smoothstep(0.0, 0.6, i.height));
            }
            ENDCG
        }
    }
}
