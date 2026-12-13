Shader "DroneRacing/LiftoffGateHolo"
{
    Properties
    {
        [HDR] _Color ("Holo Color", Color) = (0.0, 0.92, 1.0, 1.0)
        _LineDensity ("Scanline Density", Float) = 90.0
        _ScrollSpeed ("Scroll Speed", Float) = 3.5
        _Alpha ("Base Alpha", Range(0, 1)) = 0.18
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend SrcAlpha One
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
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            fixed4 _Color;
            float _LineDensity;
            float _ScrollSpeed;
            float _Alpha;

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 centered = (i.uv - 0.5) * 2.0;
                float r = length(centered);
                if (r > 1.0) discard;

                // Benzi holografice orizontale animate ca în Liftoff, plus halou luminos pe margine
                float scanWave = 0.5 + 0.5 * sin(i.uv.y * _LineDensity + _Time.y * _ScrollSpeed);
                float stripes = smoothstep(0.25, 0.92, scanWave);
                float edgeRim = smoothstep(0.55, 0.98, r);
                float innerFade = smoothstep(0.05, 0.85, r);

                float alpha = (_Alpha * (0.28 + 0.72 * stripes) * (0.18 + innerFade * 0.22)) + edgeRim * 0.35;
                fixed3 rgb = _Color.rgb * (0.65 + 0.60 * edgeRim);
                return fixed4(rgb, saturate(alpha) * _Color.a);
            }
            ENDCG
        }
    }
}
