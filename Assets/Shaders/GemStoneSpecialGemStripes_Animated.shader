Shader "GemStoneHorizon/UI/SpecialGemStripes"
{
    Properties
    {
        [PerRendererData] _MainTex ("Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        [Enum(Horizontal,0,Vertical,1)] _Direction ("Stripe Direction", Float) = 0
        _StripeCount ("Stripe Count", Range(1,12)) = 4
        _StripeWidth ("Stripe Width", Range(0.02,0.8)) = 0.18
        _StripeOpacity ("Stripe Opacity", Range(0,1)) = 0.8
        _HaloWidth ("Glow Width", Range(0.01,0.35)) = 0.12
        _HaloOpacity ("Glow Opacity", Range(0,1)) = 0.22
        _ScrollSpeed ("Scroll Speed", Range(-2,2)) = 0.3
        [Toggle] _OverlayOnly ("Transparent Overlay Only", Float) = 0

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
            Name "SpecialGemStripes"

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
            float _Direction, _StripeCount, _StripeWidth, _HaloWidth, _ScrollSpeed;
            half _StripeOpacity, _HaloOpacity, _OverlayOnly;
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

                // Horizontal stripes move along Y; vertical stripes move along X.
                // Positive speed moves up/right; negative speed moves down/left.
                float axis = lerp(i.uv.y, i.uv.x, step(0.5, _Direction));
                float count = max(1.0, floor(_StripeCount + 0.5));
                float phase = frac(_Time.y * _ScrollSpeed * count);
                float stripeDistance = abs(frac(axis * count - phase) - 0.5);
                float halfWidth = _StripeWidth * 0.5;

                // Soft white core and lower-opacity halo. Gaps are unaffected.
                float edge = 0.02;
                float haloWidth = min(_HaloWidth, 0.5 - halfWidth);
                half core = 1.0 - smoothstep(halfWidth, halfWidth + edge, stripeDistance);
                half halo = 1.0 - smoothstep(halfWidth, halfWidth + haloWidth, stripeDistance);
                half opacity = saturate(max(core * _StripeOpacity, halo * _HaloOpacity));

                half textureAlpha = saturate(tex.a * i.color.a);
                half3 gemRGB = tex.rgb * i.color.rgb;
                half3 white = half3(1, 1, 1);
                half overlayOnly = step(0.5, _OverlayOnly);

                // Default: composite the white effect over the gem in one pass.
                // Overlay Only: output translucent stripes for a separate RawImage.
                half3 RGB = lerp(lerp(gemRGB, white, opacity), white, overlayOnly);
                half alpha = textureAlpha * lerp(1.0, opacity, overlayOnly);
                half4 col = half4(RGB, alpha);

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

