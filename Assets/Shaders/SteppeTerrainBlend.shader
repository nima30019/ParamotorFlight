Shader "Custom/SteppeTerrainBlend"
{
    Properties
    {
        _PlainTex ("Steppe Plain Albedo", 2D) = "white" {}
        [Normal] _PlainNormal ("Steppe Plain Normal", 2D) = "bump" {}
        _PlainTint ("Steppe Warm Ochre Earth Tint", Color) = (1.06, 0.87, 0.65, 1)
        _PlainDryPatchTint ("Steppe Dry Straw/Dust Patch Tint", Color) = (0.86, 0.69, 0.49, 1)
        _FieldOliveTint ("Distant Dry Pasture Olive Tint", Color) = (0.64, 0.60, 0.40, 1)

        _DirtTex ("Dirt Track Albedo", 2D) = "white" {}
        [Normal] _DirtNormal ("Dirt Track Normal", 2D) = "bump" {}
        _DirtTint ("Sunlit Dusty Road Tint", Color) = (1.14, 0.96, 0.76, 1)
        _RutTint ("Compacted Tire Rut Tint", Color) = (0.84, 0.67, 0.50, 1)

        _RockTex ("Arid Rock / Gravel Albedo", 2D) = "white" {}
        [Normal] _RockNormal ("Arid Rock / Gravel Normal", 2D) = "bump" {}
        _RockTint ("Arid Ochre Soil & Gravel Tint", Color) = (0.98, 0.80, 0.59, 1)

        _NormalStrength ("Normal Strength", Range(0, 1.5)) = 0.82
        _Smoothness ("Surface Smoothness", Range(0, 0.5)) = 0.08
        _EdgeNoiseAmp ("Road Edge Organic Breakup", Range(0, 0.45)) = 0.28
        _MacroAmp ("Macro Landscape Variation", Range(0, 0.5)) = 0.26
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Geometry"
        }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                float4 color      : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float2 meterUV    : TEXCOORD2;
                float4 vColor     : TEXCOORD3;
                float  fogFactor  : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            TEXTURE2D(_PlainTex);    SAMPLER(sampler_PlainTex);
            TEXTURE2D(_PlainNormal); SAMPLER(sampler_PlainNormal);
            TEXTURE2D(_DirtTex);     SAMPLER(sampler_DirtTex);
            TEXTURE2D(_DirtNormal);  SAMPLER(sampler_DirtNormal);
            TEXTURE2D(_RockTex);     SAMPLER(sampler_RockTex);
            TEXTURE2D(_RockNormal);  SAMPLER(sampler_RockNormal);

            CBUFFER_START(UnityPerMaterial)
                half4 _PlainTint;
                half4 _PlainDryPatchTint;
                half4 _FieldOliveTint;
                half4 _DirtTint;
                half4 _RutTint;
                half4 _RockTint;
                half  _NormalStrength;
                half  _Smoothness;
                half  _EdgeNoiseAmp;
                half  _MacroAmp;
            CBUFFER_END

            float hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float periodicNoise(float2 meters, float cellSize, float periodYCells)
            {
                float2 g = meters / cellSize;
                float2 i = floor(g);
                float2 f = frac(g);
                f = f * f * (3.0 - 2.0 * f);

                float2 i00 = float2(i.x,       fmod(fmod(i.y,       periodYCells) + periodYCells, periodYCells));
                float2 i10 = float2(i.x + 1.0, i00.y);
                float2 i01 = float2(i.x,       fmod(fmod(i.y + 1.0, periodYCells) + periodYCells, periodYCells));
                float2 i11 = float2(i.x + 1.0, i01.y);

                float a = hash21(i00);
                float b = hash21(i10);
                float c = hash21(i01);
                float d = hash21(i11);
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);

                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs nrmInputs = GetVertexNormalInputs(IN.normalOS);

                OUT.positionCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;
                OUT.normalWS   = NormalizeNormalPerVertex(nrmInputs.normalWS);
                OUT.meterUV    = IN.uv;
                OUT.vColor     = IN.color;
                OUT.fogFactor  = ComputeFogFactor(posInputs.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);

                float2 m = IN.meterUV;

                // Strictly periodic UV scales (exact integer divisors of 60m chunk length -> ZERO seam, ZERO scrolling slide!)
                float2 uvPlain      = float2(m.x / 15.0, m.y / 15.0);
                float2 uvPlainMacro = float2(m.x / 60.0 + 0.37, m.y / 60.0 + 0.19);
                float2 uvDirt       = float2(m.x / 10.0, m.y / 10.0);
                float2 uvRock       = float2(m.x / 12.0, m.y / 12.0);

                // Multi-octave periodic landscape noise
                float nFine  = periodicNoise(m, 2.0, 30.0);
                float nMed   = periodicNoise(m, 6.0, 10.0);
                float nMacro = periodicNoise(m, 20.0, 3.0);
                float nWide  = periodicNoise(m, 30.0, 2.0);
                float edgeNoise = (nMed * 0.62 + nFine * 0.38) - 0.5;

                // Sample dry steppe plain & dusty ochre soil -> airy sun-baked golden sandy-tan plain (matching golden-hour steppe!)
                half3 plainDetail = SAMPLE_TEXTURE2D(_PlainTex, sampler_PlainTex, uvPlain).rgb;
                half3 plainMacro  = SAMPLE_TEXTURE2D(_PlainTex, sampler_PlainTex, uvPlainMacro).rgb;
                half3 plainRaw    = lerp(plainDetail, plainMacro, 0.38h);
                half3 rockRaw     = SAMPLE_TEXTURE2D(_RockTex, sampler_RockTex, uvRock).rgb;

                // Blend dry grassy steppe (_PlainTex) & cracked sandy-ochre soil (_RockTex), lifted & softly desaturated for realistic bright dusty earth
                half ochreMix = saturate((half)(0.48 + (nMed - 0.5) * 0.40 + (nFine - 0.5) * 0.14));
                half3 earthBase = lerp(plainRaw, rockRaw, ochreMix);
                half earthLuma  = dot(earthBase, half3(0.299h, 0.587h, 0.114h));
                half3 warmEarth = lerp(earthBase, half3(earthLuma * 1.03h, earthLuma * 0.99h, earthLuma * 0.91h), 0.38h) * 0.72h + half3(0.28h, 0.24h, 0.19h);

                // Large-scale warm sandy-tan <-> dry straw-wheat variation
                half patchMix = saturate((half)(nMacro * 0.66 + nWide * 0.34));
                half3 steppeTint = lerp(_PlainDryPatchTint.rgb, _PlainTint.rgb, patchMix);

                // Natural distant agricultural field & sunlit olive pasture strips on outer plain (|x| > 34m)
                half outerFieldMask = smoothstep(32.0h, 62.0h, (half)abs(m.x));
                half fieldPlotX = (half)(sin(m.x * 0.055 + nWide * 1.2) * 0.5 + 0.5);
                half fieldPlotZ = (half)(sin(m.y * 0.104719755 + nMacro * 1.5) * 0.5 + 0.5);
                half oliveFieldMask = smoothstep(0.45h, 0.80h, fieldPlotX * 0.68h + fieldPlotZ * 0.32h) * outerFieldMask;
                half furrowFine = (half)(sin(m.x * 1.10 + nMed * 0.45) * 0.020) * outerFieldMask;

                half3 plainCol = warmEarth * steppeTint * (1.0h + (half)((nWide - 0.5) * _MacroAmp) + furrowFine);
                plainCol = lerp(plainCol, warmEarth * _FieldOliveTint.rgb * 1.12h, oliveFieldMask * 0.48h);

                // Sun-baked pale sandy-cream dirt road + subtle compacted tire ruts
                half3 dirtRaw    = SAMPLE_TEXTURE2D(_DirtTex, sampler_DirtTex, uvDirt).rgb;
                half dirtLuma    = dot(dirtRaw, half3(0.299h, 0.587h, 0.114h));
                half3 gradedDust = lerp(half3(0.76h, 0.69h, 0.58h), lerp(dirtRaw, half3(dirtLuma * 1.03h, dirtLuma * 0.99h, dirtLuma * 0.92h), 0.45h) * 0.72h + half3(0.26h, 0.23h, 0.18h), 0.42h);
                half fineGravel  = (half)((nFine - 0.5) * 0.055 + (dirtLuma - 0.5) * 0.06);
                half trackGrain  = (half)(sin(m.x * 2.0 + nMed * 1.8) * 0.018);
                half3 dirtCol    = (gradedDust + fineGravel + trackGrain) * _DirtTint.rgb * (0.96h + (half)(nMed * 0.08));

                // Dry stony earth & weathered gravel patches
                half rockLuma = dot(rockRaw, half3(0.299h, 0.587h, 0.114h));
                half3 rockCol = (lerp(rockRaw, half3(rockLuma * 1.03h, rockLuma * 0.99h, rockLuma * 0.92h), 0.38h) * 0.72h + half3(0.26h, 0.22h, 0.17h)) * _RockTint.rgb;

                // Vertex color splat weights + very gentle broad outer rural farm tracks (NO squiggly zig-zags!)
                half rawDirt = IN.vColor.r;
                half rawRut  = IN.vColor.g;
                half rawRock = IN.vColor.b;
                half vertAO  = lerp(0.88h, 1.0h, IN.vColor.a);

                float phaseZ = m.y * 0.104719755;
                float leftRoadCenter  = -38.0 + sin(phaseZ + 0.5) * 1.9;
                float rightRoadCenter =  41.0 + cos(phaseZ - 0.4) * 2.1;
                float dLeft  = abs(m.x - leftRoadCenter);
                float dRight = abs(m.x - rightRoadCenter);
                float dOuter = min(dLeft, dRight);
                half outerRoadMask = (1.0h - smoothstep(2.4h, 6.2h, (half)dOuter + (half)(edgeNoise * 2.2))) * 0.62h;
                half outerRutMask  = (1.0h - smoothstep(0.40h, 1.25h, (half)abs(dOuter - 1.35))) * outerRoadMask;

                half dirtMask = saturate(max(
                    smoothstep(0.10h, 0.88h, rawDirt + (half)(edgeNoise * _EdgeNoiseAmp)),
                    outerRoadMask));
                half rutMask  = saturate(max(
                    smoothstep(0.14h, 0.84h, rawRut + (half)((nFine - 0.5) * 0.14)) * dirtMask,
                    outerRutMask * 0.65h));
                half rockMask = smoothstep(0.18h, 0.82h, rawRock + (half)(edgeNoise * 0.24)) * (1.0h - dirtMask * 0.65h);

                half3 albedo = lerp(plainCol, rockCol, rockMask * 0.68h);
                half3 roadTrackCol = lerp(dirtCol, (gradedDust + fineGravel) * _RutTint.rgb, rutMask * 0.62h);
                albedo = lerp(albedo, roadTrackCol, dirtMask * 0.80h);
                albedo *= vertAO;

                // Blend PBR normals cleanly
                half3 nPlain = UnpackNormalScale(SAMPLE_TEXTURE2D(_PlainNormal, sampler_PlainNormal, uvPlain), _NormalStrength);
                half3 nDirt  = UnpackNormalScale(SAMPLE_TEXTURE2D(_DirtNormal,  sampler_DirtNormal,  uvDirt),  _NormalStrength * 0.60h);
                half3 nRock  = UnpackNormalScale(SAMPLE_TEXTURE2D(_RockNormal,  sampler_RockNormal,  uvRock),  _NormalStrength * 0.90h);
                half3 nTS = normalize(lerp(lerp(nPlain, nRock, saturate(ochreMix * 0.55h + rockMask * 0.45h)), nDirt, dirtMask));

                float3 Ngeom = normalize(IN.normalWS);
                float3 T = normalize(cross(Ngeom, float3(0.0, 0.0, 1.0)));
                float3 B = normalize(cross(T, Ngeom));
                if (T.x < 0.0) { T = -T; B = -B; }
                float3 N = normalize(T * nTS.x + B * nTS.y + Ngeom * nTS.z);

                // Crisp URP Golden-Hour Sunlight + Real-Time Soft Long Shadows + Dusty Sky Ambient!
                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                half NdotL = saturate(dot(N, mainLight.direction));
                half shadowAtten = mainLight.shadowAttenuation * mainLight.distanceAttenuation;

                half3 directDiffuse = mainLight.color * (NdotL * shadowAtten);
                half3 ambientSH = SampleSH(N);

                // Subtle warm low-angle grazing sheen across compacted dirt roads & dusty soil
                float3 V = normalize(GetWorldSpaceViewDir(IN.positionWS));
                float3 H = normalize(mainLight.direction + V);
                half specPower = lerp(12.0h, 20.0h, dirtMask);
                half specStrength = lerp(0.032h, 0.068h, dirtMask);
                half spec = pow(saturate(dot(N, H)), specPower) * specStrength * shadowAtten * NdotL;

                half3 finalColor = albedo * (directDiffuse + ambientSH) + mainLight.color * spec;
                finalColor = MixFog(finalColor, IN.fogFactor);

                return half4(finalColor, 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }

            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings ShadowPassVertex(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                float3 nrmWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.positionCS = TransformWorldToHClip(ApplyShadowBias(posWS, nrmWS, _LightDirection));
                #if UNITY_REVERSED_Z
                    OUT.positionCS.z = min(OUT.positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    OUT.positionCS.z = max(OUT.positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                return OUT;
            }

            half4 ShadowPassFragment(Varyings IN) : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }

            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings DepthOnlyVertex(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                return OUT;
            }

            half4 DepthOnlyFragment(Varyings IN) : SV_Target { return 0; }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
