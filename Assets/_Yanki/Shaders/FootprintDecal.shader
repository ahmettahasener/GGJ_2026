// Yanki/FootprintDecal: one boot print pressed into snow, drawn instanced on a small quad that
// lies on the ground. The print texture is a height map (R = pressed depth, G = pushed-up rim);
// the shader builds a normal from it and lights it, so the sole, the lugs and the heel read as
// a real dent under any light. _Fade (per instance) lets new snow fill the print back in.
Shader "Yanki/FootprintDecal"
{
    Properties
    {
        _PrintTex("Print height (R depth, G rim)", 2D) = "black" {}
        _SnowColor("Snow", Color) = (0.9, 0.93, 0.97, 1)
        _PressedColor("Pressed snow", Color) = (0.6, 0.67, 0.76, 1)
        _Relief("Relief strength", Float) = 5
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-60" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            Offset -2, -2

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _SHADOWS_SOFT

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_PrintTex);
            SAMPLER(sampler_PrintTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _PrintTex_TexelSize;
                half4 _SnowColor;
                half4 _PressedColor;
                float _Relief;
            CBUFFER_END

            UNITY_INSTANCING_BUFFER_START(Props)
                UNITY_DEFINE_INSTANCED_PROP(float, _Fade)
            UNITY_INSTANCING_BUFFER_END(Props)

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
                float3 positionWS : TEXCOORD1;
                float3 tangentWS : TEXCOORD2;
                float3 bitangentWS : TEXCOORD3;
                float3 normalWS : TEXCOORD4;
                float fogFactor : TEXCOORD5;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = p.positionCS;
                output.positionWS = p.positionWS;
                output.uv = input.uv;
                output.tangentWS = normalize(TransformObjectToWorldDir(float3(1, 0, 0)));
                output.bitangentWS = normalize(TransformObjectToWorldDir(float3(0, 0, 1)));
                output.normalWS = normalize(TransformObjectToWorldDir(float3(0, 1, 0)));
                output.fogFactor = ComputeFogFactor(p.positionCS.z);
                return output;
            }

            float Height(float2 uv)
            {
                half2 s = SAMPLE_TEXTURE2D(_PrintTex, sampler_PrintTex, uv).rg;
                return s.g * 0.45 - s.r;   // rim up, print down
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float fade = UNITY_ACCESS_INSTANCED_PROP(Props, _Fade);
                half2 s = SAMPLE_TEXTURE2D(_PrintTex, sampler_PrintTex, input.uv).rg;

                float2 texel = _PrintTex_TexelSize.xy;
                float hx = Height(input.uv + float2(texel.x, 0)) - Height(input.uv - float2(texel.x, 0));
                float hz = Height(input.uv + float2(0, texel.y)) - Height(input.uv - float2(0, texel.y));
                float relief = _Relief * fade;
                float3 normalTS = normalize(float3(-hx * relief, 1.0, -hz * relief));
                float3 normalWS = normalize(normalTS.x * input.tangentWS + normalTS.y * input.normalWS + normalTS.z * input.bitangentWS);

                Light light = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                half ndotl = saturate(dot(normalWS, light.direction));
                half3 ambient = SampleSH(normalWS);
                half3 albedo = lerp(_SnowColor.rgb, _PressedColor.rgb, saturate(s.r * 1.2) * fade);
                half3 color = albedo * (light.color * ndotl * light.shadowAttenuation + ambient);
                color = MixFog(color, input.fogFactor);

                half alpha = saturate(max(s.r, s.g) * 2.2) * fade;
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
}
