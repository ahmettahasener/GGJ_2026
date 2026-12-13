// Yanki/SnowFlake: additive-ish soft particle for falling and blowing snow (Shuriken).
Shader "Yanki/SnowFlake"
{
    Properties
    {
        _MainTex("Flake", 2D) = "white" {}
        _Color("Color", Color) = (0.9, 0.93, 1, 0.85)
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            Name "SnowFlake"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _Color;
            CBUFFER_END

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; half fog : TEXCOORD1; };

            // Indoor boxes from WeatherController: flakes inside them are hidden (no snow through roofs).
            float _YankiInteriorCount;   // set with SetGlobalFloat: a float, so it is never misread
            float4 _YankiInteriorMin[8];
            float4 _YankiInteriorMax[8];
            float _YankiDayFactor;

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(positionWS);
                output.uv = TRANSFORM_TEX(input.uv, _MainTex);
                output.color = input.color * _Color;
                // Flakes are dim at night; they only read where light hits them.
                output.color.rgb *= lerp(0.18, 1.0, _YankiDayFactor);

                // A small margin hides flakes whose quads straddle a wall.
                float3 centre = positionWS;
                [unroll] for (int i = 0; i < 8; i++)
                {
                    if (i < (int)(_YankiInteriorCount + 0.5) &&
                        all(centre > _YankiInteriorMin[i].xyz - 0.25) && all(centre < _YankiInteriorMax[i].xyz + 0.25))
                        output.color.a = 0;
                }

                output.fog = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half4 color = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv) * input.color;
                // Fog fades distant flakes into the storm instead of tinting them.
                color.a *= saturate(input.fog + 0.15);
                return color;
            }
            ENDHLSL
        }
    }
}
