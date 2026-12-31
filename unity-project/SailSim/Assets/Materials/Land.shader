// Land, buildings, plants and moored boats: one colour for each vertex, windows, lamps and haze in the distance.
Shader "SailSim/Land"
{
    Properties
    {
        _Grain ("Roughness of the colour", Range(0, 1)) = 0.25
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdbase nolightmap nodirlightmap nodynlightmap novertexlight
            #include "UnityCG.cginc"
            #include "Lighting.cginc"
            #include "AutoLight.cginc"

            half _Grain;
            sampler2D _SeaNoise;
            float _NightLights;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                half4 color : COLOR;
                float4 detail : TEXCOORD0; // Windows across and up, kind, bobbing.
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 world : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float3 detail : TEXCOORD2;
                half4 color : COLOR;
                SHADOW_COORDS(3)
            };

            v2f vert (appdata v)
            {
                v2f o;
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                // Boats next to each other don't move together.
                o.world.y += step(0.001, v.detail.w) * 0.035 * sin(_Time.y * 1.3 + v.detail.w);
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.detail = v.detail.xyz;
                o.color = v.color;
                o.pos = mul(UNITY_MATRIX_VP, float4(o.world, 1));
                TRANSFER_SHADOW(o);
                return o;
            }

            half4 frag (v2f i) : SV_Target
            {
                float3 toEye = _WorldSpaceCameraPos - i.world;
                float distance = length(toEye);
                float3 normal = normalize(i.normal);
                half3 albedo = i.color.rgb;
                float2 across = i.world.xz + i.world.y * float2(0.7, 0.4);
                half grain = tex2D(_SeaNoise, across / 3.7).b * 0.5 + tex2D(_SeaNoise, across / 41.0).a * 0.5;
                albedo *= 1 + (grain - 0.5) * 2 * _Grain * i.color.a;

                half3 glow = 0;
                if (i.detail.z > 0)
                {
                    float2 cell = frac(i.detail.xy);
                    // From far away the windows blend into the wall instead of shimmering.
                    float2 width = fwidth(i.detail.xy) + 0.01;
                    float2 inside = smoothstep(0.24 - width, 0.24 + width, cell) * smoothstep(0.24 - width, 0.24 + width, 1 - cell);
                    float window = lerp(inside.x * inside.y, 0.25, saturate(max(width.x, width.y) * 2 - 0.5));
                    float2 which = floor(i.detail.xy);
                    float lit = step(0.68, frac(sin(dot(which, float2(12.9, 78.2)) + i.detail.z * 3.7) * 4375.5));
                    albedo = lerp(albedo, half3(0.12, 0.15, 0.18), window * 0.85);
                    glow = half3(1, 0.72, 0.38) * window * lit * _NightLights * 0.9;
                }
                else if (i.detail.z < 0) glow = i.color.rgb * _NightLights * 1.3;

                half3 light = ShadeSH9(half4(normal, 1)) +
                    _LightColor0.rgb * saturate(dot(normal, normalize(_WorldSpaceLightPos0.xyz))) * SHADOW_ATTENUATION(i);
                half3 color = albedo * light + glow;

                float3 view = -toEye / distance;
                view.y = max(view.y, 0.03);
                half3 sky = DecodeHDR(UNITY_SAMPLE_TEXCUBE_LOD(unity_SpecCube0, normalize(view), 3), unity_SpecCube0_HDR);
                return half4(lerp(color, sky, 0.85 * (1 - exp(-distance / 7000))), 1);
            }
            ENDCG
        }
    }
    Fallback "VertexLit"
}
