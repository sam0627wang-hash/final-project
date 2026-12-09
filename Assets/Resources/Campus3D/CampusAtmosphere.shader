Shader "Campus3D/Atmospheric Sky"
{
    Properties
    {
        _Horizon ("Horizon", Color) = (0.73, 0.82, 0.87, 1)
        _Zenith ("Zenith", Color) = (0.32, 0.53, 0.72, 1)
        _CloudTint ("Cloud tint", Color) = (0.93, 0.94, 0.93, 1)
        _CloudStrength ("Cloud opacity", Range(0, 1)) = 0.45
    }

    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Horizon;
                half4 _Zenith;
                half4 _CloudTint;
                half _CloudStrength;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 direction : TEXCOORD0;
            };

            Varyings Vert(float3 positionOS : POSITION)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(positionOS);
                output.direction = positionOS;
                return output;
            }

            float Hash(float2 p)
            {
                p = frac(p * float2(0.1031, 0.11369));
                p += dot(p, p.yx + 17.17);
                return frac((p.x + p.y) * p.x);
            }

            float Noise(float2 p)
            {
                float2 cell = floor(p);
                float2 offset = frac(p);
                offset = offset * offset * (3.0 - 2.0 * offset);
                return lerp(lerp(Hash(cell), Hash(cell + float2(1, 0)), offset.x),
                            lerp(Hash(cell + float2(0, 1)), Hash(cell + float2(1, 1)), offset.x), offset.y);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 direction = normalize(input.direction);
                float elevation = saturate(direction.y);
                half3 sky = lerp(_Horizon.rgb, _Zenith.rgb, pow(elevation, 0.52));
                float2 p = direction.xz * (4.4 / max(elevation + 0.22, 0.25));
                p += float2(4.8, -2.6) + _Time.y * float2(0.006, 0.002);
                float clouds = Noise(p) * 0.64 + Noise(p * 2.07) * 0.23 + Noise(p * 4.22) * 0.13;
                half cloudOpacity = smoothstep(0.49, 0.79, clouds) * smoothstep(0.04, 0.31, elevation) * _CloudStrength;
                return half4(lerp(sky, _CloudTint.rgb, cloudOpacity), 1);
            }
            ENDHLSL
        }
    }
}
