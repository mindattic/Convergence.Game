// GG-T3112 (BIBLE §14.26): the falling Somnolith shards' crystal sculptures (ShardRig). One unlit URP forward pass, lit
// by its own key direction like SomnolithShard, so the rig needs no scene lights. Thin-film iridescence (the colour
// shifts with the facet's thickness and the view angle), a breathing inner light that reaches the bloom threshold, a
// Fresnel rim in the Somnolith's blue, and a cellular dissolve. Cull Off, and back faces are shaded with the flipped
// normal, so facets that fold the wrong way light from the wrong side. _Phase is the rig's clock, so Reduce Motion,
// which holds the rig, also stills the breathing. Colours are used as given: the project is in Gamma space.
// uv.x carries a per-facet random (film thickness), uv.y the height up the sculpture (the inner light's gradient).
// GG-T3143: a magic shard tints and thins its film, lets slow veins of a second light crawl up its facets, and passes
// everything through a soft ceiling so its light never clips to white (_Ceiling 0 leaves a common shard as it was).
// GG-T3145: veins are broader seams so they read at board size; _Halo 1 turns a material into a charge fragment's soft
// additive halo (a camera-facing quad, blended One One with ZWrite off through _SrcBlend/_DstBlend/_ZWrite).
// GG-T3151: _Flesh (a band height in uv.y) lets organic flesh creep over the lower facets with an uneven edge; the
// Somnolith's crust sets it, ShardRig never does, and at 0 the output is unchanged.
Shader "Convergence/ShardCrystal"
{
    Properties
    {
        _DeepColor ("Deep", Color) = (0.07, 0.01, 0.16, 1)
        _InnerColor ("Inner light", Color) = (0.55, 0.75, 1.3, 1)
        _RimColor ("Rim", Color) = (0.46, 0.57, 0.78, 1)
        _KeyDir ("Key light toward (world)", Vector) = (-0.5, 0.7, -0.5, 0)
        _Glow ("Inner light strength", Float) = 1
        _Breathe ("Breaths a second", Float) = 0.35
        _Phase ("Clock", Float) = 0
        _Dissolve ("Dissolve", Range(0, 1)) = 0
        _Film ("Film bands", Float) = 2.4
        _FilmTint ("Film tint", Color) = (1, 1, 1, 1)
        _FilmMix ("Film on facing facets", Float) = 0.25
        _VeinColor ("Vein light", Color) = (0.35, 0.75, 0.8, 1)
        _Veins ("Vein strength", Float) = 0
        _Ceiling ("Soft ceiling (0 off)", Float) = 0
        _Halo ("Halo quad (0 off)", Float) = 0
        _Flesh ("Flesh band height (0 off)", Float) = 0
        _FleshColor ("Flesh lit", Color) = (0.59, 0.29, 0.45, 1)
        _FleshDeep ("Flesh deep", Color) = (0.18, 0.2, 0.42, 1)
        _FleshWet ("Flesh wet sheen", Float) = 0.6
        [HideInInspector] _SrcBlend ("Src blend", Float) = 1
        [HideInInspector] _DstBlend ("Dst blend", Float) = 0
        [HideInInspector] _ZWrite ("ZWrite", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        LOD 200

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            Blend [_SrcBlend] [_DstBlend]
            ZWrite [_ZWrite]

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _DeepColor, _InnerColor, _RimColor, _FilmTint, _VeinColor, _FleshColor, _FleshDeep;
                float4 _KeyDir;
                half _Glow, _Breathe, _Dissolve, _Film, _FilmMix, _Veins, _Ceiling, _Halo, _Flesh, _FleshWet;
                float _Phase;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
                float3 positionOS : TEXCOORD3;
            };

            Varyings vert(Attributes i)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                o.uv = i.uv;
                o.positionOS = i.positionOS.xyz;
                return o;
            }

            float Hash(float3 p)
            {
                return frac(sin(dot(p, float3(12.9898, 78.233, 37.719))) * 43758.5453);
            }

            // Smooth value noise in 0..1: the flesh edge's creep.
            float Noise(float3 p)
            {
                float3 i = floor(p);
                float3 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = lerp(lerp(Hash(i), Hash(i + float3(1, 0, 0)), f.x), lerp(Hash(i + float3(0, 1, 0)), Hash(i + float3(1, 1, 0)), f.x), f.y);
                float b = lerp(lerp(Hash(i + float3(0, 0, 1)), Hash(i + float3(1, 0, 1)), f.x), lerp(Hash(i + float3(0, 1, 1)), Hash(i + 1.0), f.x), f.y);
                return lerp(a, b, f.z);
            }

            half4 frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                if (_Halo > 0.0)
                {
                    float r = length(i.uv - 0.5) * 2.0;
                    float breathH = 0.8 + 0.2 * sin(_Phase * _Breathe * 6.28318);
                    float3 h = _InnerColor.rgb * pow(saturate(1.0 - r), 2.2) * _Glow * breathH;
                    return half4(h, saturate(max(h.r, max(h.g, h.b)))); // coverage as bright as the glow: no dark square in the texture
                }
                float3 cell = floor(i.positionOS * 16.0);
                float grain = Hash(cell);
                float cut = grain - _Dissolve * 1.08;
                clip(cut);

                float3 n = normalize(i.normalWS) * (front ? 1.0 : -1.0);
                float3 v = normalize(GetWorldSpaceViewDir(i.positionWS));
                float3 l = normalize(_KeyDir.xyz);
                float ndv = saturate(abs(dot(n, v)));
                float fres = pow(1.0 - ndv, 3.0);

                // Thin film: the colour a soap film of this thickness reflects at this angle, banded and drifting.
                float thick = i.uv.x * 0.7 + i.uv.y * 0.45 + _Phase * 0.04;
                float3 film = 0.5 + 0.5 * cos(6.28318 * (thick * _Film + (1.0 - ndv) * 1.7 + float3(0.0, 0.33, 0.67)));
                film = film * film * _FilmTint.rgb;

                float wrap = 0.35 + 0.65 * saturate(dot(n, l) * 0.5 + 0.5);
                float spec = pow(saturate(dot(n, normalize(l + v))), 40.0) * 1.4;
                float breath = 0.5 + 0.5 * sin(_Phase * _Breathe * 6.28318 + i.uv.x * 1.5);
                float3 inner = _InnerColor.rgb * pow(ndv, 1.5) * (0.25 + 0.75 * breath) * _Glow * (0.35 + 0.9 * i.uv.y);

                // Veins: thin seams of a second light crawling slowly up the facets, each facet out of step.
                float vein = smoothstep(0.78, 0.96, 0.5 + 0.5 * sin(i.uv.y * 6.5 - _Phase * 0.5 + i.uv.x * 6.28318));
                inner += _VeinColor.rgb * vein * _Veins * (0.55 + 0.45 * breath) * (0.45 + 0.55 * ndv);

                float3 c = lerp(_DeepColor.rgb, film, _FilmMix + 0.65 * fres) * wrap;
                c += spec * film + inner + fres * _RimColor.rgb * 1.2;
                if (_Flesh > 0.0)
                {
                    // Flesh creeping up the lower facets: soft wet tissue with a thin dark rim, the inner light muted
                    // under it but leaking as a faint glow along its edge.
                    float f = smoothstep(_Flesh, _Flesh * 0.4, i.uv.y + 0.08 * Noise(i.positionOS * 90.0));
                    float wet = pow(saturate(dot(n, normalize(l + v))), 24.0) * _FleshWet;
                    float3 flesh = lerp(_FleshDeep.rgb, _FleshColor.rgb, wrap) * (1.0 - 0.75 * pow(1.0 - ndv, 4.0)) + wet;
                    c = lerp(c, flesh, f) + inner * f * (1.0 - f) * 2.4;
                }
                c += (cut < 0.08 ? 1.0 : 0.0) * _Dissolve * _InnerColor.rgb * 3.0; // the dissolving edge burns
                if (_Ceiling > 0.0) c = _Ceiling * (1.0 - exp(-c / _Ceiling)); // eases toward the ceiling, never past
                return half4(c, 1.0);
            }
            ENDHLSL
        }
    }
}
