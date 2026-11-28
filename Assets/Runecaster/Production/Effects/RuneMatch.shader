Shader "Runecaster/Effects/RuneMatch"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "RenderType" = "Transparent" }
        Pass
        {
            Name "RuneEnergy"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite Off
            Blend One OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local _ _RUNE_MATCH_LINK _RUNE_SHATTER_PULSE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float3 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.uv = input.uv;
                output.color = input.color;
                return output;
            }

            float Stroke(float distance, float width)
            {
                float aa = max(fwidth(distance), 0.001);
                return 1.0 - smoothstep(width, width + aa, abs(distance));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half3 tint = input.color.rgb;
                half3 hot = lerp(tint, half3(1.0, 0.97, 0.90), 0.54);
                half opacity = input.color.a;
                float2 uv = input.uv;

                #if defined(_RUNE_MATCH_LINK)
                    float side = uv.y * 2.0 - 1.0;
                    float age = _Time.y;
                    float glow = exp(-3.6 * side * side) * (1.0 - smoothstep(0.69, 1.0, abs(side)));
                    float core = exp(-53.0 * side * side);
                    float wave = 0.24 * sin(31.0 * uv.x - age * 11.0);
                    float filament = Stroke(side - wave, 0.020) * 0.58 + Stroke(side + wave * 0.81, 0.021) * 0.32;

                    // A row of etched lozenges travels along the current.
                    float cell = abs(frac(uv.x * 22.0 - age * 0.85) - 0.5) * 2.0;
                    float stamp = Stroke(1.8 * cell + 1.7 * abs(side) - 0.78, 0.058);
                    stamp *= 1.0 - smoothstep(0.49, 0.7, abs(side));
                    float surge = 0.68 + 0.32 * pow(saturate(0.5 + 0.5 * sin(29.0 * uv.x - age * 6.0)), 3.0);
                    half3 energy = tint * (0.22 * glow + 0.44 * filament + 0.41 * stamp + 0.65 * core);
                    energy += hot * (0.67 * core + 0.38 * stamp) * surge;
                    return half4(energy * opacity, (0.19 * glow + 0.45 * core) * opacity);
                #else
                    float2 p = uv * 2.0 - 1.0;
                    #if defined(_RUNE_SHATTER_PULSE)
                        float radius = length(p);
                        float angle = atan2(p.y, p.x);
                        float ring = Stroke(radius - 0.72, 0.045);
                        float inner = Stroke(radius - 0.57, 0.019) * smoothstep(-0.45, 0.65, cos(angle * 8.0));
                        float hatch = Stroke(radius - 0.83, 0.020) * smoothstep(0.35, 0.88, cos(angle * 12.0));
                        float glow = exp(-19.0 * (radius - 0.70) * (radius - 0.70));
                        glow *= 1.0 - smoothstep(0.79, 1.0, radius);
                        float flash = exp(-11.0 * dot(p, p));
                        half3 energy = tint * (0.17 * glow + 0.42 * inner + 0.40 * hatch + 0.45 * flash);
                        energy += hot * (0.78 * ring + 0.34 * flash);
                        return half4(energy * opacity, (0.18 * ring + 0.13 * glow + 0.18 * flash) * opacity);
                    #else
                        float2 ray = p * float2(0.81, 1.30);
                        float falloff = 1.0 - smoothstep(0.1, 0.97, length(ray));
                        float pin = exp(-7.0 * (abs(ray.x) + abs(ray.y)));
                        half3 energy = tint * falloff * 0.65 + hot * pin * 1.65;
                        return half4(energy * opacity, falloff * opacity * 0.43);
                    #endif
                #endif
            }
            ENDHLSL
        }
    }
}
