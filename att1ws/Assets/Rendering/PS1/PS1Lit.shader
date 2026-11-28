// PS1-style lit shader for URP (Forward renderer).
// - Gouraud (per-vertex) lighting: main light + per-object additional lights + ambient probe
// - Vertex snapping to a low-resolution pixel grid (_PS1_SnapResolution, set by PS1Settings)
// - Affine (non perspective-correct) texture mapping, blendable with correct mapping
// - Per-vertex fog, vertex colors used as baked light / ambient occlusion
Shader "PS1/Lit"
{
    Properties
    {
        [MainTexture] _BaseMap ("Texture", 2D) = "white" {}
        [MainColor] _BaseColor ("Color", Color) = (1, 1, 1, 1)
        [HDR] _EmissionColor ("Self Illumination (multiplies texture)", Color) = (0, 0, 0, 0)
        _AffineStrength ("Affine Texture Warp", Range(0, 1)) = 0.7
        _SnapStrength ("Vertex Snapping", Range(0, 1)) = 1
        _VertexColorStrength ("Vertex Color (baked light)", Range(0, 1)) = 1
        _LightClamp ("Max Light (PS1 2x modulate)", Range(1, 4)) = 2
        [Toggle(_ALPHATEST_ON)] _AlphaClip ("Alpha Clip", Float) = 0
        _Cutoff ("Alpha Cutoff", Range(0, 1)) = 0.5
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
        _OffsetFactor ("Depth Offset Factor (decals: -1)", Float) = 0
        _OffsetUnits ("Depth Offset Units (decals: -2)", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" "IgnoreProjector" = "True" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half4 _EmissionColor;
            half _AffineStrength;
            half _SnapStrength;
            half _VertexColorStrength;
            half _LightClamp;
            half _Cutoff;
        CBUFFER_END

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);

        // xy = snapping grid resolution in pixels (set globally by PS1Settings)
        float4 _PS1_SnapResolution;

        float4 PS1SnapClipPosition(float4 positionCS)
        {
            if (positionCS.w <= 0.0001) return positionCS;
            float2 res = _PS1_SnapResolution.xy;
            if (res.x < 1.0) res = float2(320.0, 180.0);
            float2 halfRes = res * 0.5;
            float2 ndc = positionCS.xy / positionCS.w;
            float2 snapped = round(ndc * halfRes) / halfRes;
            positionCS.xy = lerp(positionCS.xy, snapped * positionCS.w, _SnapStrength);
            return positionCS;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]
            ZWrite On
            Offset [_OffsetFactor], [_OffsetUnits]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                noperspective float2 uvAffine : TEXCOORD1;
                half3 light : TEXCOORD2;
                half fogFactor : TEXCOORD3;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                half3 normalWS = normalize(TransformObjectToWorldNormal(input.normalOS));
                float4 positionCS = TransformWorldToHClip(positionWS);

                // --- Gouraud lighting
                half3 light = SampleSH(normalWS);
                Light mainLight = GetMainLight();
                light += mainLight.color * saturate(dot(normalWS, mainLight.direction));

                uint lightCount = GetAdditionalLightsCount();
                for (uint li = 0u; li < lightCount; ++li)
                {
                    Light l = GetAdditionalLight(li, positionWS);
                    // wrap a little so lamps also light surfaces at grazing angles (softer PS1 look)
                    half ndl = saturate(dot(normalWS, l.direction) * 0.8 + 0.2);
                    light += l.color * (l.distanceAttenuation * ndl);
                }

                half3 vcol = lerp(half3(1, 1, 1), input.color.rgb, _VertexColorStrength);
                o.light = min(light * vcol, _LightClamp.xxx);

                o.fogFactor = ComputeFogFactor(positionCS.z);
                o.positionCS = PS1SnapClipPosition(positionCS);

                float2 uv = TRANSFORM_TEX(input.uv, _BaseMap);
                o.uv = uv;
                o.uvAffine = uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 uv = lerp(i.uv, i.uvAffine, _AffineStrength);
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv) * _BaseColor;
                #if defined(_ALPHATEST_ON)
                    clip(tex.a - _Cutoff);
                #endif
                half3 color = tex.rgb * i.light + tex.rgb * _EmissionColor.rgb;
                color = MixFog(color, i.fogFactor);
                return half4(color, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull [_Cull]
            Offset [_OffsetFactor], [_OffsetUnits]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                o.positionCS = PS1SnapClipPosition(TransformObjectToHClip(input.positionOS.xyz));
                o.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return o;
            }

            half frag(Varyings i) : SV_Target
            {
                #if defined(_ALPHATEST_ON)
                    clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a * _BaseColor.a - _Cutoff);
                #endif
                return 0;
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
