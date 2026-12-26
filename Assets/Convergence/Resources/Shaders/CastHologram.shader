// GG-T3633 (prototype, docs/FEEL_LAB.md "Cast Lab"): the cast cinematic's two kinds of quad, one unlit URP pass.
// _Holo 0 is the board snapshot lying in 3D: the texture as captured, cropped through _MainTex_ST; _Corner rounds it (a unit's tile).
// _Holo 1 is a standing hologram: the unit's art pulled toward _Tint, a ShardCrystal-style thin-film band drifting up
// the figure, screen-space scanlines, a bright seam at the rise line (_Rise 0..1 reveals it from the feet up) and a
// _Real 0..1 (GG-T3859) sweeps a bright line up the figure, and below it the hologram is gone: the plain art, solid. A
// _Flash wash for the effect's beat. _Alpha fades the whole quad. Colours are used as given: the project is in Gamma.
Shader "Convergence/CastHologram"
{
    Properties
    {
        _MainTex ("Art", 2D) = "white" {}
        _Tint ("Hologram tint", Color) = (0.45, 0.9, 1, 1)
        _Holo ("Hologram (0 = board)", Float) = 1
        _Rise ("Rise", Range(0, 1)) = 1
        _Real ("Resolved into the real figure", Range(0, 1)) = 0
        _Alpha ("Alpha", Range(0, 1)) = 1
        _Flash ("Flash", Range(0, 1)) = 0
        _Phase ("Clock", Float) = 0
        _Corner ("Corner radius, share of the side", Range(0, 0.5)) = 0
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
            ZTest Always
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha // the view keeps its cover, so the screen under it never shows through

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _Tint;
                half _Holo, _Rise, _Real, _Alpha, _Flash;
                float _Phase, _Corner;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 local : TEXCOORD1;
            };

            Varyings vert(Attributes i)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(i.positionOS.xyz);
                o.uv = i.uv * _MainTex_ST.xy + _MainTex_ST.zw;
                o.local = i.uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half4 col = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);
                if (_Holo < 0.5) 
                {
                    float2 q = max(abs(i.local - 0.5) - (0.5 - _Corner), 0.0);
                    float d = length(q) - _Corner;
                    half cover = _Corner > 0.0 ? saturate(0.5 - d / max(fwidth(d), 1e-5)) : 1.0;
                    return half4(col.rgb, _Alpha * cover);
                }

                float h = i.local.y;
                clip(_Rise - h);
                float lum = dot(col.rgb, float3(0.3, 0.59, 0.11));
                float3 film = 0.5 + 0.5 * cos(6.28318 * (h * 1.4 - _Phase * 0.35 + lum * 0.8 + float3(0.0, 0.33, 0.67)));
                float3 rgb = lerp(col.rgb, _Tint.rgb * (0.35 + lum * 1.3), 0.5) + film * film * 0.28;
                float scan = 0.72 + 0.28 * step(0.5, frac(i.positionCS.y * 0.25));
                float seam = saturate(1.0 - abs(h - _Rise) * 18.0) * step(_Rise, 0.999);
                rgb += _Tint.rgb * (seam * 1.2 + _Flash * 0.8);
                float flicker = 0.92 + 0.08 * sin(_Phase * 37.0 + h * 9.0);
                float alpha = saturate(col.a * (0.62 + 0.3 * scan) * flicker + seam * col.a);
                // The line that makes it real: ragged like light catching, brightest where it passes.
                float edge = h + 0.018 * sin(i.local.x * 47.0 + _Phase * 21.0);
                float solid = _Real >= 1.0 ? 1.0 : smoothstep(0.0, 0.05, _Real * 1.08 - edge);
                float sweep = _Real > 0.0 && _Real < 1.0 ? saturate(1.0 - abs(edge - _Real * 1.08) * 14.0) : 0.0;
                rgb = lerp(rgb, col.rgb + _Tint.rgb * _Flash * 0.3, solid) + lerp(_Tint.rgb, 1.0, 0.6) * sweep;
                return half4(rgb, lerp(alpha, col.a, max(solid, sweep)) * _Alpha);
            }
            ENDHLSL
        }
    }
}
