// GG-T679/GG-T680: the Somnolith satellite (and MoonRig's body). Standard PBR from the Meshy maps plus a Fresnel rim in the
// Somnolith's blue (docs/SOMNOLITH_VISUAL_SPEC.md). _MetallicGlossMap packs metallic in R and smoothness (1 - roughness) in A.
// GG-T3045: Unity 7 dropped surface shaders, so this is the old `surface surf Standard` (noshadow, no lightmaps, no fog)
// written out as forward vertex/fragment passes on Unity's own Standard BRDF: the base pass takes the main directional
// light, ambient (SH) and the reflection probe; the add pass each further light. The rim uses the normal-mapped normal,
// as the surface version's tangent-space viewDir did, and is added in the base pass only (it was Emission).
Shader "Convergence/SomnolithSatellite"
{
    Properties
    {
        _MainTex ("Base", 2D) = "white" {}
        _MetallicGlossMap ("Metallic (R) Smoothness (A)", 2D) = "black" {}
        _BumpMap ("Normal", 2D) = "bump" {}
        _BumpScale ("Normal strength", Float) = 1
        _RimColor ("Rim", Color) = (0.459, 0.565, 0.784, 1)
        _RimPower ("Rim exponent", Float) = 3
        _RimIntensity ("Rim intensity", Float) = 1.5
    }
    CGINCLUDE
        #include "UnityCG.cginc"
        #include "UnityPBSLighting.cginc"
        #include "AutoLight.cginc"

        sampler2D _MainTex, _MetallicGlossMap, _BumpMap;
        float4 _MainTex_ST;
        half _BumpScale, _RimPower, _RimIntensity;
        half4 _RimColor;

        struct appdata
        {
            float4 vertex : POSITION;
            float3 normal : NORMAL;
            float4 tangent : TANGENT;
            float2 uv : TEXCOORD0;
        };

        struct v2f
        {
            float4 pos : SV_POSITION;
            float2 uv : TEXCOORD0;
            float3 worldPos : TEXCOORD1;
            half3 tSpace0 : TEXCOORD2; // tangent-to-world rows
            half3 tSpace1 : TEXCOORD3;
            half3 tSpace2 : TEXCOORD4;
            half3 sh : TEXCOORD5;
        };

        v2f vert (appdata v)
        {
            v2f o;
            o.pos = UnityObjectToClipPos(v.vertex);
            o.uv = TRANSFORM_TEX(v.uv, _MainTex);
            o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
            half3 n = UnityObjectToWorldNormal(v.normal);
            half3 t = UnityObjectToWorldDir(v.tangent.xyz);
            half3 b = cross(n, t) * v.tangent.w * unity_WorldTransformParams.w;
            o.tSpace0 = half3(t.x, b.x, n.x);
            o.tSpace1 = half3(t.y, b.y, n.y);
            o.tSpace2 = half3(t.z, b.z, n.z);
            o.sh = ShadeSHPerVertex(n, half3(0, 0, 0));
            return o;
        }

        // The surface at this fragment: Standard's metallic setup from the two maps and the normal-mapped world normal.
        void Surface (v2f i, out half3 albedo, out half3 specColor, out half oneMinusReflectivity, out half smoothness,
                      out half3 normal, out half3 viewDir)
        {
            half4 mg = tex2D(_MetallicGlossMap, i.uv);
            smoothness = mg.a;
            albedo = DiffuseAndSpecularFromMetallic(tex2D(_MainTex, i.uv).rgb, mg.r, specColor, oneMinusReflectivity);
            half3 tn = UnpackScaleNormal(tex2D(_BumpMap, i.uv), _BumpScale);
            normal = normalize(half3(dot(i.tSpace0, tn), dot(i.tSpace1, tn), dot(i.tSpace2, tn)));
            viewDir = normalize(UnityWorldSpaceViewDir(i.worldPos));
        }

        // Each pass compiles only its own fragment: the base pass's shadow variants (SHADOWS_SCREEN) would
        // otherwise break the add pass's UNITY_LIGHT_ATTENUATION, which gets no shadow coordinates here.
        #if defined(UNITY_PASS_FORWARDBASE)
        half4 fragBase (v2f i) : SV_Target
        {
            half3 albedo, specColor, normal, viewDir; half oneMinusReflectivity, smoothness;
            Surface(i, albedo, specColor, oneMinusReflectivity, smoothness, normal, viewDir);

            UnityLight light;
            light.color = _LightColor0.rgb;
            light.dir = normalize(_WorldSpaceLightPos0.xyz);

            UnityIndirect indirect;
            indirect.diffuse = ShadeSHPerPixel(normal, i.sh, i.worldPos);
            Unity_GlossyEnvironmentData env = UnityGlossyEnvironmentSetup(smoothness, viewDir, normal, specColor);
            indirect.specular = Unity_GlossyEnvironment(UNITY_PASS_TEXCUBE(unity_SpecCube0), unity_SpecCube0_HDR, env);

            half4 c = UNITY_BRDF_PBS(albedo, specColor, oneMinusReflectivity, smoothness, normal, viewDir, light, indirect);
            half rim = 1 - saturate(dot(viewDir, normal));
            c.rgb += _RimColor.rgb * _RimIntensity * pow(rim, _RimPower);
            c.a = 1;
            return c;
        }

        #endif

        #if defined(UNITY_PASS_FORWARDADD)
        half4 fragAdd (v2f i) : SV_Target
        {
            half3 albedo, specColor, normal, viewDir; half oneMinusReflectivity, smoothness;
            Surface(i, albedo, specColor, oneMinusReflectivity, smoothness, normal, viewDir);

            UnityLight light;
            #if defined(POINT) || defined(SPOT) || defined(POINT_COOKIE)
                light.dir = normalize(_WorldSpaceLightPos0.xyz - i.worldPos);
            #else
                light.dir = normalize(_WorldSpaceLightPos0.xyz);
            #endif
            UNITY_LIGHT_ATTENUATION(atten, 0, i.worldPos);
            light.color = _LightColor0.rgb * atten;

            UnityIndirect indirect;
            indirect.diffuse = 0;
            indirect.specular = 0;

            half4 c = UNITY_BRDF_PBS(albedo, specColor, oneMinusReflectivity, smoothness, normal, viewDir, light, indirect);
            c.a = 0;
            return c;
        }
        #endif
    ENDCG

    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        LOD 300

        Pass
        {
            Tags { "LightMode" = "ForwardBase" }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragBase
            #pragma target 3.0
            #pragma multi_compile_fwdbase nolightmap nodynlightmap nodirlightmap
            ENDCG
        }

        Pass
        {
            Tags { "LightMode" = "ForwardAdd" }
            Blend One One
            ZWrite Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragAdd
            #pragma target 3.0
            #pragma multi_compile_fwdadd
            ENDCG
        }
    }
    FallBack Off
}
