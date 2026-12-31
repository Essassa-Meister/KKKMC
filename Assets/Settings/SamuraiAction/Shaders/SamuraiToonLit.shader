Shader "SamuraiAction/ToonLit"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (1,1,1,1)
        _ShadowColor ("Shadow Color", Color) = (0.58,0.60,0.72,1)
        _BaseMap ("Base Map", 2D) = "white" {}
        _RimColor ("Rim Color", Color) = (0.76,0.84,1.0,1)
        _RimPower ("Rim Power", Range(1.0, 8.0)) = 3.5
        _RimIntensity ("Rim Intensity", Range(0.0, 1.0)) = 0.28
        _Smoothness ("Smoothness", Range(0.0, 1.0)) = 0.25
        _Metallic ("Metallic", Range(0.0, 1.0)) = 0.0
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
                float _RimPower;
                float _RimIntensity;
                float _Smoothness;
                float _Metallic;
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

                // 原神風の滑らかなハーフランバート＋柔らかい2トーンランプ
                float ndl = dot(normalWS, lightDir);
                float halfLambert = ndl * 0.5 + 0.5;
                float shadowStep = smoothstep(0.38, 0.58, halfLambert * lerp(0.55, 1.0, mainLight.shadowAttenuation));
                half3 litFactor = lerp(_ShadowColor.rgb, half3(1.0, 1.0, 1.0), shadowStep);

                // 環境光とメインライト色
                half3 sh = SampleSH(normalWS);
                half3 diffuse = albedo * (sh * 0.52 + mainLight.color * litFactor * 0.92);

                // 髪・刃・布の柔らかなスペキュラ
                float3 halfVec = normalize(lightDir + viewDirWS);
                float ndh = max(0.0, dot(normalWS, halfVec));
                float specPow = lerp(8.0, 96.0, _Smoothness);
                float spec = pow(ndh, specPow) * lerp(0.08, 0.95, max(_Metallic, _Smoothness * 0.65));
                half3 specular = mainLight.color * spec * shadowStep;

                // シルエットを美しく立てるリムライト
                float fresnel = pow(1.0 - saturate(dot(normalWS, viewDirWS)), _RimPower);
                half3 rim = _RimColor.rgb * fresnel * _RimIntensity;

                // 石灯籠など追加ポイントライトの影響も反映
                half3 addLight = half3(0, 0, 0);
                #ifdef _ADDITIONAL_LIGHTS
                uint lightCount = GetAdditionalLightsCount();
                for (uint i = 0; i < lightCount; ++i)
                {
                    Light al = GetAdditionalLight(i, IN.positionWS);
                    float andl = smoothstep(0.1, 0.85, dot(normalWS, al.direction) * 0.5 + 0.5);
                    addLight += albedo * al.color * al.distanceAttenuation * andl * 0.45;
                }
                #endif

                half3 finalColor = diffuse + specular + rim + addLight;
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

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
            };

            Varyings ShadowVert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                return OUT;
            }

            half4 ShadowFrag(Varyings IN) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
