Shader "Runecaster/Effects/DamageOrb"
{
    Properties
    {
        [HDR] _OrbColor ("Orb color", Color) = (1, 0.88, 0.54, 1)
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "RenderType" = "Transparent" "DisableBatching" = "True" }
        Pass
        {
            Name "Energy"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite Off
            Blend One OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local _ _DAMAGE_ORB_TRAIL
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _OrbColor;
            CBUFFER_END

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
                half opacity : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                #if defined(_DAMAGE_ORB_TRAIL)
                    output.positionCS = TransformObjectToHClip(input.positionOS);
                    output.opacity = input.color.a;
                #else
                    // Expand from the model pivot in view space, so the halo faces any battle camera.
                    float3 centerVS = TransformWorldToView(TransformObjectToWorld(float3(0, 0, 0)));
                    float4x4 model = GetObjectToWorldMatrix();
                    float2 size = float2(length(model._m00_m10_m20), length(model._m01_m11_m21));
                    centerVS.xy += input.positionOS.xy * size;
                    output.positionCS = mul(UNITY_MATRIX_P, float4(centerVS, 1));
                    output.opacity = 1;
                #endif
                output.uv = input.uv;
                return output;
            }

            float2 Rotate(float2 p, float angle)
            {
                float s, c;
                sincos(angle, s, c);
                return float2(c * p.x - s * p.y, s * p.x + c * p.y);
            }

            float ThinLine(float distance, float width)
            {
                float aa = max(fwidth(distance), 0.002);
                return 1.0 - smoothstep(width, width + aa, abs(distance));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half3 rune = _OrbColor.rgb;
                static const half3 ivory = half3(1.0, 0.97, 0.88);
                #if defined(_DAMAGE_ORB_TRAIL)
                    float side = abs(input.uv.y * 2.0 - 1.0);
                    float falloff = 1.0 - smoothstep(0.0, 1.0, side);
                    float spine = exp(-17.0 * side * side);
                    half3 tail = rune * (0.40 * falloff + 0.64 * spine) + ivory * (0.18 * spine);
                    return half4(tail * input.opacity, falloff * input.opacity * 0.20);
                #else
                    float2 p = input.uv * 2.0 - 1.0;
                    float t = _Time.y;
                    float radius = length(p);
                    float angle = atan2(p.y, p.x);
                    float body = 1.0 - smoothstep(0.29, 0.36, radius);
                    float halo = exp(-6.0 * radius * radius) * (1.0 - smoothstep(0.64, 0.98, radius));
                    float2 hot = p - float2(-0.046, 0.052);
                    float pulse = 0.95 + 0.05 * sin(t * 5.0);
                    float heat = exp(-25.0 * dot(hot, hot));
                    float core = exp(-165.0 * dot(hot, hot));
                    float shell = ThinLine(radius - 0.335, 0.014) * (0.62 + 0.38 * sin(2.0 * angle - t));
                    float plasma = pow(0.5 + 0.5 * sin(28.0 * radius - 3.0 * angle + t * 7.0), 4.0) * body;
                    float chroma = saturate(heat * 1.6);

                    float2 orbit = Rotate(p, 0.48 + 0.18 * sin(t * 0.9));
                    float orbitLine = ThinLine(length(orbit * float2(1.0, 2.05)) - 0.59, 0.011);
                    orbitLine *= smoothstep(-0.4, 0.7, sin(3.0 * angle - t * 1.3)) * (1.0 - body);

                    float inscribed = ThinLine(radius - 0.49, 0.009);
                    inscribed *= smoothstep(0.53, 0.93, cos(7.0 * angle + t * 0.85)) * 0.55;
                    float2 notch = Rotate(p, -t * 0.31);
                    float axis = atan2(notch.y, notch.x);
                    float marks = ThinLine(radius - (0.525 + 0.045 * cos(axis * 5.0)), 0.013);
                    marks *= smoothstep(0.87, 0.99, cos(5.0 * axis)) * 0.54;

                    half3 light = rune * (0.21 * halo + 0.34 * body + 1.12 * heat + 0.34 * plasma + 0.60 * shell);
                    light += lerp(rune, ivory, 0.32) * (orbitLine * 0.39 + inscribed * 0.38 + marks * 0.58);
                    light += lerp(rune, ivory, chroma) * core * 1.32;
                    half opacity = body * 0.66 + halo * 0.16;
                    return half4(light * pulse, opacity);
                #endif
            }
            ENDHLSL
        }
    }
}
