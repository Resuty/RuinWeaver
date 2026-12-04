Shader "Runecaster/Hero Toon"
{
    Properties
    {
        [MainTexture] _BaseMap("Base Color", 2D) = "white" {}
        [MainColor] _BaseColor("Base Tint", Color) = (1,1,1,1)
        _ShadowColor("Shadow Tint", Color) = (0.55,0.61,0.76,1)
        _MidColor("Midtone Tint", Color) = (0.86,0.91,1.02,1)
        _ShadowThreshold("Shadow Threshold", Range(0,1)) = .39
        _LightThreshold("Light Threshold", Range(0,1)) = .65
        _BandSoftness("Band Softness", Range(.001,.2)) = .036
        [Enum(Two,0,Three,1)] _UseMidtone("Three Bands", Float) = 1
        _SceneShadow("Cast Shadow Influence", Range(0,1)) = .25
        _EnvironmentTint("Environment Tint", Range(0,1)) = .32
        _FillStrength("Camera-side Fill", Range(0,.65)) = .42
        _LightGain("Lit Band Gain", Range(1,1.8)) = 1.21
        [HDR] _RimColor("Rim Tint", Color) = (.36,.53,.78,1)
        _RimStrength("Rim Strength", Range(0,.5)) = .09
        _RimThreshold("Rim Threshold", Range(0,1)) = .72
        _OutlineColor("Ink Tint", Color) = (.095,.071,.113,1)
        _OutlinePixels("Ink Width (Render Pixels)", Range(0,3)) = .82
        _SurfaceSeparation("Surface Separation", Range(0,1))  = .66
        [HDR] _EmissionColor("Emission / Runtime Flash", Color) = (0,0,0,0)
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor, _ShadowColor, _MidColor, _RimColor, _OutlineColor, _EmissionColor;
            float _ShadowThreshold, _LightThreshold, _BandSoftness, _UseMidtone;
            float _SceneShadow, _EnvironmentTint, _RimStrength, _RimThreshold, _OutlinePixels;
            float _FillStrength, _LightGain, _SurfaceSeparation;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "HeroForward"
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ToonVertex
            #pragma fragment ToonFragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            struct MeshInput { float3 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct ToonVaryings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                half fog : TEXCOORD3;
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    float4 screenPos : TEXCOORD4;
                #endif
            };

            ToonVaryings ToonVertex(MeshInput input)
            {
                ToonVaryings output;
                VertexPositionInputs position = GetVertexPositionInputs(input.positionOS);
                output.positionCS = position.positionCS;
                output.positionWS = position.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = TRANSFORM_TEX(input.uv,_BaseMap);
                output.fog = ComputeFogFactor(position.positionCS.z);
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    output.screenPos = position.positionNDC;
                #endif
                return output;
            }

            half4 ToonFragment(ToonVaryings input) : SV_Target
            {
                half3 normal = normalize(input.normalWS);
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    Light light = GetMainLight(input.screenPos);
                #else
                    Light light = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                #endif
                half3 view = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half3 fill = normalize(view + half3(-.28h,.42h,0));
                half direct = dot(normal,light.direction)*.5h+.5h;
                // Stylized sky bounce keeps the over-shoulder view readable under a backlight.
                half facingFill = dot(normal,fill)*.5h+.5h;
                half lit = lerp(direct*lerp(1,light.shadowAttenuation,_SceneShadow),facingFill,_FillStrength);
                half transition = max(_BandSoftness,fwidth(lit)*.7h);
                half low = smoothstep(_ShadowThreshold-transition,_ShadowThreshold+transition,lit);
                half high = smoothstep(_LightThreshold-transition,_LightThreshold+transition,lit);
                half3 ramp = lerp(_ShadowColor.rgb,lerp(_LightGain,_MidColor.rgb,_UseMidtone),low);
                ramp = lerp(ramp,_LightGain,high*_UseMidtone);
                half3 sky = max(0,SampleSH(normal));
                half3 daylight = saturate(light.color*.68h+sky*.52h+.2h);
                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,input.uv).rgb*_BaseColor.rgb;
                half facing = saturate(dot(normal,view));
                half rim = smoothstep(_RimThreshold,1,1-facing)*(.4h+.6h*low);
                half3 color = albedo*ramp*lerp(1,daylight,_EnvironmentTint);
                // The shared atlas already distinguishes blue cloth and warm skin in its chroma.
                half value = dot(albedo,half3(.2126h,.7152h,.0722h));
                half blue = smoothstep(-.006h,.024h,albedo.b-albedo.r)
                    * smoothstep(.008h,.023h,value) * (1-smoothstep(.08h,.14h,value));
                half skin = smoothstep(.08h,.28h,value)*smoothstep(.025h,.12h,albedo.r-albedo.b);
                half clothBand = smoothstep(.43h,.50h,facingFill) * (.48h+.52h*low);
                half3 cloth = color*half3(.96h,1.23h,1.65h) + half3(.007h,.017h,.045h)*clothBand;
                half3 skinColor = color*half3(1.06h,.99h,.90h) + half3(.024h,.011h,.006h)*low;
                color = lerp(color,cloth,blue*_SurfaceSeparation);
                color = lerp(color,skinColor,skin*_SurfaceSeparation);
                half rimFactor = lerp(.28h,1,saturate(albedo*1.8h).g) * lerp(1,.56h,skin);
                color += _RimColor.rgb*rim*_RimStrength*rimFactor;
                return half4(MixFog(color+_EmissionColor.rgb,input.fog),1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "HeroInk"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Front
            ZWrite Off
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex InkVertex
            #pragma fragment InkFragment
            #pragma multi_compile_fog

            struct InkInput { float3 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct InkVaryings { float4 positionCS : SV_POSITION; half fog : TEXCOORD0; };

            InkVaryings InkVertex(InkInput input)
            {
                float3 world = TransformObjectToWorld(input.positionOS);
                float3 normal = TransformObjectToWorldNormal(input.normalOS);
                float4 clipPos = TransformWorldToHClip(world);
                float4 projection = mul(UNITY_MATRIX_VP,float4(normal,0));
                float2 pixelNormal = (projection.xy - (clipPos.xy/max(clipPos.w,1e-5))*projection.w)*_ScaledScreenParams.xy;
                float invLength = rsqrt(max(dot(pixelNormal,pixelNormal),1e-6));
                clipPos.xy += pixelNormal*invLength*(2*_OutlinePixels/_ScaledScreenParams.xy)*clipPos.w;
                InkVaryings output;
                output.positionCS = clipPos;
                output.fog = ComputeFogFactor(clipPos.z);
                return output;
            }

            half4 InkFragment(InkVaryings input) : SV_Target
            {
                clip(_OutlinePixels-.01);
                return half4(MixFog(_OutlineColor.rgb,input.fog),1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back
            HLSLPROGRAM
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Back
            HLSLPROGRAM
            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormalsOnly" }
            ZWrite On
            Cull Back
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex DepthNormalsVertex
            #pragma fragment DepthNormalsFragment
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthNormalsPass.hlsl"
            ENDHLSL
        }
    }
}