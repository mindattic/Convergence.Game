// GG-T679/GG-T680: the Somnolith satellite (and MoonRig's body). Standard PBR from the Meshy maps plus a Fresnel rim in the
// Somnolith's blue (docs/SOMNOLITH_VISUAL_SPEC.md). _MetallicGlossMap packs metallic in R and smoothness (1 - roughness) in A.
// GG-T3050: Unity 7 removed the Built-In Render Pipeline and surface shaders, so this is one URP forward pass on URP's own
// PBR lighting (UniversalFragmentPBR): the main light, the rig's other per-pixel lights, ambient (SH) and the reflection
// probe; no shadows, as the rig lights cast none. The rim is emission on the normal-mapped normal, as before. The metallic
// maps go in through URP's specular setup with the Standard shader's own dielectric reflectance for the colour space
// (0.22 in this Gamma project, 0.04 in Linear): URP always uses 0.04, which left the body far darker than it was.
// GG-T3152: off-by-default organic veins (_Veins 0 skips them, so MoonRig, which never sets them, is unchanged): F2-F1
// cellular edges on the object-space position after one domain-warp step, raised as ridges by tilting the normal along
// the field's screen-space slope (so the key light catches them through UniversalFragmentPBR), with a faint inner light
// that breathes at _Pulse breaths a second on the rig's clock _Phase. ALU only, no textures.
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
        _Veins ("Veins (0 = off)", Float) = 0
        _VeinColor ("Vein light", Color) = (0.592, 0.294, 0.447, 1)
        _VeinScale ("Vein cells per object unit", Float) = 6
        _Pulse ("Breaths a second", Float) = 0.35
        _Phase ("Phase (seconds)", Float) = 0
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
                half4 _RimColor, _VeinColor;
                half _BumpScale, _RimPower, _RimIntensity, _Veins, _Pulse;
                float _VeinScale, _Phase;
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
                float3 positionOS : TEXCOORD4;
            };

            float3 VeinHash(float3 c)
            {
                c = frac(c * float3(0.1031, 0.1030, 0.0973));
                c += dot(c, c.yxz + 33.33);
                return frac((c.xxy + c.yxx) * c.zyx);
            }

            // x: the vein, 0 between cells .. 1 on a cell edge (F2 - F1 under width), the edges thinning out on a slow
            // field so the net reads as branching veins rather than a uniform mesh; y: its wider, rounded ridge.
            half2 VeinField(float3 p)
            {
                p += 0.5 * sin(p.yzx * 1.7 + float3(1.3, 4.1, 2.7)); // one domain-warp step
                float3 cell = floor(p), f = frac(p);
                float f1 = 8, f2 = 8;
                [unroll] for (int z = -1; z <= 1; z++)
                [unroll] for (int y = -1; y <= 1; y++)
                [unroll] for (int x = -1; x <= 1; x++)
                {
                    float3 o = float3(x, y, z);
                    float3 d = o + VeinHash(cell + o) - f;
                    float dd = dot(d, d);
                    f2 = dd < f1 ? f1 : min(f2, dd);
                    f1 = min(f1, dd);
                }
                half edge = (half)(sqrt(f2) - sqrt(f1));
                half width = max(0.16h * saturate(0.25h + 0.9h * (half)sin(dot(p, float3(0.9, 1.3, 0.7)) + 0.5)), 0.001h);
                return 1 - half2(smoothstep(0, width, edge), smoothstep(0, width * 2.5h, edge));
            }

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
                o.positionOS = v.positionOS.xyz;
                return o;
            }

            half4 frag (Varyings i) : SV_Target
            {
                half4 mg = SAMPLE_TEXTURE2D(_MetallicGlossMap, sampler_MetallicGlossMap, i.uv);
                half3 normalTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv), _BumpScale);
                half3 bitangent = i.tangentWS.w * cross(i.normalWS, i.tangentWS.xyz);
                half3 normalWS = NormalizeNormalPerPixel(TransformTangentToWorld(normalTS, half3x3(i.tangentWS.xyz, bitangent, i.normalWS)));
                half3 bodyNormalWS = normalWS;
                half vein = 0;
                [branch] if (_Veins > 0)
                {
                    half2 field = VeinField(i.positionOS * _VeinScale);
                    vein = field.x;
                    // Raised ridge: bump from the field's screen-space slope (surface gradient, no tangent frame needed).
                    float h = field.y * _Veins * 0.004;
                    float3 dpdx = ddx(i.positionWS), dpdy = ddy(i.positionWS);
                    float3 r1 = cross(dpdy, normalWS), r2 = cross(normalWS, dpdx);
                    float det = dot(dpdx, r1);
                    float3 grad = sign(det) * (ddx(h) * r1 + ddy(h) * r2);
                    normalWS = (half3)normalize(abs(det) * normalWS - grad);
                }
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
                half rim = 1 - saturate(dot(viewWS, bodyNormalWS)); // the ridges must not light the rim
                surface.emission = _RimColor.rgb * _RimIntensity * pow(rim, _RimPower);
                if (_Veins > 0)
                {
                    half pulse = 0.5h + 0.5h * (half)sin(_Phase * _Pulse * 6.28318);
                    half crease = 1 - dot(baseColor, half3(0.299, 0.587, 0.114)); // stronger in the dark creases
                    surface.emission += _VeinColor.rgb * vein * (0.35h + 0.65h * pulse) * (0.4h + 0.6h * crease);
                }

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
