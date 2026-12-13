// Yanki/FullScreen/AerialHaze: depth-based haze drawn by a Full Screen Pass renderer feature
// before transparents. Two layers on top of Unity's own fog:
//  - ground mist: dense, hugs the ground (fast height falloff), capped so it never fully hides
//    the trees behind it: the second and third rows of trees turn to grey silhouettes.
//  - air: thin, slow height falloff, capped below 1, so ridge behind ridge stays readable as
//    lighter and lighter silhouettes instead of vanishing into white.
// Parameters come from AerialHaze.cs as globals; the colour follows the fog colour.
Shader "Yanki/FullScreen/AerialHaze"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off Cull Off ZTest Always

        Pass
        {
            Name "AerialHaze"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            float4 _YankiHazeTint;    // rgb multiplies the fog colour, a = overall strength (0 = off)
            float4 _YankiHazeMist;    // x = density (1/m), y = max opacity, z = height falloff (1/m), w = start distance
            float4 _YankiHazeAir;     // x = density (1/m), y = max opacity, z = height falloff (1/m), w = base height
            float  _YankiHazeGround;  // world height of the mist layer's floor

            // Mean density factor along the ray for an exponential height profile exp(-k * (y - base)).
            float HeightFactor(float y0, float y1, float k)
            {
                y0 = max(y0, 0.0);
                y1 = max(y1, 0.0);
                float dy = y1 - y0;
                float a = exp(-k * y0);
                if (abs(dy) < 0.01) return a;
                return (a - exp(-k * y1)) / (k * dy);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                half4 color = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv);
                if (_YankiHazeTint.a <= 0.0) return color;

                float rawDepth = SampleSceneDepth(uv);
            #if UNITY_REVERSED_Z
                if (rawDepth <= 1e-6) return color;   // sky: drawn by the sky shader with its own horizon
            #else
                if (rawDepth >= 1.0 - 1e-6) return color;
            #endif

                float3 positionWS = ComputeWorldSpacePosition(uv, rawDepth, UNITY_MATRIX_I_VP);
                float3 camera = _WorldSpaceCameraPos;
                float distance = length(positionWS - camera);

                float mistLength = max(0.0, distance - _YankiHazeMist.w);
                float mistHeight = HeightFactor(camera.y - _YankiHazeGround, positionWS.y - _YankiHazeGround, _YankiHazeMist.z);
                float mist = _YankiHazeMist.y * (1.0 - exp(-_YankiHazeMist.x * mistLength * mistHeight));

                float airHeight = HeightFactor(camera.y - _YankiHazeAir.w, positionWS.y - _YankiHazeAir.w, _YankiHazeAir.z);
                float air = _YankiHazeAir.y * (1.0 - exp(-_YankiHazeAir.x * distance * airHeight));

                float haze = (1.0 - (1.0 - mist) * (1.0 - air)) * _YankiHazeTint.a;
                half3 hazeColor = unity_FogColor.rgb * _YankiHazeTint.rgb;
                color.rgb = lerp(color.rgb, hazeColor, saturate(haze));
                return color;
            }
            ENDHLSL
        }
    }
}
