// 미니맵용 색 정리 셰이더. MinimapViewport가 맵 이미지에 쓴다.
// 위에서 찍은 맵의 주황 바닥과 갈색 블록은 색이 비슷해 작게 보면 구분되지 않으므로, 밝기와 색으로 나눠 정해진 색으로 다시 칠한다.
// 실제 맵의 재질은 바뀌지 않는다. 바닥 색, 블록 색, 둘레 벽 색에 속하지 않는 밝은 색(팀 블록 등)은 원래 색으로 남긴다
Shader "ZooFight/MinimapTone"
{
    Properties
    {
        [PerRendererData] _MainTex ("Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Floor ("Floor", Color) = (1,1,1,1)
        _Block ("Block", Color) = (0,0,0,1)
        _Edge ("Edge", Color) = (0,0,0,1)

        // UI Mask가 쓰는 값
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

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

            sampler2D _MainTex;
            fixed4 _Color, _Floor, _Block, _Edge;

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color * _Color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float3 source = tex2D(_MainTex, i.uv).rgb;
                // 구분 기준값은 화면에 보이는 색(감마) 기준이다
                float3 seen = source;
                #ifndef UNITY_COLORSPACE_GAMMA
                seen = LinearToGammaSpace(source);
                #endif

                float brightness = max(seen.r, max(seen.g, seen.b));
                float blueness = seen.b / max(seen.g, 0.01);

                float isOpen = smoothstep(0.36, 0.5, brightness);           // 밝으면 바닥, 어두우면 블록
                float isEdge = smoothstep(0.5, 0.58, blueness);             // 덜 노란 밝은 색은 둘레 벽
                float isOther = smoothstep(0.78, 0.9, blueness) * isOpen;   // 그 밖의 밝은 색은 그대로 둔다

                float3 col = lerp(_Block.rgb, lerp(_Floor.rgb, _Edge.rgb, isEdge), isOpen);
                col = lerp(col, source, isOther);
                return fixed4(col * i.color.rgb, i.color.a);
            }
            ENDCG
        }
    }
}
