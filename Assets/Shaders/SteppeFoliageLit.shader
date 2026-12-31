Shader "Custom/SteppeFoliageLit"
{
    Properties
    {
        _BaseMap ("Foliage Cluster Albedo (RGBA)", 2D) = "white" {}
        [Normal] _BumpMap ("Foliage Normal", 2D) = "bump" {}
        _BaseColor ("Earthy Olive Tint", Color) = (0.50, 0.53, 0.38, 1)
        _ShadowTint ("Deep Inner Canopy AO Tint", Color) = (0.14, 0.17, 0.10, 1)
        _TranslucencyColor ("Subtle Natural Sun Rim", Color) = (0.38, 0.40, 0.20, 1)
        _TranslucencyStrength ("Translucency Strength", Range(0, 1.0)) = 0.12
        _Cutoff ("Alpha Cutoff", Range(0.05, 0.9)) = 0.42
        _NormalStrength ("Leaf Micro Normal Strength", Range(0, 1.5)) = 0.92
        _WindSpeed ("Wind Speed", Range(0, 4)) = 1.15
        _WindAmp ("Wind Sway Amplitude", Range(0, 0.35)) = 0.055
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "TransparentCutout"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "AlphaTest"
        }
        Cull Off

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
                float2 uv         : TEXCOORD2;
                float4 vColor     : TEXCOORD3;
                float  fogFactor  : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _ShadowTint;
                half4 _TranslucencyColor;
                half  _TranslucencyStrength;
                half  _Cutoff;
                half  _NormalStrength;
                half  _WindSpeed;
                half  _WindAmp;
            CBUFFER_END

            float3 ApplyWind(float3 posOS, float3 posWS, half windMask)
            {
                float phase = _Time.y * _WindSpeed + posWS.x * 0.25 + posWS.z * 0.17;
                float sway = sin(phase) * 0.72 + sin(phase * 2.1 + posWS.y * 0.5) * 0.28;
                posOS.x += sway * _WindAmp * windMask;
                posOS.z += cos(phase * 0.85) * _WindAmp * 0.50 * windMask;
                return posOS;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);

                float3 roughWS = TransformObjectToWorld(IN.positionOS.xyz);
                half windMask = IN.color.b;
                float3 movedOS = ApplyWind(IN.positionOS.xyz, roughWS, windMask);

                VertexPositionInputs posInputs = GetVertexPositionInputs(movedOS);
                VertexNormalInputs nrmInputs = GetVertexNormalInputs(IN.normalOS);

                OUT.positionCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;
                OUT.normalWS   = NormalizeNormalPerVertex(nrmInputs.normalWS);
                OUT.uv         = IN.uv;
                OUT.vColor     = IN.color;
                OUT.fogFactor  = ComputeFogFactor(posInputs.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);

                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv);
                clip(tex.a - _Cutoff);

                // Crisp realistic leaf relief blended over gentle canopy direction (true side-sun shadow depth, NOT flat glowy balls!)
                float3 N = normalize(IN.normalWS);
                half3 nDetail = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, IN.uv), _NormalStrength);
                float3 upRef = abs(N.y) < 0.95 ? float3(0, 1, 0) : float3(1, 0, 0);
                float3 T = normalize(cross(upRef, N));
                float3 B = cross(N, T);
                N = normalize(N + (T * nDetail.x + B * nDetail.y) * 0.62);

                // Keep rich Mediterranean oak olive-green hue with light sunlit warmth
                half texLuma = dot(tex.rgb, half3(0.299h, 0.587h, 0.114h));
                half3 aridLeaf = lerp(tex.rgb, half3(texLuma * 1.03h, texLuma * 1.00h, texLuma * 0.88h), 0.14h);

                // Balanced inner-crown ambient occlusion (rich deep olive, NEVER crushed black!) + sunlit golden upper crown
                half crownAO = lerp(0.42h, 1.0h, IN.vColor.r);
                half topLift = lerp(0.76h, 1.18h, IN.vColor.g);
                half3 albedo = aridLeaf * _BaseColor.rgb * lerp(_ShadowTint.rgb, half3(1, 1, 1), crownAO) * topLift;

                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                half shadowAtten = mainLight.shadowAttenuation * mainLight.distanceAttenuation;

                // Soft-wrapped golden-hour directional shading so sunlit side glows warm yellow-olive while shadow side stays leafy olive
                half rawNdotL = dot(N, mainLight.direction);
                half wrappedNdotL = saturate((rawNdotL + 0.32h) / 1.32h);
                half3 direct = mainLight.color * (wrappedNdotL * lerp(0.35h, 1.0h, shadowAtten) * lerp(0.55h, 1.16h, crownAO));

                // Warm golden-hour backlit & sun-kissed canopy crown rim glow
                float3 V = normalize(GetWorldSpaceViewDir(IN.positionWS));
                half backLit = pow(saturate(dot(V, -mainLight.direction)), 2.4h) * 0.65h;
                half topSunRim = saturate(rawNdotL * 0.60h + 0.40h) * IN.vColor.g * 0.55h;
                half3 translucency = _TranslucencyColor.rgb * mainLight.color * ((backLit + topSunRim) * _TranslucencyStrength * crownAO);

                half3 ambient = SampleSH(N) * lerp(0.58h, 1.02h, crownAO);

                half3 color = albedo * (direct + ambient) + translucency * aridLeaf;
                color = MixFog(color, IN.fogFactor);
                return half4(color, 1.0h);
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
            Cull Off

            HLSLPROGRAM
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _ShadowTint;
                half4 _TranslucencyColor;
                half  _TranslucencyStrength;
                half  _Cutoff;
                half  _NormalStrength;
                half  _WindSpeed;
                half  _WindAmp;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings ShadowPassVertex(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                float3 nrmWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.positionCS = TransformWorldToHClip(ApplyShadowBias(posWS, nrmWS, _LightDirection));
                #if UNITY_REVERSED_Z
                    OUT.positionCS.z = min(OUT.positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    OUT.positionCS.z = max(OUT.positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                OUT.uv = IN.uv;
                return OUT;
            }

            half4 ShadowPassFragment(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                half alpha = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv).a;
                clip(alpha - _Cutoff);
                return 0;
            }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
