// GG-T3690 (docs/FEEL_LAB.md "Prop Lab"): the cast cinematic's low-poly props (App/Battle/Cinematic/CastProps.cs), one
// unlit URP pass in the CastHologram look. The facet normal comes from the screen derivatives of the world position, so
// every face is flat-shaded whatever the mesh's winding; it is lit by a light fixed to the camera's upper left. The
// vertex colour (the prop's light and dark parts) times _Tint is the base, plus a fresnel rim of _Rim, CastHologram's
// screen-space scanlines and flicker, and a _Flash wash for the effect's beat; _Glow makes it shine instead of being lit. _Alpha fades the whole prop. Colours are
// used as given: the project is in Gamma.
Shader "Convergence/CastProp"
{
    Properties
    {
        _Tint ("Tint", Color) = (0.45, 0.9, 1, 1)
        _Rim ("Rim", Range(0, 3)) = 1
        _Alpha ("Alpha", Range(0, 1)) = 1
        _Flash ("Flash", Range(0, 1)) = 0
        _Phase ("Clock", Float) = 0
        _Glow ("Glow", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+3" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite On
            ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                half _Rim, _Alpha, _Flash, _Glow;
                float _Phase;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half4 color : COLOR;
            };

            Varyings vert(Attributes i)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.color = i.color;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 n = normalize(cross(ddy(i.positionWS), ddx(i.positionWS)));
                float3 v = normalize(_WorldSpaceCameraPos - i.positionWS);
                if (dot(n, v) < 0) n = -n;
                float ndv = saturate(dot(n, v));
                float3 l = normalize(v + UNITY_MATRIX_I_V._m01_m11_m21 * 0.8 - UNITY_MATRIX_I_V._m00_m10_m20 * 0.5);
                float lit = 0.4 + 0.6 * saturate(dot(n, l));
                float rim = pow(1.0 - ndv, 2.5) * _Rim;
                float3 rgb = _Tint.rgb * i.color.rgb * lit + _Tint.rgb * (rim * 1.1 + _Flash * 0.8);
                // GG-T3715: things made of light (a flame, a bolt, a star) shine by themselves, white-hot where they face you.
                rgb = lerp(rgb, _Tint.rgb * (0.75 + 0.5 * i.color.r) + ndv * ndv * 0.45, _Glow);
                float scan = 0.8 + 0.2 * step(0.5, frac(i.positionCS.y * 0.25));
                float flicker = 0.94 + 0.06 * sin(_Phase * 37.0 + i.positionWS.y * 0.05);
                return half4(rgb, saturate((0.82 + rim * 0.4) * scan * flicker) * _Alpha * _Tint.a * i.color.a);
            }
            ENDHLSL
        }
    }
}
