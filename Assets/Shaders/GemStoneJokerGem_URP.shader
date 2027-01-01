Shader "GemStoneHorizon/URP/JokerGem"
{
    Properties
    {
        [MainTexture] _BaseMap ("Base Texture", 2D) = "white" {}
        [MainColor] _BaseColor ("Gem Colour", Color) = (1,1,1,1)
        [HDR] _EffectColor ("Energy Colour", Color) = (1.5,1.5,1.5,1)
        _FacetShading ("Unlit Facet Shading", Range(0,1)) = 0.65
        _PatternScale ("Pattern Scale", Range(0.1,5)) = 1
        _PatternCenter ("Pattern Pivot Offset (Object Space)", Vector) = (0,0,0,0)
        _HueSpeed ("Rainbow Speed", Range(-2,2)) = 0.24
        _HueSpread ("Rainbow Spread", Range(0,2)) = 0.55
        _Saturation ("Colour Saturation", Range(0,1)) = 0.9
        _Brightness ("Brightness", Range(0,2)) = 0.95
        _TextureDetail ("Texture Detail", Range(0,1)) = 0.65
        _RingCount ("Ring Count", Range(1,8)) = 3
        _RingWidth ("Ring Width", Range(0.02,0.8)) = 0.16
        _RingOpacity ("Ring Opacity", Range(0,1)) = 0.65
        _HaloWidth ("Glow Width", Range(0.01,0.35)) = 0.16
        _HaloOpacity ("Glow Opacity", Range(0,1)) = 0.28
        _ScrollSpeed ("Ripple Speed", Range(-2,2)) = 0.6
        _PulseSpeed ("Burst Pulse Speed", Range(0,2)) = 0.65
        _PulseStrength ("Burst Pulse Strength", Range(0,1)) = 0.32
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        Cull Back
        ZWrite On
        ZTest LEqual

        Pass
        {
            Name "GemUnlit"
            Tags { "LightMode" = "SRPDefaultUnlit" }

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half4 _EffectColor;
                float4 _PatternCenter;
                float _PatternScale;
                half _FacetShading;
                float _HueSpeed, _HueSpread, _RingCount, _RingWidth, _ScrollSpeed, _PulseSpeed;
                half _Saturation, _Brightness, _TextureDetail, _RingOpacity, _HaloWidth, _HaloOpacity, _PulseStrength;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 pattern : TEXCOORD1;
                half3 normalVS : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv * _BaseMap_ST.xy + _BaseMap_ST.zw;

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

                output.normalVS = TransformWorldToViewDir(TransformObjectToWorldNormal(input.normalOS), true);
                return output;
            }

            // A stable camera-space fake key light retains the facets without
            // sampling real scene lights or requiring a URP Lit shader.
            half FacetShade(half3 normalVS)
            {
                half3 n = normalize(normalVS);
                half value = 0.30h + 0.70h * saturate(dot(n, normalize(half3(-0.35h, 0.55h, 1.0h))));
                return lerp(1.0h, value, _FacetShading);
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
                half3 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb;
                float radius = length(input.pattern * 2.0);
                float count = max(1.0, floor(_RingCount + 0.5));
                float wave = radius * count - _Time.y * _ScrollSpeed * count;
                float mask = EnergyMask(wave, _RingWidth, _RingOpacity, _HaloWidth, _HaloOpacity);
                float hue = frac(_Time.y * _HueSpeed + radius * _HueSpread);
                half3 rainbow = saturate(abs(frac(hue + float3(0.0, 0.666667, 0.333333)) * 6.0 - 3.0) - 1.0);
                rainbow = lerp(half3(1,1,1), rainbow, _Saturation) * _Brightness;
                half detail = saturate(dot(tex, half3(0.2126h, 0.7152h, 0.0722h)));
                half shading = lerp(1.0h, 0.30h + 0.70h * detail, _TextureDetail);
                half3 baseColour = rainbow * shading * _BaseColor.rgb * FacetShade(input.normalVS);
                half pulse = (0.5h + 0.5h * sin(_Time.y * _PulseSpeed * 6.2831853)) * step(0.001, _PulseSpeed);
                half centreGlow = (1.0h - smoothstep(0.0h, 0.8h, radius)) * pulse * _PulseStrength;
                half energy = saturate(mask + centreGlow * (1.0h - mask));
                half3 colour = lerp(baseColour, _EffectColor.rgb, energy);
                return half4(colour, 1.0h);
            }
            ENDHLSL
        }
    }
    FallBack Off
}

