// Stylised low-fi night sky: fog-coloured horizon, dark zenith, moon with halo and blocky stars.
Shader "PS1/NightSky"
{
    Properties
    {
        _ZenithColor ("Zenith Color", Color) = (0.015, 0.02, 0.045, 1)
        _HorizonColor ("Horizon Color (used when fog is off)", Color) = (0.08, 0.09, 0.12, 1)
        _HorizonHeight ("Horizon Blend Height", Range(0.01, 1)) = 0.35
        _UseFogColor ("Horizon Uses Fog Color", Range(0, 1)) = 1
        _MoonDirection ("Moon Direction", Vector) = (-0.3, 0.45, 0.85, 0)
        [HDR] _MoonColor ("Moon Color", Color) = (1.1, 1.05, 0.9, 1)
        _MoonSize ("Moon Size", Range(0.001, 0.1)) = 0.025
        _MoonHalo ("Moon Halo", Range(0, 1)) = 0.35
        _StarDensity ("Star Density", Range(0, 0.05)) = 0.012
        _StarBrightness ("Star Brightness", Range(0, 2)) = 0.6
        _StarGrid ("Star Grid Size", Float) = 180
    }

    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ZenithColor;
                half4 _HorizonColor;
                half _HorizonHeight;
                half _UseFogColor;
                float4 _MoonDirection;
                half4 _MoonColor;
                half _MoonSize;
                half _MoonHalo;
                half _StarDensity;
                half _StarBrightness;
                float _StarGrid;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.dir = v.positionOS.xyz;
                return o;
            }

            float Hash31(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.zyx + 31.32);
                return frac((p.x + p.y) * p.z);
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 dir = normalize(i.dir);
                half3 horizon = lerp(_HorizonColor.rgb, unity_FogColor.rgb, _UseFogColor);
                float h = saturate(dir.y / _HorizonHeight);
                half3 col = lerp(horizon, _ZenithColor.rgb, smoothstep(0.0, 1.0, h));

                // blocky stars, fading out towards the foggy horizon
                float3 cell = floor(dir * _StarGrid);
                float rnd = Hash31(cell);
                float star = step(1.0 - _StarDensity, rnd) * saturate((dir.y - 0.12) * 3.0);
                col += star * _StarBrightness * (0.5 + 0.5 * Hash31(cell + 17.0));

                // moon disc + halo
                float3 moonDir = normalize(_MoonDirection.xyz);
                float d = 1.0 - dot(dir, moonDir);
                float disc = step(d, _MoonSize * _MoonSize * 8.0);
                float halo = exp(-d * 140.0) * _MoonHalo;
                col = lerp(col, _MoonColor.rgb, disc);
                col += _MoonColor.rgb * halo * 0.35;

                // below the horizon: blend into fog
                col = lerp(col, horizon, saturate(-dir.y * 6.0));
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}
