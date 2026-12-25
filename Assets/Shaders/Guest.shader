// Everything a guest wears or is made of. Mud lives in a small 3D picture of the body, filled in by
// ClothingDirt, so it stays exactly where it landed while the body bends.
Shader "Clean White Shirt/Guest"
{
    Properties
    {
        [MainColor] _BaseColor("Colour", Color) = (1, 1, 1, 1)
        _Smoothness("Smoothness", Range(0, 1)) = 0.2
        _Reflection("Reflection", Range(0, 1)) = 0.5
        _Fuzz("Soft edge", Range(0, 1)) = 0
        _Weave("Cloth weave", Range(0, 1)) = 0
        _Strands("Hair strands", Range(0, 1)) = 0
        _Glow("Light through it", Color) = (0, 0, 0, 1)
        _MudColor("Mud colour", Color) = (0.33, 0.21, 0.12, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Party.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half4 _MudColor;
            half4 _Glow;
            half _Smoothness;
            half _Reflection;
            half _Fuzz;
            half _Weave;
            half _Strands;
        CBUFFER_END

        // Set on the player's own arms in first person, and 0 on everything else. They keep their
        // size when the camera zooms, and are drawn in front so they never poke through a wall.
        float _InHand;

        float4 PlaceOnScreen(float3 positionWS)
        {
            float4 position = TransformWorldToHClip(positionWS);
            if (_InHand > 0.0)
            {
                position.xy *= _InHand;
                #if UNITY_REVERSED_Z
                    position.z = lerp(position.w, position.z, 0.08);
                #else
                    position.z = lerp(-position.w, position.z, 0.08);
                #endif
            }
            return position;
        }
        ENDHLSL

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

            TEXTURE3D(_MudVolume);
            SAMPLER(sampler_MudVolume);
            float3 _MudFrom;
            float3 _MudSize;
            float _HasMud;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR;
                float3 rest : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 rest : TEXCOORD2;
                half4 color : COLOR;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = PlaceOnScreen(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.rest = input.rest;
                output.color = input.color;
                return output;
            }

            // Above 0 is mud, and larger is thicker, with a ragged edge and specks beyond it.
            float MudDepth(float3 p)
            {
                float stored = SAMPLE_TEXTURE3D_LOD(_MudVolume, sampler_MudVolume, (p - _MudFrom) / _MudSize, 0).r;
                float body = stored * 1.6 - 0.6;
                float ragged = (Noise(p * 24.0) - 0.5) * 0.75 + (Noise(p * 61.0) - 0.5) * 0.25;
                float specks = min((Noise(p * 48.0 + 7.0) - 0.8) * 2.0, body + 0.55);
                return stored < 0.01 ? -1.0 : max(body + ragged, specks);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                PartySurface s;
                s.normal = normalize(input.normalWS);
                s.albedo = _BaseColor.rgb * input.color.rgb;
                s.smoothness = _Smoothness;
                s.openness = input.color.a;
                s.glow = _Glow.rgb;
                s.fuzz = _Fuzz;
                s.reflection = _Reflection;

                float3 p = input.rest;
                float closeness = saturate(1.6 - fwidth(p.y) * 700.0);

                // Fine threads, only where they are big enough to see.
                if (_Weave > 0.0 && closeness > 0.0)
                {
                    float2 threads = sin(float2(p.x + p.z * 0.7, p.y) * 1500.0);
                    s.albedo *= 1.0 + (threads.x * threads.y) * 0.05 * _Weave * closeness;
                }
                if (_Strands > 0.0)
                {
                    float strands = Noise(float3(atan2(p.x, p.z) * 34.0, p.y * 7.0, 1.0)) + Noise(p * float3(90, 24, 90)) * 0.6;
                    s.albedo *= lerp(1.0, 0.72 + strands * 0.36, _Strands);
                }

                UNITY_BRANCH
                if (_HasMud > 0.5)
                {
                    float depth = MudDepth(p);
                    half mud = smoothstep(0.0, max(fwidth(depth), 0.03), depth);
                    UNITY_BRANCH
                    if (mud > 0.0)
                    {
                        // Tilt the surface along the slope of the mud so it looks thick.
                        const float step = 0.005;
                        float3 slope = float3(MudDepth(p + float3(step, 0, 0)), MudDepth(p + float3(0, step, 0)), MudDepth(p + float3(0, 0, step))) - depth;
                        slope = clamp(slope / step * 0.03, -1.2, 1.2);
                        slope -= s.normal * dot(slope, s.normal);
                        half rim = 1.0 - smoothstep(0.1, 0.8, depth) * 0.55;
                        s.normal = normalize(s.normal - slope * mud * rim);
                        s.albedo = lerp(s.albedo, _MudColor.rgb * lerp(1.3, 0.75, saturate(depth * 1.4)), mud);
                        s.smoothness = lerp(s.smoothness, 0.72, mud);
                        s.reflection = lerp(s.reflection, 0.35, mud);
                        s.fuzz *= 1.0 - mud;
                        s.glow *= 1.0 - mud;
                    }
                }
                if (_InHand > 0.0)
                {
                    // One spot just above the shoulder decides if the arms are in the sun, so the
                    // player's own unseen head never casts a shadow over them.
                    float3 aboveShoulder = _WorldSpaceCameraPos + GetMainLight().direction * 0.75;
                    return half4(LightSurface(s, input.positionWS, aboveShoulder), 1.0);
                }
                return half4(LightSurface(s, input.positionWS, input.positionCS), 1.0);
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
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            float4 Vert(float4 positionOS : POSITION, float3 normalOS : NORMAL) : SV_POSITION
            {
                return ShadowPosition(TransformObjectToWorld(positionOS.xyz), TransformObjectToWorldNormal(normalOS));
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
            float4 Vert(float4 positionOS : POSITION) : SV_POSITION { return PlaceOnScreen(TransformObjectToWorld(positionOS.xyz)); }
            half Frag(float4 positionCS : SV_POSITION) : SV_Target { return positionCS.z; }
            ENDHLSL
        }
    }
}
