Shader "Custom/URP_CuteStylizedRabbit"
{
    Properties
    {
        [MainTexture] _BaseMap("Base Map", 2D) = "white" {}
        [MainColor] _BaseColor("Base Color", Color) = (1, 1, 1, 1)
        _WarmShadowTint("Warm Shadow Tint", Color) = (0.86, 0.75, 0.78, 1)
        _RimColor("Soft Fur Rim Color", Color) = (1.0, 0.96, 0.88, 1)
        _RimStrength("Soft Fur Rim Strength", Range(0, 1)) = 0.34
        _RimPower("Soft Fur Rim Power", Range(1.2, 6.0)) = 2.6
        _WrapLighting("Plush Fur Wrap", Range(0.1, 0.8)) = 0.45
        _ShadowSoftness("Shadow Softness", Range(0.05, 0.8)) = 0.32
        _ColorLift("Soft Pastel Lift", Range(0, 0.25)) = 0.05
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

            Cull Back
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS  : SV_POSITION;
                float3 positionWS  : TEXCOORD0;
                float3 normalWS    : TEXCOORD1;
                float2 uv          : TEXCOORD2;
                float  fogFactor   : TEXCOORD3;
            };

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4  _BaseColor;
                half4  _WarmShadowTint;
                half4  _RimColor;
                half   _RimStrength;
                half   _RimPower;
                half   _WrapLighting;
                half   _ShadowSoftness;
                half   _ColorLift;
            CBUFFER_END

            Varyings vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(input.normalOS);

                output.positionCS = posInputs.positionCS;
                output.positionWS = posInputs.positionWS;
                output.normalWS = NormalizeNormalPerVertex(normInputs.normalWS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                half4 texCol = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                half3 albedo = texCol.rgb * _BaseColor.rgb;
                // Gentle creamy lift so darks feel plush and velvety instead of harsh/muddy
                albedo = saturate(albedo + _ColorLift * (1.0h - albedo));

                float3 N = normalize(input.normalWS);
                float3 V = normalize(GetWorldSpaceViewDir(input.positionWS));

                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                Light mainLight = GetMainLight(shadowCoord);

                // Plush wrapped diffuse with soft warm stylized shadow ramp (storybook / Ghibli feel)
                float ndotlRaw = dot(N, mainLight.direction);
                float wrapped = saturate((ndotlRaw + _WrapLighting) / (1.0 + _WrapLighting));
                float softRamp = smoothstep(0.05, 0.05 + max(0.08, _ShadowSoftness), wrapped);
                float litFactor = lerp(wrapped, softRamp, 0.42);
                half shadowAtten = lerp(0.68h, 1.0h, mainLight.shadowAttenuation) * mainLight.distanceAttenuation;
                half directMask = (half)(litFactor * shadowAtten);

                // Blend between warm rosy shadow tint and bright sunlit fur
                half3 mainContrib = mainLight.color * lerp(_WarmShadowTint.rgb * 0.48h, half3(1.0h, 1.0h, 1.0h), directMask);

                // Additional point/spot lights (lanterns, night warm glows, altar lights)
                half3 extraDiffuse = half3(0.0h, 0.0h, 0.0h);
                #ifdef _ADDITIONAL_LIGHTS
                uint pixelLightCount = GetAdditionalLightsCount();
                for (uint li = 0u; li < pixelLightCount; ++li)
                {
                    Light light = GetAdditionalLight(li, input.positionWS);
                    float aNdotL = saturate((dot(N, light.direction) + _WrapLighting) / (1.0 + _WrapLighting));
                    extraDiffuse += light.color * (aNdotL * light.distanceAttenuation * light.shadowAttenuation * 0.85h);
                }
                #endif

                half3 ambient = SampleSH(N) * 0.78h;

                // Velvety backlit fur rim-fuzz around ears, cheeks & round bunny silhouette
                half fresnel = pow(1.0h - saturate(dot(N, V)), _RimPower);
                half rimMask = fresnel * _RimStrength * lerp(0.45h, 1.0h, saturate(ndotlRaw * 0.5 + 0.65));
                half3 rimGlow = _RimColor.rgb * (mainLight.color * 0.72h + ambient * 0.55h) * rimMask;

                // Subtle soft top-fur sheen (no harsh plastic specular!)
                half topFuzz = saturate(N.y * 0.5h + 0.5h) * 0.06h;

                half3 finalCol = albedo * (ambient + mainContrib * 0.86h + extraDiffuse + topFuzz) + rimGlow;
                finalCol = MixFog(finalCol, input.fogFactor);

                return half4(finalCol, 1.0h);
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
            Cull Back

            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;

            struct ShadowAttributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct ShadowVaryings
            {
                float4 positionCS : SV_POSITION;
            };

            ShadowVaryings ShadowVert(ShadowAttributes input)
            {
                ShadowVaryings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, _LightDirection));
                #if UNITY_REVERSED_Z
                    positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                output.positionCS = positionCS;
                return output;
            }

            half4 ShadowFrag(ShadowVaryings input) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }

            ZWrite On
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct DepthAttributes
            {
                float4 positionOS : POSITION;
            };

            struct DepthVaryings
            {
                float4 positionCS : SV_POSITION;
            };

            DepthVaryings DepthVert(DepthAttributes input)
            {
                DepthVaryings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return output;
            }

            half4 DepthFrag(DepthVaryings input) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
