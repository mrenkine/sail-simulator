// Foam left behind by the boat: churned water in the middle and a wave spreading on each side.
Shader "SailSim/Wake"
{
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-10" }
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            Offset -1, -1
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "Lighting.cginc"
            #include "SeaWaves.cginc"

            sampler2D _SeaNoise;
            float4 _SeaBoat;

            struct appdata
            {
                float4 vertex : POSITION;
                float4 shape : TEXCOORD0; // Metres from the middle, half width of the churned water, of the waves, strength.
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 world : TEXCOORD0;
                float4 shape : TEXCOORD1;
            };

            v2f vert (appdata v)
            {
                v2f o;
                float3 world = v.vertex.xyz;
                world.y = SeaWave(world.xz, length(world.xz - _SeaBoat.xy), 0.045).z + 0.04;
                o.world = world;
                o.shape = v.shape;
                o.pos = mul(UNITY_MATRIX_VP, float4(world, 1));
                return o;
            }

            half4 frag (v2f i) : SV_Target
            {
                float bubbles = tex2D(_SeaNoise, i.world.xz / 4.3).b * 0.55 + tex2D(_SeaNoise, i.world.zx / 1.6).b * 0.45;
                float offset = abs(i.shape.x);
                float churned = saturate(1.25 - offset / i.shape.y);
                float arm = saturate(1 - abs(offset - i.shape.z) / (0.25 + i.shape.z * 0.09)) * 0.75;
                float cover = max(churned, arm) * i.shape.w;
                float foam = smoothstep(0.78 - 0.55 * cover, 0.98 - 0.4 * cover, bubbles) * saturate(cover * 1.6);
                half3 light = ShadeSH9(half4(0, 1, 0, 1)) + _LightColor0.rgb * saturate(_WorldSpaceLightPos0.y * 1.5) * 0.75;
                // Air bubbles under the surface turn the churned water pale green.
                half3 color = lerp(half3(0.35, 0.62, 0.62), half3(0.92, 0.96, 0.98), foam) * light;
                return half4(color, max(foam * 0.85, churned * i.shape.w * 0.22));
            }
            ENDCG
        }
    }
}
