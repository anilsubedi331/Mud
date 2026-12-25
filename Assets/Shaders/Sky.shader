// A warm afternoon sky with slow, puffy clouds.
Shader "Clean White Shirt/Sky"
{
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Party.hlsl"

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 direction : TEXCOORD0;
            };

            Varyings Vert(float4 positionOS : POSITION)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(positionOS.xyz);
                output.direction = positionOS.xyz;
                return output;
            }

            float Clouds(float2 at)
            {
                float body = Fbm2(at), puffs = 1.0 - abs(Fbm2(at * 2.3 + 11.0) * 2.0 - 1.0);
                return body + puffs * 0.22;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 direction = normalize(input.direction);
                Light sun = GetMainLight();
                half3 color = SkyColor(direction, sun.color, sun.direction);

                float2 at = direction.xz / (max(direction.y, 0.0) + 0.28) * 1.7 + _Time.y * 0.004;
                float thick = smoothstep(0.69, 0.84, Clouds(at));
                float towardsSun = smoothstep(0.55, 0.95, Clouds(at + sun.direction.xz * 0.14));
                half3 cloud = lerp(half3(1.25, 1.18, 1.08), half3(0.74, 0.78, 0.90), towardsSun * 0.8);
                color = lerp(color, cloud, thick * smoothstep(0.02, 0.22, direction.y) * 0.9);

                float disc = dot(direction, sun.direction);
                color += sun.color * smoothstep(0.9992, 0.9996, disc) * 4.0;
                return half4(color, 1.0);
            }
            ENDHLSL
        }
    }
}
