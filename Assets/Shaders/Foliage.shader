// Leaves painted on many small cards, for trees, hedges and flowers.
Shader "Clean White Shirt/Foliage"
{
    Properties
    {
        [MainColor] _BaseColor("Colour", Color) = (1, 1, 1, 1)
        _SunColor("Sunlit colour", Color) = (1, 1, 1, 1)
        [NoScaleOffset] _MainTex("Leaves", 2D) = "white" {}
        _Sway("Sway", Range(0, 1)) = 0.5
    }

    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest" }
        Cull Off

        HLSLINCLUDE
        #include "Party.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half4 _SunColor;
            half _Sway;
        CBUFFER_END
        TEXTURE2D(_MainTex);
        SAMPLER(sampler_MainTex);

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float2 uv : TEXCOORD0;
            half4 color : COLOR;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        float3 Sway(float3 positionWS, float2 uv)
        {
            float gust = Noise2(positionWS.xz * 0.3 + _Time.y * float2(0.9, 0.4)) - 0.5;
            float flutter = sin(_Time.y * 2.7 + dot(positionWS, float3(2.1, 1.7, 2.6)));
            return positionWS + (float3(0.85, 0.1, 0.4) * gust * 0.14 + float3(0.3, 0.5, 0.3) * flutter * 0.012) * _Sway;
        }

        half LeafAlpha(float2 uv)
        {
            half alpha = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv).a;
            // Keeps far-off trees as full as near ones.
            return (alpha - 0.42) / max(fwidth(alpha), 0.001) + 0.5;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForwardOnly" }
            AlphaToMask On

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                half4 color : COLOR;
            };

            Varyings Vert(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Varyings output;
                output.positionWS = Sway(TransformObjectToWorld(input.positionOS.xyz), input.uv);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = input.uv;
                output.color = input.color;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half alpha = saturate(LeafAlpha(input.uv));
                clip(alpha - 0.05);
                half leaf = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv).r;

                // Normals point out from the middle of the bush, so it is lit as one soft shape.
                half3 normal = normalize(input.normalWS);
                Light sun = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                half3 view = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half facing = saturate(dot(normal, sun.direction) * 0.6 + 0.4);
                half through = pow(saturate(dot(-view, sun.direction)), 4.0) * 0.8;
                half shade = lerp(0.35, 1.0, sun.shadowAttenuation);
                half3 light = sun.color * shade * (facing * facing * 1.15 + through);

                half3 albedo = lerp(_BaseColor.rgb, _SunColor.rgb, facing * input.color.a * 0.75) * input.color.rgb * lerp(0.55, 1.2, leaf);
                half3 color = albedo * (light * lerp(0.35, 1.0, input.color.a) + AmbientLight(normal) * lerp(0.3, 1.0, input.color.a));
                return half4(AddHaze(color, input.positionWS), alpha);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings Vert(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Varyings output;
                output.positionCS = ShadowPosition(Sway(TransformObjectToWorld(input.positionOS.xyz), input.uv), float3(0, 1, 0));
                output.uv = input.uv;
                return output;
            }
            half4 Frag(Varyings input) : SV_Target { clip(LeafAlpha(input.uv) - 0.5); return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings Vert(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Varyings output;
                output.positionCS = TransformWorldToHClip(Sway(TransformObjectToWorld(input.positionOS.xyz), input.uv));
                output.uv = input.uv;
                return output;
            }
            half Frag(Varyings input) : SV_Target { clip(LeafAlpha(input.uv) - 0.5); return input.positionCS.z; }
            ENDHLSL
        }
    }
}
