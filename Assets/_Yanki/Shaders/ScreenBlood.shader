// Blood on the lens, drawn procedurally over the whole screen (a UI overlay image).
// Each hit (_Hits[i] = screen uv x, y, size, start time) is blood thrown at the camera: a torn,
// streaky splat stretched along the throw (noise-shaped, with gaps and fingers, never a round blob),
// a spray of droplets flung past it in the same direction, and thin runs crawling down the glass
// from its lower edge, slowing as they go, a bead at each tip.
// It is drawn as a filter: the view behind is multiplied by what blood lets through (thin films a
// deep translucent red, thick blood almost black), so bright snow behind never turns it pink. A
// second, additive pass puts a faint wet sheen on the thick parts.
Shader "Hidden/Yanki/ScreenBlood"
{
    Properties
    {
        [PerRendererData] _MainTex ("Unused", 2D) = "white" {}
        _Opacity ("Opacity", Range(0,1)) = 1
        _Aspect ("Aspect (w/h)", Float) = 1.7778
    }
    SubShader
    {
        Tags { "Queue"="Overlay" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" }
        Cull Off ZWrite Off ZTest Always

        CGINCLUDE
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

        float fbm(float2 p)
        {
            float v = 0.0, a = 0.5;
            for (int o = 0; o < 4; o++)
            {
                v += a * noise2(p);
                p = p * 2.03 + 17.1;
                a *= 0.5;
            }
            return v;
        }

        // Thickness of the blood at p (aspect-corrected screen space, y up): 0 none .. 1 thick.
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
                if (_Now < h.w) continue;
                float seed = h.w * 13.17 + i * 7.31;
                // It lands as a fast splash-out (first 0.09 s).
                float grow = saturate(age / 0.09);
                grow = 1.0 - (1.0 - grow) * (1.0 - grow);

                // The direction it was thrown: the splat stretches along it, the spray flies on.
                float th = hash11(seed * 1.9) * 6.2832;
                float2 ax = float2(cos(th), sin(th));
                float2 ay = float2(-ax.y, ax.x);
                float2 d = p - c;
                float2 local = float2(dot(d, ax), dot(d, ay));
                // Leading side longer than the trailing side (an impact smear).
                float stretch = local.x > 0.0 ? 1.7 : 0.9;
                float2 q = float2(local.x / stretch, local.y) / max(r * grow, 1e-4);

                // Torn shape: radial falloff broken up by warped noise; fingers along the throw.
                float2 warp = float2(fbm(q * 1.4 + seed), fbm(q * 1.4 + seed + 5.2)) - 0.5;
                float n = fbm(q * 2.2 + warp * 1.6 + seed * 0.37);
                float fingers = noise2(float2(local.y / max(r, 1e-4) * 9.0, seed)) * saturate(local.x / max(r, 1e-4));
                float body = 1.15 - length(q) + (n - 0.5) * 1.1 + fingers * 0.45;
                float splat = smoothstep(0.0, 0.22, body);
                // Thicker in the middle, a thin film round the torn edges.
                float core = smoothstep(0.15, 0.75, body);
                thick = max(thick, splat * lerp(0.45, 1.0, core));

                // Spray: droplets flung on past the splat, elongated in flight.
                for (int k = 0; k < 10; k++)
                {
                    float hk = hash11(seed + k * 3.1);
                    float spread = (hash11(seed + k * 7.7) - 0.5) * 1.4;
                    float far = r * (1.1 + hk * 1.9) * grow;
                    float2 dir = normalize(ax + ay * spread);
                    float2 dc = c + dir * far;
                    float dr = r * (0.025 + hash11(seed + k * 9.3) * hash11(seed + k * 4.1) * 0.12);
                    float2 dd = p - dc;
                    float2 dl = float2(dot(dd, dir) / 1.8, dot(dd, float2(-dir.y, dir.x)));
                    float drop = smoothstep(dr, dr * 0.45, length(dl));
                    thick = max(thick, drop * 0.9);
                }

                // Runs: thin trails crawling down from the splat, slowing as they go, a bead at
                // each tip. Some never get far.
                for (int j = 0; j < 6; j++)
                {
                    float hx = hash11(seed + j * 11.3);
                    float x0 = c.x + (hx - 0.5) * 1.3 * r;
                    float top = c.y - r * (0.15 + 0.3 * hash11(seed + j * 2.9));
                    float speed = (0.025 + hash11(seed + j * 4.7) * 0.06) * r / 0.1;
                    float maxLen = r * (0.4 + hash11(seed + j * 6.1) * hash11(seed + j * 1.3) * 5.0);
                    float len = min(maxLen, speed * pow(max(0.0, age - 0.3), 0.6));
                    float w = r * (0.02 + hash11(seed + j * 8.3) * 0.035);
                    float y = p.y;
                    if (y > top || y < top - len - w * 3.0) continue;
                    float along = saturate((top - y) / max(len, 1e-4));
                    float x = x0 + (noise2(float2(y * 22.0, seed + j)) - 0.5) * w * 2.0;
                    float width = w * lerp(1.0, 0.6, along);
                    float trail = smoothstep(width, width * 0.3, abs(p.x - x));
                    float bead = smoothstep(w * 1.6, w * 0.5, length(p - float2(x, top - len)));
                    thick = max(thick, max(trail * 0.75, bead));
                }
            }
            return saturate(thick);
        }
        ENDCG

        // Pass 1: the blood as a filter over the view.
        Pass
        {
            Blend DstColor Zero
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            fixed4 frag(v2f i) : SV_Target
            {
                float2 p = float2(i.uv.x * _Aspect, i.uv.y);
                float t = Field(p) * _Opacity * i.color.a;
                if (t <= 0.002) return 1;
                // What gets through (linear): a thin film passes deep red, thick blood almost nothing.
                float3 film = float3(0.42, 0.012, 0.008);
                float3 pool = float3(0.035, 0.0, 0.0);
                float3 through = lerp(film, pool, smoothstep(0.5, 0.95, t));
                return fixed4(lerp(float3(1, 1, 1), through, saturate(t * 3.0)), 1);
            }
            ENDCG
        }

        // Pass 2: a faint wet sheen where it is thick, lit from above.
        Pass
        {
            Blend One One
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            fixed4 frag(v2f i) : SV_Target
            {
                float2 p = float2(i.uv.x * _Aspect, i.uv.y);
                float t = Field(p);
                if (t <= 0.3) return 0;
                float e = 0.002;
                float tx = Field(p + float2(e, 0)) - t;
                float ty = Field(p + float2(0, e)) - t;
                float3 n = normalize(float3(-tx * 8.0, -ty * 8.0, 1.0));
                float3 hv = normalize(normalize(float3(-0.35, 0.6, 0.72)) + float3(0, 0, 1));
                float spec = pow(saturate(dot(n, hv)), 60.0) * 0.12 * saturate((t - 0.3) * 2.0) * _Opacity;
                return fixed4(spec * float3(0.5, 0.08, 0.06), 0);
            }
            ENDCG
        }
    }
}
