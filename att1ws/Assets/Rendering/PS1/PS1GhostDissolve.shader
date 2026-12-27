// PS1-style spectral Bayer-dithered dissolve shader for URP.
// Preserves the character's original _BaseMap texture while sweeping a pale ethereal glow
// upward from feet to head and dissolving cleanly pixel-by-pixel with a 4x4 Bayer matrix.
Shader "PS1/GhostDissolve"
{
    Properties
    {
        [MainTexture] _BaseMap ("Texture", 2D) = "white" {}
        [MainColor] _BaseColor ("Color", Color) = (1, 1, 1, 1)
        _GlowColor ("Spectral Glow Color", Color) = (0.72, 0.90, 1.0, 1)
        _Dissolve ("Dissolve Progress", Range(0, 1)) = 0
        _BaseY ("World Foot Y", Float) = 0
        _Height ("Character Height", Float) = 1.9
        _SnapStrength ("Vertex Snapping", Range(0, 1)) = 1
        [Toggle(_ALPHATEST_ON)] _AlphaClip ("Alpha Clip", Float) = 0
        _Cutoff ("Alpha Cutoff", Range(0, 1)) = 0.5
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest" "IgnoreProjector" = "True" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half4 _GlowColor;
                half _Dissolve;
                float _BaseY;
                float _Height;
                half _SnapStrength;
                half _Cutoff;
            CBUFFER_END

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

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

            // Classic PS1 4x4 Bayer ordered dither threshold in [0..1]
            half Bayer4x4(float2 screenPos)
            {
                int x = int(fmod(abs(floor(screenPos.x)), 4.0));
                int y = int(fmod(abs(floor(screenPos.y)), 4.0));
                int idx = y * 4 + x;
                const half m[16] = {
                     0.0/16.0,  8.0/16.0,  2.0/16.0, 10.0/16.0,
                    12.0/16.0,  4.0/16.0, 14.0/16.0,  6.0/16.0,
                     3.0/16.0, 11.0/16.0,  1.0/16.0,  9.0/16.0,
                    15.0/16.0,  7.0/16.0, 13.0/16.0,  5.0/16.0
                };
                return m[idx];
            }

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half fogFactor : TEXCOORD2;
            };

            Varyings vert(Attributes input)
            {
                Varyings o = (Varyings)0;
                float3 posWS = TransformObjectToWorld(input.positionOS.xyz);
                float4 posCS = TransformWorldToHClip(posWS);
                o.positionWS = posWS;
                o.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                o.fogFactor = ComputeFogFactor(posCS.z);
                o.positionCS = PS1SnapClipPosition(posCS);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv) * _BaseColor;
                #if defined(_ALPHATEST_ON)
                    clip(tex.a - _Cutoff);
                #endif

                // Smooth upward dissipation from feet (0) to head (1) mixed with gentle world-space wisps
                float hNorm = saturate((i.positionWS.y - _BaseY) / max(0.2, _Height));
                float wisp = 0.14 * sin(i.positionWS.x * 11.0 + _Time.y * 4.5) * cos(i.positionWS.z * 11.0 - _Time.y * 3.8);
                float localCut = _Dissolve * 1.45 - (hNorm * 0.45) + wisp;

                half threshold = Bayer4x4(i.positionCS.xy);
                clip(1.0 - localCut - threshold);

                // Spectral cold-white luminescence grows right along the dissolving edge & overall as she fades
                half edgeGlow = saturate((localCut + 0.35) * 1.6);
                half3 col = lerp(tex.rgb * 0.85, _GlowColor.rgb * 1.35, saturate(_Dissolve * 0.75 + edgeGlow * 0.55));
                col = MixFog(col, i.fogFactor);
                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
