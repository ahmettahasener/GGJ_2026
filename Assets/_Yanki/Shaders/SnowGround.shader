// Yanki/SnowGround: deep snow ground for a dense mesh.
// - Vertices sink where SnowTrailSystem stamped footprints / tyre tracks (_YankiTrailMap).
// - Normals rebuilt from the trail map so prints read even under flat storm light.
// - Vertex color R = packed / road snow (darker, flatter), G = bare ground showing (under trees, rocks).
// - Sparkle glints, blue-ish shadowed snow, fog.
// - _UseMaskMap: Unity Terrain has no vertex colors, so R/G come from a world-space mask texture instead.
// - Steep slopes show wind-scoured rock.
Shader "Yanki/SnowGround"
{
    Properties
    {
        _SnowColor("Fresh Snow", Color) = (0.9, 0.92, 0.96, 1)
        _PackedColor("Packed Snow", Color) = (0.68, 0.7, 0.74, 1)
        _TrailColor("Inside Prints", Color) = (0.58, 0.64, 0.74, 1)
        _GroundColor("Bare Ground", Color) = (0.22, 0.2, 0.18, 1)
        _RockColor("Rock", Color) = (0.3, 0.31, 0.33, 1)
        _RockSlope("Rock Slope (normal.y)", Vector) = (0.8, 0.58, 0, 0)
        [Toggle] _UseMaskMap("Use Mask Map (terrain)", Float) = 0
        _MaskMap("Mask (R packed, G bare)", 2D) = "black" {}
        _MaskArea("Mask Area (xy min, zw 1/size)", Vector) = (0, 0, 0.001, 0.001)
        _NoiseMap("Snow Noise", 2D) = "gray" {}
        _NoiseScale("Noise World Scale", Float) = 0.12
        _TrailDepth("Print Depth (m)", Float) = 0.22
        _TrailNormalStrength("Print Normal Strength", Float) = 2.5
        _SparkleScale("Sparkle Density", Float) = 60
        _SparkleIntensity("Sparkle Intensity", Range(0, 4)) = 1.2
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _SnowColor, _PackedColor, _TrailColor, _GroundColor, _RockColor;
            float4 _RockSlope, _MaskArea;
            float _UseMaskMap;
            float4 _NoiseMap_ST;
            float _NoiseScale, _TrailDepth, _TrailNormalStrength, _SparkleScale;
            half _SparkleIntensity;
        CBUFFER_END

        TEXTURE2D(_NoiseMap);       SAMPLER(sampler_NoiseMap);
        TEXTURE2D(_MaskMap);        SAMPLER(sampler_MaskMap);
        TEXTURE2D(_YankiTrailMap);  SAMPLER(sampler_YankiTrailMap);
        float4 _YankiTrailMap_TexelSize;
        float4 _YankiTrailArea;      // xy = world xz min corner, z = 1 / size, w = enabled
        float _YankiSnowCoverage;

        float2 TrailUV(float3 positionWS) { return (positionWS.xz - _YankiTrailArea.xy) * _YankiTrailArea.z; }

        float TrailAt(float2 uv)
        {
            if (_YankiTrailArea.w < 0.5 || any(uv < 0.0) || any(uv > 1.0)) return 0.0;
            return SAMPLE_TEXTURE2D_LOD(_YankiTrailMap, sampler_YankiTrailMap, uv, 0).r;
        }

        // R = packed snow, G = bare ground: vertex color on the yard mesh, mask texture on the terrain.
        half2 GroundMask(float3 positionWS, half4 vertexColor)
        {
            if (_UseMaskMap > 0.5)
                return SAMPLE_TEXTURE2D_LOD(_MaskMap, sampler_MaskMap, (positionWS.xz - _MaskArea.xy) * _MaskArea.zw, 0).rg;
            return vertexColor.rg;
        }

        float3 DisplaceSnow(float3 positionWS, float bareGround)
        {
            float trail = TrailAt(TrailUV(positionWS));
            positionWS.y -= trail * _TrailDepth * (1.0 - bareGround);
            return positionWS;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _FORWARD_PLUS
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                half4 color : TEXCOORD2;
                half fogFactor : TEXCOORD3;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                half2 mask = GroundMask(positionWS, input.color);
                positionWS = DisplaceSnow(positionWS, mask.g);
                output.positionWS = positionWS;
                output.positionCS = TransformWorldToHClip(positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.color = half4(mask, 0, 1);
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half3 Diffuse(Light light, float3 normalWS)
            {
                // Wrapped diffuse: snow scatters light, so shadows stay soft and blue.
                half ndl = saturate((dot(normalWS, light.direction) + 0.35) / 1.35);
                return light.color * (light.distanceAttenuation * light.shadowAttenuation * ndl);
            }

            float Hash(float2 p) { return frac(sin(dot(p, float2(12.9898, 78.233))) * 43758.5453); }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 normalWS = normalize(input.normalWS);
                float2 uv = TrailUV(input.positionWS);
                float trail = TrailAt(uv);

                // Rebuild a normal from the trail gradient so the print walls catch light.
                float2 texel = _YankiTrailMap_TexelSize.xy;
                float tx = TrailAt(uv + float2(texel.x, 0)) - TrailAt(uv - float2(texel.x, 0));
                float tz = TrailAt(uv + float2(0, texel.y)) - TrailAt(uv - float2(0, texel.y));
                normalWS = normalize(normalWS + float3(tx, 0, tz) * _TrailNormalStrength);

                float noise = SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, input.positionWS.xz * _NoiseScale).r;
                float noiseFine = SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, input.positionWS.xz * _NoiseScale * 7.3).r;

                half packed = saturate(input.color.r);
                half bare = saturate(input.color.g * (1.2 - _YankiSnowCoverage));
                half3 albedo = lerp(_SnowColor.rgb, _PackedColor.rgb, packed);
                albedo *= lerp(0.92, 1.04, noise) * lerp(0.97, 1.02, noiseFine);
                albedo = lerp(albedo, _TrailColor.rgb, saturate(trail * 1.4) * 0.75);
                albedo = lerp(albedo, _GroundColor.rgb * lerp(0.7, 1.1, noise), bare);

                // Wind strips snow off steep faces: grey rock with lingering streaks of snow.
                float rockNoise = SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, input.positionWS.xz * _NoiseScale * 0.21).r;
                half rock = saturate((_RockSlope.x - normalWS.y) / max(0.01, _RockSlope.x - _RockSlope.y) + (rockNoise - 0.5) * 0.8);
                rock *= saturate(1.3 - _YankiSnowCoverage * 0.4);
                albedo = lerp(albedo, _RockColor.rgb * lerp(0.6, 1.2, noiseFine), rock);
                bare = max(bare, rock);

                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                half3 ambient = SampleSH(normalWS);
                half3 lighting = ambient + Diffuse(mainLight, normalWS);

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
                #endif

                half3 color = albedo * lighting;

                // Sparkles: tiny cells that glint towards the main light when viewed at the right angle.
                float3 viewWS = normalize(GetWorldSpaceViewDir(input.positionWS));
                float2 cell = floor(input.positionWS.xz * _SparkleScale);
                float h = Hash(cell);
                float3 glintNormal = normalize(float3(Hash(cell + 3.1) - 0.5, 1.2, Hash(cell + 7.7) - 0.5));
                float3 halfDir = normalize(mainLight.direction + viewWS);
                float glint = step(0.985, h) * pow(saturate(dot(glintNormal, halfDir)), 120.0);
                color += glint * _SparkleIntensity * mainLight.color * mainLight.shadowAttenuation * (1.0 - bare) * (1.0 - packed * 0.7);

                color = MixFog(color, input.fogFactor);
                return half4(color, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0

            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/CommonMaterial.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; };

            float4 ShadowVert(Attributes input) : SV_POSITION
            {
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                positionWS = DisplaceSnow(positionWS, GroundMask(positionWS, input.color).g);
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
                return positionCS;
            }

            half4 ShadowFrag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask R

            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag

            struct Attributes { float4 positionOS : POSITION; half4 color : COLOR; };

            float4 DepthVert(Attributes input) : SV_POSITION
            {
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                return TransformWorldToHClip(DisplaceSnow(positionWS, GroundMask(positionWS, input.color).g));
            }

            half DepthFrag(float4 positionCS : SV_POSITION) : SV_Target { return positionCS.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma vertex NormalsVert
            #pragma fragment NormalsFrag

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; };

            Varyings NormalsVert(Attributes input)
            {
                Varyings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(DisplaceSnow(positionWS, GroundMask(positionWS, input.color).g));
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 NormalsFrag(Varyings input) : SV_Target { return half4(normalize(input.normalWS), 0); }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
