// Fake volumetric light shaft for headlights and torches: an open cone mesh (apex at the lamp,
// uv.y = 0..1 along the beam) drawn additively. Brightness falls off along the beam and towards
// the silhouette edges, fades where it meets geometry (soft depth intersection) and near the
// camera, and carries drifting snow dust. It shows up more in snow, storm and darkness:
//   _YankiSnowfall, _YankiStorm, _YankiDayFactor (globals from WeatherController / DayNightCycle).
Shader "Yanki/HeadlightBeam"
{
    Properties
    {
        [HDR] _Color ("Color", Color) = (1, 0.93, 0.78, 1)
        _Intensity ("Intensity", Float) = 2.5
        _EdgePower ("Edge Softness", Range(0.5, 6)) = 1.5
        _LengthFalloff ("Length Falloff", Range(0.3, 4)) = 1.4
        _SoftDistance ("Soft Intersection (m)", Float) = 1.2
        _NearFade ("Camera Near Fade (m)", Float) = 1.5
        _DustScale ("Dust Scale", Float) = 0.9
        _DustAmount ("Dust Amount", Range(0, 1)) = 0.5
        _DayVisibility ("Visibility In Daylight", Range(0, 1)) = 0.25
        _Enabled ("Enabled", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags { "Queue" = "Transparent+10" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Beam"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Intensity;
                half _EdgePower;
                half _LengthFalloff;
                float _SoftDistance;
                float _NearFade;
                float _DustScale;
                half _DustAmount;
                half _DayVisibility;
                half _Enabled;
            CBUFFER_END

            float _YankiSnowfall;
            float _YankiStorm;
            float _YankiDayFactor;
            float4 _YankiWindDir;
            float _YankiWind;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                float4 screenPos : TEXCOORD3;
                float fogFactor : TEXCOORD4;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                VertexPositionInputs positions = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = positions.positionCS;
                output.positionWS = positions.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = input.uv;
                output.screenPos = ComputeScreenPos(positions.positionCS);
                output.fogFactor = ComputeFogFactor(positions.positionCS.z);
                return output;
            }

            float Hash31(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.zyx + 31.32);
                return frac((p.x + p.y) * p.z);
            }

            float ValueNoise(float3 p)
            {
                float3 i = floor(p);
                float3 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float n000 = Hash31(i);
                float n100 = Hash31(i + float3(1, 0, 0));
                float n010 = Hash31(i + float3(0, 1, 0));
                float n110 = Hash31(i + float3(1, 1, 0));
                float n001 = Hash31(i + float3(0, 0, 1));
                float n101 = Hash31(i + float3(1, 0, 1));
                float n011 = Hash31(i + float3(0, 1, 1));
                float n111 = Hash31(i + float3(1, 1, 1));
                float x0 = lerp(lerp(n000, n100, f.x), lerp(n010, n110, f.x), f.y);
                float x1 = lerp(lerp(n001, n101, f.x), lerp(n011, n111, f.x), f.y);
                return lerp(x0, x1, f.z);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float along = saturate(input.uv.y);
                float3 viewDir = normalize(GetWorldSpaceViewDir(input.positionWS));
                float3 n = normalize(input.normalWS);

                // Bright core, soft silhouette edges.
                half edge = pow(saturate(abs(dot(n, viewDir))), _EdgePower);
                // Strong near the lamp, fading out along the beam; no hard point at the apex.
                half lengthFade = pow(1.0 - along, _LengthFalloff) * saturate(along * 14.0);

                // Soft intersection with the scene (road, snow, trees) and with the camera.
                float2 screenUV = input.screenPos.xy / input.screenPos.w;
                float sceneEye = LinearEyeDepth(SampleSceneDepth(screenUV), _ZBufferParams);
                float beamEye = LinearEyeDepth(input.positionCS.z, _ZBufferParams);
                half soft = saturate((sceneEye - beamEye) / max(0.01, _SoftDistance));
                half nearFade = saturate((beamEye - 0.3) / max(0.01, _NearFade));

                // Drifting snow dust inside the light.
                float3 drift = _YankiWindDir.xyz * (_Time.y * (1.0 + _YankiWind * 6.0)) + float3(0, -_Time.y * 0.8, 0);
                float3 dustPos = input.positionWS * _DustScale + drift;
                float dust = ValueNoise(dustPos) * 0.6 + ValueNoise(dustPos * 2.7 + 13.1) * 0.4;
                dust = lerp(1.0, 0.35 + dust * 1.3, _DustAmount);

                // More visible in falling snow, storms and the dark; faint in daylight.
                half air = 0.45 + saturate(_YankiSnowfall) * 0.9 + saturate(_YankiStorm) * 0.6;
                half dark = lerp(1.0, _DayVisibility, saturate(_YankiDayFactor));

                half strength = _Intensity * _Enabled * edge * lengthFade * soft * nearFade * dust * air * dark;
                // Two-sided cone: each pixel is covered twice, so halve.
                strength *= 0.5;

                half3 color = _Color.rgb * strength;
                // Additive: fog fades the shaft out with distance instead of tinting it.
                color = MixFogColor(color, half3(0, 0, 0), input.fogFactor);
                return half4(color, 0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
