// Hidden/Yanki/SnowStamp: ping-pong blit used by SnowTrailSystem.
// R channel = trail depth (0 = untouched snow, 1 = pressed down to the ground).
// Each blit: refill (new snow fills the trails) then stamp up to 16 elliptical prints.
Shader "Hidden/Yanki/SnowStamp"
{
    Properties
    {
        _MainTex("Source", 2D) = "black" {}
    }

    SubShader
    {
        Cull Off ZWrite Off ZTest Always

        Pass
        {
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float _Refill;                 // depth removed this blit
            int _StampCount;
            float4 _Stamps[16];            // xy = uv centre, z = radius (uv), w = depth
            float4 _StampShape[16];        // x = cos(yaw), y = sin(yaw), z = aspect (length / width), w = softness

            struct Attributes { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.pos = UnityObjectToClipPos(input.vertex);
                output.uv = input.uv;
                return output;
            }

            float4 Frag(Varyings input) : SV_Target
            {
                float depth = tex2D(_MainTex, input.uv).r;
                depth = max(0.0, depth - _Refill);

                for (int i = 0; i < _StampCount; i++)
                {
                    float2 delta = input.uv - _Stamps[i].xy;
                    float2 rotated = float2(delta.x * _StampShape[i].x - delta.y * _StampShape[i].y,
                                            delta.x * _StampShape[i].y + delta.y * _StampShape[i].x);
                    rotated.y /= max(_StampShape[i].z, 0.01);
                    float d = length(rotated) / max(_Stamps[i].z, 1e-5);
                    float print = smoothstep(1.0, 1.0 - _StampShape[i].w, d) * _Stamps[i].w;
                    depth = max(depth, print);
                }
                return float4(depth, 0, 0, 1);
            }
            ENDCG
        }
    }
}
