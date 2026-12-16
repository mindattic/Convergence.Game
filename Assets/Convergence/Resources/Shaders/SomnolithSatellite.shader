// GG-T679/GG-T680: the Somnolith satellite (and MoonRig's body). Standard PBR from the Meshy maps plus a Fresnel rim in the
// Somnolith's blue (docs/SOMNOLITH_VISUAL_SPEC.md). _MetallicGlossMap packs metallic in R and smoothness (1 - roughness) in A.
// GG-T3050: Unity 7 removed the Built-In Render Pipeline and surface shaders, so this is one URP forward pass on URP's own
// PBR lighting (UniversalFragmentPBR): the main light, the rig's other per-pixel lights, ambient (SH) and the reflection
// probe; no shadows, as the rig lights cast none. The rim is emission on the normal-mapped normal, as before. The metallic
// maps go in through URP's specular setup with the Standard shader's own dielectric reflectance for the colour space
// (0.22 in this Gamma project, 0.04 in Linear): URP always uses 0.04, which left the body far darker than it was.
// GG-T3152: off-by-default organic veins (_Veins 0 skips them, so MoonRig, which never sets them, is unchanged): F2-F1
// cellular edges on the object-space position after one domain-warp step, raised as ridges by tilting the normal along
// the field's analytic object-space gradient (so the key light catches them through UniversalFragmentPBR), with a faint
// inner light that breathes at _Pulse breaths a second on the rig's clock _Phase. ALU only, no textures. GG-T3154: the
// slope was ddx/ddy of the ridge, which is constant per 2x2 quad and read as dotted outlines at phone size; the gradient
// of F2-F1 is exact per pixel (the unit vectors to the two nearest seeds, through the warp's Jacobian), and the line is
// widened by its own screen footprint so a sub-pixel vein fades instead of breaking into dots.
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
            // grad: the ridge's slope in p's units (analytic, so smooth per pixel; the width's slow field is left out).
            half2 VeinField(float3 p, out float3 grad)
            {
                float3 q = p + 0.5 * sin(p.yzx * 1.7 + float3(1.3, 4.1, 2.7)); // one domain-warp step
                float3 cell = floor(q), f = frac(q);
                float f1 = 8, f2 = 8;
                float3 d1 = 0, d2 = 0;
                [unroll] for (int z = -1; z <= 1; z++)
                [unroll] for (int y = -1; y <= 1; y++)
                [unroll] for (int x = -1; x <= 1; x++)
                {
                    float3 o = float3(x, y, z);
                    float3 d = o + VeinHash(cell + o) - f;
                    float dd = dot(d, d);
                    bool first = dd < f1;
                    d2 = first ? d1 : (dd < f2 ? d : d2);
                    f2 = first ? f1 : min(f2, dd);
                    d1 = first ? d : d1;
                    f1 = min(f1, dd);
                }
                float e = sqrt(f2) - sqrt(f1);
                float3 ge = d1 * rsqrt(max(f1, 1e-8)) - d2 * rsqrt(max(f2, 1e-8)); // d|q - seed|/dq = -d/|d|
                float3 c = 0.85 * cos(p * 1.7 + float3(2.7, 1.3, 4.1)); // the warp's Jacobian, transposed
                ge = ge + float3(ge.z * c.x, ge.x * c.y, ge.y * c.z);
                float aa = fwidth(e);
                half edge = (half)e;
                half width = max(0.24h * saturate(0.25h + 0.9h * (half)sin(dot(q, float3(0.9, 1.3, 0.7)) + 0.5)), 0.001h);
                half lw = width + (half)aa;
                float wr = max(width * 3.0h, 0.2h), k = saturate(e / wr);
                grad = -6.0 * k * (1.0 - k) / wr * ge; // d(1 - smoothstep(0, wr, e))
                half vein = (1 - smoothstep(0, lw, edge)) * (0.5h + 0.5h * saturate(width / lw));
                return half2(vein, 1 - smoothstep(0, (half)wr, edge));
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
                    float3 slope;
                    half2 field = VeinField(i.positionOS * _VeinScale, slope);
                    vein = field.x;
                    // Raised ridge: tilt the normal against the field's slope (in cell units, so it is scale-free),
                    // carried to world space as a normal is, less its part along the normal (surface gradient).
                    float3 grad = TransformObjectToWorldNormal(slope, false) * (_Veins * 0.1);
                    normalWS = (half3)normalize(normalWS - (grad - dot(grad, normalWS) * normalWS));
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
