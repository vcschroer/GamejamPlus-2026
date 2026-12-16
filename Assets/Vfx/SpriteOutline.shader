Shader "Custom/SpriteHullOutline"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)

        [Header(Borda Interna Papel)]
        _OutlineColor ("Inner Outline Color", Color) = (0.98, 0.96, 0.90, 1)
        _OutlineThickness ("Inner Thickness", Range(0, 15)) = 5

        [Header(Borda Externa Preta)]
        _OuterBorderColor ("Outer Border Color", Color) = (0.1, 0.08, 0.08, 1)
        _OuterBorderThickness ("Outer Border Thickness", Range(0, 8)) = 1.5

        [Header(Suavizacao)]
        _EdgeSoftness ("Edge Smoothness", Range(0.1, 3.0)) = 1.0
    }

    SubShader
    {
        Tags
        { 
            "Queue"="Transparent" 
            "IgnoreProjector"="True" 
            "RenderType"="Transparent" 
            "PreviewType"="Plane"
            "CanUseSpriteAtlas"="True"
        }

        Cull Off
        Lighting Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata_t
            {
                float4 vertex   : POSITION;
                float4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
            };

            struct v2f
            {
                float4 vertex   : SV_POSITION;
                fixed4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
            };

            fixed4 _Color;
            fixed4 _OutlineColor;
            float _OutlineThickness;
            fixed4 _OuterBorderColor;
            float _OuterBorderThickness;
            float _EdgeSoftness;

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;

            v2f vert(appdata_t IN)
            {
                v2f OUT;
                OUT.vertex = UnityObjectToClipPos(IN.vertex);
                OUT.texcoord = IN.texcoord;
                OUT.color = IN.color * _Color;
                return OUT;
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                fixed4 texColor = tex2D(_MainTex, IN.texcoord) * IN.color;

                float innerRadius = _OutlineThickness;
                float totalRadius = _OutlineThickness + _OuterBorderThickness;

                if (totalRadius <= 0.001)
                {
                    return texColor;
                }

                float minDist = totalRadius + _EdgeSoftness + 1.0;
                const int RINGS = 6;
                const int SECTORS = 24;
                float ringStep = totalRadius / (float)RINGS;

                for (int r = 1; r <= RINGS; r++)
                {
                    float dist = r * ringStep;
                    if (dist - ringStep > minDist) break;

                    for (int s = 0; s < SECTORS; s++)
                    {
                        float angle = (6.2831853 * s) / (float)SECTORS;
                        float2 dir = float2(cos(angle), sin(angle));
                        float2 offset = dir * dist * _MainTex_TexelSize.xy;

                        float neighborAlpha = tex2D(_MainTex, IN.texcoord + offset).a;
                        if (neighborAlpha > 0.05)
                        {
                            float subPixelDist = dist + (1.0 - neighborAlpha) * ringStep;
                            if (subPixelDist < minDist)
                            {
                                minDist = subPixelDist;
                            }
                        }
                    }
                }

                float aa = max(0.05, _EdgeSoftness * 0.5);

                float outerMask = 1.0 - smoothstep(totalRadius - aa, totalRadius + aa, minDist);
                float borderBlend = smoothstep(innerRadius - aa, innerRadius + aa, minDist);

                fixed4 outlineCol = lerp(_OutlineColor, _OuterBorderColor, borderBlend);
                outlineCol.a *= outerMask * IN.color.a;

                float spriteMask = smoothstep(0.15, 0.55, texColor.a);
                fixed4 finalColor = lerp(outlineCol, texColor, spriteMask);
                finalColor.a = max(outlineCol.a, texColor.a);

                return finalColor;
            }
            ENDCG
        }
    }
}