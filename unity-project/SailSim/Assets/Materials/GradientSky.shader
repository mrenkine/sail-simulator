// Sky blended from horizon to zenith, with the sun and its glow. DayNight sets the colours.
Shader "SailSim/Gradient Sky"
{
    Properties
    {
        _Zenith ("Zenith", Color) = (0.16, 0.36, 0.68, 1)
        _Horizon ("Horizon", Color) = (0.7, 0.82, 0.92, 1)
        _Ground ("Below the horizon", Color) = (0.2, 0.3, 0.4, 1)
        _Glow ("Glow around the sun", Color) = (0.3, 0.25, 0.15, 1)
        _Disk ("Sun disk", Color) = (1, 0.95, 0.85, 1)
        _CloudLight ("Clouds in the light", Color) = (1, 1, 1, 1)
        _CloudShade ("Clouds in the shade", Color) = (0.6, 0.65, 0.72, 1)
        _CloudCover ("Cloud cover", Range(0, 1)) = 0.3
        _SunDirection ("Direction to the sun", Vector) = (0, 1, 0, 0)
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            half4 _Zenith, _Horizon, _Ground, _Glow, _Disk, _CloudLight, _CloudShade;
            float4 _SunDirection;
            float _CloudCover;
            sampler2D _SeaNoise;
            float4 _SeaWind;

            float Cloud(float2 uv)
            {
                return tex2Dlod(_SeaNoise, float4(uv, 0, 0)).a * 0.7 + tex2Dlod(_SeaNoise, float4(uv * 3.7 + 0.31, 0, 0)).a * 0.3;
            }

            struct v2f { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };

            v2f vert (appdata_base v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.dir = v.vertex.xyz;
                return o;
            }

            half4 frag (v2f i) : SV_Target
            {
                float3 dir = normalize(i.dir);
                float up = saturate(dir.y);
                half3 color = lerp(_Horizon.rgb, _Zenith.rgb, 1 - pow(1 - up, 3.5));
                float toward = saturate(dot(dir, _SunDirection.xyz));
                // Wide and low over the horizon, then tight around the sun itself.
                color += _Glow.rgb * (pow(toward, 5) * pow(1 - up, 5) * 0.8 + pow(toward, 90) * 0.6);
                color += _Disk.rgb * smoothstep(0.99985, 0.99993, toward);
                // A flat layer of clouds high above, drifting with the wind and fading into the haze.
                if (dir.y > 0.005 && _CloudCover > 0.01)
                {
                    float2 uv = dir.xz / (dir.y + 0.12) * 0.11 - _SeaWind.xy * _SeaWind.w * 0.0004;
                    float edge = lerp(0.8, 0.12, _CloudCover);
                    float thick = Cloud(uv);
                    float cover = smoothstep(edge, edge + 0.22, thick);
                    // Thinner towards the sun means that light reaches this side of the cloud.
                    float lit = saturate(0.65 + (thick - Cloud(uv + _SunDirection.xz * 0.02)) * 5 - (thick - edge) * 0.9);
                    half3 cloud = lerp(_CloudShade.rgb, _CloudLight.rgb, lit) + _Glow.rgb * pow(toward, 12) * 0.5;
                    color = lerp(color, cloud, cover * smoothstep(0.01, 0.2, dir.y) * 0.92);
                }
                color = lerp(color, _Ground.rgb, smoothstep(0, 0.04, -dir.y));
                return half4(color, 1);
            }
            ENDCG
        }
    }
}
