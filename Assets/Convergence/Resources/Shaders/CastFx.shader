// GG-T3715 (docs/gdd/11-art-and-effects.md "Effect grammar"): every flat layer of a 3D cast effect, one unlit URP pass.
// CastFx draws each layer as a quad (a half sphere for the dome) and _Shape picks what is painted on it. _T is the layer's
// own time 0..1, _Phase the running clock, _Seed varies the noise, _Count a shape's arms or points, _Aspect the quad's
// length over its width for rays. The output is premultiplied: light adds to what is behind it, and _Body is how much it
// also covers (smoke covers, a flash of light does not). Vertex colour multiplies the tint, for the motes' own fades.
Shader "Convergence/CastFx"
{
    Properties
    {
        _Color ("Colour", Color) = (1, 1, 1, 1)
        _Hot ("Core colour", Color) = (1, 1, 1, 1)
        _Shape ("Shape", Float) = 0
        _T ("Layer time", Range(0, 1)) = 0
        _Alpha ("Alpha", Range(0, 1)) = 1
        _Body ("Body", Range(0, 1)) = 0
        _Phase ("Clock", Float) = 0
        _Seed ("Seed", Float) = 0
        _Count ("Count", Float) = 1
        _Aspect ("Aspect", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite Off
            ZTest LEqual
            Blend One OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color, _Hot;
                float _Shape, _T, _Alpha, _Body, _Phase, _Seed, _Count, _Aspect;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 viewWS : TEXCOORD2;
                half4 color : COLOR;
            };

            Varyings vert(Attributes i)
            {
                Varyings o;
                float3 ws = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(ws);
                o.uv = i.uv;
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                o.viewWS = _WorldSpaceCameraPos - ws;
                o.color = i.color;
                return o;
            }

            #define TAU 6.2831853

            float hash1(float n) { return frac(sin(n * 127.1 + 11.7) * 43758.5453); }
            float hash2(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float noise1(float x)
            {
                float i = floor(x), f = frac(x);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(hash1(i), hash1(i + 1.0), f);
            }
            float noise2(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(hash2(i), hash2(i + float2(1, 0)), f.x), lerp(hash2(i + float2(0, 1)), hash2(i + 1.0), f.x), f.y);
            }
            float fbm(float2 p) { return noise2(p) * 0.55 + noise2(p * 2.1 + 7.3) * 0.3 + noise2(p * 4.3 + 3.1) * 0.15; }
            float band(float d, float w) { return saturate(1.0 - abs(d) / max(w, 1e-4)); }

            // Fades a layer in over its first tenth and out over its last third.
            float life(float t) { return saturate(t * 10.0) * saturate((1.0 - t) * 3.0); }

            // Light and core for each shape: x is the coloured light, y the white-hot core.
            float2 Ring(float2 p)
            {
                float r = length(p), t = 1.0 - (1.0 - _T) * (1.0 - _T);
                float edge = band(r - t * 0.92, 0.05 + 0.1 * (1.0 - t));
                float wake = saturate(r / max(t * 0.92, 1e-3)) * step(r, t * 0.92) * 0.35;
                return float2(edge + wake * wake, edge * edge * 0.7) * (1.0 - _T * _T);
            }

            float2 Sigil(float2 p)
            {
                float r = length(p), a = atan2(p.y, p.x), spin = _Phase * 0.7;
                float grow = saturate(_T * 3.0), n = max(3.0, _Count);
                float drawn = step(frac((a + spin) / TAU + 0.5), grow);
                float lines = band(r - 0.94, 0.025) + band(r - 0.8, 0.018);
                lines += band(r - 0.87, 0.05) * step(0.5, frac((a + spin) / TAU * n * 6.0)) * 0.6;
                // A star: the polygon through every other point, drawn twice against the spin.
                float s1 = abs(frac((a - spin) / TAU * n) - 0.5) * TAU / n;
                float s2 = abs(frac((a - spin) / TAU * n + 0.5) - 0.5) * TAU / n;
                float k = cos(TAU / n);
                lines += band(r * cos(s1) - 0.78 * max(k, 0.45), 0.02) * step(r, 0.8) + band(r * cos(s2) - 0.78 * max(k, 0.45), 0.02) * step(r, 0.8);
                float glow = saturate(1.0 - r) * 0.22 * grow;
                return float2(saturate(lines) * drawn + glow, saturate(lines) * drawn * 0.35) * life(_T);
            }

            float2 Crack(float2 p)
            {
                float r = length(p), a = atan2(p.y, p.x), n = max(3.0, _Count);
                float cell = floor((a / TAU + 0.5) * n);
                float mid = ((cell + 0.5) / n - 0.5) * TAU + (hash1(cell + _Seed) - 0.5) * TAU / n * 0.5;
                float bend = (noise1(r * 9.0 + cell * 13.0 + _Seed) - 0.5) * 0.35;
                float off = (a - mid) * r + bend * r;
                float reach = saturate(_T * 4.0) * (0.65 + 0.35 * hash1(cell * 3.1 + _Seed));
                float line1 = band(off, 0.035 * (1.0 - r * 0.7)) * step(r, reach);
                float heart = saturate(1.0 - r * 4.0);
                return float2(line1 + heart * 0.6 + saturate(1.0 - abs(off) * 6.0) * step(r, reach) * 0.25, line1 * 0.8 + heart * 0.5) * saturate((1.0 - _T) * 2.0);
            }

            // The quad's bottom edge middle is the caster; it fans up.
            float2 Cone(float2 uv)
            {
                float2 q = float2((uv.x - 0.5) * 1.1, uv.y);
                float r = length(q), a = abs(atan2(q.x, q.y));
                float front = saturate(_T * 1.6);
                float inside = saturate((0.42 - a) * 9.0) * step(r, front);
                float n = fbm(float2(a * 6.0 + _Seed, r * 5.0 - _Phase * 4.0));
                float edge = band(r - front, 0.09) * saturate((0.42 - a) * 9.0);
                return float2(inside * (0.25 + 0.75 * n) * (1.0 - r * 0.4) + edge, edge * 0.7) * saturate((1.0 - _T) * 2.5);
            }

            float2 Pillar(float2 uv)
            {
                float x = abs(uv.x - 0.5) * 2.0, open = saturate(_T * 6.0) * saturate((1.0 - _T) * 3.5);
                float w = lerp(0.12, 0.8, open);
                float streak = 0.65 + 0.35 * noise2(float2(uv.x * 14.0 + _Seed, uv.y * 3.0 - _Phase * 3.5));
                float body = saturate(1.0 - x / w);
                float top = saturate((1.0 - uv.y) * 1.6) * saturate(uv.y * 14.0);
                return float2(body * streak, body * body * body * 0.8) * top * open;
            }

            float2 Beam(float2 uv)
            {
                float head = saturate(_T * 5.0), tail = saturate((_T - 0.65) / 0.35);
                float on = step(uv.x, head) * step(tail, uv.x + 0.001);
                float y = abs(uv.y - 0.5) * 2.0;
                float pulse = 0.8 + 0.2 * sin((uv.x * _Aspect - _Phase * 6.0) * 5.0);
                float core = saturate(1.0 - y * 3.2), glow = saturate(1.0 - y);
                float tip = saturate(1.0 - abs(uv.x - head) * _Aspect * 1.2) * step(_T, 0.3);
                return float2(glow * glow * pulse + tip * glow, core + tip * core) * on;
            }

            float2 Lightning(float2 uv)
            {
                float jump = floor(_Phase * 22.0) + _Seed, light = 0.0, core = 0.0;
                float ends = sin(saturate(uv.x) * 3.14159);
                for (int s = 0; s < 3; s++)
                {
                    float k = jump + s * 17.0;
                    float c = (noise1(uv.x * _Aspect * 2.2 + k) - 0.5) * 0.75 + (noise1(uv.x * _Aspect * 7.0 + k * 1.7) - 0.5) * 0.25;
                    float d = abs(uv.y - 0.5 - c * ends * (s == 0 ? 0.7 : 1.0));
                    float w = s == 0 ? 1.0 : 0.45;
                    light += w * saturate(0.022 / (d + 0.01) - 0.06);
                    core += w * saturate(1.0 - d * 34.0);
                }
                float strobe = 0.6 + 0.4 * step(0.35, hash1(jump * 1.3));
                return float2(light, core) * step(uv.x, saturate(_T * 9.0)) * strobe * saturate((1.0 - _T) * 2.5);
            }

            float2 Tether(float2 uv)
            {
                float sway = sin(uv.x * _Aspect * 1.6 + _Phase * 5.0 + _Seed) * 0.16 * sin(saturate(uv.x) * 3.14159);
                float d = abs(uv.y - 0.5 - sway);
                float beads = pow(0.5 + 0.5 * cos((uv.x * _Aspect * 0.9 - _Phase * 2.2) * TAU), 6.0);
                float w = 0.05 + 0.1 * beads;
                return float2(saturate(1.0 - d / (w * 2.4)) * (0.45 + 0.55 * beads), saturate(1.0 - d / w) * beads) * step(uv.x, saturate(_T * 4.0)) * life(_T);
            }

            float2 Slash(float2 p)
            {
                // Two circles a little apart make a crescent; the cut runs along it and fades behind its head.
                float r = length(p), a = atan2(p.y, p.x);
                float along = (a + 2.3) / 4.6, head = saturate(_T * 2.4);
                float inner = length(p - float2(-0.36, 0.0));
                float blade = saturate((0.9 - r) * 16.0) * saturate((inner - 0.74) * 7.0) * step(0.0, along) * step(along, 1.0);
                float trail = step(along, head) * saturate(1.0 - (head - along) * lerp(0.7, 3.0, _T));
                float edge = band(r - 0.86, 0.05);
                return float2(blade * trail, blade * trail * edge) * saturate((1.0 - _T) * 2.2) * 1.3;
            }

            float2 Dome(float3 n, float3 v, float2 uv)
            {
                float rim = pow(1.0 - saturate(abs(dot(normalize(n), normalize(v)))), 2.2);
                float2 g = uv * float2(18.0, 7.0);
                g.x += step(0.5, frac(g.y * 0.5)) * 0.5;
                float2 c = abs(frac(g) - 0.5);
                float cell = saturate((max(c.x, c.y) - 0.42) * 16.0);
                float up = saturate(_T * 4.0), sweep = band(uv.y - frac(_Phase * 0.8), 0.12);
                return float2(rim + cell * 0.28 + sweep * 0.3, rim * rim * 0.4) * step(uv.y, up + 0.02) * life(_T);
            }

            float2 Dot(float2 p)
            {
                float r = length(p);
                float g = saturate(1.0 - r);
                float glint = saturate(1.0 - abs(p.x) * 14.0) * saturate(1.0 - abs(p.y) * 1.2) + saturate(1.0 - abs(p.y) * 14.0) * saturate(1.0 - abs(p.x) * 1.2);
                return float2(g * g + glint * 0.35, saturate(1.0 - r * 3.0));
            }

            float2 Smoke(float2 p)
            {
                float r = length(p);
                float n = fbm(p * 2.2 + _Seed + float2(_Phase * 0.35, -_Phase * 0.6));
                return float2(saturate((1.0 - r) * 1.5) * saturate(n * 1.9 - 0.45), 0.0);
            }

            half4 frag(Varyings i, half facing : VFACE) : SV_Target
            {
                float2 p = i.uv * 2.0 - 1.0;
                float2 l;
                if (_Shape < 0.5) l = Ring(p);
                else if (_Shape < 1.5) l = Sigil(p);
                else if (_Shape < 2.5) l = Crack(p);
                else if (_Shape < 3.5) l = Cone(i.uv);
                else if (_Shape < 4.5) l = Pillar(i.uv);
                else if (_Shape < 5.5) l = Beam(i.uv);
                else if (_Shape < 6.5) l = Lightning(i.uv);
                else if (_Shape < 7.5) l = Tether(i.uv);
                else if (_Shape < 8.5) l = Slash(p);
                else if (_Shape < 9.5) l = Dome(i.normalWS, i.viewWS, i.uv);
                else if (_Shape < 10.5) l = Dot(p);
                else l = Smoke(p);
                l = max(l, 0.0) * _Alpha * i.color.a;
                float3 rgb = _Color.rgb * i.color.rgb * l.x + _Hot.rgb * l.y;
                float cover = saturate(max(max(rgb.r, rgb.g), rgb.b));
                return half4(rgb, saturate(lerp(cover * 0.35, l.x, _Body)));
            }
            ENDHLSL
        }
    }
}
