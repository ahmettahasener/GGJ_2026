// Yanki/Glass: dirty, slightly frosted window glass. Transparent, unlit tint plus a fresnel rim
// so windows read as glass at night. Frost grows from the bottom edge with _YankiSnowCoverage.
Shader "Yanki/Glass"
{
    Properties
    {
        _Tint("Tint", Color) = (0.55, 0.65, 0.7, 0.18)
        _RimColor("Rim Color", Color) = (0.7, 0.8, 0.85, 0.35)
        _FrostColor("Frost Color", Color) = (0.85, 0.9, 0.95, 0.75)
        _FrostHeight("Frost Height (UV v)", Range(0, 1)) = 0.25
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            Name "Glass"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                half4 _RimColor;
                half4 _FrostColor;
                half _FrostHeight;
            CBUFFER_END

            float _YankiSnowCoverage;

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; float3 viewWS : TEXCOORD1; float2 uv : TEXCOORD2; half fog : TEXCOORD3; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.viewWS = GetWorldSpaceViewDir(positionWS);
                output.uv = input.uv;
                output.fog = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float facing = abs(dot(normalize(input.normalWS), normalize(input.viewWS)));
                half rim = pow(1.0 - facing, 3.0);
                half4 color = lerp(_Tint, _RimColor, rim);

                // Frost creeping up from the frame bottom (uv.y is world-space height on ProBuilder faces).
                half frostLine = _FrostHeight * _YankiSnowCoverage;
                half frost = saturate((frostLine - frac(input.uv.y)) * 6.0);
                color = lerp(color, _FrostColor, frost);
                color.rgb = MixFog(color.rgb, input.fog);
                return color;
            }
            ENDHLSL
        }
    }
}
