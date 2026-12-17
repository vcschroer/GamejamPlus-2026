Shader "Custom/IrregularTrail"
{
    Properties
    {
        [HDR] _Color ("Trail Color", Color) = (0.3, 1.0, 0.85, 1.0)
        _NoiseScale ("Noise Scale", Float) = 4.5
        _ScrollSpeed ("Scroll Speed", Float) = 2.5
        _EdgeCutoff ("Edge Cutoff", Range(0.0, 1.0)) = 0.42
        _FadePower ("Tail Taper Power", Range(0.2, 5.0)) = 0.8
        _NoiseStrength ("Noise Strength", Range(0.0, 2.0)) = 1.15
        _WobbleAmount ("Side Wobble Amount", Range(0.0, 1.0)) = 0.45
        _WobbleSpeed ("Side Wobble Speed", Float) = 3.5
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
        }

        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _NoiseScale;
                float _ScrollSpeed;
                float _EdgeCutoff;
                float _FadePower;
                float _NoiseStrength;
                float _WobbleAmount;
                float _WobbleSpeed;
            CBUFFER_END

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);

                float a = Hash21(i);
                float b = Hash21(i + float2(1.0, 0.0));
                float c = Hash21(i + float2(0.0, 1.0));
                float d = Hash21(i + float2(1.0, 1.0));

                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            float FbmNoise(float2 p)
            {
                float value = 0.0;
                float amplitude = 0.5;
                for (int i = 0; i < 3; i++)
                {
                    value += amplitude * ValueNoise(p);
                    p *= 2.0;
                    amplitude *= 0.5;
                }
                return value;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 uv = IN.uv;

                float wobble = (FbmNoise(float2(uv.x * _NoiseScale - _Time.y * _WobbleSpeed, 1.3)) - 0.5) * 2.0;
                float shiftedY = (uv.y - 0.5) + wobble * _WobbleAmount * saturate(uv.x + 0.25);
                float sideMask = 1.0 - saturate(abs(shiftedY) * 2.0);

                float tailMask = pow(saturate(1.0 - uv.x), _FadePower);

                float2 noiseUV = float2(uv.x * _NoiseScale - _Time.y * _ScrollSpeed, uv.y * _NoiseScale * 1.3);
                float noise = FbmNoise(noiseUV);

                float baseShape = sideMask * tailMask;
                float carvedShape = baseShape + (noise - 0.5) * _NoiseStrength;
                float alphaMask = step(_EdgeCutoff, carvedShape);

                half4 finalColor = _Color * IN.color;
                finalColor.a *= alphaMask;

                return finalColor;
            }
            ENDHLSL
        }
    }
}