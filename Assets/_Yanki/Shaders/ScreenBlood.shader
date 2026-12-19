// Blood on the lens, drawn procedurally over the whole screen (a UI overlay image).
// Each hit (_Hits[i] = screen uv x, y, size, start time) leaves a ragged splash with a spray of
// droplets round it; from its lower edge thin runs crawl down the glass, slowing as they go, each
// with a heavier bead at its tip. The blood is thick and dark where it pools and thin and redder at
// its edges, with a wet highlight from a light above.
Shader "Hidden/Yanki/ScreenBlood"
{
    Properties
    {
        [PerRendererData] _MainTex ("Unused", 2D) = "white" {}
        _Opacity ("Opacity", Range(0,1)) = 0.93
        _Aspect ("Aspect (w/h)", Float) = 1.7778
    }
    SubShader
    {
        Tags { "Queue"="Overlay" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" }
        Cull Off ZWrite Off ZTest Always
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            #define MAX_HITS 12

            float4 _Hits[MAX_HITS];
            float _HitCount;
            float _Opacity;
            float _Aspect;
            float _Now;

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }

            float hash11(float n) { return frac(sin(n * 12.9898) * 43758.5453); }

            float noise2(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float n = i.x + i.y * 57.0;
                return lerp(lerp(hash11(n), hash11(n + 1.0), f.x), lerp(hash11(n + 57.0), hash11(n + 58.0), f.x), f.y);
            }

            // Thickness of the blood at p (aspect-corrected screen space, y up), 0 = none.
            float Field(float2 p)
            {
                float thick = 0.0;
                int count = (int)_HitCount;
                for (int i = 0; i < MAX_HITS; i++)
                {
                    if (i >= count) break;
                    float4 h = _Hits[i];
                    float2 c = float2(h.x * _Aspect, h.y);
                    float r = h.z;
                    float age = max(0.0, _Now - h.w);
                    float seed = h.w * 13.17 + i * 7.31;
                    // It lands with a fast splash-out (first 0.12 s).
                    float grow = saturate(age / 0.12);
                    grow = 1.0 - (1.0 - grow) * (1.0 - grow);

                    // The splash: a blob with a ragged, noisy rim.
                    float2 d = p - c;
                    // Thrown, not dropped: stretched along a random direction.
                    float th = hash11(seed * 1.9) * 6.2832;
                    float2 ax = float2(cos(th), sin(th));
                    float2 dl = float2(dot(d, ax) / 1.35, dot(d, float2(-ax.y, ax.x)) / 0.8);
                    float dist = length(dl);
                    // Rim noise from the direction (continuous all the way round, no seam), plus
                    // fine ragged detail from position.
                    float2 dir = dl / max(dist, 1e-5);
                    float rim = r * grow * (0.66 + 0.4 * noise2(dir * 2.3 + seed) + 0.18 * noise2(dir * 7.5 + seed * 1.7)
                        + 0.1 * noise2(p * 90.0 + seed));
                    // Thick all through, a sharp edge; the inside a little uneven.
                    float inner = 0.88 + 0.12 * noise2(p * 7.0 + seed * 3.0);
                    thick = max(thick, smoothstep(rim, rim * 0.86, dist) * inner);

                    // Spray: droplets flung out round it.
                    for (int k = 0; k < 5; k++)
                    {
                        float a = hash11(seed + k * 3.1) * 6.2832;
                        float far = r * (1.1 + hash11(seed + k * 5.7) * 1.1) * grow;
                        float dr = r * (0.04 + hash11(seed + k * 9.3) * 0.08);
                        float2 dc = c + float2(cos(a), sin(a)) * far;
                        float dd = length(p - dc);
                        thick = max(thick, smoothstep(dr, dr * 0.4, dd) * 0.8);
                    }

                    // Runs: thin trails crawling down from the splash's lower edge, slowing as they
                    // go (and some never get far), a heavier bead at each tip.
                    for (int j = 0; j < 5; j++)
                    {
                        float hx = hash11(seed + j * 11.3);
                        float x0 = c.x + (hx - 0.5) * 1.5 * r;
                        float top = c.y - r * (0.35 + 0.25 * hash11(seed + j * 2.9));
                        float speed = (0.03 + hash11(seed + j * 4.7) * 0.07) * r / 0.12;
                        float maxLen = r * (0.6 + hash11(seed + j * 6.1) * 3.4);
                        float len = min(maxLen, speed * pow(max(0.0, age - 0.25), 0.65));
                        float w = r * (0.035 + hash11(seed + j * 8.3) * 0.05);
                        float y = p.y;
                        if (y > top || y < top - len - w * 2.5) continue;
                        float along = saturate((top - y) / max(len, 1e-4));
                        // Wanders a little sideways as it runs.
                        float x = x0 + (noise2(float2(y * 18.0, seed + j)) - 0.5) * w * 1.6;
                        float width = w * lerp(1.0, 0.75, along);
                        float body = smoothstep(width, width * 0.35, abs(p.x - x));
                        float bead = smoothstep(w * 1.5, w * 0.6, length(p - float2(x, top - len)));
                        thick = max(thick, max(body * 0.85, bead));
                    }
                }
                return thick;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 p = float2(i.uv.x * _Aspect, i.uv.y);
                float t = Field(p);
                if (t <= 0.002) return 0;
                // A wet surface: normal from the thickness gradient, lit from above.
                float e = 0.0025;
                float tx = Field(p + float2(e, 0)) - t;
                float ty = Field(p + float2(0, e)) - t;
                float3 n = normalize(float3(-tx * 6.0, -ty * 6.0, 1.0));
                float3 l = normalize(float3(-0.35, 0.6, 0.72));
                float3 hv = normalize(l + float3(0, 0, 1));
                float spec = pow(saturate(dot(n, hv)), 48.0) * 0.3 * saturate(t * 2.0);
                float rimDark = saturate(length(float2(tx, ty)) * 40.0);

                // Linear-space colours (the UI is composited in linear): a dark, wet red.
                float3 thin = float3(0.13, 0.004, 0.003);
                float3 thickColour = float3(0.028, 0.0, 0.0);
                float3 col = lerp(thin, thickColour, smoothstep(0.55, 1.0, t));
                col *= 1.0 - rimDark * 0.4;
                col += spec * float3(1.0, 0.8, 0.8);
                float alpha = saturate(t * 2.6) * _Opacity * i.color.a;
                return fixed4(col, alpha);
            }
            ENDCG
        }
    }
}
