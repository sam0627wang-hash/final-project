Shader "Campus3D/Fountain Water"
{
    Properties
    {
        _Basin ("Basin center and radius", Vector) = (0, 0, 7, 0)
        _Night ("Night", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Basin;
                float _Night;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half fog : TEXCOORD1;
            };

            Varyings Vert(float3 positionOS : POSITION)
            {
                Varyings output;
                VertexPositionInputs inputs = GetVertexPositionInputs(positionOS);
                output.positionCS = inputs.positionCS;
                output.positionWS = inputs.positionWS;
                output.fog = ComputeFogFactor(inputs.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 basinOffset = input.positionWS.xz - _Basin.xy;
                float radius = length(basinOffset);
                float time = _Time.y;
                float a = dot(basinOffset, float2(3.7, 1.6)) - time * 2.6;
                float b = dot(basinOffset, float2(-1.9, 4.5)) + time * 1.8;
                float ripples = sin(13.0 * radius - time * 8.0) * exp(-radius * 0.18);

                float3 normal = normalize(float3(0.058 * cos(a) - 0.025 * cos(b), 1.0,
                    0.032 * cos(a) + 0.052 * cos(b) + 0.035 * ripples));
                float3 view = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half fresnel = pow(1.0 - saturate(dot(view, normal)), 3.7);

                half3 deep = lerp(half3(0.030, 0.102, 0.107), half3(0.018, 0.041, 0.062), _Night);
                half3 shallows = lerp(half3(0.102, 0.184, 0.156), half3(0.038, 0.066, 0.091), _Night);
                half3 sky = lerp(half3(0.44, 0.63, 0.69), half3(0.092, 0.144, 0.25), _Night);
                half3 color = lerp(deep, shallows, smoothstep(0.70, 1.0, radius / _Basin.z));
                color = lerp(color, sky, fresnel * 0.82);

                Light sun = GetMainLight();
                float3 halfAngle = SafeNormalize(sun.direction + view);
                half highlight = pow(saturate(dot(normal, halfAngle)), 90.0);
                color += sun.color * highlight * lerp(0.42, 0.08, _Night);
                color += (0.5 + 0.5 * ripples) * half3(0.008, 0.020, 0.022);
                return half4(MixFog(color, input.fog), 1);
            }
            ENDHLSL
        }
    }
}
