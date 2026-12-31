// The sea: moving waves, wind ripples, the reflected sky, light through the crests, foam and shadows.
Shader "SailSim/Sea"
{
    Properties
    {
        _Deep ("Deep water", Color) = (0.015, 0.13, 0.22, 1)
        _Lit ("Light through the crests", Color) = (0.05, 0.42, 0.42, 1)
        _Foam ("Foam", Color) = (0.9, 0.95, 0.97, 1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry+10" }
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
            #include "SeaWaves.cginc"

            half4 _Deep, _Lit, _Foam;
            sampler2D _SeaNoise; // Slopes in red and green, foam in blue, clouds in alpha.
            float4 _SeaWind;     // Direction the wind blows to (x, z), knots, metres the ripples have moved.
            float4 _SeaBoat;     // Position (x, z), heading as (sin, cos).
            float _SeaBoatSpeed;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 world : TEXCOORD0;
                SHADOW_COORDS(1)
            };

            v2f vert (appdata_base v)
            {
                v2f o;
                float3 world = mul(unity_ObjectToWorld, v.vertex).xyz;
                world.y = SeaWave(world.xz, length(v.vertex.xz), 0.045).z;
                o.world = world;
                o.pos = mul(UNITY_MATRIX_VP, float4(world, 1));
                TRANSFER_SHADOW(o);
                return o;
            }

            // Same outline as CruiserModel.HalfBeam, a little narrower at the waterline.
            float HullHalfBeam(float z)
            {
                float aft = lerp(1.6, 1.3, pow(saturate((-0.8 - z) / 4.3), 1.8));
                float fore = 1.6 * pow(saturate(1 - pow(saturate((z + 0.8) / 5.95), 2.1)), 0.8);
                return z < -0.8 ? aft : fore;
            }

            half4 frag (v2f i) : SV_Target
            {
                float2 p = i.world.xz;
                float2 toBoat = p - _SeaBoat.xy;
                float2 local = float2(toBoat.x * _SeaBoat.w - toBoat.y * _SeaBoat.z, dot(toBoat, _SeaBoat.zw));
                float beam = HullHalfBeam(local.y);
                bool alongside = local.y > -5.1 && local.y < 5.1;
                // No water inside the hull.
                if (alongside && abs(local.x) < beam - 0.45) discard;

                float3 toEye = _WorldSpaceCameraPos - i.world;
                float distance = length(toEye);
                float3 view = toEye / distance;
                float knots = _SeaWind.z;
                float breeze = saturate(knots / 25);

                float4 wave = SeaWave(p, distance, 0.012);
                // Ripples of three sizes, drifting downwind at different speeds, stronger in patches.
                float2 drift = _SeaWind.xy * _SeaWind.w;
                float2 across = float2(-_SeaWind.y, _SeaWind.x);
                float2 r1 = tex2D(_SeaNoise, (p - drift * 0.7) / 23.0).rg * 2 - 1;
                float2 r2 = tex2D(_SeaNoise, (p.yx - drift.yx * 0.45 + across * _SeaWind.w * 0.1) / 7.3).gr * 2 - 1;
                float2 r3 = tex2D(_SeaNoise, (p - drift * 0.25) / 2.1).rg * 2 - 1;
                float patches = tex2D(_SeaNoise, (p - drift * 1.4) / 210.0).a;
                float strength = (0.12 + 0.5 * breeze) * lerp(0.6, 1.35, patches) * lerp(0.45, 1, SeaShelter(p));
                float2 slope = wave.xy + (r1 * 0.35 + r2 * 0.4 + r3 * 0.35) * strength;
                float3 normal = normalize(float3(-slope.x, 1, -slope.y));

                float rough = (0.25 + 0.75 * breeze) * saturate(distance / 250);
                float facing = saturate(dot(normal, view));
                // Seen from low down, a rough sea hides its mirror-like backs behind the crests.
                float mirror = 0.02 + 0.98 * pow(1 - max(facing, 0.17 * rough), 5);
                float3 bounce = reflect(-view, normal);
                bounce.y = abs(bounce.y) + 0.03 + 0.12 * rough;
                half4 probe = UNITY_SAMPLE_TEXCUBE_LOD(unity_SpecCube0, normalize(bounce), 0.5 + 2 * rough);
                half3 sky = DecodeHDR(probe, unity_SpecCube0_HDR);

                float3 light = normalize(_WorldSpaceLightPos0.xyz);
                half shadow = SHADOW_ATTENUATION(i);
                half3 ambient = ShadeSH9(half4(0, 1, 0, 1));
                half3 sun = _LightColor0.rgb * saturate(light.y * 1.5) * lerp(0.45, 1, shadow);
                half3 daylight = ambient + sun * 0.75;

                half3 body = _Deep.rgb * daylight;
                float crest = saturate(wave.w * 2.2 + 0.25);
                float through = pow(saturate(dot(view, -normalize(light + normal * 0.5))), 3);
                body += _Lit.rgb * daylight * crest * (0.12 + 0.35 * pow(facing, 2)) + _Lit.rgb * sun * through * crest * 0.7;
                half3 color = lerp(body, sky, mirror);

                float3 halfway = normalize(light + view);
                float shine = saturate(dot(normal, halfway));
                float tight = lerp(520, 90, saturate(distance / 180));
                color += _LightColor0.rgb * shadow * (pow(shine, tight) * 1.6 + pow(shine, 40) * 0.06) * saturate(light.y * 8);

                // Foam: whitecaps on the steepest crests once it blows, and along the hull.
                float bubbles = tex2D(_SeaNoise, (p - drift * 0.06) / 5.1).b * 0.6 + tex2D(_SeaNoise, (p + drift * 0.04) / 1.7).b * 0.4;
                float windy = saturate((knots - 8) / 22);
                float limit = lerp(0.42, 0.2, windy);
                float caps = smoothstep(limit, limit + 0.16, wave.w * lerp(0.5, 1.5, patches)) * windy;
                float streak = smoothstep(0.72 - 0.3 * caps, 0.95 - 0.35 * caps, bubbles) * saturate(caps * 2);
                float speed = saturate(_SeaBoatSpeed / 3.5);
                float gap = length(max(float2(abs(local.x) - beam, abs(local.y) - 5.1), 0));
                float reach = (0.12 + 0.55 * speed) * (0.5 + saturate((3.5 - local.y) / 8));
                float hull = saturate(1 - gap / reach) * (0.2 + 0.8 * speed);
                float edge = hull * smoothstep(0.62 - 0.45 * hull, 0.85 - 0.35 * hull, bubbles);
                float foam = saturate(streak + edge) * saturate(1.4 - distance / 700);
                color = lerp(color, _Foam.rgb * (ambient + sun * 0.8), foam * 0.9);
                return half4(color, 1);
            }
            ENDCG
        }

        // Also gives the camera the depth that it needs to draw shadows on the water.
        Pass
        {
            Tags { "LightMode"="ShadowCaster" }
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "SeaWaves.cginc"

            float4 vert (appdata_base v) : SV_POSITION
            {
                float3 world = mul(unity_ObjectToWorld, v.vertex).xyz;
                world.y = SeaWave(world.xz, length(v.vertex.xz), 0.045).z;
                return mul(UNITY_MATRIX_VP, float4(world, 1));
            }

            half4 frag () : SV_Target { return 0; }
            ENDCG
        }
    }
}
