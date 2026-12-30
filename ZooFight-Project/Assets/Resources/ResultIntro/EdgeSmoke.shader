// 결과 연출(ResultIntro)에서 화면 가장자리에 일렁이는 연기. 화면을 덮는 UI Image에 쓴다.
// 색과 전체 불투명도는 Image의 색으로 정한다. 길이는 화면 높이에 대한 비율이다
Shader "ZooFight/EdgeSmoke"
{
    Properties
    {
        // 쓰지 않지만 UI Image가 찾으므로 둔다
        [HideInInspector] _MainTex ("Texture", 2D) = "white" {}
        _Edge ("Edge Width", Float) = 0.07
        _Corner ("Corner Width", Float) = 0.2
        _Speed ("Speed", Float) = 0.22
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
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

            float _Edge, _Corner, _Speed;

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }

            float Hash(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float Noise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x),
                    lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), f.x), f.y);
            }

            float Smoke(float2 p)
            {
                return Noise(p) * 0.55 + Noise(p * 2.1 + 7.3) * 0.3 + Noise(p * 4.3 + 19.1) * 0.15;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float aspect = _ScreenParams.x / _ScreenParams.y;
                float2 p = float2(i.uv.x * aspect, i.uv.y);
                // 가로와 세로 가장자리까지의 거리
                float2 edge = float2(min(p.x, aspect - p.x), min(p.y, 1.0 - p.y));

                // 연기 결을 한 번 더 비틀어 뭉게뭉게 흐르게 한다
                float time = _Time.y * _Speed;
                float2 bend = float2(Smoke(p * 2.6 + float2(0.0, -time)), Smoke(p * 2.6 + float2(5.2, time)));
                float smoke = Smoke(p * 3.4 + bend * 1.6 + float2(time * 0.5, -time * 1.3));

                // 모서리로 갈수록 두꺼워진다
                float corner = smoothstep(0.55, 0.0, max(edge.x, edge.y));
                float width = lerp(_Edge, _Corner, corner) * lerp(0.35, 1.7, smoke);
                float inside = saturate(1.0 - min(edge.x, edge.y) / width);
                float alpha = inside * inside * (3.0 - 2.0 * inside) * lerp(0.55, 1.15, smoke);

                // 가장자리의 짙은 곳은 조금 밝게
                fixed3 color = lerp(i.color.rgb, 1.0, 0.3 * smoke * inside);
                return fixed4(color, saturate(alpha) * i.color.a);
            }
            ENDCG
        }
    }
}
