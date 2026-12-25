// Blades of grass that sway, lean away from feet, and get flattened and stained by mud.
Shader "Clean White Shirt/Grass"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+10" }
        Cull Off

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
            #include "Garden.hlsl"

            #define MAX_FEET 16
            float4 _Feet[MAX_FEET]; // Position and how strongly they press.
            float _FeetCount;

            struct Attributes
            {
                float4 positionOS : POSITION; // y runs from 0 at the root to 1 at the tip.
                float3 root : TEXCOORD0;      // Where the blade meets the ground, and a random number.
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 rootWS : TEXCOORD1;
                half4 color : COLOR;
            };

            Varyings Vert(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Varyings output;
                float height = input.positionOS.y;
                float3 root = TransformObjectToWorld(float3(input.root.x, 0, input.root.y));
                float3 position = TransformObjectToWorld(input.positionOS.xyz);
                float bend = height * height;

                float gust = Noise2(root.xz * 0.35 + _Time.y * float2(0.9, 0.4));
                float flutter = sin(_Time.y * 3.1 + root.x * 2.3 + root.z * 1.7 + input.root.z * 6.0);
                position.xz += float2(0.85, 0.4) * (gust * 0.075 + flutter * 0.012) * bend;

                float flat = 0.0;
                for (int i = 0; i < (int)_FeetCount; i++)
                {
                    float3 away = root - _Feet[i].xyz;
                    float press = saturate(1.0 - length(away.xz) / 0.42) * saturate(1.0 - abs(away.y) * 2.0) * _Feet[i].w;
                    position.xz += normalize(away.xz + 1e-4) * press * 0.13 * height;
                    flat = max(flat, press * 0.75);
                }

                float mud = saturate(ThrownMud(root.xz) * 4.0 + 0.3);
                position.y = lerp(position.y, root.y + 0.012 * height, max(flat, mud * 0.8));

                half3 lawn = LawnColor(root.xz);
                half3 tip = lawn * 1.3 + half3(0.035, 0.040, 0.005);
                output.color.rgb = lerp(lawn * 0.5, tip * lerp(0.8, 1.2, input.root.z), height);
                output.color.rgb = lerp(output.color.rgb, MudDry * lerp(0.8, 1.2, input.root.z), saturate(mud * 1.2));
                output.color.a = height * (1.0 - mud);
                output.positionWS = position;
                output.rootWS = root;
                output.positionCS = TransformWorldToHClip(position);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                // Lit like the ground beneath, with sun glowing through the tips.
                Light sun = GetMainLight(TransformWorldToShadowCoord(input.rootWS + float3(0, 0.04, 0)));
                half3 view = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half through = pow(saturate(dot(-view, sun.direction)), 3.0) * input.color.a;
                half3 light = sun.color * sun.shadowAttenuation * (saturate(sun.direction.y) + through * 0.9 + input.color.a * 0.12);
                half3 color = input.color.rgb * (light + AmbientLight(half3(0, 1, 0)) * lerp(0.65, 1.0, input.color.a));
                return half4(AddHaze(color, input.positionWS), 1.0);
            }
            ENDHLSL
        }
    }
}
