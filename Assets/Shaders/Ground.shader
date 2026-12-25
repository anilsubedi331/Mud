// Lawn, paths and wet mud. Vertex colours say which: green for mud, blue for trodden path.
Shader "Clean White Shirt/Ground"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForwardOnly" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #include "Garden.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                half4 color : COLOR;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.color = input.color;
                return output;
            }

            float MudHeight(float2 xz)
            {
                return Noise2(xz * 2.3) * 0.055 + Noise2(xz * 6.5 + 3.0) * 0.028 + Noise2(xz * 19.0) * 0.007;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 xz = input.positionWS.xz;
                float ragged = (Noise2(xz * 5.0) - 0.5) * 0.35 + (Noise2(xz * 17.0) - 0.5) * 0.2;
                half path = smoothstep(0.35, 0.6, input.color.b + ragged * 0.8);
                half pit = smoothstep(0.32, 0.55, input.color.g + ragged * 0.6);
                half thrown = smoothstep(0.0, 0.08, ThrownMud(xz));

                PartySurface s;
                s.normal = normalize(input.normalWS);
                s.smoothness = 0.05;
                s.reflection = 0.0;
                s.openness = 1.0;
                s.glow = 0.0;
                s.fuzz = 0.0;

                float grit = Noise2(xz * 60.0);
                s.albedo = LawnColor(xz) * 0.72;
                half3 dust = lerp(half3(0.33, 0.235, 0.140), half3(0.46, 0.35, 0.225), Noise2(xz * 3.1)) * lerp(0.82, 1.1, grit);
                s.albedo = lerp(s.albedo, dust, path);

                half mud = max(pit, thrown);
                UNITY_BRANCH
                if (mud > 0.0)
                {
                    const float step = 0.025;
                    float height = MudHeight(xz);
                    float2 slope = float2(MudHeight(xz + float2(step, 0)), MudHeight(xz + float2(0, step))) - height;
                    // Water settles in the low spots and lies perfectly flat.
                    half water = pit * smoothstep(0.047, 0.036, height) * smoothstep(0.6, 0.95, input.color.g);
                    slope = slope / step * lerp(1.0, 0.0, water) * lerp(0.4, 0.7, pit);
                    float3 rough = normalize(s.normal + float3(-slope.x, 0, -slope.y));
                    s.normal = normalize(lerp(s.normal, lerp(rough, float3(0, 1, 0), water), mud));
                    half3 color = lerp(MudDry, MudWet, saturate(smoothstep(0.3, 0.8, input.color.g) * 0.8 + water));
                    color *= lerp(0.8, 1.25, smoothstep(0.02, 0.08, height));
                    s.albedo = lerp(s.albedo, color, mud);
                    s.smoothness = lerp(s.smoothness, lerp(0.28, 0.95, water), mud);
                    s.reflection = lerp(0.0, lerp(0.35, 0.9, water), mud);
                }
                return half4(LightSurface(s, input.positionWS, input.positionCS), 1.0);
            }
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
            #include "Party.hlsl"
            float4 Vert(float4 positionOS : POSITION) : SV_POSITION { return TransformObjectToHClip(positionOS.xyz); }
            half Frag(float4 positionCS : SV_POSITION) : SV_Target { return positionCS.z; }
            ENDHLSL
        }
    }
}
