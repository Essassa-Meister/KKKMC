Shader "HamamatsuRPG/YokaiToon"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (1,1,1,1)
        _ShadowColor ("Shadow Tint", Color) = (0.64,0.72,0.86,1)
        _BaseMap ("Base Map", 2D) = "white" {}
        _RimColor ("Rim Color", Color) = (1.0,0.97,0.88,1)
        _RimIntensity ("Rim Intensity", Range(0.0, 0.8)) = 0.16
        _Smoothness ("Smoothness", Range(0.0, 1.0)) = 0.15
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull Mode", Float) = 2
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        LOD 200
        Cull [_Cull]

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _SHADOWS_SOFT
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                float fogCoord : TEXCOORD3;
            };

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float4 _ShadowColor;
                float4 _BaseMap_ST;
                float4 _RimColor;
                float _RimIntensity;
                float _Smoothness;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(IN.normalOS);
                OUT.positionHCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;
                OUT.normalWS = normInputs.normalWS;
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.fogCoord = ComputeFogFactor(posInputs.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN, half facing : VFACE) : SV_Target
            {
                float3 normalWS = normalize(IN.normalWS) * (facing >= 0 ? 1.0 : -1.0);
                float3 viewDirWS = normalize(GetWorldSpaceViewDir(IN.positionWS));

                half4 texCol = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv);
                half3 albedo = texCol.rgb * _BaseColor.rgb;

                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                float3 lightDir = normalize(mainLight.direction);

                // 妖怪ウォッチ2風の明るく温かい昼間のトゥーンシェーディング（影は爽やかな空色寄り）
                float ndl = dot(normalWS, lightDir);
                float halfL = ndl * 0.5 + 0.5;
                float stepLit = smoothstep(0.36, 0.62, halfL * lerp(0.62, 1.0, mainLight.shadowAttenuation));
                half3 litColor = lerp(_ShadowColor.rgb, half3(1.06, 1.04, 0.99), stepLit);

                half3 sh = SampleSH(normalWS);
                half3 diffuse = albedo * (sh * 0.42 + mainLight.color * litColor * 0.88);

                float3 halfVec = normalize(lightDir + viewDirWS);
                float ndh = max(0.0, dot(normalWS, halfVec));
                float spec = pow(ndh, lerp(10.0, 64.0, _Smoothness)) * _Smoothness * 0.55 * stepLit;
                half3 specular = mainLight.color * spec;

                float fresnel = pow(1.0 - saturate(dot(normalWS, viewDirWS)), 4.0);
                half3 rim = _RimColor.rgb * fresnel * _RimIntensity;

                half3 finalColor = diffuse + specular + rim;
                finalColor = MixFog(finalColor, IN.fogCoord);
                return half4(finalColor, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionHCS : SV_POSITION; };

            Varyings ShadowVert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                return OUT;
            }
            half4 ShadowFrag(Varyings IN) : SV_Target { return 0; }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
