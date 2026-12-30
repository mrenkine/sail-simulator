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

            half4 _Zenith, _Horizon, _Ground, _Glow, _Disk;
            float4 _SunDirection;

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
                color = lerp(color, _Ground.rgb, smoothstep(0, 0.04, -dir.y));
                return half4(color, 1);
            }
            ENDCG
        }
    }
}
