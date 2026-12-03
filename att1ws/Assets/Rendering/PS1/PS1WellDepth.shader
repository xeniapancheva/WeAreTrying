// Raycasted 3D parallax deep well interior shader for URP (PS1 style).
// Renders on a flat disc just inside the well stone rim (above the Square ground mesh),
// casting a view ray into a virtual deep wet-stone cylinder with abyssal water at the bottom.
Shader "PS1/WellDepth"
{
    Properties
    {
        [MainTexture] _BaseMap ("Stone Texture", 2D) = "gray" {}
        _WellCenterWS ("Well Opening Center (WS)", Vector) = (0, 0.80, 0, 0)
        _WellRadiusWS ("Well Inner Radius (WS)", Float) = 1.18
        _WellDepthWS ("Virtual Well Depth (WS)", Float) = 14.0
        _WallTint ("Wall Tint", Color) = (0.48, 0.53, 0.58, 1)
        _RimLight ("Rim Light", Float) = 0.85
        _DepthFalloff ("Depth Darkness Falloff", Float) = 0.34
        _WaterGlowColor ("Abyss Water Glow", Color) = (0.14, 0.34, 0.56, 1)
        _WaterGlowStrength ("Water Glow Strength", Float) = 0.55
        _SnapStrength ("Vertex Snapping", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+5" "IgnoreProjector" = "True" }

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
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _WellCenterWS;
                float _WellRadiusWS;
                float _WellDepthWS;
                half4 _WallTint;
                half _RimLight;
                half _DepthFalloff;
                half4 _WaterGlowColor;
                half _WaterGlowStrength;
                half _SnapStrength;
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

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half fogFactor : TEXCOORD1;
            };

            Varyings vert(Attributes input)
            {
                Varyings o = (Varyings)0;
                float3 posWS = TransformObjectToWorld(input.positionOS.xyz);
                float4 posCS = TransformWorldToHClip(posWS);
                o.positionWS = posWS;
                o.fogFactor = ComputeFogFactor(posCS.z);
                o.positionCS = PS1SnapClipPosition(posCS);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 relXZ = i.positionWS.xz - _WellCenterWS.xz;
                float R = max(0.1, _WellRadiusWS);
                float distXZ = length(relXZ);
                clip(R - distXZ);

                float3 rayDir = normalize(i.positionWS - _WorldSpaceCameraPos);
                // Guard grazing/upward rays so the pit always reads as deep abyss
                float rayY = min(rayDir.y, -0.02);
                float3 safeDir = normalize(float3(rayDir.x, rayY, rayDir.z));

                // Ray-cylinder intersection in XZ: |relXZ + t * safeDir.xz|^2 = R^2
                float a = dot(safeDir.xz, safeDir.xz);
                float b = dot(relXZ, safeDir.xz);
                float c = dot(relXZ, relXZ) - R * R;

                float tWall = 1e5;
                if (a > 1e-6)
                {
                    float disc = max(0.0, b * b - a * c);
                    tWall = max(0.0, (-b + sqrt(disc)) / a);
                }

                float depthMax = max(1.0, _WellDepthWS);
                float tFloor = -depthMax / safeDir.y;

                bool hitWall = (tWall < tFloor);
                float tHit = hitWall ? tWall : tFloor;
                float3 hitWS = i.positionWS + safeDir * tHit;
                float depth = clamp(_WellCenterWS.y - hitWS.y, 0.0, depthMax);

                half3 col;
                if (hitWall)
                {
                    float2 wallXZ = hitWS.xz - _WellCenterWS.xz;
                    float angle = atan2(wallXZ.y, wallXZ.x); // -PI..PI
                    float2 uv = float2((angle / 6.2831853 + 0.5) * 3.5, depth * 0.55);
                    half3 stone = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).rgb * _WallTint.rgb;

                    // Subtle stone brick horizontal ring shadows for extra depth perception
                    half ringShade = 0.85 + 0.15 * sin(depth * 5.5);
                    half atten = _RimLight * exp(-depth * _DepthFalloff);

                    // Faint cold glow rising from the water far below
                    half bottomGlow = exp(-(depthMax - depth) * 0.45) * _WaterGlowStrength * 0.45;
                    col = stone * ringShade * atten + _WaterGlowColor.rgb * bottomGlow;
                }
                else
                {
                    // Pitch-black abyssal water at the bottom with eerie slow circular ripples
                    float rFloor = length(hitWS.xz - _WellCenterWS.xz) / R;
                    half ripple = 0.5 + 0.5 * sin(rFloor * 14.0 - _Time.y * 1.9);
                    half centerGlow = saturate(1.0 - rFloor * 0.95);
                    half shimmer = (0.22 + 0.38 * ripple) * centerGlow * _WaterGlowStrength;
                    col = half3(0.008, 0.012, 0.018) + _WaterGlowColor.rgb * shimmer;
                }

                // Soft dark rim ambient occlusion right where the cylinder meets the stone lip
                half edgeAo = lerp(0.55, 1.0, saturate((R - distXZ) / (R * 0.14)));
                col *= edgeAo;

                col = MixFog(col, i.fogFactor);
                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
