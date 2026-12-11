Shader "Campus/Avatar Clothing"
{
    Properties
    {
        [MainTexture] _BaseMap("Skin texture", 2D) = "white" {}
        [MainColor] _BaseColor("Base color", Color) = (1, 1, 1, 1)
        [Normal] _BumpMap("Skin normal", 2D) = "bump" {}
        _SkinTint("Skin tint", Color) = (1, 1, 1, 1)
        _ShirtColor("Shirt", Color) = (0.30, 0.45, 0.63, 1)
        _PantsColor("Trousers", Color) = (0.23, 0.32, 0.43, 1)
        _Sleeveless("Sleeveless", Float) = 0
        _Cull("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor, _SkinTint, _ShirtColor, _PantsColor;
                float _Sleeveless;
            CBUFFER_END

            struct Attributes
            {
                float4 position : POSITION;
                float3 normal : NORMAL;
                float4 tangent : TANGENT;
                float2 uv : TEXCOORD0;
                float3 bindPosition : TEXCOORD1;
            };

            struct Varyings
            {
                float4 clip : SV_POSITION;
                float3 world : TEXCOORD0;
                half3 normal : TEXCOORD1;
                half4 tangent : TEXCOORD2;
                float2 uv : TEXCOORD3;
                float3 bindPosition : TEXCOORD4;
                half fog : TEXCOORD5;
            };

            // Bind-pose coordinates are normalized by the imported character's height.
            // They travel with the original skinned vertices when the character moves.
            half3 Clothing(float3 bindPosition)
            {
                float x = abs(bindPosition.x);
                float y = bindPosition.y;
                float front = smoothstep(-0.015, 0.045, bindPosition.z);
                float neckOpening = (1.0 - smoothstep(0.017, 0.070, x)) * front;
                float collar = 0.868 - neckOpening * lerp(0.041, 0.076, _Sleeveless);
                float tankArmhole = lerp(0.175, 0.106, smoothstep(0.706, 0.846, y));
                float sleeveEdge = lerp(0.245, tankArmhole, _Sleeveless);
                half shirt = smoothstep(0.516, 0.520, y) *
                    (1.0 - smoothstep(collar - 0.002, collar + 0.002, y)) *
                    (1.0 - smoothstep(sleeveEdge - 0.002, sleeveEdge + 0.002, x));
                half pants = (1.0 - smoothstep(0.526, 0.530, y)) * (1.0 - smoothstep(0.23, 0.24, x));
                half shoe = 1.0 - smoothstep(0.053, 0.057, y);
                return half3(shirt, pants, shoe);
            }

            Varyings Vertex(Attributes input)
            {
                Varyings output;
                half3 clothing = Clothing(input.bindPosition);
                float thickness = max(clothing.x * 0.012, clothing.y * 0.008 + clothing.z * 0.003);
                VertexPositionInputs position = GetVertexPositionInputs(input.position.xyz + input.normal * thickness);
                VertexNormalInputs normal = GetVertexNormalInputs(input.normal, input.tangent);
                output.clip = position.positionCS;
                output.world = position.positionWS;
                output.normal = normal.normalWS;
                output.tangent = half4(normal.tangentWS, input.tangent.w * GetOddNegativeScale());
                output.uv = input.uv;
                output.bindPosition = input.bindPosition;
                output.fog = ComputeFogFactor(position.positionCS.z);
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                half3 clothing = Clothing(input.bindPosition);
                half3 skin = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb * _SkinTint.rgb;
                float x = abs(input.bindPosition.x);
                float y = input.bindPosition.y;
                half weave = 0.991 + 0.009 * cos((x + y * 0.72) * 720.0);
                half seam = (1.0 - smoothstep(0.0005, 0.0025, abs(x - 0.044))) *
                    smoothstep(0.055, 0.070, y) * (1.0 - smoothstep(0.465, 0.492, y));
                half3 denim = _PantsColor.rgb * weave * (1.0 - seam * 0.12);
                half3 shoe = lerp(half3(0.27, 0.25, 0.21), half3(0.062, 0.067, 0.075), smoothstep(0.012, 0.023, y));
                half3 color = lerp(skin, denim, clothing.y);
                color = lerp(color, shoe, clothing.z);
                color = lerp(color, _ShirtColor.rgb * weave, clothing.x);

                half3 normal = normalize(input.normal);
                half3 tangent = normalize(input.tangent.xyz);
                half3 bitangent = cross(normal, tangent) * input.tangent.w;
                half normalStrength = 1.0 - max(max(clothing.x, clothing.y), clothing.z);
                half3 normalTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, input.uv), normalStrength * 0.65);
                normal = normalize(TransformTangentToWorld(normalTS, half3x3(tangent, bitangent, normal)));

                InputData lighting = (InputData)0;
                lighting.positionWS = input.world;
                lighting.normalWS = normal;
                lighting.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.world);
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    lighting.shadowCoord = ComputeScreenPos(TransformWorldToHClip(input.world));
                #else
                    lighting.shadowCoord = TransformWorldToShadowCoord(input.world);
                #endif
                lighting.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.clip);
                lighting.bakedGI = SampleSH(normal);
                lighting.vertexLighting = VertexLighting(input.world, normal);
                lighting.shadowMask = half4(1, 1, 1, 1);

                SurfaceData material = (SurfaceData)0;
                material.albedo = color;
                material.smoothness = lerp(0.17, 0.34, normalStrength);
                material.normalTS = normalTS;
                material.occlusion = 1;
                material.alpha = 1;
                half4 lit = UniversalFragmentPBR(lighting, material);
                lit.rgb = MixFog(lit.rgb, input.fog);
                return lit;
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
}
