// GG-T679/GG-T680: the Somnolith satellite (and MoonRig's body). Standard PBR from the Meshy maps plus a Fresnel rim in the
// Somnolith's blue (docs/SOMNOLITH_VISUAL_SPEC.md). _MetallicGlossMap packs metallic in R and smoothness (1 - roughness) in A.
// GG-T3050: Unity 7 removed the Built-In Render Pipeline and surface shaders, so this is one URP forward pass on URP's own
// PBR lighting (UniversalFragmentPBR): the main light, the rig's other per-pixel lights, ambient (SH) and the reflection
// probe; no shadows, as the rig lights cast none. The rim is emission on the normal-mapped normal, as before. The metallic
// maps go in through URP's specular setup with the Standard shader's own dielectric reflectance for the colour space
// (0.22 in this Gamma project, 0.04 in Linear): URP always uses 0.04, which left the body far darker than it was.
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
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        LOD 300

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            TEXTURE2D(_MetallicGlossMap); SAMPLER(sampler_MetallicGlossMap);
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _RimColor;
                half _BumpScale, _RimPower, _RimIntensity;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 tangentOS : TANGENT;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half3 normalWS : TEXCOORD2;
                half4 tangentWS : TEXCOORD3; // w: bitangent sign
            };

            Varyings vert (Attributes v)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                VertexNormalInputs n = GetVertexNormalInputs(v.normalOS, v.tangentOS);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.normalWS = n.normalWS;
                o.tangentWS = half4(n.tangentWS, v.tangentOS.w * GetOddNegativeScale());
                return o;
            }

            half4 frag (Varyings i) : SV_Target
            {
                half4 mg = SAMPLE_TEXTURE2D(_MetallicGlossMap, sampler_MetallicGlossMap, i.uv);
                half3 normalTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv), _BumpScale);
                half3 bitangent = i.tangentWS.w * cross(i.normalWS, i.tangentWS.xyz);
                half3 normalWS = NormalizeNormalPerPixel(TransformTangentToWorld(normalTS, half3x3(i.tangentWS.xyz, bitangent, i.normalWS)));
                half3 viewWS = GetWorldSpaceNormalizeViewDir(i.positionWS);

                InputData input = (InputData)0;
                input.positionWS = i.positionWS;
                input.positionCS = i.positionCS;
                input.normalWS = normalWS;
                input.viewDirectionWS = viewWS;
                input.shadowCoord = float4(0, 0, 0, 0);
                input.shadowMask = half4(1, 1, 1, 1);
                input.bakedGI = SampleSH(normalWS);
                input.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);

                #ifdef UNITY_COLORSPACE_GAMMA
                    const half dielectric = 0.220916301; // unity_ColorSpaceDielectricSpec, Gamma
                #else
                    const half dielectric = 0.04;
                #endif
                half3 baseColor = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv).rgb;

                SurfaceData surface = (SurfaceData)0;
                surface.specular = lerp(half3(dielectric, dielectric, dielectric), baseColor, mg.r);
                surface.albedo = baseColor * (1 - mg.r); // URP scales it by 1 - reflectivity(specular) itself
                surface.smoothness = mg.a;
                surface.normalTS = normalTS;
                surface.occlusion = 1;
                surface.alpha = 1;
                half rim = 1 - saturate(dot(viewWS, normalWS));
                surface.emission = _RimColor.rgb * _RimIntensity * pow(rim, _RimPower);

                // specular setup, specular highlights, no premultiply, no clear coat, no shadows, opaque, reflections
                half4 c = UniversalFragmentPBR(input, surface, true, true, false, false, false, false, true);
                c.a = 1;
                return c;
            }
            ENDHLSL
        }
    }
    FallBack Off
}
