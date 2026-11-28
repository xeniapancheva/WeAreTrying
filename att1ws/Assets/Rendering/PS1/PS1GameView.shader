// UI shader for the full-screen "GameView" RawImage that shows the low-res game render texture.
// Emulates the PS1 GPU output: 15-bit colour (5 bits per channel) with the PS1 4x4 ordered dither,
// applied per render-texture pixel, plus optional colour grading and subtle CRT scanlines.
Shader "PS1/GameView"
{
    Properties
    {
        [PerRendererData] _MainTex ("Render Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)

        _ColorLevels ("Levels Per Channel (PS1 = 32)", Range(2, 256)) = 32
        _DitherStrength ("Dither Strength", Range(0, 2)) = 1
        _Brightness ("Brightness", Range(0, 2)) = 1
        _Contrast ("Contrast", Range(0, 2)) = 1
        _Saturation ("Saturation", Range(0, 2)) = 1
        _ShadowTint ("Shadow Tint", Color) = (0, 0, 0, 0)
        _Scanlines ("Scanline Intensity", Range(0, 1)) = 0.12

        // --- standard UI properties
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "IgnoreProjector" = "True" "RenderType" = "Transparent" "PreviewType" = "Plane" "CanUseSpriteAtlas" = "True" }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            Name "Default"
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP

            struct appdata_t
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 texcoord : TEXCOORD0;
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                fixed4 color : COLOR;
                float2 texcoord : TEXCOORD0;
                float4 worldPosition : TEXCOORD1;
            };

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            fixed4 _Color;
            float4 _ClipRect;
            float _ColorLevels;
            float _DitherStrength;
            float _Brightness;
            float _Contrast;
            float _Saturation;
            fixed4 _ShadowTint;
            float _Scanlines;

            v2f vert(appdata_t v)
            {
                v2f o;
                o.worldPosition = v.vertex;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.texcoord = v.texcoord;
                o.color = v.color * _Color;
                return o;
            }

            // PS1 GPU dither matrix (values in 8-bit units)
            static const float kDither[16] =
            {
                -4, 0, -3, 1,
                 2, -2, 3, -1,
                -3, 1, -4, 0,
                 3, -1, 2, -2
            };

            fixed4 frag(v2f i) : SV_Target
            {
                float2 size = _MainTex_TexelSize.zw;
                float2 pixel = floor(i.texcoord * size);
                float2 uv = (pixel + 0.5) / size;
                float4 tex = tex2D(_MainTex, uv);

                // work in display (gamma) space like the real hardware
                float3 c = saturate(tex.rgb);
                #if !defined(UNITY_COLORSPACE_GAMMA)
                    c = LinearToGammaSpace(c);
                #endif

                // grading
                c *= _Brightness;
                c = (c - 0.5) * _Contrast + 0.5;
                float luma = dot(c, float3(0.299, 0.587, 0.114));
                c = lerp(luma.xxx, c, _Saturation);
                c += _ShadowTint.rgb * _ShadowTint.a * (1.0 - saturate(luma * 2.0));
                c = saturate(c);

                // ordered dither + quantisation to N levels per channel
                int2 p = int2(pixel) & 3;
                float step = 256.0 / _ColorLevels;
                float d = kDither[p.y * 4 + p.x] * _DitherStrength * (step / 8.0);
                float3 c8 = c * 255.0 + d;
                c8 = floor(c8 / step + 0.5) * step;
                c = saturate(c8 / 255.0);

                // subtle CRT scanlines along render-texture rows
                float row = frac(i.texcoord.y * size.y);
                c *= lerp(1.0 - _Scanlines, 1.0, sin(row * 3.14159265));

                #if !defined(UNITY_COLORSPACE_GAMMA)
                    c = GammaToLinearSpace(c);
                #endif

                fixed4 color = fixed4(c, 1) * i.color;
                #ifdef UNITY_UI_CLIP_RECT
                    color.a *= UnityGet2DClipping(i.worldPosition.xy, _ClipRect);
                #endif
                #ifdef UNITY_UI_ALPHACLIP
                    clip(color.a - 0.001);
                #endif
                return color;
            }
            ENDCG
        }
    }
}
