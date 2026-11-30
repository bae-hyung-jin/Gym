Shader "Custom/BomioMuscleHighlight"
{
    Properties
    {
        [MainTexture] _BaseMap("Base Map", 2D) = "white" {}
        [MainColor] _BaseColor("Base Color", Color) = (1, 1, 1, 1)
        _Smoothness("Smoothness", Range(0.0, 1.0)) = 0.22
        _Cutoff("Alpha Clipping", Range(0.0, 1.0)) = 0.5

        [Header(Muscle Highlight)]
        _MuscleIntensity("Muscle Intensity", Range(0.0, 1.0)) = 0.0
        _PrimaryColor("Primary Muscle Color", Color) = (1.0, 0.22, 0.12, 1.0)
        _SecondaryColor("Secondary Muscle Color", Color) = (1.0, 0.68, 0.12, 1.0)

        [HideInInspector] _ZonePos0("Zone Pos 0", Vector) = (0, 0, 0, 0)
        [HideInInspector] _ZoneDir0("Zone Dir 0", Vector) = (0, 0, 1, 0)
        [HideInInspector] _ZonePos1("Zone Pos 1", Vector) = (0, 0, 0, 0)
        [HideInInspector] _ZoneDir1("Zone Dir 1", Vector) = (0, 0, 1, 0)
        [HideInInspector] _ZonePos2("Zone Pos 2", Vector) = (0, 0, 0, 0)
        [HideInInspector] _ZoneDir2("Zone Dir 2", Vector) = (0, 0, 1, 0)
        [HideInInspector] _ZonePos3("Zone Pos 3", Vector) = (0, 0, 0, 0)
        [HideInInspector] _ZoneDir3("Zone Dir 3", Vector) = (0, 0, 1, 0)
        [HideInInspector] _ZonePos4("Zone Pos 4", Vector) = (0, 0, 0, 0)
        [HideInInspector] _ZoneDir4("Zone Dir 4", Vector) = (0, 0, 1, 0)
        [HideInInspector] _ZonePos5("Zone Pos 5", Vector) = (0, 0, 0, 0)
        [HideInInspector] _ZoneDir5("Zone Dir 5", Vector) = (0, 0, 1, 0)
        [HideInInspector] _ZonePos6("Zone Pos 6", Vector) = (0, 0, 0, 0)
        [HideInInspector] _ZoneDir6("Zone Dir 6", Vector) = (0, 0, 1, 0)
        [HideInInspector] _ZonePos7("Zone Pos 7", Vector) = (0, 0, 0, 0)
        [HideInInspector] _ZoneDir7("Zone Dir 7", Vector) = (0, 0, 1, 0)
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

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4  _BaseColor;
                half   _Smoothness;
                half   _Cutoff;
                half   _MuscleIntensity;
                half4  _PrimaryColor;
                half4  _SecondaryColor;
                float4 _ZonePos0;
                float4 _ZoneDir0;
                float4 _ZonePos1;
                float4 _ZoneDir1;
                float4 _ZonePos2;
                float4 _ZoneDir2;
                float4 _ZonePos3;
                float4 _ZoneDir3;
                float4 _ZonePos4;
                float4 _ZoneDir4;
                float4 _ZonePos5;
                float4 _ZoneDir5;
                float4 _ZonePos6;
                float4 _ZoneDir6;
                float4 _ZonePos7;
                float4 _ZoneDir7;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS   : TEXCOORD2;
                float  fogFactor  : TEXCOORD3;
            };

            // [추가] 단일 3D 근육 존의 거리·방향 마스크 계산 (w > 0: 주동근, w < 0: 보조근)
            void EvalZone(float3 posWS, float3 normWS, float4 zonePos, float4 zoneDir, inout float primMask, inout float secMask)
            {
                float radius = abs(zonePos.w);
                if (radius < 0.001) return;

                float dist = distance(posWS, zonePos.xyz);
                float falloff = smoothstep(radius, radius * 0.22, dist);
                if (falloff <= 0.001) return;

                float nd = dot(normWS, normalize(zoneDir.xyz));
                float dirMask = lerp(1.0, smoothstep(-0.18, 0.42, nd), saturate(zoneDir.w));
                float mask = falloff * dirMask;

                if (zonePos.w > 0.0)
                    primMask = max(primMask, mask);
                else
                    secMask = max(secMask, mask);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(IN.normalOS);

                OUT.positionCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;
                OUT.normalWS = normInputs.normalWS;
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 normalWS = normalize(IN.normalWS);
                half4 baseSample = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv);
                half3 albedo = baseSample.rgb * _BaseColor.rgb;

                // URP 기본 메인 라이트 + 환경광(SH) + 간단한 스페큘러 계산
                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                half NdotL = saturate(dot(normalWS, mainLight.direction));
                half3 ambient = SampleSH(normalWS);
                half3 diffuse = albedo * (ambient + mainLight.color * (NdotL * mainLight.shadowAttenuation));

                float3 viewDirWS = GetWorldSpaceNormalizeViewDir(IN.positionWS);
                float3 halfVec = normalize(mainLight.direction + viewDirWS);
                half specPow = exp2(4.0 * _Smoothness + 1.0);
                half spec = pow(saturate(dot(normalWS, halfVec)), specPow) * (_Smoothness * 0.28);
                half3 litColor = diffuse + mainLight.color * (spec * mainLight.shadowAttenuation);

                // [추가] 운동 중일 때만 해당 근육 부위에 붉은색(주동근)/주황색(보조근) 하이라이트 합성
                if (_MuscleIntensity > 0.001h)
                {
                    float primMask = 0.0;
                    float secMask  = 0.0;

                    EvalZone(IN.positionWS, normalWS, _ZonePos0, _ZoneDir0, primMask, secMask);
                    EvalZone(IN.positionWS, normalWS, _ZonePos1, _ZoneDir1, primMask, secMask);
                    EvalZone(IN.positionWS, normalWS, _ZonePos2, _ZoneDir2, primMask, secMask);
                    EvalZone(IN.positionWS, normalWS, _ZonePos3, _ZoneDir3, primMask, secMask);
                    EvalZone(IN.positionWS, normalWS, _ZonePos4, _ZoneDir4, primMask, secMask);
                    EvalZone(IN.positionWS, normalWS, _ZonePos5, _ZoneDir5, primMask, secMask);
                    EvalZone(IN.positionWS, normalWS, _ZonePos6, _ZoneDir6, primMask, secMask);
                    EvalZone(IN.positionWS, normalWS, _ZonePos7, _ZoneDir7, primMask, secMask);

                    // 주동근이 있는 부분은 주동근 색상 우선, 주변은 보조근 색상으로 자연스럽게 연결
                    float totalMask = saturate(max(primMask, secMask * 0.85));
                    float primRatio = primMask / max(primMask + secMask * 0.65, 0.0001);
                    half3 muscleCol = lerp(_SecondaryColor.rgb, _PrimaryColor.rgb, (half)saturate(primRatio));

                    // 어두운 운동복 위에서도 시니어가 한눈에 볼 수 있도록 명암 입체감 + 부드러운 자체 발광 합성
                    half shading = 0.45h + 0.55h * NdotL;
                    half blendFactor = (half)(totalMask * _MuscleIntensity);
                    half3 paintColor = muscleCol * shading + muscleCol * (0.42h * blendFactor);
                    litColor = lerp(litColor, paintColor, saturate(blendFactor * 0.92h));
                }

                litColor = MixFog(litColor, IN.fogFactor);
                return half4(litColor, 1.0h);
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }

    FallBack "Universal Render Pipeline/Lit"
}
