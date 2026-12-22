Shader "Custom/URP_ArmillaryRimGlow"
{
    Properties
    {
        _GlowColor ("Glow Color", Color) = (1.0, 0.88, 0.55, 1.0)
        _GlowIntensity ("Glow Intensity", Range(0, 4)) = 0.0
        _RimPower ("Rim Sharpness", Range(1.0, 8.0)) = 3.2
        _ShellInflate ("Shell Outward Offset", Range(0.0, 0.05)) = 0.004
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+20"
            "RenderPipeline" = "UniversalPipeline"
        }

        Pass
        {
            Name "RimGlow"
            Blend SrcAlpha One
            ZWrite Off
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 normalWS    : TEXCOORD0;
                float3 viewDirWS   : TEXCOORD1;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _GlowColor;
                half _GlowIntensity;
                half _RimPower;
                float _ShellInflate;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                float3 normWS = normalize(TransformObjectToWorldNormal(IN.normalOS));
                // Push silhouette slightly outward along world normal so glow cleanly hugs the outer perimeter
                posWS += normWS * _ShellInflate;
                OUT.positionHCS = TransformWorldToHClip(posWS);
                OUT.normalWS = normWS;
                OUT.viewDirWS = normalize(GetWorldSpaceViewDir(posWS));
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 n = normalize(IN.normalWS);
                float3 v = normalize(IN.viewDirWS);
                float ndotv = saturate(dot(n, v));
                // Strictly outer rim silhouette — center facing camera stays 0 (never washes out the bronze!)
                float rim = pow(1.0 - ndotv, _RimPower);
                half alpha = saturate(rim * _GlowIntensity);
                return half4(_GlowColor.rgb * _GlowIntensity, alpha);
            }
            ENDHLSL
        }
    }
}
