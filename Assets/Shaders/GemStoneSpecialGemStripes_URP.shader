Shader "GemStoneHorizon/URP/SpecialGemStripes"
{
    Properties
    {
        [HDR] _EffectColor ("Energy Colour", Color) = (1.5,1.5,1.5,1)
        _PatternScale ("Pattern Scale", Range(0.1,5)) = 1
        _PatternCenter ("Pattern Pivot Offset (Object Space)", Vector) = (0,0,0,0)
        [Enum(Horizontal,0,Vertical,1)] _Direction ("Stripe Direction", Float) = 0
        _StripeCount ("Stripe Count", Range(1,12)) = 4
        _StripeWidth ("Stripe Width", Range(0.02,0.8)) = 0.18
        _StripeOpacity ("Stripe Opacity", Range(0,1)) = 0.8
        _HaloWidth ("Glow Width", Range(0.01,0.35)) = 0.12
        _HaloOpacity ("Glow Opacity", Range(0,1)) = 0.22
        _ScrollSpeed ("Scroll Speed", Range(-2,2)) = 0.3
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }
        Cull Back
        ZWrite Off
        ZTest LEqual
        Offset -1, -1
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            Name "GemOverlayUnlit"
            Tags { "LightMode" = "SRPDefaultUnlit" }

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _EffectColor;
                float4 _PatternCenter;
                float _PatternScale;
                float _Direction, _StripeCount, _StripeWidth, _ScrollSpeed;
                half _StripeOpacity, _HaloWidth, _HaloOpacity;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 pattern : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);

                // The pattern follows this mesh's pivot, not its UV islands,
                // and remains camera-aligned while the physical gem spins.
                float3 deltaWS = TransformObjectToWorldDir(input.positionOS.xyz - _PatternCenter.xyz, false);
                float3 deltaVS = TransformWorldToViewDir(deltaWS, false);

                // Compensate for the object's world scale, including its parent.
                float sx = length(TransformObjectToWorldDir(float3(1,0,0), false));
                float sy = length(TransformObjectToWorldDir(float3(0,1,0), false));
                float sz = length(TransformObjectToWorldDir(float3(0,0,1), false));
                float worldScale = max(max(sx, sy), max(sz, 0.00001));
                output.pattern = deltaVS.xy / worldScale * _PatternScale;

                return output;
            }

            // White core plus a softer halo with derivative anti-aliasing.
            float EnergyMask(float wave, float width, float opacity, float haloWidth, float haloOpacity)
            {
                float d = abs(frac(wave + 0.5) - 0.5);
                float w = width * 0.5;
                float aa = clamp(fwidth(wave), 0.005, 0.12);
                float halo = max(haloWidth, aa);
                float core = 1.0 - smoothstep(w, w + aa, d);
                float glow = 1.0 - smoothstep(w, min(0.5, w + halo), d);
                return saturate(max(core * opacity, glow * haloOpacity));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                // Horizontal bands move along Y; vertical bands move along X.
                float axis = lerp(input.pattern.y, input.pattern.x, step(0.5, _Direction));
                float count = max(1.0, floor(_StripeCount + 0.5));
                float wave = (axis + 0.5) * count - _Time.y * _ScrollSpeed * count;
                float mask = EnergyMask(wave, _StripeWidth, _StripeOpacity, _HaloWidth, _HaloOpacity);
                // The original URP material remains visible between the bands.
                half alpha = mask * saturate(_EffectColor.a);
                clip(alpha - 0.001h);
                return half4(_EffectColor.rgb, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}

