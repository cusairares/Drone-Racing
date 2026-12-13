Shader "DroneRacing/LiftoffRacingLine"
{
    Properties
    {
        _Color ("Line Color", Color) = (0.16, 1.0, 0.42, 0.92)
        _ScrollSpeed ("Flow Speed", Float) = 2.6
        _GlowStrength ("Glow Strength", Float) = 1.4
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off
        ZWrite Off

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

            float4 _Color;
            float _ScrollSpeed;
            float _GlowStrength;

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color;
                o.uv = v.uv;
                return o;
            }

            half4 frag(v2f i) : SV_Target
            {
                // Anti-aliased soft cross-ribbon falloff so edges stay smooth at every angle
                float distFromCenter = abs(i.uv.y - 0.5) * 2.0;
                float bodyAlpha = smoothstep(1.0, 0.18, distFromCenter);
                float coreGlow = smoothstep(0.55, 0.0, distFromCenter);

                // Smooth forward energy pulse along the gate-to-gate trajectory
                float wave = 0.5 + 0.5 * sin(i.uv.x * 24.0 - _Time.y * (_ScrollSpeed * 3.0));
                float pulse = smoothstep(0.2, 0.95, wave);

                float brightness = (0.72 + 0.35 * pulse + 0.45 * coreGlow) * _GlowStrength;
                float3 coreTint = lerp(_Color.rgb, float3(0.75, 1.0, 0.85), coreGlow * 0.45 * (0.5 + 0.5 * pulse));
                float3 rgb = coreTint * i.color.rgb * brightness;
                float alpha = saturate(bodyAlpha * (0.68 + 0.32 * pulse) * _Color.a * i.color.a);

                return half4(rgb, alpha);
            }
            ENDCG
        }
    }
}
