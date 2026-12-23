// Yanki/PropLit
// PBR shader for scanned props (Poly Haven) and characters: base colour, normal map, roughness /
// metal / AO (separate maps or packed ARM), plus two overlays the story needs:
//   snow:  settles on up-facing surfaces (after normal mapping), driven by _SnowAmount and the
//          global _YankiSnowCoverage, so outdoor props and people coming in from the storm look it.
//   blood: dark, wet red in noisy patches (_BloodAmount, _BloodCenter/_BloodRadius in object
//          space for a wound, plus global splatter), for bodies.
Shader "Yanki/PropLit"
{
    Properties
    {
        [MainTexture] _BaseMap("Base Map", 2D) = "white" {}
        [MainColor] _BaseColor("Base Color", Color) = (1,1,1,1)
        [Normal] _BumpMap("Normal Map", 2D) = "bump" {}
        _BumpScale("Normal Strength", Float) = 1
        _RoughMap("Roughness Map (R)", 2D) = "white" {}
        _MetalMap("Metallic Map (R)", 2D) = "black" {}
        _ArmMap("ARM Map (R=AO G=Rough B=Metal)", 2D) = "white" {}
        _UseArm("Use ARM map", Float) = 0
        _Roughness("Roughness Multiplier", Range(0,2)) = 1
        _Metallic("Metallic Multiplier", Range(0,1)) = 1
        _OcclusionStrength("AO Strength", Range(0,1)) = 1
        _AlphaMap("Alpha Map (R, multiplies base alpha)", 2D) = "white" {}
        _Cutoff("Alpha Cutoff", Range(0,1)) = 0.5
        [Toggle(_ALPHATEST_ON)] _AlphaClip("Alpha Clip", Float) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull", Float) = 2

        _VertexTint("Vertex Colour (baked occlusion)", Range(0,1)) = 0

        [Header(Snow)]
        _SnowAmount("Snow Amount", Range(0,1)) = 0
        _SnowColor("Snow Color", Color) = (0.86,0.89,0.94,1)
        _SnowMap("Snow Noise", 2D) = "white" {}
        _SnowSharpness("Snow Edge Sharpness", Range(1,32)) = 5
        _SnowWorldScale("Snow Noise World Scale", Float) = 1.2

        [Header(Blood)]
        _BloodAmount("Blood Amount", Range(0,1)) = 0
        _BloodColor("Blood Color", Color) = (0.22,0.015,0.015,1)
        _BloodCenter("Wound Centre (object space)", Vector) = (0,1.5,0,0)
        _BloodRadius("Wound Radius", Float) = 0.35
        _BloodScale("Splatter Scale", Float) = 6

        [HDR] _EmissionColor("Emission", Color) = (0,0,0,1)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half _BumpScale;
            half _UseArm;
            half _Roughness;
            half _Metallic;
            half _OcclusionStrength;
            half _Cutoff;
            half _SnowAmount;
            half4 _SnowColor;
            half _SnowSharpness;
            float _SnowWorldScale;
            half _BloodAmount;
            half4 _BloodColor;
            float4 _BloodCenter;
            float _BloodRadius;
            float _BloodScale;
            half4 _EmissionColor;
            half _VertexTint;
        CBUFFER_END

        TEXTURE2D(_BaseMap);    SAMPLER(sampler_BaseMap);
        TEXTURE2D(_BumpMap);    SAMPLER(sampler_BumpMap);
        TEXTURE2D(_RoughMap);   SAMPLER(sampler_RoughMap);
        TEXTURE2D(_MetalMap);   SAMPLER(sampler_MetalMap);
        TEXTURE2D(_ArmMap);     SAMPLER(sampler_ArmMap);
        TEXTURE2D(_SnowMap);    SAMPLER(sampler_SnowMap);
        TEXTURE2D(_AlphaMap);   SAMPLER(sampler_AlphaMap);

        half Alpha(float2 uv)
        {
            return SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).a * _BaseColor.a * SAMPLE_TEXTURE2D(_AlphaMap, sampler_AlphaMap, uv).r;
        }

        float _YankiSnowCoverage;

        half Hash3(float3 p)
        {
            p = frac(p * 0.3183099 + 0.1);
            p *= 17.0;
            return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
        }

        half ValueNoise(float3 p)
        {
            float3 i = floor(p);
            float3 f = frac(p);
            f = f * f * (3.0 - 2.0 * f);
            return lerp(lerp(lerp(Hash3(i), Hash3(i + float3(1,0,0)), f.x), lerp(Hash3(i + float3(0,1,0)), Hash3(i + float3(1,1,0)), f.x), f.y),
                        lerp(lerp(Hash3(i + float3(0,0,1)), Hash3(i + float3(1,0,1)), f.x), lerp(Hash3(i + float3(0,1,1)), Hash3(i + float3(1,1,1)), f.x), f.y), f.z);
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
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _FORWARD_PLUS
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 tangentOS : TANGENT;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float4 tangentWS : TEXCOORD3;
                float3 positionOS : TEXCOORD4;
                half fogFactor : TEXCOORD5;
                half shade : TEXCOORD6;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs n = GetVertexNormalInputs(input.normalOS, input.tangentOS);
                output.positionCS = p.positionCS;
                output.positionWS = p.positionWS;
                output.positionOS = input.positionOS.xyz;
                output.normalWS = n.normalWS;
                output.tangentWS = float4(n.tangentWS, input.tangentOS.w * GetOddNegativeScale());
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.fogFactor = ComputeFogFactor(p.positionCS.z);
                output.shade = lerp(1.0, input.color.r, _VertexTint);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                half4 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv) * _BaseColor;
                #ifdef _ALPHATEST_ON
                    albedo.a *= SAMPLE_TEXTURE2D(_AlphaMap, sampler_AlphaMap, input.uv).r;
                    clip(albedo.a - _Cutoff);
                #endif

                half3 normalTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, input.uv), _BumpScale);
                float3 bitangent = input.tangentWS.w * cross(input.normalWS, input.tangentWS.xyz);
                float3 normalWS = NormalizeNormalPerPixel(TransformTangentToWorld(normalTS, half3x3(input.tangentWS.xyz, bitangent, input.normalWS)));

                half roughness, metallic, occlusion;
                if (_UseArm > 0.5)
                {
                    half3 arm = SAMPLE_TEXTURE2D(_ArmMap, sampler_ArmMap, input.uv).rgb;
                    occlusion = arm.r; roughness = arm.g; metallic = arm.b;
                }
                else
                {
                    roughness = SAMPLE_TEXTURE2D(_RoughMap, sampler_RoughMap, input.uv).r;
                    metallic = SAMPLE_TEXTURE2D(_MetalMap, sampler_MetalMap, input.uv).r;
                    occlusion = 1.0;
                }
                roughness = saturate(roughness * _Roughness);
                metallic = saturate(metallic * _Metallic);
                occlusion = lerp(1.0, occlusion, _OcclusionStrength);

                albedo.rgb *= input.shade;

                // Snow on what faces up.
                half coverage = saturate(_SnowAmount * _YankiSnowCoverage);
                if (coverage > 0.001)
                {
                    half noise = SAMPLE_TEXTURE2D(_SnowMap, sampler_SnowMap, input.positionWS.xz * _SnowWorldScale).r;
                    half snow = saturate((normalWS.y - (1.0 - coverage)) * _SnowSharpness + (noise - 0.5) * 2.0 * coverage);
                    albedo.rgb = lerp(albedo.rgb, _SnowColor.rgb * lerp(0.88, 1.04, noise), snow);
                    roughness = lerp(roughness, 0.75, snow);
                    metallic = lerp(metallic, 0.0, snow);
                    normalWS = normalize(lerp(normalWS, input.normalWS, snow * 0.6));
                }

                // Blood: a wound patch plus noisy splatter, wet (smooth) where it is thick.
                if (_BloodAmount > 0.001)
                {
                    float3 p = input.positionOS;
                    half n = ValueNoise(p * _BloodScale) * 0.65 + ValueNoise(p * _BloodScale * 3.1) * 0.35;
                    half wound = saturate(1.0 - distance(p, _BloodCenter.xyz) / max(_BloodRadius, 0.001));
                    half soak = saturate(wound * 2.2 + (n - 0.5) * 0.9 - (1.0 - _BloodAmount));
                    half splatter = saturate((n - (1.0 - _BloodAmount * 0.38)) * 6.0);
                    half blood = saturate(max(soak, splatter));
                    // Thick and wet at the wound, dried brown at the edges.
                    half3 bloodColor = lerp(_BloodColor.rgb * half3(1.25, 0.9, 0.8), _BloodColor.rgb * 0.55, wound);
                    albedo.rgb = lerp(albedo.rgb, bloodColor * lerp(0.7, 1.15, n), blood);
                    roughness = lerp(roughness, 0.22, blood * wound);
                }

                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.normalWS = normalWS;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                inputData.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                inputData.fogCoord = input.fogFactor;
                inputData.bakedGI = SampleSH(normalWS);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                inputData.shadowMask = half4(1, 1, 1, 1);

                SurfaceData surface = (SurfaceData)0;
                surface.albedo = albedo.rgb;
                surface.alpha = albedo.a;
                surface.metallic = metallic;
                surface.smoothness = 1.0 - roughness;
                surface.normalTS = normalTS;
                surface.occlusion = occlusion;
                surface.emission = _EmissionColor.rgb;
                surface.specular = half3(0, 0, 0);

                half4 color = UniversalFragmentPBR(inputData, surface);
                color.rgb = MixFog(color.rgb, inputData.fogCoord);
                return half4(color.rgb, 1.0);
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
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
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
                    clip(Alpha(input.uv) - _Cutoff);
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
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return output;
            }

            half DepthFrag(Varyings input) : SV_Target
            {
                #ifdef _ALPHATEST_ON
                    clip(Alpha(input.uv) - _Cutoff);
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
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 NormalsFrag(Varyings input) : SV_Target
            {
                #ifdef _ALPHATEST_ON
                    clip(Alpha(input.uv) - _Cutoff);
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
