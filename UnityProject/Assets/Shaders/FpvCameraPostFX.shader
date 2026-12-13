Shader "Hidden/DroneRacing/FpvCameraPostFX"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _Distortion ("Lens Distortion", Range(0, 0.8)) = 0.22
        _Chromatic ("Chromatic Aberration", Range(0, 0.02)) = 0.004
        _SpeedBlur ("Radial Speed Blur", Range(0, 0.10)) = 0.0
        _Vignette ("Vignette", Range(0, 1)) = 0.28
        _BloomIntensity ("Bloom Intensity", Range(0, 1.5)) = 0.35
        _Exposure ("Exposure", Range(0.5, 2.0)) = 1.08
        _Contrast ("Contrast", Range(0.8, 1.5)) = 1.08
        _Saturation ("Saturation", Range(0.5, 1.6)) = 1.12
        _AnalogMix ("Analog FPV Mix", Range(0, 1)) = 0.0
        _CrashGlitch ("Crash Glitch", Range(0, 1)) = 0.0
    }

    SubShader
    {
        Cull Off
        ZWrite Off
        ZTest Always

        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;

            float _Distortion;
            float _Chromatic;
            float _SpeedBlur;
            float _Vignette;
            float _BloomIntensity;
            float _Exposure;
            float _Contrast;
            float _Saturation;
            float _AnalogMix;
            float _CrashGlitch;

            float FxaaLuma(float3 rgb)
            {
                return dot(rgb, float3(0.299, 0.587, 0.114));
            }

            float3 ApplyFXAA(float2 uv, float2 texel)
            {
                const float FXAA_SPAN_MAX = 8.0;
                const float FXAA_REDUCE_MUL = 1.0 / 8.0;
                const float FXAA_REDUCE_MIN = 1.0 / 128.0;

                float3 rgbNW = tex2Dlod(_MainTex, float4(clamp(uv + float2(-1.0, -1.0) * texel, 0.001, 0.999), 0.0, 0.0)).rgb;
                float3 rgbNE = tex2Dlod(_MainTex, float4(clamp(uv + float2( 1.0, -1.0) * texel, 0.001, 0.999), 0.0, 0.0)).rgb;
                float3 rgbSW = tex2Dlod(_MainTex, float4(clamp(uv + float2(-1.0,  1.0) * texel, 0.001, 0.999), 0.0, 0.0)).rgb;
                float3 rgbSE = tex2Dlod(_MainTex, float4(clamp(uv + float2( 1.0,  1.0) * texel, 0.001, 0.999), 0.0, 0.0)).rgb;
                float3 rgbM  = tex2Dlod(_MainTex, float4(clamp(uv, 0.001, 0.999), 0.0, 0.0)).rgb;

                float lumaNW = FxaaLuma(rgbNW);
                float lumaNE = FxaaLuma(rgbNE);
                float lumaSW = FxaaLuma(rgbSW);
                float lumaSE = FxaaLuma(rgbSE);
                float lumaM  = FxaaLuma(rgbM);

                float lumaMin = min(lumaM, min(min(lumaNW, lumaNE), min(lumaSW, lumaSE)));
                float lumaMax = max(lumaM, max(max(lumaNW, lumaNE), max(lumaSW, lumaSE)));

                float range = lumaMax - lumaMin;
                if (range < max(0.0312, lumaMax * 0.125))
                {
                    return rgbM;
                }

                float2 dir;
                dir.x = -((lumaNW + lumaNE) - (lumaSW + lumaSE));
                dir.y =  ((lumaNW + lumaSW) - (lumaNE + lumaSE));

                float dirReduce = max((lumaNW + lumaNE + lumaSW + lumaSE) * (0.25 * FXAA_REDUCE_MUL), FXAA_REDUCE_MIN);
                float rcpDirMin = 1.0 / (min(abs(dir.x), abs(dir.y)) + dirReduce);

                dir = clamp(dir * rcpDirMin, float2(-FXAA_SPAN_MAX, -FXAA_SPAN_MAX), float2(FXAA_SPAN_MAX, FXAA_SPAN_MAX)) * texel;

                float3 rgbA = 0.5 * (
                    tex2Dlod(_MainTex, float4(clamp(uv + dir * (1.0 / 3.0 - 0.5), 0.001, 0.999), 0.0, 0.0)).rgb +
                    tex2Dlod(_MainTex, float4(clamp(uv + dir * (2.0 / 3.0 - 0.5), 0.001, 0.999), 0.0, 0.0)).rgb);

                float3 rgbB = rgbA * 0.5 + 0.25 * (
                    tex2Dlod(_MainTex, float4(clamp(uv + dir * -0.5, 0.001, 0.999), 0.0, 0.0)).rgb +
                    tex2Dlod(_MainTex, float4(clamp(uv + dir *  0.5, 0.001, 0.999), 0.0, 0.0)).rgb);

                float lumaB = FxaaLuma(rgbB);
                if (lumaB < lumaMin || lumaB > lumaMax)
                {
                    return rgbA;
                }
                return rgbB;
            }

            float Hash12(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * 0.1031);
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.x + p3.y) * p3.z);
            }

            float3 ACESFilm(float3 x)
            {
                return saturate((x * (2.51 * x + 0.03)) / (x * (2.43 * x + 0.59) + 0.14));
            }

            float3 SampleBrightBloom(float2 uv, float2 texel)
            {
                float3 acc = 0;
                float2 offsets[4] = {
                    float2(-3.0, -3.0),
                    float2( 3.0, -3.0),
                    float2(-3.0,  3.0),
                    float2( 3.0,  3.0)
                };
                [unroll]
                for (int k = 0; k < 4; k++)
                {
                    float3 s = tex2D(_MainTex, saturate(uv + offsets[k] * texel)).rgb;
                    float lum = dot(s, float3(0.2126, 0.7152, 0.0722));
                    acc += s * smoothstep(0.78, 1.35, lum);
                }
                return acc * 0.25;
            }

            fixed4 frag(v2f_img i) : SV_Target
            {
                float2 p = i.uv - 0.5;
                float r2 = dot(p, p);

                // Distorsiune optică wide-angle FPV (GoPro / lentile 2.1mm) cu zoom intern ca să nu taie colțurile
                float lensScale = 1.0 / (1.0 + _Distortion * 0.54);
                float2 baseUv = 0.5 + p * (lensScale * (1.0 + _Distortion * r2));

                if (_CrashGlitch > 0.001)
                {
                    float band = sin(baseUv.y * 55.0 + _Time.y * 85.0);
                    float tear = step(0.65, abs(band)) * (Hash12(float2(floor(baseUv.y * 40.0), _Time.y * 30.0)) - 0.5);
                    baseUv.x += tear * 0.08 * _CrashGlitch;
                }

                // FXAA curat pe textura scenei înainte de aberație cromatică, blur, bloom și tonemapping
                float3 col = ApplyFXAA(clamp(baseUv, 0.001, 0.999), _MainTex_TexelSize.xy);

                float2 radial = baseUv - 0.5;
                float ca = _Chromatic * (0.35 + r2 * 2.2) + _CrashGlitch * 0.012;
                if (_Chromatic > 0.0001 || _CrashGlitch > 0.001)
                {
                    float r = ApplyFXAA(clamp(baseUv + radial * ca, 0.001, 0.999), _MainTex_TexelSize.xy).r;
                    float b = ApplyFXAA(clamp(baseUv - radial * ca, 0.001, 0.999), _MainTex_TexelSize.xy).b;
                    col = float3(r, col.g, b);
                }

                // Radial motion blur periferic proporțional cu viteza / boost / accelKick
                if (_SpeedBlur > 0.0005)
                {
                    float blurMag = _SpeedBlur * smoothstep(0.04, 0.42, r2);
                    float3 blurSum = col;
                    blurSum += tex2D(_MainTex, clamp(baseUv - radial * (blurMag * 0.5), 0.001, 0.999)).rgb;
                    blurSum += tex2D(_MainTex, clamp(baseUv - radial * blurMag, 0.001, 0.999)).rgb;
                    blurSum += tex2D(_MainTex, clamp(baseUv - radial * (blurMag * 1.5), 0.001, 0.999)).rgb;
                    blurSum += tex2D(_MainTex, clamp(baseUv - radial * (blurMag * 2.0), 0.001, 0.999)).rgb;
                    col = blurSum * 0.2;
                }

                // Glow Bloom ușor pentru porțile LED și cerul puternic luminat
                if (_BloomIntensity > 0.001)
                {
                    col += SampleBrightBloom(baseUv, _MainTex_TexelSize.xy) * _BloomIntensity;
                }

                // ACES tone-mapping + balans contrast/saturație stil Liftoff
                float3 mapped = ACESFilm(col * _Exposure);
                col = lerp(col * _Exposure, mapped, 0.65);

                float luma = dot(col, float3(0.2126, 0.7152, 0.0722));
                col = lerp(float3(luma, luma, luma), col, _Saturation);
                col = (col - 0.5) * _Contrast + 0.5;

                // Scanlines + purici analogici opționali (modul Analog FPV)
                if (_AnalogMix > 0.001)
                {
                    float scan = 0.90 + 0.10 * sin(baseUv.y * 420.0 + _Time.y * 20.0);
                    float grain = (Hash12(baseUv * 500.0 + _Time.y * 60.0) - 0.5) * 0.14;
                    float3 analogCol = col * scan + grain;
                    col = lerp(col, analogCol, _AnalogMix);
                }

                // Vignetare naturală a lentilei FPV
                float vig = 1.0 - saturate(r2 * 1.45) * _Vignette;
                col *= vig;

                return fixed4(saturate(col), 1.0);
            }
            ENDCG
        }
    }
}
