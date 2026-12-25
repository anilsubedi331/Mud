// Painted wood, stone, straw, cloth, cake and thrown mud. Texture coordinates run along the grain.
Shader "Clean White Shirt/Prop"
{
    Properties
    {
        [MainColor] _BaseColor("Colour", Color) = (1, 1, 1, 1)
        _Smoothness("Smoothness", Range(0, 1)) = 0.2
        _Reflection("Reflection", Range(0, 1)) = 0.3
        _Fuzz("Soft edge", Range(0, 1)) = 0
        _Wood("Wood grain", Range(0, 1)) = 0
        _Stone("Stone", Range(0, 1)) = 0
        _Straw("Straw", Range(0, 1)) = 0
        _Glow("Light through it", Color) = (0, 0, 0, 1)
        [HDR] _Shine("Own light", Color) = (0, 0, 0, 1)
        [Enum(Off, 0, Back, 2)] _Cull("Hide faces", Float) = 2
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Cull [_Cull]

        HLSLINCLUDE
        #include "Party.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half4 _Glow;
            half4 _Shine;
            half _Smoothness;
            half _Reflection;
            half _Fuzz;
            half _Wood;
            half _Stone;
            half _Straw;
            half _Cull;
        CBUFFER_END

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float3 grain : TEXCOORD0;
            half4 color : COLOR;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForwardOnly" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 grain : TEXCOORD2;
                half4 color : COLOR;
            };

            Varyings Vert(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.grain = input.grain;
                output.color = input.color;
                return output;
            }

            half4 Frag(Varyings input, bool front : SV_IsFrontFace) : SV_Target
            {
                PartySurface s;
                s.normal = normalize(input.normalWS) * (front ? 1.0 : -1.0);
                s.albedo = _BaseColor.rgb * input.color.rgb;
                s.smoothness = _Smoothness;
                s.reflection = _Reflection;
                s.openness = input.color.a;
                s.glow = _Glow.rgb;
                s.fuzz = _Fuzz;

                float3 g = input.grain;
                float relief = 0.0;
                UNITY_BRANCH
                if (_Wood > 0.0)
                {
                    float warp = Noise(g * float3(1.4, 6.0, 6.0)) * 2.2;
                    float rings = Noise(float3(g.x * 1.1, g.yz * 26.0 + warp));
                    float fibres = Noise(g * float3(9.0, 150.0, 150.0));
                    relief = rings * 0.7 + fibres * 0.3;
                    s.albedo *= lerp(1.0, 0.66 + relief * 0.6, _Wood);
                }
                if (_Stone > 0.0)
                {
                    float blotches = Noise(g * 3.0), pits = Noise(g * 17.0), grit = Noise(g * 58.0);
                    relief = blotches * 0.5 + pits * 0.35 + grit * 0.15;
                    s.albedo *= lerp(1.0, 0.62 + relief * 0.75, _Stone);
                    // Moss settles on top.
                    half moss = smoothstep(0.55, 0.8, blotches + s.normal.y * 0.18) * _Stone;
                    s.albedo = lerp(s.albedo, half3(0.20, 0.26, 0.07), moss * 0.55);
                }
                if (_Straw > 0.0)
                {
                    float stalks = Noise(float3(g.x * 5.0, g.y * 85.0, g.z * 85.0)), clumps = Noise(g * float3(3.0, 14.0, 14.0));
                    relief = stalks * 0.65 + clumps * 0.35;
                    s.albedo *= lerp(1.0, 0.45 + relief * 1.05, _Straw);
                }
                if (relief > 0.0)
                {
                    // Turn the painted relief into bumps that catch the light.
                    float3 across = ddx(input.positionWS), down = ddy(input.positionWS);
                    float3 r1 = cross(down, s.normal), r2 = cross(s.normal, across);
                    float area = dot(across, r1);
                    float depth = 0.0045 * max(_Wood * 0.5, max(_Stone, _Straw)) * saturate(1.5 - abs(area) * 9000.0);
                    float3 slope = sign(area) * (ddx(relief) * r1 + ddy(relief) * r2) * depth;
                    s.normal = normalize(abs(area) * s.normal - clamp(slope, -abs(area), abs(area)));
                }
                return half4(LightSurface(s, input.positionWS, input.positionCS) + _Shine.rgb, 1.0);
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
            float4 Vert(Attributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                return ShadowPosition(TransformObjectToWorld(input.positionOS.xyz), TransformObjectToWorldNormal(input.normalOS));
            }
            half4 Frag() : SV_Target { return 0; }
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
            float4 Vert(Attributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                return TransformObjectToHClip(input.positionOS.xyz);
            }
            half Frag(float4 positionCS : SV_POSITION) : SV_Target { return positionCS.z; }
            ENDHLSL
        }
    }
}
