Shader "ReadyOrNot/VFX/Particle Scene Blur"
{
    Properties
    {
        [MainTexture] _MainTex("Mask (Alpha)", 2D) = "white" {}
        [MainColor] [HDR] _Tint("Tint and Opacity", Color) = (0.22, 0.85, 1.0, 1.0)
        _TintStrength("Tint Strength", Range(0, 1)) = 0.2
        _BlurRadius("Blur Radius (Render Pixels)", Range(0, 32)) = 12
        _Distortion("Ripple Distortion (Render Pixels)", Range(0, 20)) = 3
        _EdgeFeather("Edge Feather (0 Uses Mask Only)", Range(0, 1)) = 0.4
        _RimGlow("Rim Glow", Range(0, 2)) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }

        Pass
        {
            Name "Particle Scene Blur"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Off
            ZWrite Off
            ZTest LEqual

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _Tint;
                half _TintStrength;
                float _BlurRadius;
                float _Distortion;
                float _EdgeFeather;
                half _RimGlow;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.uv = input.uv;
                output.color = input.color;
                return output;
            }

            half3 SampleBlur(float2 uv, float2 stepUV)
            {
                float2 x = float2(stepUV.x, 0.0);
                float2 y = float2(0.0, stepUV.y);
                half3 color = 4.0h * SampleSceneColor(uv);
                color += 2.0h * (SampleSceneColor(uv + x) + SampleSceneColor(uv - x)
                    + SampleSceneColor(uv + y) + SampleSceneColor(uv - y));
                color += SampleSceneColor(uv + x + y) + SampleSceneColor(uv - x - y)
                    + SampleSceneColor(uv + x - y) + SampleSceneColor(uv - x + y);
                return color / 16.0h;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 centered = input.uv * 2.0 - 1.0;
                float radius = length(centered);
                half edge = _EdgeFeather > 0.0 ? 1.0h - smoothstep(1.0 - _EdgeFeather, 1.0, radius) : 1.0h;
                half mask = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, TRANSFORM_TEX(input.uv, _MainTex)).a;
                half alpha = saturate(edge * mask * input.color.a * _Tint.a);
                clip(alpha - 0.001h);

                float2 pixel = rcp(_ScaledScreenParams.xy);
                float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS);
                float ripple = sin(radius * 16.0 - _Time.y * 18.0);
                screenUV += centered * ripple * _Distortion * pixel * edge;
                half3 blurred = SampleBlur(screenUV, pixel * _BlurRadius);

                half3 tint = _Tint.rgb * input.color.rgb;
                half rim = smoothstep(0.48, 0.8, radius) * edge;
                half3 color = lerp(blurred, tint, _TintStrength) + tint * rim * _RimGlow;
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
}
