Shader "GemStoneHorizon/UI/JokerGem"
{
    Properties
    {
        [PerRendererData] _MainTex ("Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _HueSpeed ("Rainbow Speed", Range(-2,2)) = 0.24
        _HueSpread ("Rainbow Spread", Range(0,2)) = 0.55
        _Saturation ("Color Saturation", Range(0,1)) = 0.9
        _Brightness ("Brightness", Range(0,1)) = 0.95
        _TextureDetail ("Gem Shading Detail", Range(0,1)) = 0.65
        _RingCount ("Ripple Count", Range(1,8)) = 3
        _RingWidth ("Ripple Width", Range(0.02,0.8)) = 0.16
        _RingOpacity ("Ripple Opacity", Range(0,1)) = 0.65
        _HaloWidth ("Ripple Glow Width", Range(0.01,0.35)) = 0.16
        _HaloOpacity ("Ripple Glow Opacity", Range(0,1)) = 0.28
        _ScrollSpeed ("Ripple Speed", Range(-2,2)) = 0.6
        _PulseSpeed ("Burst Pulse Speed", Range(0,2)) = 0.65
        _PulseStrength ("Burst Pulse Strength", Range(0,1)) = 0.32

        // Standard uGUI masking properties.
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
        Tags
        {
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
            "RenderType" = "Transparent"
            "PreviewType" = "Plane"
            "CanUseSpriteAtlas" = "True"
        }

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
            Name "JokerGem"

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP

            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                float2 localPosition : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            sampler2D _MainTex;
            half4 _TextureSampleAdd;
            half4 _Color;
            float _HueSpeed, _HueSpread, _ScrollSpeed, _PulseSpeed;
            float _RingCount, _RingWidth, _HaloWidth;
            half _Saturation, _Brightness, _TextureDetail;
            half _RingOpacity, _HaloOpacity, _PulseStrength;
            float4 _ClipRect;

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.localPosition = v.vertex.xy;
                o.uv = v.uv;
                o.color = v.color * _Color;
                return o;
            }

            half4 frag(v2f i) : SV_Target
            {
                half4 tex = tex2D(_MainTex, i.uv) + _TextureSampleAdd;

                // Radial UV distance: 0 at the centre, 1 at the midpoints of the edges.
                float radius = length((i.uv - float2(0.5, 0.5)) * 2.0);

                // Smooth rainbow cycle, with a radial hue gradient across the whole gem.
                float hue = frac(_Time.y * _HueSpeed + radius * _HueSpread);
                half3 rainbow = saturate(abs(frac(hue + float3(0.0, 0.666667, 0.333333)) * 6.0 - 3.0) - 1.0);
                rainbow = lerp(half3(1,1,1), rainbow, _Saturation) * _Brightness;

                // Use the original gem's luminance to retain facets and shading.
                // Texture Detail = 0 gives an entirely procedural rainbow surface.
                half detail = saturate(dot(tex.rgb, half3(0.2126, 0.7152, 0.0722)));
                half shading = lerp(1.0, 0.30 + 0.70 * detail, _TextureDetail);
                half3 gemRGB = rainbow * shading;

                // Repeating energy ripples travel from the centre to the edges.
                float count = max(1.0, floor(_RingCount + 0.5));
                float phase = frac(_Time.y * _ScrollSpeed * count);
                float ringDistance = abs(frac(radius * count - phase + 0.5) - 0.5);
                float halfWidth = _RingWidth * 0.5;
                float haloWidth = min(_HaloWidth, 0.5 - halfWidth);
                half core = 1.0 - smoothstep(halfWidth, halfWidth + 0.02, ringDistance);
                half halo = 1.0 - smoothstep(halfWidth, halfWidth + haloWidth, ringDistance);
                half ripple = saturate(max(core * _RingOpacity, halo * _HaloOpacity));

                // Smooth, localized energy pulse at the centre, not a hard flash.
                half pulse = (0.5 + 0.5 * sin(_Time.y * _PulseSpeed * 6.2831853)) * step(0.001, _PulseSpeed);
                half centreGlow = (1.0 - smoothstep(0.0, 0.8, radius)) * pulse * _PulseStrength;
                half energy = saturate(ripple + centreGlow * (1.0 - ripple));
                half3 RGB = lerp(gemRGB, half3(1,1,1), energy);

                // Keep the source alpha so the entire effect follows the actual gem shape.
                half4 col = half4(RGB * i.color.rgb, saturate(tex.a * i.color.a));

                #ifdef UNITY_UI_CLIP_RECT
                col.a *= UnityGet2DClipping(i.localPosition, _ClipRect);
                #endif

                #ifdef UNITY_UI_ALPHACLIP
                clip(col.a - 0.001);
                #endif

                return col;
            }
            ENDCG
        }
    }
}

