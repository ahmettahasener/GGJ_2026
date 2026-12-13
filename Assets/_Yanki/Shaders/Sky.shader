// Yanki/Sky: procedural winter sky.
// Day/night gradient from the sun height, sunset glow, sun and moon discs, twinkling stars,
// and two layers of drifting fbm clouds. Storm darkens and closes the sky.
// Globals (set by SkyController / WeatherController):
//   _YankiSunDir, _YankiMoonDir (normalized, pointing towards the body)
//   _YankiStorm (0..1), _YankiCloudOffset (xy: layer 1, zw: layer 2, accumulated by wind)
Shader "Yanki/Sky"
{
    Properties
    {
        [Header(Gradient)]
        _ZenithDay("Zenith Day", Color) = (0.36, 0.5, 0.68, 1)
        _HorizonDay("Horizon Day", Color) = (0.74, 0.79, 0.84, 1)
        _ZenithNight("Zenith Night", Color) = (0.01, 0.015, 0.035, 1)
        _HorizonNight("Horizon Night", Color) = (0.05, 0.065, 0.1, 1)
        _SunsetColor("Sunset Glow", Color) = (0.95, 0.5, 0.28, 1)
        _GroundColor("Below Horizon", Color) = (0.32, 0.34, 0.37, 1)
        _StormColor("Storm Overcast", Color) = (0.42, 0.45, 0.49, 1)

        [Header(Sun and Moon)]
        _SunColor("Sun Color", Color) = (1, 0.92, 0.8, 1)
        _SunSize("Sun Size", Range(0.00002, 0.005)) = 0.00016
        _MoonColor("Moon Color", Color) = (0.75, 0.8, 0.9, 1)
        _MoonSize("Moon Size", Range(0.00002, 0.005)) = 0.00022

        [Header(Stars)]
        _StarDensity("Star Density", Range(0, 1)) = 0.35
        _StarBrightness("Star Brightness", Range(0, 4)) = 1.6

        [Header(Clouds)]
        _CloudScale("Cloud Scale", Float) = 1.5
        _CloudCoverage("Base Coverage", Range(0, 1)) = 0.56
        _CloudSoftness("Softness", Range(0.01, 0.6)) = 0.22
        _CloudDayColor("Cloud Day", Color) = (0.86, 0.88, 0.9, 1)
        _CloudNightColor("Cloud Night", Color) = (0.06, 0.07, 0.09, 1)
        _CloudShadowColor("Cloud Underside", Color) = (0.45, 0.48, 0.53, 1)
    }

    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ZenithDay, _HorizonDay, _ZenithNight, _HorizonNight, _SunsetColor, _GroundColor, _StormColor;
                half4 _SunColor, _MoonColor;
                half _SunSize, _MoonSize, _StarDensity, _StarBrightness;
                float _CloudScale;
                half _CloudCoverage, _CloudSoftness;
                half4 _CloudDayColor, _CloudNightColor, _CloudShadowColor;
            CBUFFER_END

            float3 _YankiSunDir;
            float3 _YankiMoonDir;
            float _YankiStorm;
            float4 _YankiCloudOffset;

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 direction : TEXCOORD0; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.direction = input.positionOS.xyz;
                return output;
            }

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                float a = Hash21(i);
                float b = Hash21(i + float2(1, 0));
                float c = Hash21(i + float2(0, 1));
                float d = Hash21(i + float2(1, 1));
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            float Fbm(float2 p)
            {
                float sum = 0.0;
                float amplitude = 0.5;
                for (int octave = 0; octave < 5; octave++)
                {
                    sum += ValueNoise(p) * amplitude;
                    p = p * 2.03 + float2(17.1, 9.2);
                    amplitude *= 0.5;
                }
                return sum;
            }

            // Returns cloud density (x) and thickness (y) for a direction.
            float2 CloudLayer(float3 dir, float scale, float2 offset, float coverage)
            {
                float2 uv = dir.xz / (dir.y + 0.12) * scale + offset;
                float warp = Fbm(uv * 0.5);
                float n = Fbm(uv + warp * 0.8);
                float density = smoothstep(1.0 - coverage, 1.0 - coverage + _CloudSoftness, n);
                float thickness = saturate((n - (1.0 - coverage)) * 2.5);
                return float2(density, thickness);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 dir = normalize(input.direction);
                float3 sunDir = normalize(_YankiSunDir + float3(0, 1e-4, 0));
                float3 moonDir = normalize(_YankiMoonDir + float3(0, 1e-4, 0));
                float storm = saturate(_YankiStorm);

                float day = smoothstep(-0.18, 0.22, sunDir.y);
                float twilight = saturate(1.0 - abs(sunDir.y) * 5.0);
                float up = saturate(dir.y);
                float horizon = pow(1.0 - up, 3.0);

                // Base gradient
                half3 zenith = lerp(_ZenithNight.rgb, _ZenithDay.rgb, day);
                half3 horizonColor = lerp(_HorizonNight.rgb, _HorizonDay.rgb, day);
                half3 color = lerp(zenith, horizonColor, horizon);

                // Sunrise / sunset glow towards the sun's azimuth
                float sunFacing = saturate(dot(normalize(float3(dir.x, 0, dir.z) + 1e-4), normalize(float3(sunDir.x, 0, sunDir.z) + 1e-4)) * 0.5 + 0.5);
                color += _SunsetColor.rgb * twilight * pow(sunFacing, 6.0) * horizon * (1.0 - storm * 0.85);

                // Stars (fixed to the sky, slow rotation feel via grid)
                float night = 1.0 - day;
                if (night > 0.01 && dir.y > 0.0)
                {
                    float2 starUV = dir.xz / (dir.y + 1.0) * 220.0;
                    float2 cell = floor(starUV);
                    float h = Hash21(cell);
                    float threshold = 1.0 - _StarDensity * 0.03;
                    float star = step(threshold, h);
                    float2 local = frac(starUV) - 0.5;
                    star *= smoothstep(0.25, 0.0, length(local));
                    float twinkle = 0.6 + 0.4 * sin(_Time.y * (2.0 + h * 6.0) + h * 40.0);
                    color += star * twinkle * _StarBrightness * night * up * (1.0 - storm);
                }

                // Sun and moon discs
                float sunDot = dot(dir, sunDir);
                float sunDisc = smoothstep(1.0 - _SunSize, 1.0 - _SunSize * 0.5, sunDot);
                float sunHalo = pow(saturate(sunDot), 64.0) * 0.35;
                float moonDot = dot(dir, moonDir);
                float moonDisc = smoothstep(1.0 - _MoonSize, 1.0 - _MoonSize * 0.6, moonDot);
                float moonHalo = pow(saturate(moonDot), 128.0) * 0.15;

                half3 bodies = _SunColor.rgb * (sunDisc * 6.0 + sunHalo) * smoothstep(-0.05, 0.05, sunDir.y)
                             + _MoonColor.rgb * (moonDisc * 1.5 + moonHalo) * night;
                // Heavy overcast hides the sun and moon; only a diffuse glow is left.
                bodies *= 1.0 - smoothstep(0.35, 0.85, storm) * 0.95;

                // Clouds: two drifting layers, much denser during a storm
                half cloudAlpha = 0.0;
                half3 cloudColor = 0;
                if (dir.y > 0.0)
                {
                    float coverage = lerp(_CloudCoverage, 1.05, storm);
                    float2 high = CloudLayer(dir, _CloudScale * 0.6, _YankiCloudOffset.zw, coverage * 0.85);
                    float2 low = CloudLayer(dir, _CloudScale, _YankiCloudOffset.xy, coverage);
                    float density = saturate(low.x + high.x * 0.6);
                    float thickness = saturate(max(low.y, high.y * 0.7));
                    float fadeHorizon = smoothstep(0.0, 0.18, dir.y);

                    half3 lit = lerp(_CloudNightColor.rgb, _CloudDayColor.rgb, day);
                    half3 shade = lerp(_CloudNightColor.rgb * 0.6, _CloudShadowColor.rgb, day);
                    cloudColor = lerp(lit, shade, thickness);
                    // Silver lining towards the sun, warm at sunset
                    cloudColor += (_SunColor.rgb * day + _SunsetColor.rgb * twilight) * pow(saturate(sunDot), 8.0) * (1.0 - thickness) * 0.5;
                    cloudColor *= 1.0 - storm * 0.45;
                    cloudAlpha = density * fadeHorizon;
                }

                color += bodies * (1.0 - cloudAlpha);
                color = lerp(color, cloudColor, cloudAlpha);

                // Storm: a low, flat overcast that swallows the horizon
                half3 overcast = _StormColor.rgb * lerp(0.08, 1.0, day);
                color = lerp(color, overcast, storm * (0.55 + 0.45 * horizon));

                // Low sky melts into the fog so distant mountains blend into it; a blizzard is a whiteout.
                color = lerp(color, unity_FogColor.rgb, saturate(pow(1.0 - up, 10.0) * 0.85 + storm * lerp(0.55, 0.95, horizon)));

                // Below the horizon: fade to the ground/fog tone
                half3 ground = lerp(_GroundColor.rgb * lerp(0.08, 1.0, day), unity_FogColor.rgb, 0.6);
                color = lerp(color, ground, smoothstep(0.0, -0.08, dir.y));

                return half4(color, 1.0);
            }
            ENDHLSL
        }
    }
}
