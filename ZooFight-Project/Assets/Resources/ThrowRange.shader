// 던진 아이템의 범위 원 (ThrowPreview). 상자를 그리면서 깊이 텍스처로 뒤에 있는 표면의 위치를 구해,
// _Center에서 거리가 _Range인 곳에 테두리를 그린다. 그래서 바닥, 벽, 블록 모서리를 따라 꺾인다
Shader "ZooFight/ThrowRange"
{
    Properties
    {
        _Tint ("Color (not gamma converted, same as the path vertex color)", Vector) = (1, 1, 1, 1)
        _Center ("Center (world)", Vector) = (0, 0, 0, 0)
        _Range ("Range (world)", Float) = 1
        _Contact ("Contact (world)", Vector) = (0, 0, 0, 0)
        _ContactRange ("Contact Dot Radius", Float) = 0.1
        _ContactGlow ("Glow Around Contact", Float) = 0
        _Body ("Player Position, Radius", Vector) = (0, 0, 0, 0)
        _Held ("Held Item Center, Radius", Vector) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "Queue"="Transparent-1" "RenderType"="Transparent" "IgnoreProjector"="True" }
        // 카메라가 상자 안에 있어도 그려지게 뒷면만 그린다
        Cull Front
        ZWrite Off
        ZTest Always
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct v2f
            {
                float4 pos : SV_POSITION;
                float4 screen : TEXCOORD0;
                float3 ray : TEXCOORD1;
            };

            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
            fixed4 _Tint;
            float4 _Center, _Contact, _Body, _Held;
            float _Range, _ContactRange, _ContactGlow;

            v2f vert(float4 vertex : POSITION)
            {
                v2f o;
                float3 world = mul(unity_ObjectToWorld, vertex).xyz;
                // 미니맵과 지시자 화면(직교 카메라)에는 그리지 않는다
                o.pos = unity_OrthoParams.w > 0.5 ? float4(0, 0, 0, 0) : UnityWorldToClipPos(world);
                o.screen = ComputeScreenPos(o.pos);
                o.ray = world - _WorldSpaceCameraPos;
                return o;
            }

            // d가 반지름 range, 두께 width인 테두리 안이면 1
            float ring(float d, float range, float width, float aa)
            {
                return smoothstep(range - width - aa, range - width, d) * (1.0 - smoothstep(range - aa, range, d));
            }

            float3 surfaceAt(float2 uv, float3 ray)
            {
                return _WorldSpaceCameraPos + ray * LinearEyeDepth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, uv));
            }

            // 이웃한 표면이 이 면에서 뒤로 꺾이거나 끊긴 정도 (0: 평평하다, 1: 모서리나 윤곽). 바닥과 벽이 만나는 안쪽 모서리는 0이다
            float bendTo(float3 surface, float3 normal, float3 neighbor)
            {
                float3 to = neighbor - surface;
                return smoothstep(0.35, 0.6, -dot(normal, to) / max(length(to), 0.0001));
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 uv = i.screen.xy / i.screen.w;
                float3 ray = i.ray / dot(i.ray, -UNITY_MATRIX_V[2].xyz);
                float3 surface = surfaceAt(uv, ray);

                // 윤곽선 굵기는 화면 높이에 비례한다
                float pixels = max(1.0, _ScreenParams.y / 540.0);
                float2 uvX = ddx(uv) * pixels, uvY = ddy(uv) * pixels;
                float3 rayX = ddx(ray) * pixels, rayY = ddy(ray) * pixels;
                float3 right = surfaceAt(uv + uvX, ray + rayX), left = surfaceAt(uv - uvX, ray - rayX);
                float3 up = surfaceAt(uv + uvY, ray + rayY), down = surfaceAt(uv - uvY, ray - rayY);
                // 양옆 중 같은 면에 있는(가까운) 쪽으로 면의 방향을 구한다
                float3 alongX = distance(right, surface) < distance(left, surface) ? right - surface : surface - left;
                float3 alongY = distance(up, surface) < distance(down, surface) ? up - surface : surface - down;
                float3 normal = normalize(cross(alongX, alongY));
                normal *= dot(normal, ray) > 0.0 ? -1.0 : 1.0;
                float outline = max(max(bendTo(surface, normal, right), bendTo(surface, normal, left)),
                                    max(bendTo(surface, normal, up), bendTo(surface, normal, down)));

                float d = distance(surface, _Center.xyz);
                float contact = distance(surface, _Contact.xyz);
                // 표면이 끊기는 윤곽에서 값이 튀어 선이 생기지 않게 제한한다
                float aa = clamp(fwidth(d), 0.001, 0.05);
                float contactAa = clamp(fwidth(contact), 0.001, 0.05);

                // 내 캐릭터와 손에 든 아이템에는 그리지 않는다
                float3 body = surface - _Body.xyz;
                clip(length(body.xz) < _Body.w && body.y > 0.05 && body.y < 1.0 ? -1 : 1);
                clip(distance(surface, _Held.xyz) - _Held.w);

                // 면은 원래 색이 보이게 옅게 칠하고, 범위는 테두리와 블록의 윤곽선으로 읽히게 한다.
                // 겹치는 곳이 하얗게 뜨지 않게 더하지 않고 큰 값을 쓴다
                float alpha = 0.09 + 0.12 * pow(saturate(d / _Range), 6.0);
                alpha = max(alpha, 0.09 + _ContactGlow * (1.0 - smoothstep(0.2, 1.5, contact)));
                alpha = max(alpha, 0.5 * outline);
                alpha = max(alpha, 0.6 * ring(d, _Range, min(0.055, _Range * 0.2), aa));
                alpha *= 1.0 - smoothstep(_Range - aa, _Range, d);
                alpha = max(alpha, 0.7 * (1.0 - smoothstep(_ContactRange, _ContactRange + contactAa, contact)));
                return fixed4(_Tint.rgb, _Tint.a * alpha);
            }
            ENDCG
        }
    }
    Fallback Off
}
