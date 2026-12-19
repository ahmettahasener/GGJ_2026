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
        [Header(Frosted pane)]
        _Frosted("Frosted (whole pane)", Range(0, 1)) = 0
        _FrostedColor("Frosted Color", Color) = (0.78, 0.82, 0.86, 0.72)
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                half4 _RimColor;
                half4 _FrostColor;
                half _FrostHeight;
                half _Frosted;
                half4 _FrostedColor;
            CBUFFER_END

            float _YankiSnowCoverage;

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; float3 viewWS : TEXCOORD1; float2 uv : TEXCOORD2; half fog : TEXCOORD3; float3 positionWS : TEXCOORD4; };

            float Hash(float3 p)
            {
                p = frac(p * 0.3183099 + 0.1);
                p *= 17.0;
                return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
            }

            float ValueNoise(float3 p)
            {
                float3 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(lerp(Hash(i), Hash(i + float3(1, 0, 0)), f.x), lerp(Hash(i + float3(0, 1, 0)), Hash(i + float3(1, 1, 0)), f.x), f.y),
                            lerp(lerp(Hash(i + float3(0, 0, 1)), Hash(i + float3(1, 0, 1)), f.x), lerp(Hash(i + float3(0, 1, 1)), Hash(i + float3(1, 1, 1)), f.x), f.y), f.z);
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.viewWS = GetWorldSpaceViewDir(positionWS);
                output.uv = input.uv;
                output.positionWS = positionWS;
                output.fog = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float facing = abs(dot(normalize(input.normalWS), normalize(input.viewWS)));
                half rim = pow(1.0 - facing, 3.0);
                half4 color = lerp(_Tint, _RimColor, rim);

                // Faint diagonal sheen so the pane reads as a surface, not a tinted hole.
                half sheen = smoothstep(0.35, 0.0, abs(input.uv.x - input.uv.y * 0.6 - 0.25)) * 0.06;
                color.rgb += sheen;
                color.a += sheen;

                // Frost creeping in from the bottom and the corners of the pane (uv runs 0..1).
                float2 edge = min(input.uv, 1.0 - input.uv);
                half frostLine = _FrostHeight * _YankiSnowCoverage;
                half frost = saturate((frostLine - input.uv.y) * 6.0);
                frost = max(frost, saturate((frostLine * 0.5 - min(edge.x, edge.y)) * 10.0));
                color = lerp(color, _FrostColor, frost);

                // Frosted (acid-etched) pane: milky and lit like the room around it, so it never
                // glows in the dark or flares behind on-screen text. Things behind it are shapes.
                if (_Frosted > 0.001)
                {
                    float grain = ValueNoise(input.positionWS * 90.0) * 0.6 + ValueNoise(input.positionWS * 23.0) * 0.4;
                    half3 ambient = SampleSH(normalize(input.normalWS)) + SampleSH(-normalize(input.normalWS));
                    half3 lit = _FrostedColor.rgb * saturate(ambient * 0.42 + 0.025);
                    half alpha = _FrostedColor.a * (0.85 + grain * 0.3);
                    color = lerp(color, half4(lit, alpha), _Frosted);
                }
                color.rgb = MixFog(color.rgb, input.fog);
                return color;
            }
            ENDHLSL
        }
    }
}
