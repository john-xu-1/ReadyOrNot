Shader "ReadyOrNot/Scribble Suit Toon"
{
    Properties
    {
        [MainColor] _BaseColor("Color", Color) = (1, 1, 1, 1)
        _ShadowTint("Shadow Tint", Color) = (0.55, 0.55, 0.55, 1)
        _LightThreshold("Light Threshold", Range(-0.5, 0.9)) = 0.28
        _BlendWidth("Shadow Edge Softness", Range(0.005, 0.2)) = 0.035
        _InkColor("Ink Color", Color) = (0.045, 0.045, 0.045, 1)
        _InkWidth("Ink Width (meters)", Range(0, 0.02)) = 0.004
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half4 _ShadowTint;
            half4 _InkColor;
            half _LightThreshold;
            half _BlendWidth;
            half _InkWidth;
        CBUFFER_END

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float2 uv : TEXCOORD0;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            half3 normalWS : TEXCOORD1;
            float2 uv : TEXCOORD2;
            half fog : TEXCOORD3;
            float4 screenPos : TEXCOORD4;
            UNITY_VERTEX_OUTPUT_STEREO
        };

        Varyings ToonVertex(Attributes input)
        {
            Varyings output = (Varyings)0;
            UNITY_SETUP_INSTANCE_ID(input);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
            output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
            output.positionCS = TransformWorldToHClip(output.positionWS);
            output.normalWS = TransformObjectToWorldNormal(input.normalOS);
            output.uv = input.uv;
            output.fog = ComputeFogFactor(output.positionCS.z);
            output.screenPos = ComputeScreenPos(output.positionCS);
            return output;
        }

        Varyings InkVertex(Attributes input)
        {
            Varyings output = ToonVertex(input);
            float3 edge = output.positionWS + (float3)output.normalWS * _InkWidth;
            output.positionCS = TransformWorldToHClip(edge);
            return output;
        }

        half4 InkFragment(Varyings input) : SV_Target
        {
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
            return half4(MixFog(_InkColor.rgb, input.fog), 1);
        }

        half4 ToonFragment(Varyings input) : SV_Target
        {
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
            #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                float4 shadowCoord = input.screenPos;
            #else
                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
            #endif

            Light key = GetMainLight(shadowCoord);
            half3 normal = NormalizeNormalPerPixel(input.normalWS);
            half facing = dot(normal, key.direction);
            half band = smoothstep(_LightThreshold - _BlendWidth, _LightThreshold + _BlendWidth, facing);
            half receivedShadow = smoothstep(0.38h, 0.60h, key.shadowAttenuation);
            half lightPresent = saturate(max(max(key.color.r, key.color.g), key.color.b));
            half illumination = lerp(0.7h, band * receivedShadow, lightPresent);
            half3 color = _BaseColor.rgb * lerp(_ShadowTint.rgb, half3(1, 1, 1), illumination);
            return half4(MixFog(color, input.fog), 1);
        }

        half4 DepthFragment(Varyings input) : SV_Target
        {
            return 0;
        }

        half4 NormalsFragment(Varyings input) : SV_Target
        {
            float3 normalWS = normalize(input.normalWS);
            #if defined(_GBUFFER_NORMALS_OCT)
                float2 oct = PackNormalOctQuadEncode(normalWS);
                return half4(PackFloat2To888(saturate(oct * 0.5 + 0.5)), 0);
            #else
                return half4(normalWS, 0);
            #endif
        }

        float3 _LightDirection;
        float3 _LightPosition;
        Varyings ShadowVertex(Attributes input)
        {
            Varyings output = ToonVertex(input);
            #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                float3 direction = normalize(_LightPosition - output.positionWS);
            #else
                float3 direction = _LightDirection;
            #endif
            float3 positionWS = ApplyShadowBias(output.positionWS, output.normalWS, direction);
            output.positionCS = ApplyShadowClamping(TransformWorldToHClip(positionWS));
            return output;
        }
        ENDHLSL

        Pass
        {
            Name "InkOutline"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Front
            ZWrite On

            HLSLPROGRAM
            #pragma vertex InkVertex
            #pragma fragment InkFragment
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            ENDHLSL
        }

        Pass
        {
            Name "ToonForward"
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma vertex ToonVertex
            #pragma fragment ToonFragment
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            Cull Back
            ZWrite On
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex ShadowVertex
            #pragma fragment DepthFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            Cull Back
            ZWrite On
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex ToonVertex
            #pragma fragment DepthFragment
            #pragma multi_compile_instancing
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormalsOnly" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma vertex ToonVertex
            #pragma fragment NormalsFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            ENDHLSL
        }
    }
}
