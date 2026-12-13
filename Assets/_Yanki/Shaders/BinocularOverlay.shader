// Full-screen binocular look, drawn as a UI overlay that MULTIPLIES the scene:
// two overlapping lens circles (black outside), soft lens falloff and vignette, a cold glass tint,
// a faint rangefinder reticle, slight edge darkening of the overlap seam and animated grain.
Shader "Yanki/UI/Binoculars"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Tint ("Glass tint", Color) = (0.93, 1.0, 0.97, 1)
        _Radius ("Lens radius (screen heights)", Range(0.2, 0.7)) = 0.47
        _Separation ("Lens separation", Range(0.0, 0.6)) = 0.3
        _Softness ("Edge softness", Range(0.001, 0.1)) = 0.022
        _Vignette ("Lens vignette", Range(0, 2)) = 0.75
        _Grain ("Grain", Range(0, 0.3)) = 0.07
        _Reticle ("Reticle strength", Range(0, 1)) = 0.55
    }

    SubShader
    {
        Tags { "Queue" = "Overlay" "RenderType" = "Transparent" "IgnoreProjector" = "True" "PreviewType" = "Plane" "CanUseSpriteAtlas" = "True" }
        Cull Off
        ZWrite Off
        ZTest Always
        Blend DstColor Zero

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
            };

            float4 _Tint;
            float _Radius, _Separation, _Softness, _Vignette, _Grain, _Reticle;

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }

            float hash(float2 p)
            {
                p = frac(p * float2(443.897, 441.423));
                p += dot(p, p.yx + 19.19);
                return frac((p.x + p.y) * p.x);
            }

            // 1 on the line, 0 away from it (width in screen-height units)
            float line1(float d, float w) { return 1.0 - smoothstep(w * 0.5, w, abs(d)); }

            float4 frag (v2f i) : SV_Target
            {
                float aspect = _ScreenParams.x / _ScreenParams.y;
                float2 p = (i.uv - 0.5) * float2(aspect, 1.0);

                // Two lenses side by side; the union is what you see through.
                float2 cL = float2(-_Separation * 0.5, 0.0);
                float2 cR = float2( _Separation * 0.5, 0.0);
                float dL = length(p - cL);
                float dR = length(p - cR);
                float d = min(dL, dR);
                float lens = 1.0 - smoothstep(_Radius - _Softness, _Radius + _Softness, d);

                // Light falls off towards each lens rim; the seam where the circles meet is a bit darker.
                float rim = saturate(d / _Radius);
                float vignette = 1.0 - _Vignette * pow(rim, 3.0);
                float seam = 1.0 - 0.25 * (1.0 - smoothstep(0.0, 0.08, abs(dL - dR))) * step(abs(p.x), _Separation * 0.5);

                // Thin rangefinder: horizontal scale with ticks and a short vertical stroke.
                float w = 1.6 / _ScreenParams.y;
                float hx = line1(p.y, w) * step(abs(p.x), 0.22);
                float ticks = line1(frac(p.x / 0.04 + 0.5) - 0.5, w * 25.0) * step(abs(p.y), 0.012) * step(abs(p.x), 0.22);
                float vy = line1(p.x, w) * step(abs(p.y), 0.09) * step(0.015, abs(p.y));
                float reticle = saturate(hx + ticks + vy) * _Reticle;

                float grain = (hash(i.uv * _ScreenParams.xy + floor(_Time.y * 24.0)) - 0.5) * _Grain;

                float3 glass = _Tint.rgb * vignette * seam * (1.0 - reticle) + grain;
                float3 result = lerp(float3(0, 0, 0), glass, lens);
                return float4(saturate(result), 1.0);
            }
            ENDHLSL
        }
    }
}
