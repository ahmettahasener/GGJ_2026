// Fresh blood on a surface, drawn procedurally on a quad laid on a wall or a floor.
// _Kind 0: a splat where a thrown drop hit (stretched along the throw, torn edges, satellite drops).
// _Kind 1: the same on a wall, and from its lower edge runs that crawl down the wall over time,
//          slowing as they go, a heavier bead at each tip.
// _Kind 2: a pool spreading out over the floor (from under a door), growing then slowing, its
//          edge pushed ahead along a flow direction.
// Quad local units: uv 0..1 across _Size (metres); the blood centre sits at _Center (uv).
// Drawn as a filter (the surface is multiplied by what blood lets through), so it darkens what is
// under it the way a real stain does and never glows in the dark. A second pass adds a faint wet
// sheen towards the camera on pools and thick splats.
Shader "Yanki/BloodSurface"
{
    Properties
    {
        _Size ("Quad size (m)", Vector) = (1, 1, 0, 0)
        _Center ("Centre (uv)", Vector) = (0.5, 0.5, 0, 0)
        _Radius ("Radius (m)", Float) = 0.1
        _DripMax ("Longest run (m)", Float) = 0.5
        _Dir ("Throw direction (quad plane)", Vector) = (0, 1, 0, 0)
        _Start ("Start time", Float) = 0
        _Seed ("Seed", Float) = 1
        _Kind ("Kind", Float) = 0
        _Grow ("Pool grow time (s)", Float) = 6
    }
    SubShader
    {
        Tags { "Queue"="Transparent-10" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off ZWrite Off
        Offset -2, -2

        CGINCLUDE
        #include "UnityCG.cginc"

        float4 _Size, _Center, _Dir;
        float _Radius, _DripMax, _Start, _Seed, _Kind, _Grow;

        struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; float3 normal : NORMAL; };
        struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 wpos : TEXCOORD1; float3 wnormal : TEXCOORD2; };

        v2f vert(appdata v)
        {
            v2f o;
            o.pos = UnityObjectToClipPos(v.vertex);
            o.uv = v.uv;
            o.wpos = mul(unity_ObjectToWorld, v.vertex).xyz;
            o.wnormal = normalize(mul((float3x3)unity_ObjectToWorld, float3(0, 0, -1)));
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
            for (int o = 0; o < 4; o++) { v += a * noise2(p); p = p * 2.03 + 17.1; a *= 0.5; }
            return v;
        }

        // Thickness (0..1) at p, metres from the blood centre in the quad plane (y up the quad).
        float Field(float2 p)
        {
            float age = max(0.0, _Time.y - _Start);
            float seed = _Seed;
            float r = _Radius;
            float thick = 0.0;

            if (_Kind > 1.5)
            {
                // A pool: grows fast then slows; the front pushed on along +y (the flow).
                float grown = r * (1.0 - exp(-age / max(_Grow, 0.1)));
                float2 q = p;
                q.y /= q.y > 0.0 ? 1.8 : 1.0;
                q /= max(grown, 1e-4);
                float2 warp = float2(fbm(q * 1.2 + seed), fbm(q * 1.2 + seed + 4.3)) - 0.5;
                float n = fbm(q * 1.8 + warp * 1.4 + seed * 0.3);
                float body = 1.05 - length(q) + (n - 0.5) * 0.7;
                return smoothstep(0.0, 0.12, body) * lerp(0.75, 1.0, smoothstep(0.1, 0.6, body));
            }

            // A splat: lands in a few hundredths of a second.
            float grow = saturate(age / 0.06);
            grow = 1.0 - (1.0 - grow) * (1.0 - grow);
            float2 ax = normalize(_Dir.xy + float2(1e-4, 0));
            float2 ay = float2(-ax.y, ax.x);
            float2 local = float2(dot(p, ax), dot(p, ay));
            float stretch = local.x > 0.0 ? 1.9 : 0.85;
            float2 q = float2(local.x / stretch, local.y) / max(r * grow, 1e-4);
            float2 warp = float2(fbm(q * 1.5 + seed), fbm(q * 1.5 + seed + 5.2)) - 0.5;
            float n = fbm(q * 2.4 + warp * 1.6 + seed * 0.37);
            float fingers = noise2(float2(local.y / max(r, 1e-4) * 8.0, seed)) * saturate(local.x / max(r, 1e-4));
            float body = 1.1 - length(q) + (n - 0.5) * 1.0 + fingers * 0.5;
            thick = smoothstep(0.0, 0.18, body) * lerp(0.5, 1.0, smoothstep(0.15, 0.7, body));

            // Satellite drops flung on along the throw.
            for (int k = 0; k < 7; k++)
            {
                float spread = (hash11(seed + k * 7.7) - 0.5) * 1.2;
                float far = r * (1.2 + hash11(seed + k * 3.1) * 1.8) * grow;
                float2 dir = normalize(ax + ay * spread);
                float2 dc = dir * far;
                float dr = r * (0.04 + hash11(seed + k * 9.3) * hash11(seed + k * 4.1) * 0.16);
                float2 dd = p - dc;
                float2 dl = float2(dot(dd, dir) / 1.7, dot(dd, float2(-dir.y, dir.x)));
                thick = max(thick, smoothstep(dr, dr * 0.45, length(dl)) * 0.95);
            }

            if (_Kind > 0.5)
            {
                // Runs down the wall from the splat's lower edge.
                for (int j = 0; j < 6; j++)
                {
                    float hx = hash11(seed + j * 11.3);
                    float x0 = (hx - 0.5) * 1.4 * r;
                    float top = -r * (0.2 + 0.35 * hash11(seed + j * 2.9));
                    float maxLen = _DripMax * (0.15 + 0.85 * hash11(seed + j * 6.1) * hash11(seed + j * 1.7));
                    float speed = 0.05 + hash11(seed + j * 4.7) * 0.12;
                    float len = min(maxLen, speed * pow(max(0.0, age - 0.35), 0.62));
                    float w = 0.0045 + hash11(seed + j * 8.3) * 0.006;
                    if (p.y > top || p.y < top - len - w * 3.0) continue;
                    float along = saturate((top - p.y) / max(len, 1e-4));
                    float x = x0 + (noise2(float2(p.y * 30.0, seed + j)) - 0.5) * w * 1.8;
                    float width = w * lerp(1.15, 0.7, along);
                    float trail = smoothstep(width, width * 0.3, abs(p.x - x));
                    float bead = smoothstep(w * 1.7, w * 0.6, length(p - float2(x, top - len)));
                    thick = max(thick, max(trail * 0.85, bead));
                }
            }
            return saturate(thick);
        }

        float2 LocalOf(float2 uv) { return (uv - _Center.xy) * _Size.xy; }
        ENDCG

        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend DstColor Zero
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            fixed4 frag(v2f i) : SV_Target
            {
                float t = Field(LocalOf(i.uv));
                if (t <= 0.003) discard;
                float3 film = float3(0.5, 0.035, 0.025);
                float3 thick = float3(0.11, 0.004, 0.003);
                float3 through = lerp(film, thick, smoothstep(0.45, 0.95, t));
                return fixed4(lerp(float3(1, 1, 1), through, saturate(t * 3.0)), 1);
            }
            ENDCG
        }

        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend One One
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            fixed4 frag(v2f i) : SV_Target
            {
                float t = Field(LocalOf(i.uv));
                if (t <= 0.4) discard;
                // Wet: a narrow sheen where the view grazes it.
                float3 v = normalize(_WorldSpaceCameraPos - i.wpos);
                float facing = abs(dot(v, i.wnormal));
                float sheen = pow(1.0 - facing, 4.0) * 0.06 + 0.012;
                return fixed4(sheen * float3(0.6, 0.12, 0.1) * saturate((t - 0.4) * 2.5), 0);
            }
            ENDCG
        }
    }
}
