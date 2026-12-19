// Yanki/SnowLit
// Simple diffuse URP shader (PS1-friendly) with world-space snow on up-facing surfaces
// and optional wind sway for trees.
// Globals driven by WeatherController:
//   _YankiSnowCoverage (0..1)  overall snow cover
//   _YankiWind         (0..1)  wind strength
//   _YankiWindDir      (xyz)   wind direction (world)
Shader "Yanki/SnowLit"
{
    Properties
    {
        [MainTexture] _BaseMap("Base Map", 2D) = "white" {}
        [MainColor] _BaseColor("Base Color", Color) = (1,1,1,1)
        _Cutoff("Alpha Cutoff", Range(0,1)) = 0.5
        [Toggle(_ALPHATEST_ON)] _AlphaClip("Alpha Clip", Float) = 0

        [Header(Variation)]
        _Stochastic("Break Up Tiling (0 = plain repeat)", Range(0,1)) = 0
        _MacroVariation("Large-Scale Tone Variation", Range(0,1)) = 0

        [Header(Snow)]
        _SnowAmount("Snow Amount (material)", Range(0,1)) = 1
        _SnowColor("Snow Color", Color) = (0.86,0.89,0.94,1)
        _SnowMap("Snow Noise", 2D) = "white" {}
        _SnowSharpness("Snow Edge Sharpness", Range(1,32)) = 6
        _SnowWorldScale("Snow Noise World Scale", Float) = 0.35

        [Header(Wind)]
        _WindStrength("Wind Sway in metres (0 = static; weight = vertex alpha)", Float) = 0
        [Toggle] _UseVertexColor("Multiply Albedo By Vertex Color", Float) = 0

        [Header(Misc)]
        [HDR] _EmissionColor("Emission", Color) = (0,0,0,1)
        _VertexSnap("PS1 Vertex Snap Resolution (0 = off)", Float) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull", Float) = 2
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half _Cutoff;
            half _SnowAmount;
            half4 _SnowColor;
            float4 _SnowMap_ST;
            half _SnowSharpness;
            float _SnowWorldScale;
            float _WindStrength;
            float _UseVertexColor;
            half4 _EmissionColor;
            float _VertexSnap;
            half _Stochastic;
            half _MacroVariation;
        CBUFFER_END

        TEXTURE2D(_BaseMap);    SAMPLER(sampler_BaseMap);
        TEXTURE2D(_SnowMap);    SAMPLER(sampler_SnowMap);

        float _YankiSnowCoverage;
        float _YankiWind;
        float3 _YankiWindDir;

        // Bends the upper part of a mesh along the wind; weight (vertex alpha) is 0 at the base, 1 at the tip.
        float3 ApplyWind(float weight, float3 positionWS)
        {
            if (_WindStrength <= 0.0) return positionWS;
            float heightFactor = saturate(weight);
            // Per-tree phase and tempo from the object's origin (instanced forests included), so
            // neighbours never move in lockstep; a slow gust front rolls across the forest.
            float3 origin = TransformObjectToWorld(float3(0, 0, 0));
            float seed = frac(sin(dot(origin.xz, float2(12.9898, 78.233))) * 43758.5453);
            float tempo = lerp(0.75, 1.2, seed);
            float phase = seed * 37.0 + positionWS.y * 0.12;
            float t = _Time.y * tempo;
            float3 dir = normalize(_YankiWindDir + float3(0.0001, 0, 0));
            float front = 0.5 + 0.5 * sin(_Time.y * 0.33 - dot(origin.xz, dir.xz) * 0.045);
            float gust = sin(t * 0.62 + phase) * 0.55 + sin(t * 1.37 + phase * 1.9) * 0.2 + 0.55 + front * 0.35;
            // A little sway even in calm air, much more in the blizzard; plus a light, slow flutter
            // at the tips only.
            float flutter = sin(t * 2.6 + phase * 3.0 + positionWS.x * 0.8) * 0.05 * heightFactor;
            float strength = (0.08 + _YankiWind) * _WindStrength * heightFactor;
            return positionWS + dir * (gust + flutter) * strength;
        }

        float4 SnapClip(float4 positionCS)
        {
            if (_VertexSnap <= 0.0) return positionCS;
            float2 grid = float2(_VertexSnap, _VertexSnap * (_ScreenParams.y / _ScreenParams.x));
            positionCS.xy = round(positionCS.xy / positionCS.w * grid) / grid * positionCS.w;
            return positionCS;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _FORWARD_PLUS
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                half fogFactor : TEXCOORD3;
                half3 vertexLight : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                positionWS = ApplyWind(input.color.a, positionWS);
                float4 positionCS = SnapClip(TransformWorldToHClip(positionWS));
                output.color = input.color;

                output.positionCS = positionCS;
                output.positionWS = positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.fogFactor = ComputeFogFactor(positionCS.z);
                #ifdef _ADDITIONAL_LIGHTS_VERTEX
                    output.vertexLight = VertexLighting(positionWS, output.normalWS);
                #endif
                return output;
            }

            half3 Diffuse(Light light, float3 normalWS)
            {
                return light.color * (light.distanceAttenuation * light.shadowAttenuation * saturate(dot(normalWS, light.direction)));
            }

            // Texture repetition broken up (after Inigo Quilez, "texture repetition", technique 3):
            // a slow noise picks, region by region, one of eight offset copies of the texture and
            // blends between neighbouring copies where the noise crosses over, the blend edge
            // following the texture's own contrast so it does not read as a soft seam. On top, a
            // very large world-space tone drift (old paint is never one colour across a wall).
            half4 SampleBaseNoTile(float2 uv, float3 positionWS)
            {
                half4 plain = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv);
                if (_Stochastic <= 0.001 && _MacroVariation <= 0.001) return plain;

                float2 dx = ddx(uv), dy = ddy(uv);
                half4 col = plain;
                if (_Stochastic > 0.001)
                {
                    float k = SAMPLE_TEXTURE2D_GRAD(_SnowMap, sampler_SnowMap, uv * 0.11, dx * 0.11, dy * 0.11).r;
                    float l = k * 8.0;
                    float f = frac(l);
                    float ia = floor(l);
                    float ib = ia + 1.0;
                    float2 offa = sin(float2(3.0, 7.0) * ia);
                    float2 offb = sin(float2(3.0, 7.0) * ib);
                    half4 cola = SAMPLE_TEXTURE2D_GRAD(_BaseMap, sampler_BaseMap, uv + offa, dx, dy);
                    half4 colb = SAMPLE_TEXTURE2D_GRAD(_BaseMap, sampler_BaseMap, uv + offb, dx, dy);
                    half3 d = cola.rgb - colb.rgb;
                    half4 mixed = lerp(cola, colb, smoothstep(0.2, 0.8, f - 0.1 * (d.r + d.g + d.b)));
                    col = lerp(plain, mixed, _Stochastic);
                }
                if (_MacroVariation > 0.001)
                {
                    // Along the wall (x+z) and up it (y): metres-wide blotches, darker low down.
                    float2 wall = float2(positionWS.x + positionWS.z, positionWS.y);
                    half a = SAMPLE_TEXTURE2D(_SnowMap, sampler_SnowMap, wall * 0.045).r;
                    half b = SAMPLE_TEXTURE2D(_SnowMap, sampler_SnowMap, wall * 0.17 + 0.37).r;
                    half tone = (a - 0.5) * 0.55 + (b - 0.5) * 0.3;
                    col.rgb *= 1.0 + tone * _MacroVariation;
                    // A faint warm-cold shift with it, like smoke and damp.
                    col.rgb *= lerp(half3(1, 1, 1), half3(1.04, 1.0, 0.93), saturate(a * 1.6 - 0.5) * _MacroVariation);
                }
                return col;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);

                half4 albedo = SampleBaseNoTile(input.uv, input.positionWS) * _BaseColor;
                albedo.rgb *= lerp(half3(1, 1, 1), input.color.rgb, _UseVertexColor);
                #ifdef _ALPHATEST_ON
                    clip(albedo.a - _Cutoff);
                #endif

                float3 normalWS = normalize(input.normalWS);

                // Snow on surfaces facing up, edge broken up by world-space noise.
                half coverage = saturate(_SnowAmount * _YankiSnowCoverage);
                half noise = SAMPLE_TEXTURE2D(_SnowMap, sampler_SnowMap, input.positionWS.xz * _SnowWorldScale).r;
                half snowMask = saturate((normalWS.y - (1.0 - coverage)) * _SnowSharpness + (noise - 0.5) * 2.0 * coverage);
                snowMask *= step(0.001, coverage);
                half3 snowColor = _SnowColor.rgb * lerp(0.85, 1.05, noise);
                half3 baseColor = lerp(albedo.rgb, snowColor, snowMask);

                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                half3 lighting = SampleSH(normalWS) + Diffuse(mainLight, normalWS);

                #if defined(_ADDITIONAL_LIGHTS)
                    InputData inputData = (InputData)0;
                    inputData.positionWS = input.positionWS;
                    inputData.normalWS = normalWS;
                    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                    uint pixelLightCount = GetAdditionalLightsCount();

                    #if USE_FORWARD_PLUS
                    for (uint lightIndex = 0; lightIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); lightIndex++)
                    {
                        Light light = GetAdditionalLight(lightIndex, input.positionWS, half4(1, 1, 1, 1));
                        lighting += Diffuse(light, normalWS);
                    }
                    #endif

                    LIGHT_LOOP_BEGIN(pixelLightCount)
                        Light light = GetAdditionalLight(lightIndex, input.positionWS, half4(1, 1, 1, 1));
                        lighting += Diffuse(light, normalWS);
                    LIGHT_LOOP_END
                #elif defined(_ADDITIONAL_LIGHTS_VERTEX)
                    lighting += input.vertexLight;
                #endif

                half3 color = baseColor * lighting + _EmissionColor.rgb;
                color = MixFog(color, input.fogFactor);
                return half4(color, albedo.a);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/CommonMaterial.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings ShadowVert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                float3 positionWS = ApplyWind(input.color.a, TransformObjectToWorld(input.positionOS.xyz));
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 lightDirection = normalize(_LightPosition - positionWS);
                #else
                    float3 lightDirection = _LightDirection;
                #endif
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirection));
                #if UNITY_REVERSED_Z
                    positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                output.positionCS = positionCS;
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return output;
            }

            half4 ShadowFrag(Varyings input) : SV_Target
            {
                #ifdef _ALPHATEST_ON
                    clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).a * _BaseColor.a - _Cutoff);
                #endif
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings DepthVert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                float3 positionWS = ApplyWind(input.color.a, TransformObjectToWorld(input.positionOS.xyz));
                output.positionCS = SnapClip(TransformWorldToHClip(positionWS));
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return output;
            }

            half DepthFrag(Varyings input) : SV_Target
            {
                #ifdef _ALPHATEST_ON
                    clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).a * _BaseColor.a - _Cutoff);
                #endif
                return input.positionCS.z;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex NormalsVert
            #pragma fragment NormalsFrag
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Packing.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
            };

            Varyings NormalsVert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                float3 positionWS = ApplyWind(input.color.a, TransformObjectToWorld(input.positionOS.xyz));
                output.positionCS = SnapClip(TransformWorldToHClip(positionWS));
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 NormalsFrag(Varyings input) : SV_Target
            {
                #ifdef _ALPHATEST_ON
                    clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).a * _BaseColor.a - _Cutoff);
                #endif
                float3 normalWS = normalize(input.normalWS);
                #if defined(_GBUFFER_NORMALS_OCT)
                    float2 octNormalWS = PackNormalOctQuadEncode(normalWS);
                    float2 remapped = saturate(octNormalWS * 0.5 + 0.5);
                    return half4(PackFloat2To888(remapped), 0.0);
                #else
                    return half4(normalWS, 0.0);
                #endif
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
