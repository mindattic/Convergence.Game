// GG-T3112 (BIBLE §14.26): the falling Somnolith shards' crystal sculptures (ShardRig). One unlit URP forward pass, lit
// by its own key direction like SomnolithShard, so the rig needs no scene lights. Thin-film iridescence (the colour
// shifts with the facet's thickness and the view angle), a breathing inner light that reaches the bloom threshold, a
// Fresnel rim in the Somnolith's blue, and a cellular dissolve. Cull Off, and back faces are shaded with the flipped
// normal, so facets that fold the wrong way light from the wrong side. _Phase is the rig's clock, so Reduce Motion,
// which holds the rig, also stills the breathing. Colours are used as given: the project is in Gamma space.
// uv.x carries a per-facet random (film thickness), uv.y the height up the sculpture (the inner light's gradient).
// GG-T3143: a magic shard tints and thins its film, lets slow veins of a second light crawl up its facets, and passes
// everything through a soft ceiling so its light never clips to white (_Ceiling 0 leaves a common shard as it was).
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

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _DeepColor, _InnerColor, _RimColor, _FilmTint, _VeinColor;
                float4 _KeyDir;
                half _Glow, _Breathe, _Dissolve, _Film, _FilmMix, _Veins, _Ceiling;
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

            half4 frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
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
                float vein = pow(saturate(0.5 + 0.5 * sin(i.uv.y * 11.0 - _Phase * 0.5 + i.uv.x * 6.28318)), 8.0);
                inner += _VeinColor.rgb * vein * _Veins * (0.4 + 0.6 * breath) * ndv;

                float3 c = lerp(_DeepColor.rgb, film, _FilmMix + 0.65 * fres) * wrap;
                c += spec * film + inner + fres * _RimColor.rgb * 1.2;
                c += (cut < 0.08 ? 1.0 : 0.0) * _Dissolve * _InnerColor.rgb * 3.0; // the dissolving edge burns
                if (_Ceiling > 0.0) c = _Ceiling * (1.0 - exp(-c / _Ceiling)); // eases toward the ceiling, never past
                return half4(c, 1.0);
            }
            ENDHLSL
        }
    }
}
